package com.mesadaapp.mobile.data.repository

import com.mesadaapp.mobile.core.api.CicloDto
import com.mesadaapp.mobile.core.api.HistoricoItemDto
import com.mesadaapp.mobile.core.api.SaldoDto
import com.mesadaapp.mobile.data.remote.ApiService
import kotlinx.coroutines.CancellationException

/** Saldo e histórico do filho: leituras online (cada tela mostra "sem conexão" quando falha; nada é inventado). */
class ContaRepository(private val api: ApiService) {

    suspend fun saldo(): Result<SaldoDto> = lerOnline { api.saldo() }

    suspend fun ciclos(): Result<List<CicloDto>> = lerOnline { api.ciclos() }

    suspend fun historico(): Result<List<HistoricoItemDto>> = lerOnline { api.historico() }

    private suspend fun <T> lerOnline(bloco: suspend () -> T): Result<T> = try {
        Result.success(bloco())
    } catch (e: CancellationException) {
        throw e
    } catch (e: Exception) {
        Result.failure(e)
    }
}
