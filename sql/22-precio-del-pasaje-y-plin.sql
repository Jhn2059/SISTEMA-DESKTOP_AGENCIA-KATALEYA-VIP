-- Corrección de la llamada del 25/12/2026: precio del pasaje que se puede cambiar al registrar,
-- «Paga ahora» y «Saldo» calculados con ese precio, y Plin como medio de pago.
-- Ejecutar ANTES de publicar la Web API nueva, después de los scripts 01 a 19 (ya ejecutados).
-- No depende de 20 ni de 21. Es idempotente: se puede ejecutar más de una vez.

BEGIN;

-- 1) Tarifa original del pasaje.
--    El precio de cada pasaje ya se guarda en pasaje.importe (el saldo se calcula con él).
--    tarifa_original guarda la tarifa vigente SOLO cuando el precio se cambió al registrar;
--    queda NULL si se vendió con la tarifa. Los pasajes que ya existen quedan con NULL:
--    su precio (importe) no cambia, porque es el que el sistema ya usó para su saldo.
ALTER TABLE pasaje
    ADD COLUMN IF NOT EXISTS tarifa_original numeric(8, 2);

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1
        FROM pg_constraint
        WHERE conrelid = 'pasaje'::regclass
          AND conname = 'ck_pasaje_tarifa_original'
    ) THEN
        ALTER TABLE pasaje
            ADD CONSTRAINT ck_pasaje_tarifa_original
            CHECK (tarifa_original IS NULL OR tarifa_original > 0);
    END IF;
END
$$;

COMMENT ON COLUMN pasaje.tarifa_original IS
    'Tarifa vigente al registrar, solo si el precio (importe) se cambió; NULL si se vendió con la tarifa.';

-- 2) Plin como medio de pago.
--    El script 06 ya admite 'Plin' en pago.medio_pago. Si la base tuviera una restricción
--    sin 'Plin', se reemplaza por una con nombre; si ya lo admite, no se toca nada.
DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1
        FROM pg_constraint
        WHERE conrelid = 'pago'::regclass
          AND contype = 'c'
          AND pg_get_constraintdef(oid) LIKE '%medio_pago%'
          AND pg_get_constraintdef(oid) LIKE '%Plin%'
    ) THEN
        ALTER TABLE pago DROP CONSTRAINT IF EXISTS pago_medio_pago_check;
        ALTER TABLE pago DROP CONSTRAINT IF EXISTS ck_pago_medio_pago;
        ALTER TABLE pago
            ADD CONSTRAINT ck_pago_medio_pago
            CHECK (medio_pago IN ('Efectivo', 'Tarjeta', 'Yape', 'Plin'));
    END IF;
END
$$;

COMMIT;

-- 3) Comprobación (solo lectura): la columna nueva y la restricción de medios de pago.
SELECT column_name, data_type, numeric_precision, numeric_scale, is_nullable
FROM information_schema.columns
WHERE table_name = 'pasaje'
  AND column_name = 'tarifa_original';

SELECT conname, pg_get_constraintdef(oid) AS definicion
FROM pg_constraint
WHERE conrelid = 'pago'::regclass
  AND contype = 'c'
  AND pg_get_constraintdef(oid) LIKE '%medio_pago%';
