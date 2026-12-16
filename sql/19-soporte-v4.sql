-- Migración v4 (punto 45): rol Soporte y columna acceso_fallido.frenado_por_limite.
-- Ejecutar después de 18-seguridad-y-diferidos-v4.sql. Es idempotente.

BEGIN;

INSERT INTO rol (nombre)
SELECT 'Soporte'
WHERE NOT EXISTS (
    SELECT 1 FROM rol WHERE lower(nombre) = 'soporte'
);

ALTER TABLE acceso_fallido
    ADD COLUMN IF NOT EXISTS frenado_por_limite boolean NOT NULL DEFAULT false;

COMMIT;
