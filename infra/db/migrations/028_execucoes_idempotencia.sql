-- Idempotência da marcação de execução vinda do app offline: o aparelho gera um id local por marcação e
-- o reenvia (após timeout/queda) sem criar uma segunda execução — o que dobraria bônus e pediria dois aprovações.
BEGIN;

ALTER TABLE execucoes ADD COLUMN chave_idempotencia uuid;

CREATE UNIQUE INDEX ux_execucoes_chave_idempotencia
    ON execucoes (chave_idempotencia)
    WHERE chave_idempotencia IS NOT NULL;

COMMIT;
