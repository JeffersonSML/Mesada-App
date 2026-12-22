package com.mesadaapp.mobile.push

import com.google.firebase.messaging.FirebaseMessagingService
import com.mesadaapp.mobile.MesadaApplication
import kotlinx.coroutines.launch

/**
 * O FCM mostra sozinho a notificação enviada pelo backend quando o app está em segundo plano. Este serviço
 * só cuida da renovação do token. Se ainda não há sessão (filho não vinculou o aparelho), a chamada é
 * rejeitada com 401 e ignorada: o registro acontece de qualquer jeito logo após o login.
 */
class MesadaFirebaseService : FirebaseMessagingService() {
    override fun onNewToken(token: String) {
        val app = application as MesadaApplication
        app.escopo.launch { app.pushRegistrar.registrarToken(token) }
    }
}
