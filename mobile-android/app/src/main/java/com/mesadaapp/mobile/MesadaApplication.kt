package com.mesadaapp.mobile

import android.app.Application
import com.mesadaapp.mobile.data.TokenStore
import com.mesadaapp.mobile.data.local.MesadaDatabase
import com.mesadaapp.mobile.data.remote.ApiService
import com.mesadaapp.mobile.data.remote.NetworkModule
import com.mesadaapp.mobile.data.repository.AutenticacaoRepository
import com.mesadaapp.mobile.data.repository.ContaRepository
import com.mesadaapp.mobile.data.repository.TarefasRepository
import com.mesadaapp.mobile.push.PushRegistrar
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob

/**
 * Localizador de serviços simples e explícito — sem framework de injeção de
 * dependência. O app tem poucas dependências e um único usuário (o filho);
 * Hilt/Koin seriam complexidade sem benefício claro neste estágio.
 */
class MesadaApplication : Application() {

    /** Trabalho que precisa sobreviver à tela (ex.: registrar o push logo após o login). */
    val escopo = CoroutineScope(SupervisorJob() + Dispatchers.Default)

    lateinit var tokenStore: TokenStore
        private set
    lateinit var apiService: ApiService
        private set
    lateinit var autenticacaoRepository: AutenticacaoRepository
        private set
    lateinit var tarefasRepository: TarefasRepository
        private set
    lateinit var contaRepository: ContaRepository
        private set
    lateinit var pushRegistrar: PushRegistrar
        private set

    override fun onCreate() {
        super.onCreate()

        tokenStore = TokenStore(this)
        apiService = NetworkModule.criarApiService(tokenStore)
        autenticacaoRepository = AutenticacaoRepository(apiService, tokenStore)
        contaRepository = ContaRepository(apiService)
        pushRegistrar = PushRegistrar(this, apiService)

        val database = MesadaDatabase.obterInstancia(this)
        tarefasRepository = TarefasRepository(apiService, database.tarefaDao(), database.execucaoPendenteDao())
    }
}
