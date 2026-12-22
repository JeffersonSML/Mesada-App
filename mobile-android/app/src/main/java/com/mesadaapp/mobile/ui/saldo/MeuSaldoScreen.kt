package com.mesadaapp.mobile.ui.saldo

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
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
import com.mesadaapp.mobile.core.api.SaldoDto
import com.mesadaapp.mobile.data.repository.ContaRepository
import com.mesadaapp.mobile.ui.common.Estado
import com.mesadaapp.mobile.ui.common.EstadoDaTela
import com.mesadaapp.mobile.ui.common.dataBr
import com.mesadaapp.mobile.ui.common.emReais
import com.mesadaapp.mobile.ui.common.mensagemDeFalhaDeRede
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.launch

class MeuSaldoViewModel(private val repositorio: ContaRepository) : ViewModel() {
    private val _estado = MutableStateFlow<Estado<SaldoDto>>(Estado.Carregando)
    val estado: StateFlow<Estado<SaldoDto>> = _estado

    fun carregar() {
        _estado.value = Estado.Carregando
        viewModelScope.launch {
            _estado.value = repositorio.saldo().fold(
                onSuccess = { Estado.Pronto(it) },
                onFailure = { Estado.Erro(mensagemDeFalhaDeRede()) },
            )
        }
    }

    companion object {
        fun factory(repositorio: ContaRepository) = object : ViewModelProvider.Factory {
            @Suppress("UNCHECKED_CAST")
            override fun <T : ViewModel> create(modelClass: Class<T>): T = MeuSaldoViewModel(repositorio) as T
        }
    }
}

/** Ciclo em andamento, como o servidor calcula: nada é estimado no aparelho. */
@Composable
fun MeuSaldoScreen(
    contaRepository: ContaRepository,
    viewModel: MeuSaldoViewModel = viewModel(factory = MeuSaldoViewModel.factory(contaRepository)),
) {
    val estado by viewModel.estado.collectAsState()
    LaunchedEffect(Unit) { viewModel.carregar() }

    Scaffold(topBar = { TopAppBar(title = { Text("Meu saldo") }) }) { paddingInterno ->
        Column(modifier = Modifier.fillMaxSize().padding(paddingInterno)) {
            EstadoDaTela(estado, aoTentarDeNovo = viewModel::carregar) { s ->
                Column(modifier = Modifier.padding(24.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
                    Text("A receber neste ciclo", style = MaterialTheme.typography.titleMedium)
                    Text(s.valorFinalPrevisto.emReais(), style = MaterialTheme.typography.displaySmall)
                    Text("${s.dataInicio.dataBr()} a ${s.dataFim.dataBr()}", style = MaterialTheme.typography.bodyMedium)
                    Linha("Mesada base", s.mesadaBase.emReais())
                    if (s.somaBonus > 0) Linha("Bônus", "+ ${s.somaBonus.emReais()}")
                    if (s.somaMultas > 0) Linha("Multas", "- ${s.somaMultas.emReais()}")
                    if (s.saldoDevedorAnterior > 0) Linha("Dívida anterior", "- ${s.saldoDevedorAnterior.emReais()}")
                    if (s.saldoDevedorPrevisto > 0) {
                        Text(
                            "Sobra uma dívida de ${s.saldoDevedorPrevisto.emReais()} para o próximo ciclo.",
                            style = MaterialTheme.typography.bodyMedium,
                        )
                    }
                    Text(
                        "Tarefas que ainda esperam aprovação só entram na conta depois de aprovadas.",
                        style = MaterialTheme.typography.bodySmall,
                    )
                }
            }
        }
    }
}

@Composable
private fun Linha(rotulo: String, valor: String) {
    Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
        Text(rotulo, style = MaterialTheme.typography.bodyLarge)
        Text(valor, style = MaterialTheme.typography.bodyLarge)
    }
}
