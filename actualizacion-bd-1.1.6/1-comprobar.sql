-- Comprobación de la base de datos para la versión 1.1.6 (rama version-1.1.5).
-- SOLO LECTURA: no cambia nada. Se ejecuta antes y después de 2-actualizar.sql.
-- Antes: muestra qué falta. Después: todo debe decir «Ya está», y los conteos de pasajes,
-- pagos, boletos y cuentas deben ser los mismos que antes (la actualización no borra datos).

SELECT paso, que_es, CASE WHEN esta THEN 'Ya está' ELSE 'FALTA' END AS estado
FROM (VALUES
    ('01-11', 'Tablas del sistema (usuario, pasaje, pago, boleto, grupo, bitácora)',
        to_regclass('public.usuario') IS NOT NULL AND to_regclass('public.pasaje') IS NOT NULL
        AND to_regclass('public.pago') IS NOT NULL AND to_regclass('public.boleto') IS NOT NULL
        AND to_regclass('public.grupo') IS NOT NULL AND to_regclass('public.registro_bitacora') IS NOT NULL),
    ('12', 'Cuenta principal (usuario.es_cuenta_principal)',
        EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'public'
                AND table_name = 'usuario' AND column_name = 'es_cuenta_principal')),
    ('13', 'Destinos (tabla destino)', to_regclass('public.destino') IS NOT NULL),
    ('14', 'Pagos y devoluciones (pago.tipo con Devolucion)',
        EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = to_regclass('public.pago') AND contype = 'c'
                AND pg_get_constraintdef(oid) LIKE '%Devolucion%')),
    ('15', 'Tema por cuenta (tabla preferencias)', to_regclass('public.preferencias') IS NOT NULL),
    ('16', 'Copia semanal (tabla copia_respaldo)', to_regclass('public.copia_respaldo') IS NOT NULL),
    ('17', 'Primera impresión del boleto (boleto.fecha_hora_impresion) y unidades sin repetir',
        EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'public'
                AND table_name = 'boleto' AND column_name = 'fecha_hora_impresion')
        AND to_regclass('public.ux_unidad_salida_numero') IS NOT NULL),
    ('18', 'Accesos fallidos (tabla acceso_fallido) y registro diferido (pasaje.escrito_sin_conexion)',
        to_regclass('public.acceso_fallido') IS NOT NULL
        AND EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'public'
                    AND table_name = 'pasaje' AND column_name = 'escrito_sin_conexion')),
    ('19', 'Rol Soporte y acceso_fallido.frenado_por_limite',
        EXISTS (SELECT 1 FROM rol WHERE lower(nombre) = 'soporte')
        AND EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'public'
                    AND table_name = 'acceso_fallido' AND column_name = 'frenado_por_limite')),
    ('22', 'Precio del pasaje (pasaje.tarifa_original) y Plin como medio de pago',
        EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'public'
                AND table_name = 'pasaje' AND column_name = 'tarifa_original')
        AND EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = to_regclass('public.pago') AND contype = 'c'
                    AND pg_get_constraintdef(oid) LIKE '%medio_pago%'
                    AND pg_get_constraintdef(oid) LIKE '%Plin%'))
) AS t (paso, que_es, esta)
ORDER BY paso;

-- Conteos: deben ser iguales antes y después de la actualización.
SELECT
    (SELECT count(*) FROM usuario) AS cuentas,
    (SELECT count(*) FROM pasaje) AS pasajes,
    (SELECT count(*) FROM pago) AS pagos,
    (SELECT count(*) FROM boleto) AS boletos,
    (SELECT count(*) FROM grupo) AS grupos;
