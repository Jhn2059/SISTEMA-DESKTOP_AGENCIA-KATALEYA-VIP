-- Limpieza de datos de prueba para entorno productivo (v4).
-- NO ejecutar automáticamente: revisar conteos antes y después en Supabase SQL Editor.
-- Conserva: rol (incluido Soporte), sede, usuario admin, preferencias (de admin),
--           tipo_vehiculo, destino, parametro_negocio, tarifa y boleto_correlativo.
-- Borra: datos transaccionales (boleto, pago, pasaje, unidad_salida, grupo,
--        registro_bitacora), copia_respaldo, acceso_fallido y cuentas no admin.

-- 1) VERIFICACIÓN PREVIA (ejecutar antes de la limpieza)
SELECT 'rol' AS tabla, count(*) AS filas FROM rol
UNION ALL SELECT 'sede', count(*) FROM sede
UNION ALL SELECT 'usuario', count(*) FROM usuario
UNION ALL SELECT 'preferencias', count(*) FROM preferencias
UNION ALL SELECT 'tipo_vehiculo', count(*) FROM tipo_vehiculo
UNION ALL SELECT 'destino', count(*) FROM destino
UNION ALL SELECT 'parametro_negocio', count(*) FROM parametro_negocio
UNION ALL SELECT 'tarifa', count(*) FROM tarifa
UNION ALL SELECT 'boleto_correlativo', count(*) FROM boleto_correlativo
UNION ALL SELECT 'grupo', count(*) FROM grupo
UNION ALL SELECT 'unidad_salida', count(*) FROM unidad_salida
UNION ALL SELECT 'pasaje', count(*) FROM pasaje
UNION ALL SELECT 'pago', count(*) FROM pago
UNION ALL SELECT 'boleto', count(*) FROM boleto
UNION ALL SELECT 'registro_bitacora', count(*) FROM registro_bitacora
UNION ALL SELECT 'copia_respaldo', count(*) FROM copia_respaldo
UNION ALL SELECT 'acceso_fallido', count(*) FROM acceso_fallido
ORDER BY tabla;

-- 2) LIMPIEZA TRANSACCIONAL
BEGIN;

TRUNCATE TABLE
    boleto,
    pago,
    pasaje,
    unidad_salida,
    grupo,
    registro_bitacora,
    copia_respaldo,
    acceso_fallido
    RESTART IDENTITY CASCADE;

DELETE FROM preferencias
WHERE usuario_id IN (SELECT id FROM usuario WHERE nombre_usuario <> 'admin');

DELETE FROM usuario
WHERE nombre_usuario <> 'admin';

UPDATE usuario
SET cantidad_intentos_fallidos = 0,
    fin_bloqueo = NULL
WHERE nombre_usuario = 'admin';

SELECT setval(
    pg_get_serial_sequence('usuario', 'id'),
    COALESCE((SELECT max(id) FROM usuario), 1),
    true
);

UPDATE boleto_correlativo
SET ultimo = 0;

COMMIT;

-- 3) VERIFICACIÓN POSTERIOR (ejecutar después de la limpieza)
SELECT 'rol' AS tabla, count(*) AS filas FROM rol
UNION ALL SELECT 'sede', count(*) FROM sede
UNION ALL SELECT 'usuario', count(*) FROM usuario
UNION ALL SELECT 'preferencias', count(*) FROM preferencias
UNION ALL SELECT 'tipo_vehiculo', count(*) FROM tipo_vehiculo
UNION ALL SELECT 'destino', count(*) FROM destino
UNION ALL SELECT 'parametro_negocio', count(*) FROM parametro_negocio
UNION ALL SELECT 'tarifa', count(*) FROM tarifa
UNION ALL SELECT 'boleto_correlativo', count(*) FROM boleto_correlativo
UNION ALL SELECT 'grupo', count(*) FROM grupo
UNION ALL SELECT 'unidad_salida', count(*) FROM unidad_salida
UNION ALL SELECT 'pasaje', count(*) FROM pasaje
UNION ALL SELECT 'pago', count(*) FROM pago
UNION ALL SELECT 'boleto', count(*) FROM boleto
UNION ALL SELECT 'registro_bitacora', count(*) FROM registro_bitacora
UNION ALL SELECT 'copia_respaldo', count(*) FROM copia_respaldo
UNION ALL SELECT 'acceso_fallido', count(*) FROM acceso_fallido
ORDER BY tabla;
