package com.mesadaapp.mobile.ui.common

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.Button
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import java.text.NumberFormat
import java.util.Locale

/** Estado de uma tela que lê dados do servidor. */
sealed interface Estado<out T> {
    data object Carregando : Estado<Nothing>
    data class Erro(val mensagem: String) : Estado<Nothing>
    data class Pronto<T>(val dados: T) : Estado<T>
}

@Composable
fun <T> EstadoDaTela(estado: Estado<T>, aoTentarDeNovo: () -> Unit, conteudo: @Composable (T) -> Unit) {
    when (estado) {
        Estado.Carregando -> Column(
            modifier = Modifier.fillMaxSize(),
            verticalArrangement = Arrangement.Center,
            horizontalAlignment = Alignment.CenterHorizontally,
        ) { CircularProgressIndicator() }

        is Estado.Erro -> Column(
            modifier = Modifier.fillMaxSize().padding(24.dp),
            verticalArrangement = Arrangement.Center,
            horizontalAlignment = Alignment.CenterHorizontally,
        ) {
            Text(text = estado.mensagem, style = MaterialTheme.typography.bodyLarge)
            Button(onClick = aoTentarDeNovo, modifier = Modifier.padding(top = 16.dp)) { Text("Tentar de novo") }
        }

        is Estado.Pronto -> conteudo(estado.dados)
    }
}

private val moeda = NumberFormat.getCurrencyInstance(Locale("pt", "BR"))

fun Double.emReais(): String = moeda.format(this)

/** "2026-12-22" → "22/12/2026"; qualquer outra coisa volta como veio. */
fun String.dataBr(): String {
    val dia = take(10).split("-")
    return if (dia.size == 3) "${dia[2]}/${dia[1]}/${dia[0]}" else this
}

fun mensagemDeFalhaDeRede() = "Sem conexão com o servidor. Confira a internet e tente de novo."
