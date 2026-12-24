package com.mesadaapp.mobile.push

import android.content.Context
import com.google.firebase.FirebaseApp
import com.google.firebase.messaging.FirebaseMessaging
import com.mesadaapp.mobile.core.api.RegistrarDispositivoBody
import com.mesadaapp.mobile.core.api.RemoverDispositivoBody
import com.mesadaapp.mobile.data.remote.ApiService
import kotlin.coroutines.resume
import kotlin.coroutines.resumeWithException
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.suspendCancellableCoroutine

/**
 * Registra o token FCM do aparelho no backend (`POST /api/dispositivos`). Sem `google-services.json` o Firebase
 * não inicializa e tudo aqui vira no-op: o app funciona normalmente, só sem push. Chamar depois do login e a
 * cada abertura (o token pode ter mudado); o backend é idempotente.
 */
class PushRegistrar(private val contexto: Context, private val api: ApiService) {

    private val firebaseDisponivel: Boolean
        get() = FirebaseApp.getApps(contexto).isNotEmpty()

    suspend fun registrar() {
        if (!firebaseDisponivel) return
        val token = try { obterToken() } catch (e: CancellationException) { throw e } catch (e: Exception) { return }
        registrarToken(token)
    }

    /** Também chamado por MesadaFirebaseService quando o FCM troca o token. */
    suspend fun registrarToken(token: String) {
        try {
            api.registrarDispositivo(RegistrarDispositivoBody(token = token, plataforma = "android"))
        } catch (e: CancellationException) {
            throw e
        } catch (e: Exception) {
            // Sem rede agora: a próxima abertura do app tenta de novo.
        }
    }

    /** Antes de limpar a sessão: este aparelho deixa de receber avisos desta pessoa. */
    suspend fun remover() {
        if (!firebaseDisponivel) return
        try {
            api.removerDispositivo(RemoverDispositivoBody(obterToken()))
        } catch (e: CancellationException) {
            throw e
        } catch (e: Exception) {
            // melhor esforço
        }
    }

    private suspend fun obterToken(): String = suspendCancellableCoroutine { cont ->
        FirebaseMessaging.getInstance().token
            .addOnSuccessListener { cont.resume(it) }
            .addOnFailureListener { cont.resumeWithException(it) }
    }
}
