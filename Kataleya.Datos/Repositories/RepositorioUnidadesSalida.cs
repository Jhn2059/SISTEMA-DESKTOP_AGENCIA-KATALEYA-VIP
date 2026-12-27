using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;
using Npgsql;
using NpgsqlTypes;

namespace Kataleya.Datos.Repositories;

public sealed class RepositorioUnidadesSalida : IRepositorioUnidadesSalida
{
    private const string ColumnasDeUnidad = """
        u.id, u.numero, u.grupo_id, u.sentido, u.tipo_vehiculo_id,
        u.fecha_hora_salida, u.estado, u.abierta_por, usr.nombre_persona,
        u.conductor_id, u.vehiculo_id, u.autorizada_por_id,
        u.fecha_hora_autorizacion, u.fecha_hora_salida_real, u.ruta_foto_salida,
        u.fecha_hora_llegada, u.ruta_foto_llegada, u.pasajeros_al_salir
        """;

    private readonly ContextoDeBaseDeDatos _contexto;

    public RepositorioUnidadesSalida(ContextoDeBaseDeDatos contexto) =>
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));

    public async Task<IReadOnlyList<UnidadDeSalidaDisponible>> ListarPorSalidaAsync(
        Sentido sentido,
        DateTime fechaHoraSalida)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            SELECT u.id,
                   u.numero,
                   u.grupo_id,
                   u.sentido,
                   u.tipo_vehiculo_id,
                   tv.nombre,
                   tv.cantidad_asientos,
                   COALESCE(
                       array_agg(p.numero_asiento::int)
                           FILTER (WHERE p.numero_asiento IS NOT NULL),
                       ARRAY[]::int[]) AS asientos_ocupados,
                   u.fecha_hora_salida,
                   u.estado,
                   usr.nombre_persona
            FROM unidad_salida u
            INNER JOIN usuario usr ON usr.id = u.abierta_por
            INNER JOIN tipo_vehiculo tv ON tv.id = u.tipo_vehiculo_id
            LEFT JOIN pasaje p
                ON p.unidad_salida_id = u.id
               AND p.estado <> 'Anulado'
            WHERE u.sentido = @sentido
              AND u.fecha_hora_salida = @fecha_hora_salida
            GROUP BY u.id, u.numero, u.grupo_id, u.sentido, u.tipo_vehiculo_id,
                     tv.nombre, tv.cantidad_asientos, u.fecha_hora_salida,
                     u.estado, usr.nombre_persona
            ORDER BY u.numero
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("sentido", NpgsqlDbType.Varchar).Value = sentido.ToString();
        comando.Parameters.Add("fecha_hora_salida", NpgsqlDbType.TimestampTz).Value = fechaHoraSalida;

        var unidades = new List<UnidadDeSalidaDisponible>();
        await using var lector = await comando.ExecuteReaderAsync();

        while (await lector.ReadAsync())
        {
            unidades.Add(new UnidadDeSalidaDisponible(
                lector.GetInt64(0),
                lector.GetInt16(1),
                lector.IsDBNull(2) ? null : lector.GetInt64(2),
                Enum.Parse<Sentido>(lector.GetString(3)),
                lector.GetInt16(4),
                lector.GetString(5),
                lector.GetInt32(6),
                lector.GetFieldValue<int[]>(7),
                lector.GetFieldValue<DateTime>(8),
                EstadosDeUnidadDeSalida.Interpretar(
                    lector.IsDBNull(9) ? null : lector.GetString(9)),
                lector.GetString(10)));
        }

        return unidades;
    }

    public async Task<UnidadDeSalida?> BuscarAsync(long id)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"""
            SELECT {ColumnasDeUnidad}
            FROM unidad_salida u
            INNER JOIN usuario usr ON usr.id = u.abierta_por
            WHERE u.id = @id
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("id", NpgsqlDbType.Bigint).Value = id;

        await using var lector = await comando.ExecuteReaderAsync();
        return await lector.ReadAsync() ? Leer(lector) : null;
    }

    public async Task<IReadOnlyList<UnidadDeSalida>> ListarPorGrupoAsync(long grupoId)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"""
            SELECT {ColumnasDeUnidad}
            FROM unidad_salida u
            INNER JOIN usuario usr ON usr.id = u.abierta_por
            WHERE u.grupo_id = @grupo_id
            ORDER BY u.numero
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("grupo_id", NpgsqlDbType.Bigint).Value = grupoId;

        var unidades = new List<UnidadDeSalida>();
        await using var lector = await comando.ExecuteReaderAsync();

        while (await lector.ReadAsync())
        {
            unidades.Add(Leer(lector));
        }

        return unidades;
    }

    public async Task<int> SiguienteNumeroAsync(Sentido sentido, DateTime fechaHoraSalida)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            SELECT COALESCE(MAX(numero), 0) + 1
            FROM unidad_salida
            WHERE sentido = @sentido
              AND fecha_hora_salida = @fecha_hora_salida
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("sentido", NpgsqlDbType.Varchar).Value = sentido.ToString();
        comando.Parameters.Add("fecha_hora_salida", NpgsqlDbType.TimestampTz).Value = fechaHoraSalida;

        var resultado = await comando.ExecuteScalarAsync();
        return resultado is int numero ? numero : 1;
    }

    public async Task<long> RegistrarAsync(UnidadDeSalida unidad)
    {
        ArgumentNullException.ThrowIfNull(unidad);

        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            INSERT INTO unidad_salida
                (numero, grupo_id, sentido, tipo_vehiculo_id, fecha_hora_salida,
                 estado, abierta_por, conductor_id, vehiculo_id, autorizada_por_id,
                 fecha_hora_autorizacion, fecha_hora_salida_real, ruta_foto_salida,
                 fecha_hora_llegada, ruta_foto_llegada, pasajeros_al_salir)
            VALUES
                (@numero, @grupo_id, @sentido, @tipo_vehiculo_id, @fecha_hora_salida,
                 @estado, @abierta_por, @conductor_id, @vehiculo_id, @autorizada_por_id,
                 @fecha_hora_autorizacion, @fecha_hora_salida_real, @ruta_foto_salida,
                 @fecha_hora_llegada, @ruta_foto_llegada, @pasajeros_al_salir)
            RETURNING id
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        AgregarParametrosDeUnidad(comando, unidad);
        comando.Parameters.Add("abierta_por", NpgsqlDbType.Integer).Value = unidad.AbiertaPorId;

        var idResultado = await comando.ExecuteScalarAsync();
        return idResultado is long id ? id : 0;
    }

    public async Task ActualizarAsync(UnidadDeSalida unidad)
    {
        ArgumentNullException.ThrowIfNull(unidad);

        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            UPDATE unidad_salida
            SET numero = @numero,
                grupo_id = @grupo_id,
                sentido = @sentido,
                tipo_vehiculo_id = @tipo_vehiculo_id,
                fecha_hora_salida = @fecha_hora_salida,
                estado = @estado,
                conductor_id = @conductor_id,
                vehiculo_id = @vehiculo_id,
                autorizada_por_id = @autorizada_por_id,
                fecha_hora_autorizacion = @fecha_hora_autorizacion,
                fecha_hora_salida_real = @fecha_hora_salida_real,
                ruta_foto_salida = @ruta_foto_salida,
                fecha_hora_llegada = @fecha_hora_llegada,
                ruta_foto_llegada = @ruta_foto_llegada,
                pasajeros_al_salir = @pasajeros_al_salir
            WHERE id = @id
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        AgregarParametrosDeUnidad(comando, unidad);
        comando.Parameters.Add("id", NpgsqlDbType.Bigint).Value = unidad.Id;

        await comando.ExecuteNonQueryAsync();
    }

    public async Task EliminarAsync(long id)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            DELETE FROM unidad_salida
            WHERE id = @id
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("id", NpgsqlDbType.Bigint).Value = id;

        await comando.ExecuteNonQueryAsync();
    }

    public async Task<bool> EliminarSinPasajesAsync(long id)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            DELETE FROM unidad_salida u
            WHERE u.id = @id
              AND NOT EXISTS (SELECT 1 FROM pasaje p WHERE p.unidad_salida_id = u.id)
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("id", NpgsqlDbType.Bigint).Value = id;

        return await comando.ExecuteNonQueryAsync() > 0;
    }

    public async Task<int> ContarAsientosOcupadosAsync(long unidadDeSalidaId)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            SELECT count(*)::int
            FROM pasaje
            WHERE unidad_salida_id = @unidad_salida_id
              AND estado <> 'Anulado'
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("unidad_salida_id", NpgsqlDbType.Bigint).Value = unidadDeSalidaId;

        var resultado = await comando.ExecuteScalarAsync();
        return resultado is int cantidad ? cantidad : 0;
    }

    public async Task<IReadOnlyList<UnidadDeSalida>> ListarDelDiaAsync(
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"""
            SELECT {ColumnasDeUnidad}
            FROM unidad_salida u
            INNER JOIN usuario usr ON usr.id = u.abierta_por
            WHERE u.fecha_hora_salida >= @desde
              AND u.fecha_hora_salida < @hasta
            ORDER BY u.fecha_hora_salida, u.numero
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("desde", NpgsqlDbType.TimestampTz).Value = desdeUtc;
        comando.Parameters.Add("hasta", NpgsqlDbType.TimestampTz).Value = hastaUtcExclusivo;

        var unidades = new List<UnidadDeSalida>();
        await using var lector = await comando.ExecuteReaderAsync();

        while (await lector.ReadAsync())
        {
            unidades.Add(Leer(lector));
        }

        return unidades;
    }

    public async Task<int> LimpiarFotosAnterioresAsync(DateTime corteUtc)
    {
        var conexion = await _contexto.ObtenerConexionAsync();

        await using var comando = new NpgsqlCommand(
            """
            WITH salidas AS (
                UPDATE unidad_salida
                SET ruta_foto_salida = NULL
                WHERE ruta_foto_salida IS NOT NULL
                  AND fecha_hora_salida_real IS NOT NULL
                  AND fecha_hora_salida_real < @corte
                RETURNING 1
            ),
            llegadas AS (
                UPDATE unidad_salida
                SET ruta_foto_llegada = NULL
                WHERE ruta_foto_llegada IS NOT NULL
                  AND fecha_hora_llegada IS NOT NULL
                  AND fecha_hora_llegada < @corte
                RETURNING 1
            )
            SELECT (SELECT count(*) FROM salidas) + (SELECT count(*) FROM llegadas)
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("corte", NpgsqlDbType.TimestampTz).Value = corteUtc;

        var resultado = await comando.ExecuteScalarAsync();
        return resultado is long cantidad ? (int)cantidad : 0;
    }

    public async Task<IReadOnlyList<UnidadDeSalida>> ListarPorConductorEnRangoAsync(
        int conductorId,
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"""
            SELECT {ColumnasDeUnidad}
            FROM unidad_salida u
            INNER JOIN usuario usr ON usr.id = u.abierta_por
            WHERE u.conductor_id = @conductor_id
              AND u.fecha_hora_salida >= @desde
              AND u.fecha_hora_salida < @hasta
            ORDER BY u.fecha_hora_salida, u.numero
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("conductor_id", NpgsqlDbType.Integer).Value = conductorId;
        comando.Parameters.Add("desde", NpgsqlDbType.TimestampTz).Value = desdeUtc;
        comando.Parameters.Add("hasta", NpgsqlDbType.TimestampTz).Value = hastaUtcExclusivo;

        var unidades = new List<UnidadDeSalida>();
        await using var lector = await comando.ExecuteReaderAsync();

        while (await lector.ReadAsync())
        {
            unidades.Add(Leer(lector));
        }

        return unidades;
    }

    private static UnidadDeSalida Leer(NpgsqlDataReader lector) =>
        UnidadDeSalida.Reconstruir(new UnidadDeSalidaGuardada(
            lector.GetInt64(0),
            lector.GetInt16(1),
            lector.IsDBNull(2) ? null : lector.GetInt64(2),
            lector.IsDBNull(3) ? null : Enum.Parse<Sentido>(lector.GetString(3)),
            lector.GetInt16(4),
            lector.GetFieldValue<DateTime>(5),
            EstadosDeUnidadDeSalida.Interpretar(
                lector.IsDBNull(6) ? null : lector.GetString(6)),
            lector.GetInt32(7),
            lector.GetString(8),
            lector.IsDBNull(9) ? null : lector.GetInt32(9),
            lector.IsDBNull(10) ? null : lector.GetInt32(10),
            lector.IsDBNull(11) ? null : lector.GetInt32(11),
            lector.IsDBNull(12) ? null : lector.GetFieldValue<DateTime>(12),
            lector.IsDBNull(13) ? null : lector.GetFieldValue<DateTime>(13),
            lector.IsDBNull(14) ? null : lector.GetString(14),
            lector.IsDBNull(15) ? null : lector.GetFieldValue<DateTime>(15),
            lector.IsDBNull(16) ? null : lector.GetString(16),
            lector.IsDBNull(17) ? null : lector.GetInt32(17)));

    private static void AgregarParametrosDeUnidad(NpgsqlCommand comando, UnidadDeSalida unidad)
    {
        comando.Parameters.Add("numero", NpgsqlDbType.Smallint).Value = unidad.Numero;
        comando.Parameters.Add("grupo_id", NpgsqlDbType.Bigint).Value =
            (object?)unidad.GrupoId ?? DBNull.Value;
        comando.Parameters.Add("sentido", NpgsqlDbType.Varchar).Value =
            (object?)unidad.Sentido?.ToString() ?? DBNull.Value;
        comando.Parameters.Add("tipo_vehiculo_id", NpgsqlDbType.Smallint).Value = unidad.TipoVehiculoId;
        comando.Parameters.Add("fecha_hora_salida", NpgsqlDbType.TimestampTz).Value = unidad.FechaHoraSalida;
        comando.Parameters.Add("estado", NpgsqlDbType.Varchar).Value = unidad.Estado.ToString();
        comando.Parameters.Add("conductor_id", NpgsqlDbType.Integer).Value =
            (object?)unidad.ConductorId ?? DBNull.Value;
        comando.Parameters.Add("vehiculo_id", NpgsqlDbType.Integer).Value =
            (object?)unidad.VehiculoId ?? DBNull.Value;
        comando.Parameters.Add("autorizada_por_id", NpgsqlDbType.Integer).Value =
            (object?)unidad.AutorizadaPorId ?? DBNull.Value;
        comando.Parameters.Add("fecha_hora_autorizacion", NpgsqlDbType.TimestampTz).Value =
            (object?)unidad.FechaHoraAutorizacion ?? DBNull.Value;
        comando.Parameters.Add("fecha_hora_salida_real", NpgsqlDbType.TimestampTz).Value =
            (object?)unidad.FechaHoraSalidaReal ?? DBNull.Value;
        comando.Parameters.Add("ruta_foto_salida", NpgsqlDbType.Text).Value =
            (object?)unidad.RutaFotoSalida ?? DBNull.Value;
        comando.Parameters.Add("fecha_hora_llegada", NpgsqlDbType.TimestampTz).Value =
            (object?)unidad.FechaHoraLlegada ?? DBNull.Value;
        comando.Parameters.Add("ruta_foto_llegada", NpgsqlDbType.Text).Value =
            (object?)unidad.RutaFotoLlegada ?? DBNull.Value;
        comando.Parameters.Add("pasajeros_al_salir", NpgsqlDbType.Smallint).Value =
            (object?)unidad.PasajerosAlSalir ?? DBNull.Value;
    }
}
