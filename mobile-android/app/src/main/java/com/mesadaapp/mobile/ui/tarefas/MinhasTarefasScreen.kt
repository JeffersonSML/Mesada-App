package com.mesadaapp.mobile.ui.tarefas

import android.Manifest
import android.os.Build
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.Card
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import androidx.lifecycle.viewmodel.compose.viewModel
import com.mesadaapp.mobile.data.local.TarefaEntity
import com.mesadaapp.mobile.data.repository.TarefasRepository

@Composable
fun MinhasTarefasScreen(
    tarefasRepository: TarefasRepository,
    aoAbrirTarefa: (String) -> Unit,
    aoAbrirHistorico: () -> Unit,
    aoAbrirSaldo: () -> Unit,
    aoSessaoExpirada: () -> Unit,
    aoAbrir: () -> Unit,
    viewModel: MinhasTarefasViewModel = viewModel(
        factory = MinhasTarefasViewModel.factory(tarefasRepository),
    ),
) {
    val tarefas by viewModel.tarefas.collectAsState()
    val pendentes by viewModel.pendentes.collectAsState()
    val atualizando by viewModel.atualizando.collectAsState()
    val aviso by viewModel.aviso.collectAsState()
    val sessaoExpirada by viewModel.sessaoExpirada.collectAsState()

    // Android 13+: sem esta permissão os avisos do responsável (push) não aparecem.
    val pedirPermissaoDeAvisos = rememberLauncherForActivityResult(ActivityResultContracts.RequestPermission()) { }

    LaunchedEffect(Unit) {
        viewModel.atualizar()
        aoAbrir()
        if (Build.VERSION.SDK_INT >= 33) pedirPermissaoDeAvisos.launch(Manifest.permission.POST_NOTIFICATIONS)
    }
    LaunchedEffect(sessaoExpirada) { if (sessaoExpirada) aoSessaoExpirada() }

    Scaffold(
        topBar = {
            TopAppBar(
                title = { Text("Minhas tarefas") },
                navigationIcon = { TextButton(onClick = aoAbrirSaldo) { Text("Saldo") } },
                actions = {
                    TextButton(onClick = viewModel::atualizar, enabled = !atualizando) { Text(if (atualizando) "..." else "Atualizar") }
                    TextButton(onClick = aoAbrirHistorico) { Text("Histórico") }
                },
            )
        },
    ) { paddingInterno ->
        Column(modifier = Modifier.padding(paddingInterno)) {
            if (pendentes > 0) {
                Text(
                    text = if (pendentes == 1) "1 marcação aguardando envio" else "$pendentes marcações aguardando envio",
                    style = MaterialTheme.typography.bodySmall,
                    modifier = Modifier.padding(horizontal = 16.dp, vertical = 8.dp),
                )
            }
            if (aviso != null) {
                Card(modifier = Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 8.dp)) {
                    Column(modifier = Modifier.padding(16.dp)) {
                        Text(text = aviso.orEmpty(), style = MaterialTheme.typography.bodyMedium)
                        TextButton(onClick = viewModel::limparAviso) { Text("Ok") }
                    }
                }
            }
            if (tarefas.isEmpty() && !atualizando) {
                Text(
                    text = "Nenhuma tarefa por enquanto. Quando seu responsável atribuir alguma, ela aparece aqui.",
                    style = MaterialTheme.typography.bodyLarge,
                    modifier = Modifier.padding(24.dp),
                )
            }
            LazyColumn(modifier = Modifier.fillMaxSize()) {
                items(tarefas, key = { it.tarefaUsuarioId }) { tarefa ->
                    CartaoTarefa(tarefa = tarefa, aoClicar = { aoAbrirTarefa(tarefa.tarefaUsuarioId) })
                }
            }
        }
    }
}

@Composable
private fun CartaoTarefa(tarefa: TarefaEntity, aoClicar: () -> Unit) {
    Card(
        modifier = Modifier
            .fillMaxWidth()
            .padding(horizontal = 16.dp, vertical = 8.dp)
            .clickable(onClick = aoClicar),
    ) {
        Column(modifier = Modifier.padding(16.dp)) {
            Text(text = tarefa.nome, style = MaterialTheme.typography.titleMedium)
            if (tarefa.descricao != null) {
                Text(text = tarefa.descricao, style = MaterialTheme.typography.bodyMedium)
            }
            if (tarefa.tipoEvidencia == "Foto") {
                Text(text = "Pede uma foto", style = MaterialTheme.typography.bodySmall)
            }
        }
    }
}
