BEGIN;

INSERT INTO tipo_vehiculo (nombre, cantidad_asientos, distribucion)
VALUES
    ('Auto de 4', 4, '{"filas": [["C", null, 1], [2, 3, 4]]}'),
    ('Camioneta de 6', 6, '{"filas": [["C", null, 1], [2, 3, 4], [5, 6, null]]}'),
    ('Minivan de 8', 8, '{"filas": [["C", null, 1], [2, 3, null], [4, 5, null], [6, 7, 8]]}'),
    ('Minivan de 10', 10, '{"filas": [["C", 1, 2], [3, 4, null], [5, 6, 7], [8, 9, 10]]}'),
    ('Combi de 15', 15, '{"filas": [["C", 1, 2], [3, 4, 5, null], [6, 7, null, 8], [9, 10, null, 11], [12, 13, 14, 15]]}'),
    ('Combi de 18', 18, '{"filas": [["C", 1, 2], [3, 4, 5, null], [6, 7, null, 8], [9, 10, null, 11], [12, 13, null, 14], [15, 16, 17, 18]]}'),
    ('Combi de 20', 20, '{"filas": [["C", null, 1], [2, 3, 4, null], [5, 6, null, 7], [8, 9, null, 10], [11, 12, null, 13], [14, 15, null, 16], [17, 18, 19, 20]]}')
ON CONFLICT (nombre, cantidad_asientos) DO UPDATE
SET distribucion = EXCLUDED.distribucion;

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

INSERT INTO parametro_negocio (nombre, valor, usuario_id)
SELECT 'horarios_salida', '06:00,10:00,13:00,15:00,20:00', u.id
FROM usuario u
WHERE u.nombre_usuario = 'admin'
ON CONFLICT (nombre) DO NOTHING;

INSERT INTO parametro_negocio (nombre, valor, usuario_id)
SELECT 'plazo_maximo_reserva_dias', '7', u.id
FROM usuario u
WHERE u.nombre_usuario = 'admin'
ON CONFLICT (nombre) DO NOTHING;

INSERT INTO parametro_negocio (nombre, valor, usuario_id)
SELECT 'aviso_previo_horas', '3', u.id
FROM usuario u
WHERE u.nombre_usuario = 'admin'
ON CONFLICT (nombre) DO NOTHING;

INSERT INTO tarifa (tipo, nombre, importe, usuario_id, sentido)
SELECT 'Regular', NULL, 120.00, u.id, 'HuancayoIca'
FROM usuario u
WHERE u.nombre_usuario = 'admin'
  AND NOT EXISTS (
      SELECT 1 FROM tarifa
      WHERE tipo = 'Regular' AND sentido = 'HuancayoIca'
  );

INSERT INTO tarifa (tipo, nombre, importe, usuario_id, sentido)
SELECT 'Regular', NULL, 120.00, u.id, 'IcaHuancayo'
FROM usuario u
WHERE u.nombre_usuario = 'admin'
  AND NOT EXISTS (
      SELECT 1 FROM tarifa
      WHERE tipo = 'Regular' AND sentido = 'IcaHuancayo'
  );

COMMIT;
