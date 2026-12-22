-- Pagar.me como provedor de cobrança (ADR 0006) e idempotência dos webhooks.
--
-- 1) assinaturas.provider só aceitava 'asaas'/'stripe' (escopo original da spec).
-- 2) Um mesmo charge do provedor não pode virar duas linhas em historico_cobranca:
--    o Pagar.me reenvia webhooks, e a deduplicação vive no banco, não só no código.
BEGIN;

ALTER TABLE assinaturas DROP CONSTRAINT IF EXISTS assinaturas_provider_check;
ALTER TABLE assinaturas
    ADD CONSTRAINT assinaturas_provider_check
    CHECK (provider IS NULL OR provider IN ('asaas', 'stripe', 'pagarme'));

CREATE UNIQUE INDEX IF NOT EXISTS ux_historico_cobranca_provider_charge_id
    ON historico_cobranca (provider_charge_id)
    WHERE provider_charge_id IS NOT NULL;

COMMIT;
