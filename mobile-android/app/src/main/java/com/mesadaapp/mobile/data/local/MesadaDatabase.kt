package com.mesadaapp.mobile.data.local

import android.content.Context
import androidx.room.Database
import androidx.room.Room
import androidx.room.RoomDatabase
import androidx.room.migration.Migration
import androidx.sqlite.db.SupportSQLiteDatabase

@Database(
    entities = [TarefaEntity::class, ExecucaoPendenteEntity::class],
    version = 2,
    exportSchema = false,
)
abstract class MesadaDatabase : RoomDatabase() {
    abstract fun tarefaDao(): TarefaDao
    abstract fun execucaoPendenteDao(): ExecucaoPendenteDao

    companion object {
        @Volatile
        private var instancia: MesadaDatabase? = null

        /**
         * 1 → 2: tarefa passa a guardar o tipo de evidência. Migração de verdade (nada de
         * fallbackToDestructiveMigration): o mesmo banco guarda as marcações offline ainda não enviadas.
         */
        private val MIGRACAO_1_2 = object : Migration(1, 2) {
            override fun migrate(db: SupportSQLiteDatabase) {
                db.execSQL("ALTER TABLE tarefas_locais ADD COLUMN tipoEvidencia TEXT NOT NULL DEFAULT 'Nenhuma'")
            }
        }

        fun obterInstancia(context: Context): MesadaDatabase =
            instancia ?: synchronized(this) {
                instancia ?: Room.databaseBuilder(
                    context.applicationContext,
                    MesadaDatabase::class.java,
                    "mesada.db",
                ).addMigrations(MIGRACAO_1_2).build().also { instancia = it }
            }
    }
}
