-- Ampliación del alcance v5 (puntos 58, 59, 60 y 70): las tablas nuevas de las salidas,
-- los turnos, las averías, la liquidación, el dinero, la cochera, las sanciones, los avisos
-- y los dispositivos; las columnas nuevas de unidad_salida; las restricciones y los índices.
-- Ejecutar después de 22-precio-del-pasaje-y-plin.sql. Es idempotente: se puede repetir.

BEGIN;

-- 1) unidad_salida: nuevos estados (Abierta, ConConductor, Autorizada, EnViaje, Llego, Perdida).
--    Los estados anteriores se convierten: Programada -> Abierta, Completada -> Llego,
--    Cancelada -> Perdida; EnViaje se conserva.
ALTER TABLE unidad_salida
    DROP CONSTRAINT IF EXISTS unidad_salida_estado_check;

UPDATE unidad_salida
SET estado = CASE estado
        WHEN 'Programada' THEN 'Abierta'
        WHEN 'Completada' THEN 'Llego'
        WHEN 'Cancelada' THEN 'Perdida'
        ELSE estado
    END
WHERE estado IN ('Programada', 'Completada', 'Cancelada');

ALTER TABLE unidad_salida
    ALTER COLUMN estado SET DEFAULT 'Abierta';

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1
        FROM pg_constraint
        WHERE conrelid = 'unidad_salida'::regclass
          AND conname = 'ck_unidad_salida_estado'
    ) THEN
        ALTER TABLE unidad_salida
            ADD CONSTRAINT ck_unidad_salida_estado
            CHECK (estado IN ('Abierta', 'ConConductor', 'Autorizada', 'EnViaje', 'Llego', 'Perdida'));
    END IF;
END
$$;

-- 2) Las tablas nuevas (modelo de datos de las salidas, SDD 0107 3.5).

CREATE TABLE IF NOT EXISTS vehiculo (
    id integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    placa varchar(8) UNIQUE,
    tipo_vehiculo_id smallint REFERENCES tipo_vehiculo (id),
    titular varchar(12),
    estado varchar(10) DEFAULT 'Activo',
    CONSTRAINT ck_vehiculo_titular
        CHECK (titular IS NULL OR titular IN ('Propio', 'DeLaEmpresa')),
    CONSTRAINT ck_vehiculo_estado
        CHECK (estado IS NULL OR estado IN ('Activo', 'Inactivo'))
);

CREATE TABLE IF NOT EXISTS conductor (
    id integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    nombre_completo varchar(100),
    tipo_documento varchar(20),
    numero_documento varchar(12) UNIQUE,
    telefono char(9),
    tipo varchar(6),
    estado varchar(12),
    licencia_numero varchar(12),
    licencia_categoria varchar(10),
    licencia_vencimiento date,
    contrato_hasta date,
    fin_suspension date,
    vehiculo_id integer REFERENCES vehiculo (id),
    usuario_id integer REFERENCES usuario (id) UNIQUE,
    CONSTRAINT ck_conductor_tipo
        CHECK (tipo IS NULL OR tipo IN ('Fijo', 'Apoyo')),
    CONSTRAINT ck_conductor_estado
        CHECK (estado IS NULL OR estado IN ('Activo', 'Suspendido', 'Retirado')),
    CONSTRAINT ck_conductor_documento
        CHECK (tipo_documento IS NULL OR tipo_documento IN ('DNI', 'Pasaporte', 'CarneExtranjeria'))
);

CREATE TABLE IF NOT EXISTS turno (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    conductor_id integer REFERENCES conductor (id),
    sede_id smallint REFERENCES sede (id),
    fecha date,
    fecha_hora_llegada timestamptz,
    lugar smallint,
    fuera_de_hora boolean DEFAULT false,
    estado varchar(10) DEFAULT 'EnCola',
    ruta_foto text,
    latitud numeric(9, 6),
    longitud numeric(9, 6),
    CONSTRAINT ck_turno_estado
        CHECK (estado IS NULL OR estado IN ('EnCola', 'Asignado', 'Ausente', 'Terminado')),
    CONSTRAINT uq_turno_conductor_sede_fecha
        UNIQUE (conductor_id, sede_id, fecha)
);

CREATE TABLE IF NOT EXISTS averia (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    unidad_salida_id bigint REFERENCES unidad_salida (id),
    fecha_hora timestamptz,
    descripcion text,
    destino varchar(16),
    conductor_averiado_id integer REFERENCES conductor (id),
    vehiculo_averiado_id integer REFERENCES vehiculo (id),
    usuario_id integer REFERENCES usuario (id),
    CONSTRAINT ck_averia_destino
        CHECK (destino IS NULL OR destino IN ('Apoyo', 'CarrosAjenos'))
);

CREATE TABLE IF NOT EXISTS liquidacion (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    unidad_salida_id bigint UNIQUE REFERENCES unidad_salida (id),
    conductor_id integer REFERENCES conductor (id),
    fecha_hora timestamptz,
    cobrado_efectivo numeric(8, 2) DEFAULT 0,
    cobrado_yape numeric(8, 2) DEFAULT 0,
    cobrado_plin numeric(8, 2) DEFAULT 0,
    cantidad_pasajeros smallint DEFAULT 0,
    comision_por_pasajero numeric(6, 2) DEFAULT 0,
    entregado_efectivo numeric(8, 2) DEFAULT 0,
    entregado_yape numeric(8, 2) DEFAULT 0,
    entregado_plin numeric(8, 2) DEFAULT 0,
    usuario_id integer REFERENCES usuario (id),
    CONSTRAINT ck_liquidacion_no_negativos
        CHECK (
            COALESCE(cobrado_efectivo, 0) >= 0 AND COALESCE(cobrado_yape, 0) >= 0
            AND COALESCE(cobrado_plin, 0) >= 0
            AND COALESCE(entregado_efectivo, 0) >= 0 AND COALESCE(entregado_yape, 0) >= 0
            AND COALESCE(entregado_plin, 0) >= 0
            AND COALESCE(cantidad_pasajeros, 0) >= 0
            AND COALESCE(comision_por_pasajero, 0) >= 0
        )
);

CREATE TABLE IF NOT EXISTS movimiento (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    ambito varchar(20),
    tipo varchar(7),
    concepto varchar(120),
    importe numeric(10, 2),
    fecha date,
    medio varchar(10),
    origen varchar(10),
    conductor_id integer REFERENCES conductor (id),
    vehiculo_id integer REFERENCES vehiculo (id),
    usuario_id integer REFERENCES usuario (id),
    CONSTRAINT ck_movimiento_importe
        CHECK (importe IS NULL OR importe > 0),
    CONSTRAINT ck_movimiento_ambito
        CHECK (ambito IS NULL OR ambito IN ('Oficina', 'Conductor', 'VehiculoDeLaEmpresa')),
    CONSTRAINT ck_movimiento_tipo
        CHECK (tipo IS NULL OR tipo IN ('Ingreso', 'Egreso')),
    CONSTRAINT ck_movimiento_medio
        CHECK (medio IS NULL OR medio IN ('Efectivo', 'Yape', 'Plin', 'Tarjeta')),
    CONSTRAINT ck_movimiento_origen
        CHECK (origen IS NULL OR origen IN ('Manual', 'Automatico')),
    -- RN-76: el conductor o el vehículo según el ámbito del movimiento.
    CONSTRAINT ck_movimiento_con_ambito
        CHECK (
            ambito IS NULL
            OR (ambito <> 'Conductor' OR conductor_id IS NOT NULL)
            AND (ambito <> 'VehiculoDeLaEmpresa' OR vehiculo_id IS NOT NULL)
        )
);

CREATE TABLE IF NOT EXISTS pago_cochera (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    vehiculo_id integer REFERENCES vehiculo (id),
    mes date,
    importe numeric(8, 2),
    fecha_hora timestamptz,
    medio varchar(10),
    usuario_id integer REFERENCES usuario (id),
    CONSTRAINT ck_pago_cochera_importe
        CHECK (importe IS NULL OR importe > 0),
    CONSTRAINT ck_pago_cochera_medio
        CHECK (medio IS NULL OR medio IN ('Efectivo', 'Yape', 'Plin', 'Tarjeta')),
    -- RN-20: una mensualidad por vehículo y mes.
    CONSTRAINT uq_pago_cochera_vehiculo_mes
        UNIQUE (vehiculo_id, mes)
);

CREATE TABLE IF NOT EXISTS sancion (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    conductor_id integer REFERENCES conductor (id),
    tipo varchar(12),
    motivo text,
    fecha date,
    importe numeric(8, 2),
    dias smallint,
    multa_pagada boolean DEFAULT false,
    turno_id bigint REFERENCES turno (id),
    usuario_id integer REFERENCES usuario (id),
    CONSTRAINT ck_sancion_tipo
        CHECK (tipo IS NULL OR tipo IN ('Amonestacion', 'Multa', 'Suspension')),
    CONSTRAINT ck_sancion_multa_importe
        CHECK (tipo IS DISTINCT FROM 'Multa' OR (importe IS NOT NULL AND importe > 0))
);

CREATE TABLE IF NOT EXISTS aviso (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    tipo varchar(20),
    fecha_hora timestamptz,
    texto text,
    unidad_salida_id bigint REFERENCES unidad_salida (id),
    conductor_id integer REFERENCES conductor (id),
    CONSTRAINT ck_aviso_tipo
        CHECK (tipo IS NULL OR tipo IN ('Salida', 'Llegada', 'LicenciaPorVencer'))
);

-- dispositivo: el token del celular de la empresa, para el aviso por Firebase (punto 71).
CREATE TABLE IF NOT EXISTS dispositivo (
    id integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    usuario_id integer REFERENCES usuario (id),
    token text UNIQUE,
    fecha_hora timestamptz
);

-- 3) Columnas nuevas de unidad_salida.
ALTER TABLE unidad_salida
    ADD COLUMN IF NOT EXISTS conductor_id integer REFERENCES conductor (id),
    ADD COLUMN IF NOT EXISTS vehiculo_id integer REFERENCES vehiculo (id),
    ADD COLUMN IF NOT EXISTS autorizada_por_id integer REFERENCES usuario (id),
    ADD COLUMN IF NOT EXISTS fecha_hora_autorizacion timestamptz,
    ADD COLUMN IF NOT EXISTS fecha_hora_salida_real timestamptz,
    ADD COLUMN IF NOT EXISTS ruta_foto_salida text,
    ADD COLUMN IF NOT EXISTS fecha_hora_llegada timestamptz,
    ADD COLUMN IF NOT EXISTS ruta_foto_llegada text,
    ADD COLUMN IF NOT EXISTS pasajeros_al_salir smallint;

-- 4) Restricciones.
-- RN-10: un solo conductor fijo por vehículo (sin contar a los retirados).
CREATE UNIQUE INDEX IF NOT EXISTS un_fijo_por_vehiculo
    ON conductor (vehiculo_id)
    WHERE tipo = 'Fijo' AND estado <> 'Retirado';

-- RN-75: la liquidación no se modifica una vez guardada (se revoca UPDATE y DELETE).
-- Reemplace 'kataleya_api' por el rol real con el que la Web API se conecta, si es otro.
DO $$
DECLARE
    rol text;
BEGIN
    FOREACH rol IN ARRAY ARRAY['anon', 'authenticated', 'kataleya_api']
    LOOP
        IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = rol) THEN
            EXECUTE format('REVOKE UPDATE, DELETE ON liquidacion FROM %I', rol);
        END IF;
    END LOOP;
END
$$;

-- 5) Índices de las búsquedas frecuentes (OP-1).
-- (ix_pasaje_unidad_salida, ix_unidad_salida_fecha_hora e ix_registro_bitacora_fecha_hora ya existen.)
CREATE INDEX IF NOT EXISTS ix_pasaje_fecha_hora_salida
    ON pasaje (fecha_hora_salida);

CREATE INDEX IF NOT EXISTS ix_pago_fecha_pago
    ON pago (fecha_pago);

CREATE INDEX IF NOT EXISTS ix_movimiento_fecha_ambito
    ON movimiento (fecha, ambito);

CREATE INDEX IF NOT EXISTS ix_turno_cola
    ON turno (sede_id, fecha, lugar);

CREATE INDEX IF NOT EXISTS ix_conductor_usuario
    ON conductor (usuario_id);

CREATE INDEX IF NOT EXISTS ix_conductor_vehiculo
    ON conductor (vehiculo_id);

COMMIT;

-- Comprobación (solo lectura): las tablas nuevas y las columnas de unidad_salida.
SELECT table_name
FROM information_schema.tables
WHERE table_schema = 'public'
  AND table_name IN ('vehiculo', 'conductor', 'turno', 'averia', 'liquidacion',
                     'movimiento', 'pago_cochera', 'sancion', 'aviso', 'dispositivo')
ORDER BY table_name;

SELECT column_name, data_type
FROM information_schema.columns
WHERE table_name = 'unidad_salida'
  AND column_name IN ('estado', 'conductor_id', 'vehiculo_id', 'autorizada_por_id',
                      'fecha_hora_autorizacion', 'fecha_hora_salida_real', 'ruta_foto_salida',
                      'fecha_hora_llegada', 'ruta_foto_llegada', 'pasajeros_al_salir')
ORDER BY column_name;
