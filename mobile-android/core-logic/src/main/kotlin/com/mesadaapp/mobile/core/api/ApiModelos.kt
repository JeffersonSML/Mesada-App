package com.mesadaapp.mobile.core.api

import com.mesadaapp.mobile.core.ExecucaoPendente
import com.mesadaapp.mobile.core.StatusExecucaoLocal
import java.time.Instant
import kotlinx.serialization.ExperimentalSerializationApi
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json

/**
 * Contrato JSON com o backend para o app do filho. Os testes leem respostas REAIS da API
 * (src/test/resources/fixtures, geradas pelos controllers do backend), então um campo renomeado lá
 * quebra aqui antes de quebrar no aparelho. Valores em dinheiro vêm como número JSON (Double basta para
 * exibição; o cálculo é sempre do servidor). Enums vêm como texto: "Feito", "Parcial", "NaoFeito", "Pendente"...
 */
@OptIn(ExperimentalSerializationApi::class)
val ApiJson: Json = Json {
    ignoreUnknownKeys = true // o backend pode ganhar campos sem quebrar apps antigos
    explicitNulls = false
}

/** GET /api/tarefas/minhas */
@Serializable
data class MinhaTarefaDto(
    val tarefaUsuarioId: String,
    val tarefaId: String,
    val nome: String,
    val descricao: String? = null,
    val modoCalculo: String,
    val valor: Double? = null,
    val pontos: Double? = null,
    val permiteParcial: Boolean,
    val requerAprovacao: Boolean,
    /** "Nenhuma" ou "Foto" — se "Foto", o app pede a foto ao marcar. */
    val tipoEvidencia: String,
)

/** Corpo de POST /api/execucoes. `chaveIdempotencia` = execucaoLocalId; `marcadaEm` = hora do aparelho (ISO-8601, UTC). */
@Serializable
data class MarcarExecucaoBody(
    val tarefaUsuarioId: String,
    val status: String,
    val percentualConclusao: Double,
    val chaveIdempotencia: String,
    val marcadaEm: String,
)

/** Resposta de POST /api/execucoes (201 criada, 200 se a chave já tinha sido processada). */
@Serializable
data class ExecucaoDto(
    val id: String,
    val tarefaUsuarioId: String,
    val dataExecucao: String,
    val status: String,
    val percentualConclusao: Double,
    val statusAprovacao: String,
    val valorCalculado: Double? = null,
    val pontosCalculado: Double? = null,
    val nomeTarefa: String? = null,
    val nomeFilho: String? = null,
    val tipoEvidencia: String? = null,
    val quantidadeEvidencias: Int = 0,
)

/** GET /api/meu/saldo — prévia do ciclo em andamento. Datas "yyyy-MM-dd". */
@Serializable
data class SaldoDto(
    val dataInicio: String,
    val dataFim: String,
    val mesadaBase: Double,
    val somaBonus: Double,
    val somaMultas: Double,
    val saldoDevedorAnterior: Double,
    val valorFinalPrevisto: Double,
    val saldoDevedorPrevisto: Double,
)

/** GET /api/meu/ciclos */
@Serializable
data class CicloDto(
    val id: String,
    val dataInicio: String,
    val dataFim: String,
    val mesadaBase: Double,
    val somaBonus: Double,
    val somaMultas: Double,
    val saldoDevedorAnterior: Double,
    val valorFinal: Double? = null,
    val saldoDevedorResultante: Double,
)

/** GET /api/meu/historico */
@Serializable
data class HistoricoItemDto(
    val id: String,
    val dataExecucao: String,
    val status: String,
    val percentualConclusao: Double,
    val statusAprovacao: String,
    val valorCalculado: Double? = null,
    val pontosCalculado: Double? = null,
    val nomeTarefa: String? = null,
    val nomeCategoria: String? = null,
)

/** Corpo de erro (ProblemDetails) — `title` já é uma frase em português pronta para mostrar. */
@Serializable
data class ProblemaDto(val title: String? = null, val status: Int? = null)

/** POST /api/dispositivos e /api/dispositivos/remover */
@Serializable
data class RegistrarDispositivoBody(val token: String, val plataforma: String = "android")

@Serializable
data class RemoverDispositivoBody(val token: String)

fun StatusExecucaoLocal.paraApi(): String = when (this) {
    StatusExecucaoLocal.FEITO -> "Feito"
    StatusExecucaoLocal.PARCIAL -> "Parcial"
    StatusExecucaoLocal.NAO_FEITO -> "NaoFeito"
    StatusExecucaoLocal.PENDENTE -> throw IllegalArgumentException("'Pendente' é o estado inicial: não se envia ao servidor.")
}

fun ExecucaoPendente.paraCorpoApi(): MarcarExecucaoBody = MarcarExecucaoBody(
    tarefaUsuarioId = tarefaUsuarioId,
    status = status.paraApi(),
    percentualConclusao = percentualConclusao,
    chaveIdempotencia = execucaoLocalId,
    marcadaEm = Instant.ofEpochMilli(timestampLocalEpochMillis).toString(),
)
