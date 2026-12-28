using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;
using Npgsql;
using NpgsqlTypes;

namespace Kataleya.Datos.Repositories;

public sealed class RepositorioPagos : IRepositorioPagos
{
    private readonly ContextoDeBaseDeDatos _contexto;

    public RepositorioPagos(ContextoDeBaseDeDatos contexto) =>
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));

    public async Task<long> RegistrarAsync(Pago pago)
    {
        ArgumentNullException.ThrowIfNull(pago);

        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            INSERT INTO pago
                (pasaje_id, grupo_id, monto, medio_pago, tipo, fecha_pago,
                 cobrador_id, cobrador)
            VALUES
                (@pasaje_id, @grupo_id, @monto, @medio_pago, @tipo, @fecha_pago,
                 @cobrador_id, @cobrador)
            RETURNING id
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("pasaje_id", NpgsqlDbType.Bigint).Value =
            (object?)pago.PasajeId ?? DBNull.Value;
        comando.Parameters.Add("grupo_id", NpgsqlDbType.Bigint).Value =
            (object?)pago.GrupoId ?? DBNull.Value;
        comando.Parameters.Add("monto", NpgsqlDbType.Numeric).Value = pago.Monto;
        comando.Parameters.Add("medio_pago", NpgsqlDbType.Varchar).Value = pago.MedioDePago.ToString();
        comando.Parameters.Add("tipo", NpgsqlDbType.Varchar).Value = pago.Tipo.ToString();
        comando.Parameters.Add("fecha_pago", NpgsqlDbType.TimestampTz).Value = pago.FechaPago;
        comando.Parameters.Add("cobrador_id", NpgsqlDbType.Integer).Value = pago.CobradorId;
        comando.Parameters.Add("cobrador", NpgsqlDbType.Varchar).Value = pago.Cobrador;

        var idResultado = await comando.ExecuteScalarAsync();
        return idResultado is long id ? id : 0;
    }

    public async Task<IReadOnlyList<Pago>> ListarPorPasajeAsync(long pasajeId)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            SELECT id, pasaje_id, grupo_id, monto, medio_pago, tipo, fecha_pago,
                   cobrador_id, cobrador
            FROM pago
            WHERE pasaje_id = @pasaje_id
            ORDER BY fecha_pago, id
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("pasaje_id", NpgsqlDbType.Bigint).Value = pasajeId;

        var pagos = new List<Pago>();
        await using var lector = await comando.ExecuteReaderAsync();

        while (await lector.ReadAsync())
        {
            pagos.Add(Pago.Reconstruir(new PagoGuardado(
                lector.GetInt64(0),
                lector.IsDBNull(1) ? null : lector.GetInt64(1),
                lector.IsDBNull(2) ? null : lector.GetInt64(2),
                lector.GetDecimal(3),
                Enum.Parse<MedioPago>(lector.GetString(4)),
                Enum.Parse<TipoDeMovimiento>(lector.GetString(5)),
                lector.GetFieldValue<DateTime>(6),
                lector.GetInt32(7),
                lector.GetString(8))));
        }

        return pagos;
    }

    public Task<IReadOnlyList<Pago>> ListarPorGrupoAsync(long grupoId) =>
        ListarAsync("grupo_id", grupoId);

    public async Task<IReadOnlyDictionary<long, decimal>> SumarPorPasajeAsync(
        IReadOnlyCollection<long> pasajeIds)
    {
        ArgumentNullException.ThrowIfNull(pasajeIds);

        var sumas = new Dictionary<long, decimal>();
        if (pasajeIds.Count == 0)
        {
            return sumas;
        }

        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            SELECT pasaje_id, SUM(CASE WHEN tipo = 'Devolucion' THEN -monto ELSE monto END)
            FROM pago
            WHERE pasaje_id = ANY(@ids)
            GROUP BY pasaje_id
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("ids", NpgsqlDbType.Array | NpgsqlDbType.Bigint).Value =
            pasajeIds.ToArray();

        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
        {
            sumas[lector.GetInt64(0)] = lector.GetDecimal(1);
        }

        return sumas;
    }

    public async Task<IReadOnlyList<TotalesPorEmisor>> SumarCuadreAsync(
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo,
        int? emisorId)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            WITH pagado AS (
                SELECT p.id, p.estado, p.emisor_id, p.emisor, p.importe, p.fecha_anulacion,
                       COALESCE(SUM(CASE WHEN pg.tipo = 'Devolucion' THEN -pg.monto ELSE pg.monto END), 0) AS pagado
                FROM pasaje p
                LEFT JOIN pago pg ON pg.pasaje_id = p.id
                WHERE p.tipo_registro = 'Individual'
                  AND (@emisor_id IS NULL OR p.emisor_id = @emisor_id)
                  AND (p.estado IN ('Reservado', 'ReservadoConAdelanto')
                       OR (p.estado = 'Anulado'
                           AND p.fecha_anulacion >= @desde AND p.fecha_anulacion < @hasta))
                GROUP BY p.id
            ),
            lineas AS (
                SELECT COALESCE(p.emisor_id, g.creado_por) AS emisor_id,
                       COALESCE(p.emisor, g.creado_por_nombre) AS emisor,
                       CASE WHEN pg.tipo <> 'Devolucion' AND pg.medio_pago = 'Efectivo' THEN pg.monto ELSE 0 END AS efectivo,
                       CASE WHEN pg.tipo <> 'Devolucion' AND pg.medio_pago = 'Yape' THEN pg.monto ELSE 0 END AS yape,
                       CASE WHEN pg.tipo <> 'Devolucion' AND pg.medio_pago = 'Plin' THEN pg.monto ELSE 0 END AS plin,
                       CASE WHEN pg.tipo = 'Devolucion' THEN pg.monto ELSE 0 END AS devoluciones,
                       0::numeric AS retenido, 0 AS anulados, 0::numeric AS importe_anulado,
                       0 AS pendientes, 0::numeric AS importe_pendiente
                FROM pago pg
                LEFT JOIN pasaje p ON p.id = pg.pasaje_id
                LEFT JOIN grupo g ON g.id = pg.grupo_id
                WHERE pg.fecha_pago >= @desde AND pg.fecha_pago < @hasta
                  AND (@emisor_id IS NULL OR COALESCE(p.emisor_id, g.creado_por) = @emisor_id)
                UNION ALL
                SELECT emisor_id, emisor, 0, 0, 0, 0,
                       GREATEST(pagado, 0), 1, importe, 0, 0
                FROM pagado
                WHERE estado = 'Anulado'
                UNION ALL
                -- Un grupo cancelado cuenta una vez, con lo que la agencia retuvo.
                SELECT g.creado_por, g.creado_por_nombre, 0, 0, 0, 0,
                       GREATEST(COALESCE((
                           SELECT SUM(CASE WHEN pg.tipo = 'Devolucion' THEN -pg.monto ELSE pg.monto END)
                           FROM pago pg
                           WHERE pg.grupo_id = g.id), 0), 0),
                       1, g.precio_acordado, 0, 0
                FROM grupo g
                INNER JOIN pasaje r ON r.grupo_id = g.id AND r.es_responsable
                WHERE r.estado = 'Anulado'
                  AND r.fecha_anulacion >= @desde AND r.fecha_anulacion < @hasta
                  AND (@emisor_id IS NULL OR g.creado_por = @emisor_id)
                UNION ALL
                SELECT emisor_id, emisor, 0, 0, 0, 0, 0, 0, 0, 1, importe - pagado
                FROM pagado
                WHERE estado <> 'Anulado' AND importe > pagado
            )
            SELECT emisor_id, MIN(emisor), SUM(efectivo), SUM(yape), SUM(plin), SUM(devoluciones),
                   SUM(retenido), SUM(anulados)::int, SUM(importe_anulado),
                   SUM(pendientes)::int, SUM(importe_pendiente)
            FROM lineas
            GROUP BY emisor_id
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("desde", NpgsqlDbType.TimestampTz).Value = desdeUtc;
        comando.Parameters.Add("hasta", NpgsqlDbType.TimestampTz).Value = hastaUtcExclusivo;
        comando.Parameters.Add("emisor_id", NpgsqlDbType.Integer).Value =
            (object?)emisorId ?? DBNull.Value;

        var totales = new List<TotalesPorEmisor>();
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
        {
            totales.Add(new TotalesPorEmisor(
                lector.GetInt32(0),
                lector.GetString(1),
                new TotalesDeCuadre(
                    lector.GetDecimal(2),
                    lector.GetDecimal(3),
                    lector.GetDecimal(5),
                    lector.GetDecimal(6),
                    lector.GetInt32(7),
                    lector.GetDecimal(8),
                    lector.GetInt32(9),
                    lector.GetDecimal(10),
                    lector.GetDecimal(4))));
        }

        return totales;
    }

    public async Task<IReadOnlyList<MovimientoDeCuadre>> ListarMovimientosDeCuadreAsync(
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo,
        int? emisorId)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            SELECT pg.id, pg.pasaje_id, pg.grupo_id, pg.fecha_pago, pg.monto,
                   pg.medio_pago, pg.tipo, pg.cobrador_id, pg.cobrador,
                   COALESCE(p.emisor_id, g.creado_por),
                   COALESCE(p.emisor, g.creado_por_nombre),
                   COALESCE(p.nombre_pasajero, r.nombre_pasajero, 'Grupo ' || g.codigo),
                   COALESCE(p.numero_documento, r.numero_documento, ''),
                   p.numero_asiento,
                   COALESCE(p.origen, g.origen),
                   COALESCE(p.destino, g.destino),
                   COALESCE(p.fecha_hora_salida, g.fecha_hora_salida),
                   COALESCE(p.importe, g.precio_acordado),
                   COALESCE(p.estado, CASE WHEN r.estado = 'Anulado' THEN r.estado ELSE 'Pagado' END),
                   p.motivo_anulacion,
                   p.fecha_anulacion,
                   COALESCE(g.codigo, (SELECT g2.codigo FROM grupo g2 WHERE g2.id = p.grupo_id))
            FROM pago pg
            LEFT JOIN pasaje p ON p.id = pg.pasaje_id
            LEFT JOIN grupo g ON g.id = pg.grupo_id
            LEFT JOIN LATERAL (
                SELECT rp.nombre_pasajero, rp.numero_documento, rp.estado
                FROM pasaje rp
                WHERE rp.grupo_id = pg.grupo_id
                  AND rp.es_responsable
                LIMIT 1
            ) r ON pg.pasaje_id IS NULL
            WHERE pg.fecha_pago >= @desde
              AND pg.fecha_pago < @hasta
              AND (@emisor_id IS NULL OR COALESCE(p.emisor_id, g.creado_por) = @emisor_id)
            ORDER BY pg.fecha_pago, pg.id
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("desde", NpgsqlDbType.TimestampTz).Value = desdeUtc;
        comando.Parameters.Add("hasta", NpgsqlDbType.TimestampTz).Value = hastaUtcExclusivo;
        comando.Parameters.Add("emisor_id", NpgsqlDbType.Integer).Value =
            (object?)emisorId ?? DBNull.Value;

        var movimientos = new List<MovimientoDeCuadre>();
        await using var lector = await comando.ExecuteReaderAsync();

        while (await lector.ReadAsync())
        {
            movimientos.Add(new MovimientoDeCuadre(
                lector.GetInt64(0),
                lector.IsDBNull(1) ? null : lector.GetInt64(1),
                lector.IsDBNull(2) ? null : lector.GetInt64(2),
                lector.GetFieldValue<DateTime>(3),
                lector.GetDecimal(4),
                Enum.Parse<MedioPago>(lector.GetString(5)),
                Enum.Parse<TipoDeMovimiento>(lector.GetString(6)),
                lector.GetInt32(7),
                lector.GetString(8),
                lector.GetInt32(9),
                lector.GetString(10),
                lector.GetString(11),
                lector.GetString(12),
                lector.IsDBNull(13) ? null : lector.GetInt32(13),
                lector.GetString(14),
                lector.GetString(15),
                lector.GetFieldValue<DateTime>(16),
                lector.GetDecimal(17),
                Enum.Parse<EstadoPasaje>(lector.GetString(18)),
                lector.IsDBNull(21) ? null : lector.GetString(21),
                lector.IsDBNull(19) ? null : lector.GetString(19),
                lector.IsDBNull(20) ? null : lector.GetFieldValue<DateTime>(20)));
        }

        return movimientos;
    }

    private async Task<IReadOnlyList<Pago>> ListarAsync(string columna, long id)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"""
            SELECT id, pasaje_id, grupo_id, monto, medio_pago, tipo, fecha_pago,
                   cobrador_id, cobrador
            FROM pago
            WHERE {columna} = @id
            ORDER BY fecha_pago, id
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("id", NpgsqlDbType.Bigint).Value = id;

        var pagos = new List<Pago>();
        await using var lector = await comando.ExecuteReaderAsync();

        while (await lector.ReadAsync())
        {
            pagos.Add(Pago.Reconstruir(new PagoGuardado(
                lector.GetInt64(0),
                lector.IsDBNull(1) ? null : lector.GetInt64(1),
                lector.IsDBNull(2) ? null : lector.GetInt64(2),
                lector.GetDecimal(3),
                Enum.Parse<MedioPago>(lector.GetString(4)),
                Enum.Parse<TipoDeMovimiento>(lector.GetString(5)),
                lector.GetFieldValue<DateTime>(6),
                lector.GetInt32(7),
                lector.GetString(8))));
        }

        return pagos;
    }
}
