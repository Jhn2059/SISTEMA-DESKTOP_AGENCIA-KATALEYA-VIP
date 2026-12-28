using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;
using Npgsql;
using NpgsqlTypes;

namespace Kataleya.Datos.Repositories;

public sealed class RepositorioBitacora : IRepositorioBitacora
{
    private readonly ContextoDeBaseDeDatos _contexto;

    public RepositorioBitacora(ContextoDeBaseDeDatos contexto) =>
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));

    public async Task AgregarAsync(RegistroDeBitacora registro)
    {
        ArgumentNullException.ThrowIfNull(registro);

        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            INSERT INTO registro_bitacora
                (usuario_id, operacion, cuenta_afectada_id, valor_anterior,
                 valor_nuevo, clave_de_operacion, pasaje_id)
            VALUES
                (@usuario_id, @operacion, @cuenta_afectada_id, @valor_anterior,
                 @valor_nuevo, @clave_de_operacion, @pasaje_id)
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };

        comando.Parameters.Add("usuario_id", NpgsqlDbType.Integer).Value = registro.Usuario.Id;
        comando.Parameters.Add("operacion", NpgsqlDbType.Varchar).Value = registro.Operacion;
        comando.Parameters.Add("cuenta_afectada_id", NpgsqlDbType.Integer).Value =
            registro.CuentaAfectadaId is null ? DBNull.Value : registro.CuentaAfectadaId.Value;
        comando.Parameters.Add("valor_anterior", NpgsqlDbType.Jsonb).Value =
            registro.ValorAnterior is null ? DBNull.Value : registro.ValorAnterior;
        comando.Parameters.Add("valor_nuevo", NpgsqlDbType.Jsonb).Value =
            registro.ValorNuevo is null ? DBNull.Value : registro.ValorNuevo;
        comando.Parameters.Add("clave_de_operacion", NpgsqlDbType.Uuid).Value =
            registro.ClaveDeOperacion is null ? DBNull.Value : registro.ClaveDeOperacion.Value;
        comando.Parameters.Add("pasaje_id", NpgsqlDbType.Bigint).Value =
            registro.PasajeId is null ? DBNull.Value : registro.PasajeId.Value;

        await comando.ExecuteNonQueryAsync();
    }

    public async Task<bool> ExisteClaveAsync(Guid clave)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            "SELECT EXISTS (SELECT 1 FROM registro_bitacora WHERE clave_de_operacion = @clave)",
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("clave", NpgsqlDbType.Uuid).Value = clave;

        var resultado = await comando.ExecuteScalarAsync();
        return resultado is true;
    }

    public async Task<IReadOnlyList<RegistroDeBitacora>> ListarAsync(
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo,
        int? usuarioId,
        int pagina = 1,
        long? pasajeId = null)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            SELECT b.id,
                   b.fecha_hora,
                   b.operacion,
                   b.valor_anterior::text,
                   b.valor_nuevo::text,
                   b.clave_de_operacion,
                   b.pasaje_id,
                   u.id,
                   u.nombre_persona,
                   u.nombre_usuario,
                   u.resumen_contrasena,
                   u.sal,
                   u.estado,
                   u.cantidad_intentos_fallidos,
                   u.fin_bloqueo,
                   u.es_cuenta_principal,
                   r.id,
                   r.nombre,
                   s.id,
                   s.nombre,
                   b.cuenta_afectada_id,
                   ca.nombre_persona
            FROM registro_bitacora b
            INNER JOIN usuario u ON u.id = b.usuario_id
            INNER JOIN rol r ON r.id = u.rol_id
            INNER JOIN sede s ON s.id = u.sede_id
            LEFT JOIN usuario ca ON ca.id = b.cuenta_afectada_id
            WHERE b.fecha_hora >= @desde
              AND b.fecha_hora < @hasta
              AND (@usuario_id IS NULL OR b.usuario_id = @usuario_id)
              AND (@pasaje_id IS NULL OR b.pasaje_id = @pasaje_id)
            ORDER BY b.fecha_hora DESC, b.id DESC
            LIMIT CASE WHEN @pagina > 0 THEN 50 END OFFSET GREATEST(@pagina - 1, 0) * 50
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("desde", NpgsqlDbType.TimestampTz).Value = desdeUtc;
        comando.Parameters.Add("hasta", NpgsqlDbType.TimestampTz).Value = hastaUtcExclusivo;
        comando.Parameters.Add("usuario_id", NpgsqlDbType.Integer).Value =
            usuarioId is null ? DBNull.Value : usuarioId.Value;
        comando.Parameters.Add("pasaje_id", NpgsqlDbType.Bigint).Value =
            pasajeId is null ? DBNull.Value : pasajeId.Value;
        comando.Parameters.Add("pagina", NpgsqlDbType.Integer).Value = Math.Max(0, pagina);

        var registros = new List<RegistroDeBitacora>();
        await using var lector = await comando.ExecuteReaderAsync();

        while (await lector.ReadAsync())
        {
            registros.Add(LeerRegistro(lector));
        }

        return registros;
    }

    public async Task<IReadOnlyList<RegistroDeBitacora>> BuscarBloqueosAsync(
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            SELECT b.id,
                   b.fecha_hora,
                   b.operacion,
                   b.valor_anterior::text,
                   b.valor_nuevo::text,
                   b.clave_de_operacion,
                   b.pasaje_id,
                   u.id,
                   u.nombre_persona,
                   u.nombre_usuario,
                   u.resumen_contrasena,
                   u.sal,
                   u.estado,
                   u.cantidad_intentos_fallidos,
                   u.fin_bloqueo,
                   u.es_cuenta_principal,
                   r.id,
                   r.nombre,
                   s.id,
                   s.nombre,
                   b.cuenta_afectada_id,
                   ca.nombre_persona
            FROM registro_bitacora b
            INNER JOIN usuario u ON u.id = b.usuario_id
            INNER JOIN rol r ON r.id = u.rol_id
            INNER JOIN sede s ON s.id = u.sede_id
            LEFT JOIN usuario ca ON ca.id = b.cuenta_afectada_id
            WHERE b.fecha_hora >= @desde
              AND b.fecha_hora < @hasta
              AND b.operacion ILIKE '%se bloqueó por%'
            ORDER BY b.fecha_hora DESC, b.id DESC
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("desde", NpgsqlDbType.TimestampTz).Value = desdeUtc;
        comando.Parameters.Add("hasta", NpgsqlDbType.TimestampTz).Value = hastaUtcExclusivo;

        var registros = new List<RegistroDeBitacora>();
        await using var lector = await comando.ExecuteReaderAsync();

        while (await lector.ReadAsync())
        {
            registros.Add(LeerRegistro(lector));
        }

        return registros;
    }

    public async Task<IReadOnlyList<RegistroDeBitacora>> ListarHistoriaDeAsync(
        IReadOnlyCollection<long> pasajeIds)
    {
        if (pasajeIds.Count == 0)
        {
            return [];
        }

        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            SELECT b.id,
                   b.fecha_hora,
                   b.operacion,
                   b.valor_anterior::text,
                   b.valor_nuevo::text,
                   b.clave_de_operacion,
                   b.pasaje_id,
                   u.id,
                   u.nombre_persona,
                   u.nombre_usuario,
                   u.resumen_contrasena,
                   u.sal,
                   u.estado,
                   u.cantidad_intentos_fallidos,
                   u.fin_bloqueo,
                   u.es_cuenta_principal,
                   r.id,
                   r.nombre,
                   s.id,
                   s.nombre,
                   b.cuenta_afectada_id,
                   ca.nombre_persona
            FROM registro_bitacora b
            INNER JOIN usuario u ON u.id = b.usuario_id
            INNER JOIN rol r ON r.id = u.rol_id
            INNER JOIN sede s ON s.id = u.sede_id
            LEFT JOIN usuario ca ON ca.id = b.cuenta_afectada_id
            WHERE b.pasaje_id = ANY(@ids)
            ORDER BY b.fecha_hora ASC, b.id ASC
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("ids", NpgsqlDbType.Array | NpgsqlDbType.Bigint).Value = pasajeIds.ToArray();

        var registros = new List<RegistroDeBitacora>();
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
        {
            registros.Add(LeerRegistro(lector));
        }

        return registros;
    }

    public async Task EliminarHistoriaDeAsync(IReadOnlyCollection<long> pasajeIds)
    {
        if (pasajeIds.Count == 0)
        {
            return;
        }

        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            "DELETE FROM registro_bitacora WHERE pasaje_id = ANY(@ids)",
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("ids", NpgsqlDbType.Array | NpgsqlDbType.Bigint).Value = pasajeIds.ToArray();

        await comando.ExecuteNonQueryAsync();
    }

    private static RegistroDeBitacora LeerRegistro(NpgsqlDataReader lector)
    {
        var finBloqueo = lector.IsDBNull(14) ? (DateTime?)null : lector.GetDateTime(14);
        var usuario = Usuario.Reconstruir(new UsuarioGuardado(
            lector.GetInt32(7),
            lector.GetString(8),
            lector.GetString(9),
            lector.GetString(10),
            lector.GetString(11),
            lector.GetBoolean(15),
            new RolGuardado(lector.GetInt16(16), lector.GetString(17)),
            new SedeGuardada(lector.GetInt16(18), lector.GetString(19)),
            Enum.Parse<EstadoCuenta>(lector.GetString(12)),
            lector.GetInt16(13),
            finBloqueo));

        return RegistroDeBitacora.Reconstruir(new RegistroDeBitacoraGuardado(
            lector.GetInt64(0),
            lector.GetDateTime(1),
            lector.GetString(2),
            usuario,
            lector.IsDBNull(3) ? null : lector.GetString(3),
            lector.IsDBNull(4) ? null : lector.GetString(4),
            lector.IsDBNull(5) ? null : lector.GetGuid(5),
            lector.IsDBNull(6) ? null : lector.GetInt64(6),
            lector.IsDBNull(20) ? null : lector.GetInt32(20),
            lector.IsDBNull(21) ? null : lector.GetString(21)));
    }
}
