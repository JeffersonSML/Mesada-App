package com.mesadaapp.mobile.data.local

import androidx.room.Dao
import androidx.room.Delete
import androidx.room.Insert
import androidx.room.OnConflictStrategy
import androidx.room.Query
import androidx.room.Transaction
import kotlinx.coroutines.flow.Flow

@Dao
interface TarefaDao {
    @Query("SELECT * FROM tarefas_locais ORDER BY nome")
    fun observarTarefas(): Flow<List<TarefaEntity>>

    @Query("SELECT * FROM tarefas_locais WHERE tarefaUsuarioId = :id")
    suspend fun obter(id: String): TarefaEntity?

    @Insert(onConflict = OnConflictStrategy.REPLACE)
    suspend fun salvarTarefas(tarefas: List<TarefaEntity>)

    @Query("DELETE FROM tarefas_locais")
    suspend fun limpar()

    /** O servidor é a fonte da verdade: tarefa removida/desativada lá some daqui na próxima atualização. */
    @Transaction
    suspend fun substituirTodas(tarefas: List<TarefaEntity>) {
        limpar()
        salvarTarefas(tarefas)
    }
}

@Dao
interface ExecucaoPendenteDao {
    @Query("SELECT * FROM execucoes_pendentes ORDER BY timestampLocalEpochMillis")
    suspend fun listarPendentes(): List<ExecucaoPendenteEntity>

    @Query("SELECT COUNT(*) FROM execucoes_pendentes")
    fun observarQuantidade(): Flow<Int>

    @Insert(onConflict = OnConflictStrategy.REPLACE)
    suspend fun enfileirar(execucao: ExecucaoPendenteEntity)

    @Delete
    suspend fun remover(execucao: ExecucaoPendenteEntity)
}
