package com.mesadaapp.mobile.data.repository

import com.mesadaapp.mobile.core.ExecucaoPendente
import com.mesadaapp.mobile.core.FilaSincronizacao
import com.mesadaapp.mobile.core.StatusExecucaoLocal
import com.mesadaapp.mobile.core.api.ApiJson
import com.mesadaapp.mobile.core.api.ProblemaDto
import com.mesadaapp.mobile.core.api.RelatorioSincronizacao
import com.mesadaapp.mobile.core.api.ResultadoEnvio
import com.mesadaapp.mobile.core.api.Sincronizador
import com.mesadaapp.mobile.core.api.classificarRespostaHttp
import com.mesadaapp.mobile.core.api.paraCorpoApi
import com.mesadaapp.mobile.data.local.ExecucaoPendenteDao
import com.mesadaapp.mobile.data.local.ExecucaoPendenteEntity
import com.mesadaapp.mobile.data.local.TarefaDao
import com.mesadaapp.mobile.data.local.TarefaEntity
import com.mesadaapp.mobile.data.remote.ApiService
import java.io.File
import java.io.IOException
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.MultipartBody
import okhttp3.RequestBody.Companion.asRequestBody

/**
 * Tarefas do filho com cache local (Room) e envio offline-first das marcações.
 *
 * - `atualizarTarefas()` baixa `GET /api/tarefas/minhas` e substitui o cache.
 * - `marcarConclusao()` grava na fila local (funciona sem rede).
 * - `sincronizarPendentes()` esvazia a fila com o :core-logic (Sincronizador). Reenviar é seguro: a chave de
 *   idempotência é o id local da marcação, então se a resposta se perder o servidor devolve a mesma execução.
 */
class TarefasRepository(
    private val api: ApiService,
    private val tarefaDao: TarefaDao,
    private val execucaoPendenteDao: ExecucaoPendenteDao,
) {
    private val travaSincronizacao = Mutex()

    fun observarTarefas(): Flow<List<TarefaEntity>> = tarefaDao.observarTarefas()

    fun observarQuantidadePendente(): Flow<Int> = execucaoPendenteDao.observarQuantidade()

    suspend fun obterTarefa(tarefaUsuarioId: String): TarefaEntity? = tarefaDao.obter(tarefaUsuarioId)

    suspend fun atualizarTarefas(): Result<Unit> = try {
        val tarefas = api.minhasTarefas().map {
            TarefaEntity(
                tarefaUsuarioId = it.tarefaUsuarioId,
                nome = it.nome,
                descricao = it.descricao,
                prazoEpochMillis = null,
                permiteParcial = it.permiteParcial,
                tipoEvidencia = it.tipoEvidencia,
            )
        }
        tarefaDao.substituirTodas(tarefas)
        Result.success(Unit)
    } catch (e: CancellationException) {
        throw e
    } catch (e: Exception) {
        Result.failure(e)
    }

    suspend fun marcarConclusao(
        tarefaUsuarioId: String,
        status: StatusExecucaoLocal,
        percentualConclusao: Double,
        evidenciaPathLocal: String?,
    ) {
        val execucao = ExecucaoPendente(
            execucaoLocalId = java.util.UUID.randomUUID().toString(),
            tarefaUsuarioId = tarefaUsuarioId,
            status = status,
            percentualConclusao = percentualConclusao,
            timestampLocalEpochMillis = System.currentTimeMillis(),
            evidenciaPathLocal = evidenciaPathLocal,
        )
        execucaoPendenteDao.enfileirar(execucao.paraEntity())
    }

    /** Esvazia a fila local contra o servidor e devolve o relatório (enviadas, recusadas, sessão expirada...). */
    suspend fun sincronizarPendentes(): RelatorioSincronizacao = travaSincronizacao.withLock {
        val doBanco = execucaoPendenteDao.listarPendentes()
        val fila = FilaSincronizacao()
        doBanco.forEach { fila.enfileirar(it.paraCore()) }

        val relatorio = Sincronizador(fila) { enviar(it) }.sincronizar()

        // Reflete no banco o que a fila decidiu: saiu → apaga; ficou com tentativas novas → atualiza.
        val restantes = (fila.pendentes() + fila.comFalhaPermanente()).associateBy { it.execucaoLocalId }
        for (linha in doBanco) {
            val atual = restantes[linha.execucaoLocalId]
            when {
                atual == null -> execucaoPendenteDao.remover(linha)
                atual.tentativasEnvio != linha.tentativasEnvio -> execucaoPendenteDao.enfileirar(atual.paraEntity())
            }
        }
        relatorio
    }

    private suspend fun enviar(execucao: ExecucaoPendente): ResultadoEnvio {
        val resposta = try {
            api.marcarExecucao(execucao.paraCorpoApi())
        } catch (e: CancellationException) {
            throw e
        } catch (e: IOException) {
            return ResultadoEnvio.Transitorio
        } catch (e: Exception) {
            // Resposta 2xx que o app não entendeu (contrato mudou?): não perde a marcação, tenta de novo depois.
            return ResultadoEnvio.Transitorio
        }

        if (!resposta.isSuccessful) {
            return classificarRespostaHttp(resposta.code(), mensagemDoErro(resposta.errorBody()?.string()))
        }
        val execucaoId = resposta.body()?.id ?: return ResultadoEnvio.Transitorio
        val caminho = execucao.evidenciaPathLocal ?: return ResultadoEnvio.Enviado
        return enviarFoto(execucaoId, caminho)
    }

    /**
     * A marcação já está no servidor; a foto é o segundo passo. Falha passageira → tenta tudo de novo depois
     * (o POST repetido devolve 200 com a mesma execução). Foto recusada (4xx) ou arquivo perdido não prende a
     * fila: a marcação vale, só a foto fica de fora.
     */
    private suspend fun enviarFoto(execucaoId: String, caminho: String): ResultadoEnvio {
        val arquivo = File(caminho)
        if (!arquivo.exists()) return ResultadoEnvio.Enviado
        val parte = MultipartBody.Part.createFormData(
            "arquivo", arquivo.name, arquivo.asRequestBody("image/jpeg".toMediaType()),
        )
        val resposta = try {
            api.enviarEvidencia(execucaoId, parte)
        } catch (e: CancellationException) {
            throw e
        } catch (e: Exception) {
            return ResultadoEnvio.Transitorio
        }
        return when (val r = classificarRespostaHttp(resposta.code(), null)) {
            ResultadoEnvio.Enviado -> { arquivo.delete(); ResultadoEnvio.Enviado }
            is ResultadoEnvio.Rejeitado -> ResultadoEnvio.Enviado
            else -> r
        }
    }

    private fun mensagemDoErro(corpo: String?): String? =
        corpo?.let { runCatching { ApiJson.decodeFromString(ProblemaDto.serializer(), it).title }.getOrNull() }
}

private fun ExecucaoPendente.paraEntity() = ExecucaoPendenteEntity(
    execucaoLocalId = execucaoLocalId,
    tarefaUsuarioId = tarefaUsuarioId,
    status = status.name,
    percentualConclusao = percentualConclusao,
    timestampLocalEpochMillis = timestampLocalEpochMillis,
    evidenciaPathLocal = evidenciaPathLocal,
    tentativasEnvio = tentativasEnvio,
)

private fun ExecucaoPendenteEntity.paraCore() = ExecucaoPendente(
    execucaoLocalId = execucaoLocalId,
    tarefaUsuarioId = tarefaUsuarioId,
    status = StatusExecucaoLocal.valueOf(status),
    percentualConclusao = percentualConclusao,
    timestampLocalEpochMillis = timestampLocalEpochMillis,
    evidenciaPathLocal = evidenciaPathLocal,
    tentativasEnvio = tentativasEnvio,
)
