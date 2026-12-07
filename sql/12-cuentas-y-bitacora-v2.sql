-- Cambios v2: cuentas y bitácora (puntos 1 a 4, 7 y 21).
-- Ejecutar después de 11-contingencia.sql. Es idempotente.

BEGIN;

DO $$
BEGIN
    IF EXISTS (
        SELECT 1
        FROM information_schema.columns
        WHERE table_schema = 'public'
          AND table_name = 'usuario'
          AND column_name = 'nombre'
    ) THEN
        ALTER TABLE usuario RENAME COLUMN nombre TO nombre_persona;
    END IF;

    IF EXISTS (
        SELECT 1
        FROM information_schema.columns
        WHERE table_schema = 'public'
          AND table_name = 'usuario'
          AND column_name = 'intentos_fallidos'
    ) THEN
        ALTER TABLE usuario RENAME COLUMN intentos_fallidos TO cantidad_intentos_fallidos;
    END IF;
END $$;

ALTER TABLE usuario
    ADD COLUMN IF NOT EXISTS es_cuenta_principal boolean NOT NULL DEFAULT false;

UPDATE usuario
SET es_cuenta_principal = true
WHERE nombre_usuario = 'admin';

ALTER TABLE registro_bitacora
    ADD COLUMN IF NOT EXISTS cuenta_afectada_id integer;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1
        FROM pg_constraint
        WHERE conname = 'registro_bitacora_cuenta_afectada_id_fkey'
    ) THEN
        ALTER TABLE registro_bitacora
            ADD CONSTRAINT registro_bitacora_cuenta_afectada_id_fkey
            FOREIGN KEY (cuenta_afectada_id) REFERENCES usuario (id);
    END IF;
END $$;

CREATE INDEX IF NOT EXISTS ix_registro_bitacora_cuenta_afectada
    ON registro_bitacora (cuenta_afectada_id);

COMMIT;
