-- Cambios v2: tema por cuenta (punto 12 y punto 25-f).
-- Ejecutar después de 14-pagos-v2.sql. Es idempotente.

BEGIN;

-- Sin fila, la cuenta sigue el tema de Windows.
CREATE TABLE IF NOT EXISTS preferencias (
    usuario_id integer PRIMARY KEY REFERENCES usuario (id),
    tema varchar(6) NOT NULL
        CHECK (tema IN ('Claro', 'Oscuro'))
);

COMMIT;
