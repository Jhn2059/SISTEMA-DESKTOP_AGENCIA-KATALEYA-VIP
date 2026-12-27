-- Carga los CSV de una copia descifrada en una base con el esquema ya creado.
-- Se ejecuta con psql desde la carpeta donde están los CSV (restaurar-copia.md).
BEGIN;

-- El esquema ya trae el rol Soporte, los destinos y el correlativo del boleto: se quitan para
-- cargar los de la copia. Si la base no estuviera vacía, la primera orden falla por las cuentas
-- que usan esos roles y, como todo va en una transacción, no se cambia nada.
DELETE FROM rol;
DELETE FROM destino;
DELETE FROM boleto_correlativo;

\copy rol FROM 'rol.csv' WITH (FORMAT csv, HEADER)
\copy sede FROM 'sede.csv' WITH (FORMAT csv, HEADER)
\copy usuario FROM 'usuario.csv' WITH (FORMAT csv, HEADER)
\copy preferencias FROM 'preferencias.csv' WITH (FORMAT csv, HEADER)
\copy tipo_vehiculo FROM 'tipo_vehiculo.csv' WITH (FORMAT csv, HEADER)
\copy destino FROM 'destino.csv' WITH (FORMAT csv, HEADER)
\copy parametro_negocio FROM 'parametro_negocio.csv' WITH (FORMAT csv, HEADER)
\copy tarifa FROM 'tarifa.csv' WITH (FORMAT csv, HEADER)
\copy boleto_correlativo FROM 'boleto_correlativo.csv' WITH (FORMAT csv, HEADER)
\copy grupo FROM 'grupo.csv' WITH (FORMAT csv, HEADER)
\copy vehiculo FROM 'vehiculo.csv' WITH (FORMAT csv, HEADER)
\copy conductor FROM 'conductor.csv' WITH (FORMAT csv, HEADER)
\copy unidad_salida FROM 'unidad_salida.csv' WITH (FORMAT csv, HEADER)
\copy pasaje FROM 'pasaje.csv' WITH (FORMAT csv, HEADER)
\copy pago FROM 'pago.csv' WITH (FORMAT csv, HEADER)
\copy boleto FROM 'boleto.csv' WITH (FORMAT csv, HEADER)
\copy registro_bitacora FROM 'registro_bitacora.csv' WITH (FORMAT csv, HEADER)
\copy copia_respaldo FROM 'copia_respaldo.csv' WITH (FORMAT csv, HEADER)
\copy acceso_fallido FROM 'acceso_fallido.csv' WITH (FORMAT csv, HEADER)
\copy turno FROM 'turno.csv' WITH (FORMAT csv, HEADER)
\copy averia FROM 'averia.csv' WITH (FORMAT csv, HEADER)
\copy liquidacion FROM 'liquidacion.csv' WITH (FORMAT csv, HEADER)
\copy movimiento FROM 'movimiento.csv' WITH (FORMAT csv, HEADER)
\copy pago_cochera FROM 'pago_cochera.csv' WITH (FORMAT csv, HEADER)
\copy sancion FROM 'sancion.csv' WITH (FORMAT csv, HEADER)
\copy aviso FROM 'aviso.csv' WITH (FORMAT csv, HEADER)
\copy dispositivo FROM 'dispositivo.csv' WITH (FORMAT csv, HEADER)

-- Las columnas de identidad siguen desde el último id cargado.
SELECT setval(pg_get_serial_sequence(tabla, 'id'), COALESCE(maximo, 0) + 1, false)
FROM (
    VALUES
        ('rol', (SELECT max(id) FROM rol)),
        ('sede', (SELECT max(id) FROM sede)),
        ('usuario', (SELECT max(id) FROM usuario)),
        ('tipo_vehiculo', (SELECT max(id) FROM tipo_vehiculo)),
        ('tarifa', (SELECT max(id) FROM tarifa)),
        ('grupo', (SELECT max(id) FROM grupo)),
        ('unidad_salida', (SELECT max(id) FROM unidad_salida)),
        ('pasaje', (SELECT max(id) FROM pasaje)),
        ('pago', (SELECT max(id) FROM pago)),
        ('boleto', (SELECT max(id) FROM boleto)),
        ('registro_bitacora', (SELECT max(id) FROM registro_bitacora)),
        ('copia_respaldo', (SELECT max(id)::bigint FROM copia_respaldo)),
        ('acceso_fallido', (SELECT max(id)::bigint FROM acceso_fallido)),
        ('vehiculo', (SELECT max(id)::bigint FROM vehiculo)),
        ('conductor', (SELECT max(id)::bigint FROM conductor)),
        ('turno', (SELECT max(id)::bigint FROM turno)),
        ('averia', (SELECT max(id)::bigint FROM averia)),
        ('liquidacion', (SELECT max(id)::bigint FROM liquidacion)),
        ('movimiento', (SELECT max(id)::bigint FROM movimiento)),
        ('pago_cochera', (SELECT max(id)::bigint FROM pago_cochera)),
        ('sancion', (SELECT max(id)::bigint FROM sancion)),
        ('aviso', (SELECT max(id)::bigint FROM aviso)),
        ('dispositivo', (SELECT max(id)::bigint FROM dispositivo))
) AS identidades (tabla, maximo);

SELECT setval('grupo_codigo_seq', COALESCE(maximo, 1), maximo IS NOT NULL)
FROM (SELECT max(substring(codigo FROM 2)::bigint) AS maximo FROM grupo WHERE codigo ~ '^G[0-9]+$') AS grupos;

COMMIT;
