package com.mesadaapp.mobile.core.api

import com.mesadaapp.mobile.core.ExecucaoPendente
import com.mesadaapp.mobile.core.FilaSincronizacao
import com.mesadaapp.mobile.core.StatusExecucaoLocal
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertTrue
import kotlinx.coroutines.runBlocking

class SincronizadorTest {

    private fun item(id: String, t: Long) = ExecucaoPendente(id, "tu-$id", StatusExecucaoLocal.FEITO, 100.0, t, null)

    private fun fila(vararg itens: ExecucaoPendente) = FilaSincronizacao().also { f -> itens.forEach(f::enfileirar) }

    private class Roteiro(vararg respostas: ResultadoEnvio) : EnviadorExecucoes {
        private val fila = ArrayDeque(respostas.toList())
        val enviados = mutableListOf<String>()
        override suspend fun enviar(execucao: ExecucaoPendente): ResultadoEnvio {
            enviados += execucao.execucaoLocalId
            return fila.removeFirstOrNull() ?: ResultadoEnvio.Enviado
        }
    }

    @Test
    fun `envia tudo em ordem de marcacao e esvazia a fila`() = runBlocking {
        val f = fila(item("b", 200), item("a", 100), item("c", 300))
        val r = Roteiro()
        val rel = Sincronizador(f, r).sincronizar()
        assertEquals(listOf("a", "b", "c"), r.enviados)
        assertEquals(3, rel.enviadas)
        assertEquals(0, f.tamanho)
        assertTrue(!rel.interrompidaPorFalha && !rel.sessaoExpirada && rel.rejeitadas.isEmpty())
    }

    @Test
    fun `falha transitoria para a rodada, gasta tentativa so do item e mantem a ordem`() = runBlocking {
        val f = fila(item("a", 100), item("b", 200), item("c", 300))
        val r = Roteiro(ResultadoEnvio.Enviado, ResultadoEnvio.Transitorio)
        val rel = Sincronizador(f, r).sincronizar()
        assertEquals(listOf("a", "b"), r.enviados) // c nem foi tentado
        assertTrue(rel.interrompidaPorFalha)
        assertEquals(1, rel.enviadas)
        assertEquals(2, f.tamanho)
        assertEquals(1, f.pendentes().single { it.execucaoLocalId == "b" }.tentativasEnvio)
        assertEquals(0, f.pendentes().single { it.execucaoLocalId == "c" }.tentativasEnvio)

        // Próxima rodada, rede de volta: continua de b, sem pular nem repetir a.
        val r2 = Roteiro()
        Sincronizador(f, r2).sincronizar()
        assertEquals(listOf("b", "c"), r2.enviados)
        assertEquals(0, f.tamanho)
    }

    @Test
    fun `rejeitado sai da fila com o motivo e o resto segue`() = runBlocking {
        val f = fila(item("a", 100), item("b", 200))
        val r = Roteiro(ResultadoEnvio.Rejeitado("Esta aderência está inativa."), ResultadoEnvio.Enviado)
        val rel = Sincronizador(f, r).sincronizar()
        assertEquals(1, rel.enviadas)
        assertEquals("a", rel.rejeitadas.single().first.execucaoLocalId)
        assertEquals("Esta aderência está inativa.", rel.rejeitadas.single().second)
        assertEquals(0, f.tamanho)
    }

    @Test
    fun `sessao expirada para sem gastar tentativa`() = runBlocking {
        val f = fila(item("a", 100), item("b", 200))
        val rel = Sincronizador(f, Roteiro(ResultadoEnvio.SessaoExpirada)).sincronizar()
        assertTrue(rel.sessaoExpirada)
        assertEquals(0, rel.enviadas)
        assertEquals(2, f.tamanho)
        assertTrue(f.pendentes().all { it.tentativasEnvio == 0 })
    }

    @Test
    fun `depois de cinco falhas seguidas o item sai da rodada e fica para intervencao`() = runBlocking {
        val f = fila(item("a", 100))
        repeat(5) { Sincronizador(f, Roteiro(ResultadoEnvio.Transitorio)).sincronizar() }
        assertEquals(1, f.comFalhaPermanente().size)
        val r = Roteiro()
        val rel = Sincronizador(f, r).sincronizar()
        assertTrue(r.enviados.isEmpty())
        assertEquals(0, rel.enviadas)
    }

    @Test
    fun `classificacao dos codigos HTTP`() {
        assertEquals(ResultadoEnvio.Enviado, classificarRespostaHttp(201, null))
        assertEquals(ResultadoEnvio.Enviado, classificarRespostaHttp(200, null)) // reenvio idempotente
        assertEquals(ResultadoEnvio.SessaoExpirada, classificarRespostaHttp(401, null))
        for (c in listOf(408, 429, 500, 502, 503)) assertEquals(ResultadoEnvio.Transitorio, classificarRespostaHttp(c, null), "código $c")
        assertEquals(ResultadoEnvio.Rejeitado("frase"), classificarRespostaHttp(400, "frase"))
        assertEquals(ResultadoEnvio.Rejeitado("O servidor não aceitou esta marcação."), classificarRespostaHttp(404, null))
        assertEquals(ResultadoEnvio.Rejeitado("O servidor não aceitou esta marcação."), classificarRespostaHttp(403, null))
    }
}
