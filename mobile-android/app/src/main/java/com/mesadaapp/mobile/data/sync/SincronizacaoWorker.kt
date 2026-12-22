package com.mesadaapp.mobile.data.sync

import android.content.Context
import androidx.work.BackoffPolicy
import androidx.work.Constraints
import androidx.work.CoroutineWorker
import androidx.work.ExistingWorkPolicy
import androidx.work.NetworkType
import androidx.work.OneTimeWorkRequestBuilder
import androidx.work.WorkManager
import androidx.work.WorkerParameters
import com.mesadaapp.mobile.MesadaApplication
import java.util.concurrent.TimeUnit

/**
 * Envia as marcações pendentes assim que houver rede, mesmo com o app fechado. `retry()` quando sobrou
 * item por falha passageira (o WorkManager reagenda com backoff); sucesso/sessão expirada encerram.
 */
class SincronizacaoWorker(contexto: Context, parametros: WorkerParameters) : CoroutineWorker(contexto, parametros) {

    override suspend fun doWork(): Result {
        val app = applicationContext as MesadaApplication
        val relatorio = app.tarefasRepository.sincronizarPendentes()
        return if (relatorio.interrompidaPorFalha) Result.retry() else Result.success()
    }

    companion object {
        private const val NOME = "sincronizar-marcacoes"

        /** Idempotente: várias chamadas seguidas viram uma só execução. */
        fun agendar(contexto: Context) {
            val pedido = OneTimeWorkRequestBuilder<SincronizacaoWorker>()
                .setConstraints(Constraints.Builder().setRequiredNetworkType(NetworkType.CONNECTED).build())
                .setBackoffCriteria(BackoffPolicy.EXPONENTIAL, 30, TimeUnit.SECONDS)
                .build()
            WorkManager.getInstance(contexto).enqueueUniqueWork(NOME, ExistingWorkPolicy.KEEP, pedido)
        }
    }
}
