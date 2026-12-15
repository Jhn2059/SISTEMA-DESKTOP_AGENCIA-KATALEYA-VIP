-- Migración v4 (puntos 34 y 38): tabla acceso_fallido y columna pasaje.escrito_sin_conexion.
-- Ejecutar después de 17-concurrencia-e-impresion-v3.sql. Es idempotente.

BEGIN;

CREATE TABLE IF NOT EXISTS acceso_fallido (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    fecha_hora timestamptz NOT NULL DEFAULT now(),
    usuario_id integer REFERENCES usuario(id),
    direccion_ip inet NOT NULL
);

CREATE INDEX IF NOT EXISTS ix_acceso_fallido_fecha_hora
    ON acceso_fallido (fecha_hora DESC);

CREATE INDEX IF NOT EXISTS ix_acceso_fallido_ip_fecha
    ON acceso_fallido (direccion_ip, fecha_hora DESC);

-- RNF-05: si la Web API usa un rol de PostgreSQL dedicado, revocar UPDATE y DELETE:
-- REVOKE UPDATE, DELETE ON acceso_fallido FROM <usuario_web_api>;

ALTER TABLE pasaje
    ADD COLUMN IF NOT EXISTS escrito_sin_conexion boolean NOT NULL DEFAULT false;

COMMIT;
