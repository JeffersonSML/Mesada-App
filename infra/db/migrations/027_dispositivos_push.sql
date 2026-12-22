-- Dispositivos que recebem push (FCM). Um token identifica um aparelho/instalação;
-- ele pertence a UM usuário por vez (se outra pessoa entrar no mesmo aparelho, o
-- registro troca de dono — por isso token é único no sistema, não por família).
-- A troca de dono entre famílias passa pela role admin (o app só enxerga a própria).
BEGIN;

CREATE TABLE dispositivos_push (
    id          uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    familia_id  uuid NOT NULL REFERENCES familias(id) ON DELETE CASCADE,
    papel       text NOT NULL CHECK (papel IN ('master', 'comum')),
    usuario_id  uuid NOT NULL,
    token       text NOT NULL,
    plataforma  text NOT NULL CHECK (plataforma IN ('android', 'ios', 'web')),
    created_at  timestamptz NOT NULL DEFAULT now(),
    updated_at  timestamptz NOT NULL DEFAULT now(),
    UNIQUE (token)
);

CREATE INDEX ix_dispositivos_push_familia_id ON dispositivos_push (familia_id);
CREATE INDEX ix_dispositivos_push_usuario ON dispositivos_push (usuario_id);

CREATE TRIGGER trg_dispositivos_push_updated_at
    BEFORE UPDATE ON dispositivos_push
    FOR EACH ROW EXECUTE FUNCTION set_updated_at();

ALTER TABLE dispositivos_push ENABLE ROW LEVEL SECURITY;

CREATE POLICY dispositivos_push_isolamento ON dispositivos_push
    USING (familia_id = current_setting('app.current_familia_id', true)::uuid)
    WITH CHECK (familia_id = current_setting('app.current_familia_id', true)::uuid);

GRANT SELECT, INSERT, UPDATE, DELETE ON dispositivos_push TO mesada_app;
GRANT ALL PRIVILEGES ON dispositivos_push TO mesada_admin;

COMMIT;
