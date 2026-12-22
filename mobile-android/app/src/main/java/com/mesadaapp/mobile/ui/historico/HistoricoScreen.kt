package com.mesadaapp.mobile.ui.historico

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import androidx.lifecycle.ViewModel
import androidx.lifecycle.ViewModelProvider
import androidx.lifecycle.viewModelScope
import androidx.lifecycle.viewmodel.compose.viewModel
import com.mesadaapp.mobile.core.api.HistoricoItemDto
import com.mesadaapp.mobile.data.repository.ContaRepository
import com.mesadaapp.mobile.ui.common.Estado
import com.mesadaapp.mobile.ui.common.EstadoDaTela
import com.mesadaapp.mobile.ui.common.dataBr
import com.mesadaapp.mobile.ui.common.emReais
import com.mesadaapp.mobile.ui.common.mensagemDeFalhaDeRede
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.launch

class HistoricoViewModel(private val repositorio: ContaRepository) : ViewModel() {
    private val _estado = MutableStateFlow<Estado<List<HistoricoItemDto>>>(Estado.Carregando)
    val estado: StateFlow<Estado<List<HistoricoItemDto>>> = _estado

    fun carregar() {
        _estado.value = Estado.Carregando
        viewModelScope.launch {
            _estado.value = repositorio.historico().fold(
                onSuccess = { Estado.Pronto(it) },
                onFailure = { Estado.Erro(mensagemDeFalhaDeRede()) },
            )
        }
    }

    companion object {
        fun factory(repositorio: ContaRepository) = object : ViewModelProvider.Factory {
            @Suppress("UNCHECKED_CAST")
            override fun <T : ViewModel> create(modelClass: Class<T>): T = HistoricoViewModel(repositorio) as T
        }
    }
}

private fun situacao(i: HistoricoItemDto): String {
    val feito = when (i.status) {
        "Feito" -> "Feita"
        "Parcial" -> "Parcial (${i.percentualConclusao.toInt()}%)"
        "NaoFeito" -> "Não feita"
        else -> i.status
    }
    val aprovacao = when (i.statusAprovacao) {
        "Pendente" -> " · aguardando aprovação"
        "Aprovado" -> " · aprovada"
        "Rejeitado" -> " · não aprovada"
        else -> ""
    }
    return feito + aprovacao
}

@Composable
fun HistoricoScreen(
    contaRepository: ContaRepository,
    viewModel: HistoricoViewModel = viewModel(factory = HistoricoViewModel.factory(contaRepository)),
) {
    val estado by viewModel.estado.collectAsState()
    LaunchedEffect(Unit) { viewModel.carregar() }

    Scaffold(topBar = { TopAppBar(title = { Text("Histórico") }) }) { paddingInterno ->
        Column(modifier = Modifier.fillMaxSize().padding(paddingInterno)) {
            EstadoDaTela(estado, aoTentarDeNovo = viewModel::carregar) { itens ->
                if (itens.isEmpty()) {
                    Text(
                        "Você ainda não marcou nenhuma tarefa.",
                        modifier = Modifier.padding(24.dp),
                        style = MaterialTheme.typography.bodyLarge,
                    )
                } else {
                    LazyColumn(modifier = Modifier.fillMaxSize()) {
                        items(itens, key = { it.id }) { i ->
                            Column(modifier = Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 10.dp)) {
                                Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
                                    Text(i.nomeTarefa ?: "Tarefa", style = MaterialTheme.typography.titleMedium)
                                    val valor = i.valorCalculado
                                    if (valor != null && valor > 0) Text(valor.emReais(), style = MaterialTheme.typography.bodyMedium)
                                }
                                Text(
                                    "${i.dataExecucao.dataBr()} · ${situacao(i)}",
                                    style = MaterialTheme.typography.bodySmall,
                                )
                            }
                        }
                    }
                }
            }
        }
    }
}
