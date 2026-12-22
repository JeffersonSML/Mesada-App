package com.mesadaapp.mobile.core.api

import com.mesadaapp.mobile.core.ExecucaoPendente
import com.mesadaapp.mobile.core.StatusExecucaoLocal
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFailsWith
import kotlin.test.assertNull
import kotlin.test.assertTrue
import kotlinx.serialization.builtins.ListSerializer
import kotlinx.serialization.encodeToString

/** As fixtures são respostas reais do backend (geradas pelos controllers, ver docs/adr/0005). */
class ContratoApiTest {

    private fun fixture(nome: String) =
        checkNotNull(this::class.java.getResource("/fixtures/$nome.json")) { "fixture $nome ausente" }.readText()

    @Test
    fun `minhas tarefas real do backend e lida`() {
        val t = ApiJson.decodeFromString(ListSerializer(MinhaTarefaDto.serializer()), fixture("minhas-tarefas")).single()
        assertEquals("Lavar prato", t.nome)
        assertEquals("Todo dia", t.descricao)
        assertEquals(5.0, t.valor)
        assertNull(t.pontos)
        assertEquals("ValorDireto", t.modoCalculo)
        assertTrue(t.permiteParcial && t.requerAprovacao)
        assertEquals("Foto", t.tipoEvidencia)
    }

    @Test
    fun `execucao criada real do backend e lida`() {
        val e = ApiJson.decodeFromString(ExecucaoDto.serializer(), fixture("marcar-201"))
        assertEquals("Parcial", e.status)
        assertEquals(50.0, e.percentualConclusao)
        assertEquals("Pendente", e.statusAprovacao)
        assertEquals(2.5, e.valorCalculado)
        assertEquals("Foto", e.tipoEvidencia)
        assertEquals(0, e.quantidadeEvidencias)
    }

    @Test
    fun `saldo historico e ciclos reais do backend sao lidos`() {
        val s = ApiJson.decodeFromString(SaldoDto.serializer(), fixture("saldo"))
        assertEquals(100.0, s.mesadaBase)
        assertEquals(100.0, s.valorFinalPrevisto)
        assertEquals("2026-12-22", s.dataInicio)

        val h = ApiJson.decodeFromString(ListSerializer(HistoricoItemDto.serializer()), fixture("historico")).single()
        assertEquals("Lavar prato", h.nomeTarefa)
        assertEquals("Casa", h.nomeCategoria)
        assertEquals("Parcial", h.status)

        assertTrue(ApiJson.decodeFromString(ListSerializer(CicloDto.serializer()), fixture("ciclos")).isEmpty())
    }

    @Test
    fun `erro 400 real do backend traz a frase pronta para o filho`() {
        val p = ApiJson.decodeFromString(ProblemaDto.serializer(), fixture("marcar-400"))
        assertEquals("Status 'feito' exige percentual de conclusão igual a 100.", p.title)
        assertEquals(400, p.status)
    }

    @Test
    fun `campos novos no backend nao quebram o app`() {
        val json = """{"title":"x","status":400,"traceId":"abc","errors":{"a":["b"]}}"""
        assertEquals("x", ApiJson.decodeFromString(ProblemaDto.serializer(), json).title)
    }

    @Test
    fun `corpo de envio usa id local como chave e hora do aparelho em ISO UTC`() {
        val pendente = ExecucaoPendente(
            execucaoLocalId = "11111111-2222-3333-4444-555555555555",
            tarefaUsuarioId = "aaaa",
            status = StatusExecucaoLocal.NAO_FEITO,
            percentualConclusao = 0.0,
            timestampLocalEpochMillis = 1_700_000_000_000,
            evidenciaPathLocal = null,
        )
        val corpo = pendente.paraCorpoApi()
        assertEquals("11111111-2222-3333-4444-555555555555", corpo.chaveIdempotencia)
        assertEquals("NaoFeito", corpo.status)
        assertEquals("2023-11-14T22:13:20Z", corpo.marcadaEm)

        val json = ApiJson.encodeToString(corpo)
        assertTrue(json.contains("\"chaveIdempotencia\":\"11111111-2222-3333-4444-555555555555\""), json)
        assertTrue(json.contains("\"percentualConclusao\":0.0"), json)
    }

    @Test
    fun `status pendente nunca vai para o servidor`() {
        assertFailsWith<IllegalArgumentException> { StatusExecucaoLocal.PENDENTE.paraApi() }
        assertEquals("Feito", StatusExecucaoLocal.FEITO.paraApi())
        assertEquals("Parcial", StatusExecucaoLocal.PARCIAL.paraApi())
    }
}
