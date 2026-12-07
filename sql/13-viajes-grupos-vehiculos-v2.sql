-- Cambios v2, fase 2: viajes, grupos y vehículos (puntos 16 a 20).
-- Ejecutar después de 12-cuentas-y-bitacora-v2.sql.

BEGIN;

-- Punto 16: sin lugar de embarque individual y teléfono del grupo opcional.
ALTER TABLE pasaje
    DROP COLUMN IF EXISTS lugar_embarque;

ALTER TABLE grupo
    ALTER COLUMN telefono_contacto DROP NOT NULL;

ALTER TABLE grupo
    ALTER COLUMN lugar_recojo TYPE varchar(100);

-- Punto 17: lista fija de destinos del pasaje individual.
CREATE TABLE IF NOT EXISTS destino (
    id smallint PRIMARY KEY,
    nombre varchar(60) NOT NULL UNIQUE,
    orden smallint NOT NULL
);

INSERT INTO destino (id, nombre, orden)
VALUES
    (1, 'Huancayo', 1),
    (2, 'Ica', 2),
    (3, 'Cañete', 3),
    (4, 'Paracas', 4),
    (5, 'Chincha', 5),
    (6, 'Barrio Chino', 6),
    (7, 'Pisco', 7),
    (8, 'Expansión', 8)
ON CONFLICT (id) DO UPDATE
SET nombre = EXCLUDED.nombre,
    orden = EXCLUDED.orden;

-- Punto 18: siete tipos de vehículo con su distribución del Anexo E.1.
UPDATE tipo_vehiculo AS tipo
SET nombre = nuevo.nombre,
    distribucion = nuevo.distribucion::jsonb
FROM (VALUES
    (4, 'Auto de 4', '{"filas": [["C", null, 1], [2, 3, 4]]}'),
    (6, 'Camioneta de 6', '{"filas": [["C", null, 1], [2, 3, 4], [5, 6, null]]}'),
    (8, 'Minivan de 8', '{"filas": [["C", null, 1], [2, 3, null], [4, 5, null], [6, 7, 8]]}'),
    (10, 'Minivan de 10', '{"filas": [["C", 1, 2], [3, 4, null], [5, 6, 7], [8, 9, 10]]}'),
    (15, 'Combi de 15', '{"filas": [["C", 1, 2], [3, 4, 5, null], [6, 7, null, 8], [9, 10, null, 11], [12, 13, 14, 15]]}'),
    (18, 'Combi de 18', '{"filas": [["C", 1, 2], [3, 4, 5, null], [6, 7, null, 8], [9, 10, null, 11], [12, 13, null, 14], [15, 16, 17, 18]]}'),
    (20, 'Combi de 20', '{"filas": [["C", null, 1], [2, 3, 4, null], [5, 6, null, 7], [8, 9, null, 10], [11, 12, null, 13], [14, 15, null, 16], [17, 18, 19, 20]]}')
) AS nuevo (cantidad_asientos, nombre, distribucion)
WHERE tipo.cantidad_asientos = nuevo.cantidad_asientos;

COMMIT;
