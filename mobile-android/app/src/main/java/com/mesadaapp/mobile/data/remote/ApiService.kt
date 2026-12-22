package com.mesadaapp.mobile.data.remote

import com.mesadaapp.mobile.core.api.CicloDto
import com.mesadaapp.mobile.core.api.ExecucaoDto
import com.mesadaapp.mobile.core.api.HistoricoItemDto
import com.mesadaapp.mobile.core.api.MarcarExecucaoBody
import com.mesadaapp.mobile.core.api.MinhaTarefaDto
import com.mesadaapp.mobile.core.api.RegistrarDispositivoBody
import com.mesadaapp.mobile.core.api.RemoverDispositivoBody
import com.mesadaapp.mobile.core.api.SaldoDto
import com.mesadaapp.mobile.data.remote.dto.ResgatarConviteRequest
import com.mesadaapp.mobile.data.remote.dto.TokenResponse
import okhttp3.MultipartBody
import okhttp3.ResponseBody
import retrofit2.Response
import retrofit2.http.Body
import retrofit2.http.GET
import retrofit2.http.Multipart
import retrofit2.http.POST
import retrofit2.http.Part
import retrofit2.http.Path
import retrofit2.http.Query

/**
 * Endpoints do backend usados pelo app do filho. Os DTOs vivem em :core-logic (pacote core.api) e são
 * testados contra respostas reais do backend. Chamadas que o app precisa classificar por status HTTP
 * (envio offline) devolvem `Response<...>`; as de leitura lançam em erro e quem chama trata.
 */
interface ApiService {

    @POST("api/auth/convites/{codigo}/resgatar")
    suspend fun resgatarConvite(
        @Path("codigo") codigo: String,
        @Body request: ResgatarConviteRequest,
    ): TokenResponse

    @GET("api/tarefas/minhas")
    suspend fun minhasTarefas(): List<MinhaTarefaDto>

    /** 201 = criada; 200 = a chave de idempotência já tinha sido processada (reenvio). */
    @POST("api/execucoes")
    suspend fun marcarExecucao(@Body corpo: MarcarExecucaoBody): Response<ExecucaoDto>

    /** Campo multipart `arquivo`; JPEG/PNG/WebP até 5 MB, no máximo 3 por execução. */
    @Multipart
    @POST("api/execucoes/{id}/evidencias")
    suspend fun enviarEvidencia(
        @Path("id") execucaoId: String,
        @Part arquivo: MultipartBody.Part,
    ): Response<ResponseBody>

    @GET("api/meu/saldo")
    suspend fun saldo(): SaldoDto

    @GET("api/meu/ciclos")
    suspend fun ciclos(): List<CicloDto>

    @GET("api/meu/historico")
    suspend fun historico(@Query("limite") limite: Int = 50): List<HistoricoItemDto>

    @POST("api/dispositivos")
    suspend fun registrarDispositivo(@Body corpo: RegistrarDispositivoBody): Response<Unit>

    @POST("api/dispositivos/remover")
    suspend fun removerDispositivo(@Body corpo: RemoverDispositivoBody): Response<Unit>
}
