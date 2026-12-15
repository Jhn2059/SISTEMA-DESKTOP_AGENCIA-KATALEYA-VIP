using System.Net;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Interfaces;
using Npgsql;
using NpgsqlTypes;

namespace Kataleya.Datos.Repositories;

public sealed class RepositorioAccesosFallidos : IRepositorioAccesosFallidos
{
    private readonly ContextoDeBaseDeDatos _contexto;

    public RepositorioAccesosFallidos(ContextoDeBaseDeDatos contexto) =>
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));

    public async Task AgregarAsync(AccesoFallido acceso, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(acceso);

        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            INSERT INTO acceso_fallido (usuario_id, direccion_ip, frenado_por_limite)
            VALUES (@usuario_id, @direccion_ip, @frenado_por_limite)
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };

        comando.Parameters.Add("usuario_id", NpgsqlDbType.Integer).Value =
            acceso.UsuarioId is null ? DBNull.Value : acceso.UsuarioId.Value;
        comando.Parameters.Add("direccion_ip", NpgsqlDbType.Inet).Value =
            IPAddress.Parse(acceso.DireccionIp);
        comando.Parameters.Add("frenado_por_limite", NpgsqlDbType.Boolean).Value =
            acceso.FrenadoPorLimite;

        await comando.ExecuteNonQueryAsync(cancelacion);
    }

    public async Task<bool> ExisteFrenadoRecienteAsync(
        string direccionIp,
        DateTime desdeUtc,
        CancellationToken cancelacion = default)
    {
        if (!IPAddress.TryParse(direccionIp, out var ip))
        {
            return false;
        }

        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            SELECT EXISTS (
                SELECT 1
                FROM acceso_fallido
                WHERE direccion_ip = @direccion_ip
                  AND frenado_por_limite = true
                  AND fecha_hora >= @desde)
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };

        comando.Parameters.Add("direccion_ip", NpgsqlDbType.Inet).Value = ip;
        comando.Parameters.Add("desde", NpgsqlDbType.TimestampTz).Value =
            DateTime.SpecifyKind(desdeUtc, DateTimeKind.Utc);

        var resultado = await comando.ExecuteScalarAsync(cancelacion);
        return resultado is true;
    }

    public async Task<IReadOnlyList<AccesoFallido>> ListarAsync(
        DateTime desdeUtc,
        DateTime hastaUtc,
        CancellationToken cancelacion = default)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            SELECT a.id,
                   a.fecha_hora,
                   a.usuario_id,
                   u.nombre_usuario,
                   host(a.direccion_ip) AS direccion_ip,
                   a.frenado_por_limite
            FROM acceso_fallido a
            LEFT JOIN usuario u ON u.id = a.usuario_id
            WHERE a.fecha_hora >= @desde
              AND a.fecha_hora < @hasta
            ORDER BY a.fecha_hora DESC, a.id DESC
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };

        comando.Parameters.Add("desde", NpgsqlDbType.TimestampTz).Value =
            DateTime.SpecifyKind(desdeUtc, DateTimeKind.Utc);
        comando.Parameters.Add("hasta", NpgsqlDbType.TimestampTz).Value =
            DateTime.SpecifyKind(hastaUtc, DateTimeKind.Utc);

        var lista = new List<AccesoFallido>();
        await using var lector = await comando.ExecuteReaderAsync(cancelacion);
        while (await lector.ReadAsync(cancelacion))
        {
            lista.Add(AccesoFallido.Reconstruir(
                lector.GetInt64(0),
                lector.GetFieldValue<DateTimeOffset>(1).UtcDateTime,
                lector.IsDBNull(2) ? null : lector.GetInt32(2),
                lector.IsDBNull(3) ? null : lector.GetString(3),
                lector.GetString(4),
                lector.GetBoolean(5)));
        }

        return lista;
    }

    public async Task<IReadOnlyList<DireccionSospechosa>> BuscarDireccionesSospechosasAsync(
        DateTime desdeUtc,
        DateTime hastaUtc,
        int limitePorHora,
        CancellationToken cancelacion = default)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            SELECT host(direccion_ip) AS direccion_ip,
                   date_trunc('hour', fecha_hora AT TIME ZONE 'UTC') AS hora_utc,
                   COUNT(*)::int AS cantidad
            FROM acceso_fallido
            WHERE fecha_hora >= @desde
              AND fecha_hora < @hasta
            GROUP BY host(direccion_ip), date_trunc('hour', fecha_hora AT TIME ZONE 'UTC')
            HAVING COUNT(*) > @limite
            ORDER BY cantidad DESC, hora_utc DESC
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };

        comando.Parameters.Add("desde", NpgsqlDbType.TimestampTz).Value =
            DateTime.SpecifyKind(desdeUtc, DateTimeKind.Utc);
        comando.Parameters.Add("hasta", NpgsqlDbType.TimestampTz).Value =
            DateTime.SpecifyKind(hastaUtc, DateTimeKind.Utc);
        comando.Parameters.Add("limite", NpgsqlDbType.Integer).Value = limitePorHora;

        var lista = new List<DireccionSospechosa>();
        await using var lector = await comando.ExecuteReaderAsync(cancelacion);
        while (await lector.ReadAsync(cancelacion))
        {
            lista.Add(new DireccionSospechosa(
                lector.GetString(0),
                DateTime.SpecifyKind(lector.GetDateTime(1), DateTimeKind.Utc),
                lector.GetInt32(2)));
        }

        return lista;
    }
}
