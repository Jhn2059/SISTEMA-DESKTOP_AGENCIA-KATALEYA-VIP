-- Actualización de la base de datos para la versión 1.1.6 del sistema (rama version-1.1.5).
-- Junta, en una sola transacción y en orden, los scripts 15, 16, 17, 18, 19 y 22 de la carpeta sql/,
-- copiados tal cual. Todos se pueden ejecutar más de una vez: lo que ya está en la base no se vuelve a crear.
-- No borra ni cambia pasajes, pagos, boletos, grupos ni cuentas: solo agrega tablas, columnas, índices,
-- el rol Soporte y la restricción de los medios de pago con Plin.
-- No incluye el 20 (horario de Supabase Cron, que lleva datos que se escriben a mano) ni el 21
-- (BORRA TODOS LOS DATOS: no se ejecuta en la base de la agencia).
-- Si algo falla, no se aplica nada: la transacción se deshace entera. Vea LEEME.md.

BEGIN;

-- 0) La base ya tiene que tener los scripts 01 a 14. Si falta alguno, se detiene sin cambiar nada.
DO $$
BEGIN
    IF to_regclass('public.usuario') IS NULL OR to_regclass('public.rol') IS NULL
       OR to_regclass('public.unidad_salida') IS NULL OR to_regclass('public.pasaje') IS NULL
       OR to_regclass('public.pago') IS NULL OR to_regclass('public.boleto') IS NULL
       OR to_regclass('public.grupo') IS NULL OR to_regclass('public.registro_bitacora') IS NULL THEN
        RAISE EXCEPTION 'Faltan las tablas de los scripts 01 a 11: esta no es la base del sistema. No se cambió nada.';
    END IF;
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                   WHERE table_schema = 'public' AND table_name = 'usuario'
                     AND column_name = 'es_cuenta_principal') THEN
        RAISE EXCEPTION 'Falta el script 12 (sql/12-cuentas-y-bitacora-v2.sql): ejecute 12, 13 y 14 y vuelva a ejecutar este. No se cambió nada.';
    END IF;
    IF to_regclass('public.destino') IS NULL THEN
        RAISE EXCEPTION 'Falta el script 13 (sql/13-viajes-grupos-vehiculos-v2.sql): ejecute 13 y 14 y vuelva a ejecutar este. No se cambió nada.';
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint
                   WHERE conrelid = to_regclass('public.pago') AND contype = 'c'
                     AND pg_get_constraintdef(oid) LIKE '%Devolucion%') THEN
        RAISE EXCEPTION 'Falta el script 14 (sql/14-pagos-v2.sql): ejecútelo y vuelva a ejecutar este. No se cambió nada.';
    END IF;
END
$$;

-- ====================================================================================================
-- sql/15-preferencias.sql (copiado tal cual, sin su BEGIN y su COMMIT)
-- ====================================================================================================
-- Cambios v2: tema por cuenta (punto 12 y punto 25-f).
-- Ejecutar después de 14-pagos-v2.sql. Es idempotente.


-- Sin fila, la cuenta sigue el tema de Windows.
CREATE TABLE IF NOT EXISTS preferencias (
    usuario_id integer PRIMARY KEY REFERENCES usuario (id),
    tema varchar(6) NOT NULL
        CHECK (tema IN ('Claro', 'Oscuro'))
);

-- ====================================================================================================
-- sql/16-copia-de-respaldo.sql (copiado tal cual, sin su BEGIN y su COMMIT)
-- ====================================================================================================
-- Copia semanal de la base (CDU-22, RNF-17).
-- Ejecutar después de 15-preferencias.sql. Es idempotente.


CREATE TABLE IF NOT EXISTS copia_respaldo (
    id integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    fecha_hora timestamptz NOT NULL DEFAULT now(),
    correcta boolean NOT NULL,
    nombre_archivo text
);

CREATE INDEX IF NOT EXISTS ix_copia_respaldo_fecha_hora
    ON copia_respaldo (fecha_hora DESC);

-- ====================================================================================================
-- sql/17-concurrencia-e-impresion-v3.sql (copiado tal cual, sin su BEGIN y su COMMIT)
-- ====================================================================================================
-- Cambios v3: concurrencia laptop + celular y primera impresión del boleto (puntos 28 y 29).
-- Ejecutar después de 16-copia-de-respaldo.sql.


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

-- ====================================================================================================
-- sql/18-seguridad-y-diferidos-v4.sql (copiado tal cual, sin su BEGIN y su COMMIT)
-- ====================================================================================================
-- Migración v4 (puntos 34 y 38): tabla acceso_fallido y columna pasaje.escrito_sin_conexion.
-- Ejecutar después de 17-concurrencia-e-impresion-v3.sql. Es idempotente.


CREATE TABLE IF NOT EXISTS acceso_fallido (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    fecha_hora timestamptz NOT NULL DEFAULT now(),
    usuario_id integer REFERENCES usuario(id),
    direccion_ip inet NOT NULL
);

CREATE INDEX IF NOT EXISTS ix_acceso_fallido_fecha_hora
    ON acceso_fallido (fecha_hora DESC);

CREATE INDEX IF NOT EXISTS ix_acceso_fallido_ip_fecha
    ON acceso_fallido (direccion_ip, fecha_hora DESC);

-- RNF-05: si la Web API usa un rol de PostgreSQL dedicado, revocar UPDATE y DELETE:
-- REVOKE UPDATE, DELETE ON acceso_fallido FROM <usuario_web_api>;

ALTER TABLE pasaje
    ADD COLUMN IF NOT EXISTS escrito_sin_conexion boolean NOT NULL DEFAULT false;

-- ====================================================================================================
-- sql/19-soporte-v4.sql (copiado tal cual, sin su BEGIN y su COMMIT)
-- ====================================================================================================
-- Migración v4 (punto 45): rol Soporte y columna acceso_fallido.frenado_por_limite.
-- Ejecutar después de 18-seguridad-y-diferidos-v4.sql. Es idempotente.


INSERT INTO rol (nombre)
SELECT 'Soporte'
WHERE NOT EXISTS (
    SELECT 1 FROM rol WHERE lower(nombre) = 'soporte'
);

ALTER TABLE acceso_fallido
    ADD COLUMN IF NOT EXISTS frenado_por_limite boolean NOT NULL DEFAULT false;

-- ====================================================================================================
-- sql/22-precio-del-pasaje-y-plin.sql (copiado tal cual, sin su BEGIN y su COMMIT)
-- ====================================================================================================
-- Corrección de la llamada del 25/12/2026: precio del pasaje que se puede cambiar al registrar,
-- «Paga ahora» y «Saldo» calculados con ese precio, y Plin como medio de pago.
-- Ejecutar ANTES de publicar la Web API nueva, después de los scripts 01 a 19 (ya ejecutados).
-- No depende de 20 ni de 21. Es idempotente: se puede ejecutar más de una vez.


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

-- Comprobación (solo lectura): todo debe decir «Ya está». Es la misma consulta de 1-comprobar.sql.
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
