-- Pagos v2: movimientos de pago y devolución (punto 26).
-- Ejecutar después de 13-viajes-grupos-vehiculos-v2.sql.

ALTER TABLE pago
    DROP CONSTRAINT IF EXISTS pago_tipo_check;

ALTER TABLE pago
    DROP CONSTRAINT IF EXISTS ck_pago_tipo;

UPDATE pago
SET tipo = 'Pago'
WHERE tipo <> 'Devolucion';

ALTER TABLE pago
    ALTER COLUMN tipo TYPE varchar(10);

ALTER TABLE pago
    ADD CONSTRAINT pago_tipo_check
    CHECK (tipo IN ('Pago', 'Devolucion'));
