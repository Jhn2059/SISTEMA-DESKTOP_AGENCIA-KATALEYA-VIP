-- Cambios v3: concurrencia laptop + celular y primera impresión del boleto (puntos 28 y 29).
-- Ejecutar después de 16-copia-de-respaldo.sql.

BEGIN;

-- Punto 28a: índice único parcial de asiento ocupado (ya existe en 06 como ux_pasaje_asiento_vigente).
CREATE UNIQUE INDEX IF NOT EXISTS ux_pasaje_asiento_vigente
    ON pasaje (unidad_salida_id, numero_asiento)
    WHERE estado <> 'Anulado' AND numero_asiento IS NOT NULL;

-- Punto 28b: índice único parcial de unidad de salida solo para salidas individuales (grupo_id IS NULL).
ALTER TABLE unidad_salida
    DROP CONSTRAINT IF EXISTS unidad_salida_fecha_hora_salida_sentido_numero_key;

CREATE UNIQUE INDEX IF NOT EXISTS ux_unidad_salida_numero
    ON unidad_salida (fecha_hora_salida, sentido, numero)
    WHERE grupo_id IS NULL;

-- Punto 29: fecha y hora de la primera impresión del boleto (NULL = sin imprimir).
ALTER TABLE boleto
    ADD COLUMN IF NOT EXISTS fecha_hora_impresion timestamptz;

COMMIT;
