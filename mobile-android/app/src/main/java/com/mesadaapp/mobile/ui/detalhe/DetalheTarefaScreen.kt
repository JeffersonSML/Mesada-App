package com.mesadaapp.mobile.ui.detalhe

import android.net.Uri
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.Button
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Slider
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.unit.dp
import androidx.core.content.FileProvider
import androidx.lifecycle.ViewModel
import androidx.lifecycle.ViewModelProvider
import androidx.lifecycle.viewModelScope
import androidx.lifecycle.viewmodel.compose.viewModel
import com.mesadaapp.mobile.core.StatusExecucaoLocal
import com.mesadaapp.mobile.data.local.TarefaEntity
import com.mesadaapp.mobile.data.repository.TarefasRepository
import java.io.File
import kotlinx.coroutines.launch

@Composable
fun DetalheTarefaScreen(
    tarefaUsuarioId: String,
    tarefasRepository: TarefasRepository,
    aoConcluir: () -> Unit,
    viewModel: DetalheTarefaViewModel = viewModel(
        factory = DetalheTarefaViewModel.factory(tarefasRepository),
    ),
) {
    val contexto = LocalContext.current
    var tarefa by remember { mutableStateOf<TarefaEntity?>(null) }
    var carregou by remember { mutableStateOf(false) }
    LaunchedEffect(tarefaUsuarioId) {
        tarefa = tarefasRepository.obterTarefa(tarefaUsuarioId)
        carregou = true
    }

    // Foto em tamanho real: a câmera grava num arquivo do cache do app, exposto só por FileProvider.
    var arquivoFoto by remember { mutableStateOf<File?>(null) }
    var fotoTirada by remember { mutableStateOf(false) }
    val lancadorCamera = rememberLauncherForActivityResult(ActivityResultContracts.TakePicture()) { ok -> fotoTirada = ok }

    var percentual by remember { mutableFloatStateOf(50f) }

    Scaffold(topBar = { TopAppBar(title = { Text(tarefa?.nome ?: "Tarefa") }) }) { paddingInterno ->
        val t = tarefa
        Column(modifier = Modifier.fillMaxSize().padding(paddingInterno).padding(24.dp)) {
            if (t == null) {
                if (carregou) Text("Tarefa não encontrada. Volte e atualize a lista.", style = MaterialTheme.typography.bodyLarge)
                return@Column
            }
            if (t.descricao != null) Text(t.descricao, style = MaterialTheme.typography.bodyLarge)

            val exigeFoto = t.tipoEvidencia == "Foto"
            if (exigeFoto) {
                Text(
                    "Seu responsável pediu uma foto desta tarefa.",
                    style = MaterialTheme.typography.bodyMedium,
                    modifier = Modifier.padding(top = 16.dp),
                )
                OutlinedButton(
                    onClick = {
                        val arquivo = File(contexto.cacheDir, "evidencia_${System.currentTimeMillis()}.jpg")
                        arquivoFoto = arquivo
                        fotoTirada = false
                        val uri: Uri = FileProvider.getUriForFile(contexto, "${contexto.packageName}.fileprovider", arquivo)
                        lancadorCamera.launch(uri)
                    },
                    modifier = Modifier.padding(top = 8.dp),
                ) { Text(if (fotoTirada) "Foto registrada — tirar outra" else "Tirar foto") }
            }

            val caminhoFoto = if (exigeFoto && fotoTirada) arquivoFoto?.absolutePath else null
            val podeConcluir = !exigeFoto || caminhoFoto != null

            Button(
                onClick = {
                    viewModel.marcar(contexto, tarefaUsuarioId, StatusExecucaoLocal.FEITO, 100.0, caminhoFoto, aoConcluir)
                },
                enabled = podeConcluir,
                modifier = Modifier.padding(top = 24.dp),
            ) { Text("Concluí a tarefa") }

            if (t.permiteParcial) {
                Text(
                    "Fiz só uma parte: ${percentual.toInt()}%",
                    style = MaterialTheme.typography.bodyMedium,
                    modifier = Modifier.padding(top = 24.dp),
                )
                Slider(value = percentual, onValueChange = { percentual = it }, valueRange = 1f..99f)
                OutlinedButton(
                    onClick = {
                        viewModel.marcar(contexto, tarefaUsuarioId, StatusExecucaoLocal.PARCIAL, percentual.toInt().toDouble(), caminhoFoto, aoConcluir)
                    },
                    enabled = podeConcluir,
                ) { Text("Registrar parte feita") }
            }

            Text(
                "Sem internet? Tudo bem: a marcação fica salva e é enviada sozinha quando a conexão voltar.",
                style = MaterialTheme.typography.bodySmall,
                modifier = Modifier.padding(top = 24.dp),
            )
        }
    }
}

class DetalheTarefaViewModel(private val tarefasRepository: TarefasRepository) : ViewModel() {

    fun marcar(
        contexto: android.content.Context,
        tarefaUsuarioId: String,
        status: StatusExecucaoLocal,
        percentual: Double,
        evidenciaPathLocal: String?,
        aoConcluir: () -> Unit,
    ) {
        viewModelScope.launch {
            tarefasRepository.marcarConclusao(tarefaUsuarioId, status, percentual, evidenciaPathLocal)
            com.mesadaapp.mobile.data.sync.SincronizacaoWorker.agendar(contexto.applicationContext)
            aoConcluir()
        }
    }

    companion object {
        fun factory(tarefasRepository: TarefasRepository) = object : ViewModelProvider.Factory {
            @Suppress("UNCHECKED_CAST")
            override fun <T : ViewModel> create(modelClass: Class<T>): T =
                DetalheTarefaViewModel(tarefasRepository) as T
        }
    }
}
