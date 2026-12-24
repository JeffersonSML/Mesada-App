package com.mesadaapp.mobile.core.api

import com.mesadaapp.mobile.core.ExecucaoPendente
import com.mesadaapp.mobile.core.FilaSincronizacao

/** O que a camada de rede conclui de um envio. Quem traduz HTTP → isto é o ApiService do app. */
sealed interface ResultadoEnvio {
    /** 200/201: o servidor tem a execução (inclusive se já tinha, pela chave de idempotência). */
    data object Enviado : ResultadoEnvio

    /** 4xx que não vai melhorar com nova tentativa (aderência inativa, dados inválidos...). `mensagem` é para o filho. */
    data class Rejeitado(val mensagem: String) : ResultadoEnvio

    /** Sem rede, timeout, 5xx, 408/429: tentar de novo depois. */
    data object Transitorio : ResultadoEnvio

    /** 401: o token venceu. Parar e pedir novo vínculo; não é culpa do item. */
    data object SessaoExpirada : ResultadoEnvio
}

fun interface EnviadorExecucoes {
    suspend fun enviar(execucao: ExecucaoPendente): ResultadoEnvio
}

data class RelatorioSincronizacao(
    val enviadas: Int,
    /** Execuções que o servidor recusou de vez e saíram da fila, com o motivo para mostrar ao filho. */
    val rejeitadas: List<Pair<ExecucaoPendente, String>>,
    val sessaoExpirada: Boolean,
    /** Parou por falha transitória (sobraram itens para a próxima rodada). */
    val interrompidaPorFalha: Boolean,
)

/**
 * Esvazia a fila em ordem (FIFO). Regras:
 *  - Enviado → sai da fila.
 *  - Rejeitado → sai da fila (reenviar não adianta) e vai para o relatório.
 *  - Transitorio → conta uma tentativa SÓ nesse item e PARA a rodada (sem rede, não adianta tentar os outros
 *    nem gastar as tentativas deles; a ordem de marcação é preservada).
 *  - SessaoExpirada → para sem gastar tentativa.
 * Reenviar é seguro: a chave de idempotência é o `execucaoLocalId`.
 */
class Sincronizador(private val fila: FilaSincronizacao, private val enviador: EnviadorExecucoes) {

    suspend fun sincronizar(): RelatorioSincronizacao {
        var enviadas = 0
        val rejeitadas = mutableListOf<Pair<ExecucaoPendente, String>>()
        while (true) {
            val proxima = fila.proximoParaEnvio() ?: return RelatorioSincronizacao(enviadas, rejeitadas, sessaoExpirada = false, interrompidaPorFalha = false)
            when (val resultado = enviador.enviar(proxima)) {
                ResultadoEnvio.Enviado -> {
                    fila.marcarComoEnviado(proxima.execucaoLocalId)
                    enviadas++
                }
                is ResultadoEnvio.Rejeitado -> {
                    fila.marcarComoEnviado(proxima.execucaoLocalId)
                    rejeitadas += proxima to resultado.mensagem
                }
                ResultadoEnvio.Transitorio -> {
                    fila.marcarFalhaDeEnvio(proxima.execucaoLocalId)
                    return RelatorioSincronizacao(enviadas, rejeitadas, sessaoExpirada = false, interrompidaPorFalha = true)
                }
                ResultadoEnvio.SessaoExpirada ->
                    return RelatorioSincronizacao(enviadas, rejeitadas, sessaoExpirada = true, interrompidaPorFalha = false)
            }
        }
    }
}

/** Classificação padrão de status HTTP, isolada aqui para ser testada (o app só repassa o código). */
fun classificarRespostaHttp(codigo: Int, mensagemDoServidor: String?): ResultadoEnvio = when {
    codigo in 200..299 -> ResultadoEnvio.Enviado
    codigo == 401 -> ResultadoEnvio.SessaoExpirada
    codigo == 408 || codigo == 429 || codigo >= 500 -> ResultadoEnvio.Transitorio
    else -> ResultadoEnvio.Rejeitado(mensagemDoServidor ?: "O servidor não aceitou esta marcação.")
}
