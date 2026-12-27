-- Ampliación del alcance v5 (puntos 60 y 73): el rol Conductor y los parámetros nuevos
-- de Configuración. Ejecutar después de 23-ampliacion-v5.sql. Es idempotente.

BEGIN;

-- 1) Rol Conductor (solo usa el celular: CDU-15, A14).
INSERT INTO rol (nombre)
SELECT 'Conductor'
WHERE NOT EXISTS (
    SELECT 1 FROM rol WHERE lower(nombre) = 'conductor'
);

-- 2) Parámetros nuevos del negocio (los nombres, a elección del programador).
INSERT INTO parametro_negocio (nombre, valor, usuario_id)
SELECT v.nombre, v.valor, u.id
FROM (
    VALUES
        ('comision_por_pasajero', '10.00'),
        ('mensualidad_cochera', '200.00'),
        ('reingreso', '200.00'),
        ('multa', '50.00'),
        ('hora_limite_huancayo', '06:15'),
        ('hora_limite_ica', '06:30'),
        ('minimo_camioneta', '4'),
        ('minimo_auto', '3')
) AS v (nombre, valor)
CROSS JOIN (
    SELECT id FROM usuario WHERE nombre_usuario = 'admin' LIMIT 1
) AS u
ON CONFLICT (nombre) DO NOTHING;

COMMIT;

-- Comprobación (solo lectura).
SELECT id, nombre FROM rol WHERE lower(nombre) = 'conductor';

SELECT nombre, valor
FROM parametro_negocio
WHERE nombre IN ('comision_por_pasajero', 'mensualidad_cochera', 'reingreso', 'multa',
                 'hora_limite_huancayo', 'hora_limite_ica', 'minimo_camioneta', 'minimo_auto')
ORDER BY nombre;
