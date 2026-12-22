package com.mesadaapp.mobile.ui.tarefas

import androidx.lifecycle.ViewModel
import androidx.lifecycle.ViewModelProvider
import androidx.lifecycle.viewModelScope
import com.mesadaapp.mobile.data.local.TarefaEntity
import com.mesadaapp.mobile.data.repository.TarefasRepository
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharingStarted
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.stateIn
import kotlinx.coroutines.launch

class MinhasTarefasViewModel(private val tarefasRepository: TarefasRepository) : ViewModel() {

    val tarefas: StateFlow<List<TarefaEntity>> = tarefasRepository.observarTarefas()
        .stateIn(viewModelScope, SharingStarted.WhileSubscribed(5_000), emptyList())

    val pendentes: StateFlow<Int> = tarefasRepository.observarQuantidadePendente()
        .stateIn(viewModelScope, SharingStarted.WhileSubscribed(5_000), 0)

    private val _atualizando = MutableStateFlow(false)
    val atualizando: StateFlow<Boolean> = _atualizando

    /** Aviso para o filho (marcação recusada, sem conexão...). Some quando ele toca em "ok". */
    private val _aviso = MutableStateFlow<String?>(null)
    val aviso: StateFlow<String?> = _aviso

    private val _sessaoExpirada = MutableStateFlow(false)
    val sessaoExpirada: StateFlow<Boolean> = _sessaoExpirada

    /** Envia o que ficou pendente e depois baixa a lista atual. Sem rede, mantém o que já está no aparelho. */
    fun atualizar() {
        if (_atualizando.value) return
        _atualizando.value = true
        viewModelScope.launch {
            val relatorio = tarefasRepository.sincronizarPendentes()
            if (relatorio.sessaoExpirada) {
                _sessaoExpirada.value = true
            } else {
                val avisos = relatorio.rejeitadas.map { (e, motivo) -> motivo }
                if (avisos.isNotEmpty()) _aviso.value = avisos.joinToString("\n")
                val resultado = tarefasRepository.atualizarTarefas()
                if (resultado.isFailure && tarefas.value.isEmpty()) {
                    _aviso.value = "Sem conexão. Mostrando o que está salvo neste aparelho."
                }
            }
            _atualizando.value = false
        }
    }

    fun limparAviso() { _aviso.value = null }

    companion object {
        fun factory(tarefasRepository: TarefasRepository) = object : ViewModelProvider.Factory {
            @Suppress("UNCHECKED_CAST")
            override fun <T : ViewModel> create(modelClass: Class<T>): T =
                MinhasTarefasViewModel(tarefasRepository) as T
        }
    }
}
