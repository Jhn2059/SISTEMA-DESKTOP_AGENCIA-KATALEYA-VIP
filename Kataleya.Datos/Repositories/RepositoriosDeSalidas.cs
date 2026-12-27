using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;
using Npgsql;
using NpgsqlTypes;

namespace Kataleya.Datos.Repositories;

public sealed class RepositorioVehiculos : IRepositorioVehiculos
{
    private const string Columnas = "id, placa, tipo_vehiculo_id, titular, estado";

    private readonly ContextoDeBaseDeDatos _contexto;

    public RepositorioVehiculos(ContextoDeBaseDeDatos contexto) =>
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));

    public async Task<IReadOnlyList<Vehiculo>> ListarAsync()
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"SELECT {Columnas} FROM vehiculo ORDER BY placa NULLS LAST, id",
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };

        var vehiculos = new List<Vehiculo>();
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
        {
            vehiculos.Add(Leer(lector));
        }

        return vehiculos;
    }

    public async Task<Vehiculo?> BuscarAsync(int id)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"SELECT {Columnas} FROM vehiculo WHERE id = @id",
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("id", NpgsqlDbType.Integer).Value = id;

        await using var lector = await comando.ExecuteReaderAsync();
        return await lector.ReadAsync() ? Leer(lector) : null;
    }

    public async Task<Vehiculo?> BuscarPorPlacaAsync(string placa, int? excluirId = null)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"""
             SELECT {Columnas}
             FROM vehiculo
             WHERE upper(placa) = upper(@placa)
               AND (@excluir IS NULL OR id <> @excluir)
             LIMIT 1
             """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("placa", NpgsqlDbType.Varchar).Value = placa ?? string.Empty;
        comando.Parameters.Add("excluir", NpgsqlDbType.Integer).Value =
            (object?)excluirId ?? DBNull.Value;

        await using var lector = await comando.ExecuteReaderAsync();
        return await lector.ReadAsync() ? Leer(lector) : null;
    }

    public async Task<int> RegistrarAsync(Vehiculo vehiculo)
    {
        ArgumentNullException.ThrowIfNull(vehiculo);

        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            INSERT INTO vehiculo (placa, tipo_vehiculo_id, titular, estado)
            VALUES (@placa, @tipo_vehiculo_id, @titular, @estado)
            RETURNING id
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        AgregarParametros(comando, vehiculo);

        var resultado = await comando.ExecuteScalarAsync();
        return resultado is int id ? id : 0;
    }

    public async Task ActualizarAsync(Vehiculo vehiculo)
    {
        ArgumentNullException.ThrowIfNull(vehiculo);

        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            UPDATE vehiculo
            SET placa = @placa,
                tipo_vehiculo_id = @tipo_vehiculo_id,
                titular = @titular,
                estado = @estado
            WHERE id = @id
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        AgregarParametros(comando, vehiculo);
        comando.Parameters.Add("id", NpgsqlDbType.Integer).Value = vehiculo.Id;

        await comando.ExecuteNonQueryAsync();
    }

    private static void AgregarParametros(NpgsqlCommand comando, Vehiculo vehiculo)
    {
        comando.Parameters.Add("placa", NpgsqlDbType.Varchar).Value = vehiculo.Placa;
        comando.Parameters.Add("tipo_vehiculo_id", NpgsqlDbType.Smallint).Value = vehiculo.TipoVehiculoId;
        comando.Parameters.Add("titular", NpgsqlDbType.Varchar).Value = vehiculo.Titular.ToString();
        comando.Parameters.Add("estado", NpgsqlDbType.Varchar).Value = vehiculo.Estado.ToString();
    }

    private static Vehiculo Leer(NpgsqlDataReader lector) =>
        Vehiculo.Reconstruir(new VehiculoGuardado(
            lector.GetInt32(0),
            lector.IsDBNull(1) ? string.Empty : lector.GetString(1),
            lector.IsDBNull(2) ? (short)0 : lector.GetInt16(2),
            lector.IsDBNull(3)
                ? TitularDelVehiculo.Propio
                : Enum.Parse<TitularDelVehiculo>(lector.GetString(3)),
            lector.IsDBNull(4)
                ? EstadoVehiculo.Activo
                : Enum.Parse<EstadoVehiculo>(lector.GetString(4))));
}

public sealed class RepositorioConductores : IRepositorioConductores
{
    private const string Columnas = """
        id, nombre_completo, tipo_documento, numero_documento, trim(telefono),
        tipo, estado, licencia_numero, licencia_categoria, licencia_vencimiento,
        contrato_hasta, fin_suspension, vehiculo_id, usuario_id
        """;

    private readonly ContextoDeBaseDeDatos _contexto;

    public RepositorioConductores(ContextoDeBaseDeDatos contexto) =>
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));

    public async Task<IReadOnlyList<Conductor>> ListarAsync()
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"SELECT {Columnas} FROM conductor ORDER BY nombre_completo NULLS LAST, id",
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };

        var conductores = new List<Conductor>();
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
        {
            conductores.Add(Leer(lector));
        }

        return conductores;
    }

    public async Task<Conductor?> BuscarAsync(int id)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"SELECT {Columnas} FROM conductor WHERE id = @id",
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("id", NpgsqlDbType.Integer).Value = id;

        await using var lector = await comando.ExecuteReaderAsync();
        return await lector.ReadAsync() ? Leer(lector) : null;
    }

    public async Task<Conductor?> BuscarPorUsuarioAsync(int usuarioId)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"SELECT {Columnas} FROM conductor WHERE usuario_id = @usuario_id LIMIT 1",
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("usuario_id", NpgsqlDbType.Integer).Value = usuarioId;

        await using var lector = await comando.ExecuteReaderAsync();
        return await lector.ReadAsync() ? Leer(lector) : null;
    }

    public async Task<Conductor?> BuscarPorDocumentoAsync(
        TipoDocumento tipo,
        string numeroDocumento)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"""
             SELECT {Columnas}
             FROM conductor
             WHERE tipo_documento = @tipo AND numero_documento = @numero
             LIMIT 1
             """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("tipo", NpgsqlDbType.Varchar).Value = tipo.ToString();
        comando.Parameters.Add("numero", NpgsqlDbType.Varchar).Value = numeroDocumento;

        await using var lector = await comando.ExecuteReaderAsync();
        return await lector.ReadAsync() ? Leer(lector) : null;
    }

    public async Task<Conductor?> BuscarFijoPorVehiculoAsync(
        int vehiculoId,
        int? excluirConductorId = null)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"""
             SELECT {Columnas}
             FROM conductor
             WHERE vehiculo_id = @vehiculo_id
               AND tipo = 'Fijo'
               AND estado <> 'Retirado'
               AND (@excluir IS NULL OR id <> @excluir)
             LIMIT 1
             """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("vehiculo_id", NpgsqlDbType.Integer).Value = vehiculoId;
        comando.Parameters.Add("excluir", NpgsqlDbType.Integer).Value =
            (object?)excluirConductorId ?? DBNull.Value;

        await using var lector = await comando.ExecuteReaderAsync();
        return await lector.ReadAsync() ? Leer(lector) : null;
    }

    public async Task<bool> ExisteCuentaVinculadaAsync(int usuarioId, int? excluirConductorId = null)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            SELECT EXISTS (
                SELECT 1 FROM conductor
                WHERE usuario_id = @usuario_id
                  AND (@excluir IS NULL OR id <> @excluir))
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("usuario_id", NpgsqlDbType.Integer).Value = usuarioId;
        comando.Parameters.Add("excluir", NpgsqlDbType.Integer).Value =
            (object?)excluirConductorId ?? DBNull.Value;

        return await comando.ExecuteScalarAsync() is true;
    }

    public async Task<int> RegistrarAsync(Conductor conductor)
    {
        ArgumentNullException.ThrowIfNull(conductor);

        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            INSERT INTO conductor
                (nombre_completo, tipo_documento, numero_documento, telefono,
                 tipo, estado, licencia_numero, licencia_categoria,
                 licencia_vencimiento, contrato_hasta, fin_suspension,
                 vehiculo_id, usuario_id)
            VALUES
                (@nombre_completo, @tipo_documento, @numero_documento, @telefono,
                 @tipo, @estado, @licencia_numero, @licencia_categoria,
                 @licencia_vencimiento, @contrato_hasta, @fin_suspension,
                 @vehiculo_id, @usuario_id)
            RETURNING id
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        AgregarParametros(comando, conductor);

        var resultado = await comando.ExecuteScalarAsync();
        return resultado is int id ? id : 0;
    }

    public async Task ActualizarAsync(Conductor conductor)
    {
        ArgumentNullException.ThrowIfNull(conductor);

        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            UPDATE conductor
            SET nombre_completo = @nombre_completo,
                tipo_documento = @tipo_documento,
                numero_documento = @numero_documento,
                telefono = @telefono,
                tipo = @tipo,
                estado = @estado,
                licencia_numero = @licencia_numero,
                licencia_categoria = @licencia_categoria,
                licencia_vencimiento = @licencia_vencimiento,
                contrato_hasta = @contrato_hasta,
                fin_suspension = @fin_suspension,
                vehiculo_id = @vehiculo_id,
                usuario_id = @usuario_id
            WHERE id = @id
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        AgregarParametros(comando, conductor);
        comando.Parameters.Add("id", NpgsqlDbType.Integer).Value = conductor.Id;

        await comando.ExecuteNonQueryAsync();
    }

    private static void AgregarParametros(NpgsqlCommand comando, Conductor conductor)
    {
        comando.Parameters.Add("nombre_completo", NpgsqlDbType.Varchar).Value = conductor.NombreCompleto;
        comando.Parameters.Add("tipo_documento", NpgsqlDbType.Varchar).Value = conductor.TipoDocumento.ToString();
        comando.Parameters.Add("numero_documento", NpgsqlDbType.Varchar).Value = conductor.NumeroDocumento;
        comando.Parameters.Add("telefono", NpgsqlDbType.Char).Value = conductor.Telefono;
        comando.Parameters.Add("tipo", NpgsqlDbType.Varchar).Value = conductor.Tipo.ToString();
        comando.Parameters.Add("estado", NpgsqlDbType.Varchar).Value = conductor.Estado.ToString();
        comando.Parameters.Add("licencia_numero", NpgsqlDbType.Varchar).Value = conductor.LicenciaNumero;
        comando.Parameters.Add("licencia_categoria", NpgsqlDbType.Varchar).Value = conductor.LicenciaCategoria;
        comando.Parameters.Add("licencia_vencimiento", NpgsqlDbType.Date).Value = conductor.LicenciaVencimiento;
        comando.Parameters.Add("contrato_hasta", NpgsqlDbType.Date).Value =
            (object?)conductor.ContratoHasta ?? DBNull.Value;
        comando.Parameters.Add("fin_suspension", NpgsqlDbType.Date).Value =
            (object?)conductor.FinSuspension ?? DBNull.Value;
        comando.Parameters.Add("vehiculo_id", NpgsqlDbType.Integer).Value =
            (object?)conductor.VehiculoId ?? DBNull.Value;
        comando.Parameters.Add("usuario_id", NpgsqlDbType.Integer).Value =
            (object?)conductor.UsuarioId ?? DBNull.Value;
    }

    private static Conductor Leer(NpgsqlDataReader lector) =>
        Conductor.Reconstruir(new ConductorGuardado(
            lector.GetInt32(0),
            lector.IsDBNull(1) ? string.Empty : lector.GetString(1),
            lector.IsDBNull(2)
                ? TipoDocumento.DNI
                : Enum.Parse<TipoDocumento>(lector.GetString(2)),
            lector.IsDBNull(3) ? string.Empty : lector.GetString(3),
            lector.IsDBNull(4) ? string.Empty : lector.GetString(4),
            lector.IsDBNull(5)
                ? TipoDeConductor.Fijo
                : Enum.Parse<TipoDeConductor>(lector.GetString(5)),
            lector.IsDBNull(6)
                ? EstadoConductor.Activo
                : Enum.Parse<EstadoConductor>(lector.GetString(6)),
            lector.IsDBNull(7) ? string.Empty : lector.GetString(7),
            lector.IsDBNull(8) ? string.Empty : lector.GetString(8),
            lector.IsDBNull(9) ? default : lector.GetFieldValue<DateOnly>(9),
            lector.IsDBNull(10) ? null : lector.GetFieldValue<DateOnly>(10),
            lector.IsDBNull(11) ? null : lector.GetFieldValue<DateOnly>(11),
            lector.IsDBNull(12) ? null : lector.GetInt32(12),
            lector.IsDBNull(13) ? null : lector.GetInt32(13)));
}

public sealed class RepositorioTurnos : IRepositorioTurnos
{
    private const string Columnas = """
        id, conductor_id, sede_id, fecha, fecha_hora_llegada, lugar,
        fuera_de_hora, estado, ruta_foto, latitud, longitud
        """;

    private readonly ContextoDeBaseDeDatos _contexto;

    public RepositorioTurnos(ContextoDeBaseDeDatos contexto) =>
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));

    public async Task<Turno?> BuscarAsync(long id)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"SELECT {Columnas} FROM turno WHERE id = @id",
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("id", NpgsqlDbType.Bigint).Value = id;

        await using var lector = await comando.ExecuteReaderAsync();
        return await lector.ReadAsync() ? Leer(lector) : null;
    }

    public async Task<Turno?> BuscarDelDiaAsync(int conductorId, short sedeId, DateOnly fecha)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"""
             SELECT {Columnas}
             FROM turno
             WHERE conductor_id = @conductor_id AND sede_id = @sede_id AND fecha = @fecha
             LIMIT 1
             """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("conductor_id", NpgsqlDbType.Integer).Value = conductorId;
        comando.Parameters.Add("sede_id", NpgsqlDbType.Smallint).Value = sedeId;
        comando.Parameters.Add("fecha", NpgsqlDbType.Date).Value = fecha;

        await using var lector = await comando.ExecuteReaderAsync();
        return await lector.ReadAsync() ? Leer(lector) : null;
    }

    public async Task<IReadOnlyList<Turno>> ListarDelDiaAsync(DateOnly fecha, short? sedeId = null)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"""
             SELECT {Columnas}
             FROM turno
             WHERE fecha = @fecha
               AND (@sede_id IS NULL OR sede_id = @sede_id)
             ORDER BY sede_id, fuera_de_hora, lugar NULLS LAST, id
             """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("fecha", NpgsqlDbType.Date).Value = fecha;
        comando.Parameters.Add("sede_id", NpgsqlDbType.Smallint).Value =
            (object?)sedeId ?? DBNull.Value;

        var turnos = new List<Turno>();
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
        {
            turnos.Add(Leer(lector));
        }

        return turnos;
    }

    public async Task<IReadOnlyList<Turno>> ListarEnColaAsync(short sedeId, DateOnly fecha)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"""
             SELECT {Columnas}
             FROM turno
             WHERE sede_id = @sede_id AND fecha = @fecha AND estado = 'EnCola'
             ORDER BY fuera_de_hora, lugar NULLS LAST, id
             """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("sede_id", NpgsqlDbType.Smallint).Value = sedeId;
        comando.Parameters.Add("fecha", NpgsqlDbType.Date).Value = fecha;

        var turnos = new List<Turno>();
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
        {
            turnos.Add(Leer(lector));
        }

        return turnos;
    }

    public async Task<short> SiguienteLugarAsync(short sedeId, DateOnly fecha)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            SELECT COALESCE(MAX(lugar), 0) + 1
            FROM turno
            WHERE sede_id = @sede_id AND fecha = @fecha
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("sede_id", NpgsqlDbType.Smallint).Value = sedeId;
        comando.Parameters.Add("fecha", NpgsqlDbType.Date).Value = fecha;

        var resultado = await comando.ExecuteScalarAsync();
        return resultado is short lugar ? lugar : Convert.ToInt16(resultado);
    }

    public async Task<int> ContarAusenciasAsync(int conductorId)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            SELECT count(*)::int
            FROM turno
            WHERE conductor_id = @conductor_id AND estado = 'Ausente'
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("conductor_id", NpgsqlDbType.Integer).Value = conductorId;

        var resultado = await comando.ExecuteScalarAsync();
        return resultado is int cantidad ? cantidad : 0;
    }

    public async Task<int> LimpiarFotosAnterioresAsync(DateOnly fechaCorte)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            UPDATE turno
            SET ruta_foto = NULL
            WHERE fecha < @fecha_corte AND ruta_foto IS NOT NULL
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("fecha_corte", NpgsqlDbType.Date).Value = fechaCorte;

        return await comando.ExecuteNonQueryAsync();
    }

    public async Task<long> RegistrarAsync(Turno turno)
    {
        ArgumentNullException.ThrowIfNull(turno);

        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            INSERT INTO turno
                (conductor_id, sede_id, fecha, fecha_hora_llegada, lugar,
                 fuera_de_hora, estado, ruta_foto, latitud, longitud)
            VALUES
                (@conductor_id, @sede_id, @fecha, @fecha_hora_llegada, @lugar,
                 @fuera_de_hora, @estado, @ruta_foto, @latitud, @longitud)
            RETURNING id
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        AgregarParametros(comando, turno);

        var resultado = await comando.ExecuteScalarAsync();
        return resultado is long id ? id : 0;
    }

    public async Task ActualizarAsync(Turno turno)
    {
        ArgumentNullException.ThrowIfNull(turno);

        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            UPDATE turno
            SET conductor_id = @conductor_id,
                sede_id = @sede_id,
                fecha = @fecha,
                fecha_hora_llegada = @fecha_hora_llegada,
                lugar = @lugar,
                fuera_de_hora = @fuera_de_hora,
                estado = @estado,
                ruta_foto = @ruta_foto,
                latitud = @latitud,
                longitud = @longitud
            WHERE id = @id
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        AgregarParametros(comando, turno);
        comando.Parameters.Add("id", NpgsqlDbType.Bigint).Value = turno.Id;

        await comando.ExecuteNonQueryAsync();
    }

    private static void AgregarParametros(NpgsqlCommand comando, Turno turno)
    {
        comando.Parameters.Add("conductor_id", NpgsqlDbType.Integer).Value = turno.ConductorId;
        comando.Parameters.Add("sede_id", NpgsqlDbType.Smallint).Value = turno.SedeId;
        comando.Parameters.Add("fecha", NpgsqlDbType.Date).Value = turno.Fecha;
        comando.Parameters.Add("fecha_hora_llegada", NpgsqlDbType.TimestampTz).Value =
            (object?)turno.FechaHoraLlegada ?? DBNull.Value;
        comando.Parameters.Add("lugar", NpgsqlDbType.Smallint).Value =
            (object?)turno.Lugar ?? DBNull.Value;
        comando.Parameters.Add("fuera_de_hora", NpgsqlDbType.Boolean).Value = turno.FueraDeHora;
        comando.Parameters.Add("estado", NpgsqlDbType.Varchar).Value = turno.Estado.ToString();
        comando.Parameters.Add("ruta_foto", NpgsqlDbType.Text).Value =
            (object?)turno.RutaFoto ?? DBNull.Value;
        comando.Parameters.Add("latitud", NpgsqlDbType.Numeric).Value =
            (object?)turno.Latitud ?? DBNull.Value;
        comando.Parameters.Add("longitud", NpgsqlDbType.Numeric).Value =
            (object?)turno.Longitud ?? DBNull.Value;
    }

    private static Turno Leer(NpgsqlDataReader lector) =>
        Turno.Reconstruir(new TurnoGuardado(
            lector.GetInt64(0),
            lector.IsDBNull(1) ? 0 : lector.GetInt32(1),
            lector.IsDBNull(2) ? (short)0 : lector.GetInt16(2),
            lector.IsDBNull(3) ? default : lector.GetFieldValue<DateOnly>(3),
            lector.IsDBNull(4) ? null : lector.GetFieldValue<DateTime>(4),
            lector.IsDBNull(5) ? null : lector.GetInt16(5),
            !lector.IsDBNull(6) && lector.GetBoolean(6),
            lector.IsDBNull(7)
                ? EstadoTurno.EnCola
                : Enum.Parse<EstadoTurno>(lector.GetString(7)),
            lector.IsDBNull(8) ? null : lector.GetString(8),
            lector.IsDBNull(9) ? null : lector.GetDecimal(9),
            lector.IsDBNull(10) ? null : lector.GetDecimal(10)));
}

public sealed class RepositorioAverias : IRepositorioAverias
{
    private const string Columnas = """
        id, unidad_salida_id, fecha_hora, descripcion, destino,
        conductor_averiado_id, vehiculo_averiado_id, usuario_id
        """;

    private readonly ContextoDeBaseDeDatos _contexto;

    public RepositorioAverias(ContextoDeBaseDeDatos contexto) =>
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));

    public async Task<Averia?> BuscarAsync(long id)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"SELECT {Columnas} FROM averia WHERE id = @id",
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("id", NpgsqlDbType.Bigint).Value = id;

        await using var lector = await comando.ExecuteReaderAsync();
        return await lector.ReadAsync() ? Leer(lector) : null;
    }

    public async Task<long> RegistrarAsync(Averia averia)
    {
        ArgumentNullException.ThrowIfNull(averia);

        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            INSERT INTO averia
                (unidad_salida_id, fecha_hora, descripcion, destino,
                 conductor_averiado_id, vehiculo_averiado_id, usuario_id)
            VALUES
                (@unidad_salida_id, @fecha_hora, @descripcion, @destino,
                 @conductor_averiado_id, @vehiculo_averiado_id, @usuario_id)
            RETURNING id
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        AgregarParametros(comando, averia);

        var resultado = await comando.ExecuteScalarAsync();
        return resultado is long id ? id : 0;
    }

    public async Task ActualizarAsync(Averia averia)
    {
        ArgumentNullException.ThrowIfNull(averia);

        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            UPDATE averia
            SET unidad_salida_id = @unidad_salida_id,
                fecha_hora = @fecha_hora,
                descripcion = @descripcion,
                destino = @destino,
                conductor_averiado_id = @conductor_averiado_id,
                vehiculo_averiado_id = @vehiculo_averiado_id,
                usuario_id = @usuario_id
            WHERE id = @id
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        AgregarParametros(comando, averia);
        comando.Parameters.Add("id", NpgsqlDbType.Bigint).Value = averia.Id;

        await comando.ExecuteNonQueryAsync();
    }

    public async Task<Averia?> BuscarActivaPorUnidadAsync(long unidadSalidaId)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"""
             SELECT {Columnas}
             FROM averia
             WHERE unidad_salida_id = @unidad_salida_id AND destino IS NULL
             ORDER BY id DESC
             LIMIT 1
             """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("unidad_salida_id", NpgsqlDbType.Bigint).Value = unidadSalidaId;

        await using var lector = await comando.ExecuteReaderAsync();
        return await lector.ReadAsync() ? Leer(lector) : null;
    }

    public async Task<IReadOnlyList<Averia>> ListarPorUnidadAsync(long unidadSalidaId)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"""
             SELECT {Columnas}
             FROM averia
             WHERE unidad_salida_id = @unidad_salida_id
             ORDER BY fecha_hora, id
             """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("unidad_salida_id", NpgsqlDbType.Bigint).Value = unidadSalidaId;

        var averias = new List<Averia>();
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
        {
            averias.Add(Leer(lector));
        }

        return averias;
    }

    private static void AgregarParametros(NpgsqlCommand comando, Averia averia)
    {
        comando.Parameters.Add("unidad_salida_id", NpgsqlDbType.Bigint).Value = averia.UnidadSalidaId;
        comando.Parameters.Add("fecha_hora", NpgsqlDbType.TimestampTz).Value = averia.FechaHora;
        comando.Parameters.Add("descripcion", NpgsqlDbType.Text).Value = averia.Descripcion;
        comando.Parameters.Add("destino", NpgsqlDbType.Varchar).Value =
            averia.Destino is null ? DBNull.Value : averia.Destino.Value.ToString();
        comando.Parameters.Add("conductor_averiado_id", NpgsqlDbType.Integer).Value =
            (object?)averia.ConductorAveriadoId ?? DBNull.Value;
        comando.Parameters.Add("vehiculo_averiado_id", NpgsqlDbType.Integer).Value =
            (object?)averia.VehiculoAveriadoId ?? DBNull.Value;
        comando.Parameters.Add("usuario_id", NpgsqlDbType.Integer).Value = averia.UsuarioId;
    }

    private static Averia Leer(NpgsqlDataReader lector) =>
        Averia.Reconstruir(new AveriaGuardada(
            lector.GetInt64(0),
            lector.IsDBNull(1) ? 0 : lector.GetInt64(1),
            lector.IsDBNull(2) ? default : lector.GetFieldValue<DateTime>(2),
            lector.IsDBNull(3) ? string.Empty : lector.GetString(3),
            lector.IsDBNull(4) ? null : Enum.Parse<DestinoDeLosPasajeros>(lector.GetString(4)),
            lector.IsDBNull(5) ? null : lector.GetInt32(5),
            lector.IsDBNull(6) ? null : lector.GetInt32(6),
            lector.IsDBNull(7) ? 0 : lector.GetInt32(7)));
}

public sealed class RepositorioLiquidaciones : IRepositorioLiquidaciones
{
    private const string Columnas = """
        id, unidad_salida_id, conductor_id, fecha_hora,
        cobrado_efectivo, cobrado_yape, cobrado_plin, cantidad_pasajeros,
        comision_por_pasajero, entregado_efectivo, entregado_yape,
        entregado_plin, usuario_id
        """;

    private readonly ContextoDeBaseDeDatos _contexto;

    public RepositorioLiquidaciones(ContextoDeBaseDeDatos contexto) =>
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));

    public async Task<Liquidacion?> BuscarPorUnidadAsync(long unidadSalidaId)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"SELECT {Columnas} FROM liquidacion WHERE unidad_salida_id = @unidad_id",
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("unidad_id", NpgsqlDbType.Bigint).Value = unidadSalidaId;

        await using var lector = await comando.ExecuteReaderAsync();
        return await lector.ReadAsync() ? Leer(lector) : null;
    }

    public async Task<long> RegistrarAsync(Liquidacion liquidacion)
    {
        ArgumentNullException.ThrowIfNull(liquidacion);

        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            INSERT INTO liquidacion
                (unidad_salida_id, conductor_id, fecha_hora,
                 cobrado_efectivo, cobrado_yape, cobrado_plin, cantidad_pasajeros,
                 comision_por_pasajero, entregado_efectivo, entregado_yape,
                 entregado_plin, usuario_id)
            VALUES
                (@unidad_salida_id, @conductor_id, @fecha_hora,
                 @cobrado_efectivo, @cobrado_yape, @cobrado_plin, @cantidad_pasajeros,
                 @comision_por_pasajero, @entregado_efectivo, @entregado_yape,
                 @entregado_plin, @usuario_id)
            RETURNING id
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("unidad_salida_id", NpgsqlDbType.Bigint).Value = liquidacion.UnidadSalidaId;
        comando.Parameters.Add("conductor_id", NpgsqlDbType.Integer).Value = liquidacion.ConductorId;
        comando.Parameters.Add("fecha_hora", NpgsqlDbType.TimestampTz).Value = liquidacion.FechaHora;
        comando.Parameters.Add("cobrado_efectivo", NpgsqlDbType.Numeric).Value = liquidacion.CobradoEfectivo;
        comando.Parameters.Add("cobrado_yape", NpgsqlDbType.Numeric).Value = liquidacion.CobradoYape;
        comando.Parameters.Add("cobrado_plin", NpgsqlDbType.Numeric).Value = liquidacion.CobradoPlin;
        comando.Parameters.Add("cantidad_pasajeros", NpgsqlDbType.Smallint).Value =
            (short)liquidacion.CantidadPasajeros;
        comando.Parameters.Add("comision_por_pasajero", NpgsqlDbType.Numeric).Value =
            liquidacion.ComisionPorPasajero;
        comando.Parameters.Add("entregado_efectivo", NpgsqlDbType.Numeric).Value =
            liquidacion.EntregadoEfectivo;
        comando.Parameters.Add("entregado_yape", NpgsqlDbType.Numeric).Value = liquidacion.EntregadoYape;
        comando.Parameters.Add("entregado_plin", NpgsqlDbType.Numeric).Value = liquidacion.EntregadoPlin;
        comando.Parameters.Add("usuario_id", NpgsqlDbType.Integer).Value = liquidacion.UsuarioId;

        var resultado = await comando.ExecuteScalarAsync();
        return resultado is long id ? id : 0;
    }

    public async Task<IReadOnlyList<Liquidacion>> ListarPorConductorAsync(
        int conductorId,
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"""
             SELECT {Columnas}
             FROM liquidacion
             WHERE conductor_id = @conductor_id
               AND fecha_hora >= @desde AND fecha_hora < @hasta
             ORDER BY fecha_hora DESC, id DESC
             """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("conductor_id", NpgsqlDbType.Integer).Value = conductorId;
        comando.Parameters.Add("desde", NpgsqlDbType.TimestampTz).Value = desdeUtc;
        comando.Parameters.Add("hasta", NpgsqlDbType.TimestampTz).Value = hastaUtcExclusivo;

        var liquidaciones = new List<Liquidacion>();
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
        {
            liquidaciones.Add(Leer(lector));
        }

        return liquidaciones;
    }

    public async Task<IReadOnlyList<UnidadPorLiquidar>> ListarUnidadesPorLiquidarAsync()
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            SELECT u.id, u.numero, u.sentido, u.fecha_hora_salida,
                   u.fecha_hora_salida_real, c.id, c.nombre_completo,
                   v.placa, COALESCE(u.pasajeros_al_salir, 0)
            FROM unidad_salida u
            INNER JOIN conductor c ON c.id = u.conductor_id
            LEFT JOIN vehiculo v ON v.id = u.vehiculo_id
            WHERE u.fecha_hora_salida_real IS NOT NULL
              AND NOT EXISTS (
                  SELECT 1 FROM liquidacion l WHERE l.unidad_salida_id = u.id)
            ORDER BY u.fecha_hora_salida_real DESC, u.id DESC
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };

        var unidades = new List<UnidadPorLiquidar>();
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
        {
            unidades.Add(new UnidadPorLiquidar(
                lector.GetInt64(0),
                lector.GetInt16(1),
                lector.IsDBNull(2) ? null : Enum.Parse<Sentido>(lector.GetString(2)),
                lector.GetFieldValue<DateTime>(3),
                lector.IsDBNull(4) ? null : lector.GetFieldValue<DateTime>(4),
                lector.GetInt32(5),
                lector.GetString(6),
                lector.IsDBNull(7) ? null : lector.GetString(7),
                lector.GetInt32(8)));
        }

        return unidades;
    }

    public async Task<CobradoDeLaUnidad> ObtenerCobradoDeLaUnidadAsync(long unidadSalidaId)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            SELECT
                COALESCE(SUM(CASE WHEN p.medio_pago = 'Efectivo' THEN p.monto END), 0),
                COALESCE(SUM(CASE WHEN p.medio_pago = 'Yape' THEN p.monto END), 0),
                COALESCE(SUM(CASE WHEN p.medio_pago = 'Plin' THEN p.monto END), 0),
                COALESCE((SELECT pasajeros_al_salir FROM unidad_salida WHERE id = @unidad_id), 0)
            FROM pago p
            LEFT JOIN pasaje pa ON pa.id = p.pasaje_id
            CROSS JOIN unidad_salida u
            WHERE u.id = @unidad_id
              AND p.tipo <> 'Devolucion'
              AND (
                  (p.pasaje_id IS NOT NULL
                   AND pa.unidad_salida_id = u.id
                   AND pa.estado NOT IN ('Anulado', 'NoSePresento'))
                  OR (p.grupo_id IS NOT NULL AND u.grupo_id IS NOT NULL
                      AND p.grupo_id = u.grupo_id)
              )
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("unidad_id", NpgsqlDbType.Bigint).Value = unidadSalidaId;

        await using var lector = await comando.ExecuteReaderAsync();
        if (!await lector.ReadAsync())
        {
            return new CobradoDeLaUnidad(0, 0, 0, 0);
        }

        return new CobradoDeLaUnidad(
            lector.GetDecimal(0),
            lector.GetDecimal(1),
            lector.GetDecimal(2),
            lector.GetInt32(3));
    }

    private static Liquidacion Leer(NpgsqlDataReader lector) =>
        Liquidacion.Reconstruir(new LiquidacionGuardada(
            lector.GetInt64(0),
            lector.GetInt64(1),
            lector.GetInt32(2),
            lector.GetFieldValue<DateTime>(3),
            lector.GetDecimal(4),
            lector.GetDecimal(5),
            lector.GetDecimal(6),
            lector.GetInt16(7),
            lector.GetDecimal(8),
            lector.GetDecimal(9),
            lector.GetDecimal(10),
            lector.GetDecimal(11),
            lector.GetInt32(12)));
}

public sealed class RepositorioMovimientos : IRepositorioMovimientos
{
    private const string Columnas = """
        id, ambito, tipo, concepto, importe, fecha, medio, origen,
        conductor_id, vehiculo_id, usuario_id
        """;

    private const string Condicion =
        """
        WHERE fecha >= @desde AND fecha <= @hasta
          AND (@ambito IS NULL OR ambito = @ambito)
          AND (@tipo IS NULL OR tipo = @tipo)
        """;

    private readonly ContextoDeBaseDeDatos _contexto;

    public RepositorioMovimientos(ContextoDeBaseDeDatos contexto) =>
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));

    public async Task<long> RegistrarAsync(MovimientoDeDinero movimiento)
    {
        ArgumentNullException.ThrowIfNull(movimiento);

        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            INSERT INTO movimiento
                (ambito, tipo, concepto, importe, fecha, medio, origen,
                 conductor_id, vehiculo_id, usuario_id)
            VALUES
                (@ambito, @tipo, @concepto, @importe, @fecha, @medio, @origen,
                 @conductor_id, @vehiculo_id, @usuario_id)
            RETURNING id
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("ambito", NpgsqlDbType.Varchar).Value = movimiento.Ambito.ToString();
        comando.Parameters.Add("tipo", NpgsqlDbType.Varchar).Value = movimiento.Tipo.ToString();
        comando.Parameters.Add("concepto", NpgsqlDbType.Varchar).Value = movimiento.Concepto;
        comando.Parameters.Add("importe", NpgsqlDbType.Numeric).Value = movimiento.Importe;
        comando.Parameters.Add("fecha", NpgsqlDbType.Date).Value = movimiento.Fecha;
        comando.Parameters.Add("medio", NpgsqlDbType.Varchar).Value = movimiento.Medio.ToString();
        comando.Parameters.Add("origen", NpgsqlDbType.Varchar).Value = movimiento.Origen.ToString();
        comando.Parameters.Add("conductor_id", NpgsqlDbType.Integer).Value =
            (object?)movimiento.ConductorId ?? DBNull.Value;
        comando.Parameters.Add("vehiculo_id", NpgsqlDbType.Integer).Value =
            (object?)movimiento.VehiculoId ?? DBNull.Value;
        comando.Parameters.Add("usuario_id", NpgsqlDbType.Integer).Value = movimiento.UsuarioId;

        var resultado = await comando.ExecuteScalarAsync();
        return resultado is long id ? id : 0;
    }

    public async Task<IReadOnlyList<MovimientoDeDinero>> ListarAsync(FiltroDeMovimientos filtro)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"""
             SELECT {Columnas}
             FROM movimiento
             {Condicion}
             ORDER BY fecha DESC, id DESC
             LIMIT 50 OFFSET @offset
             """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        AgregarFiltro(comando, filtro);

        var movimientos = new List<MovimientoDeDinero>();
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
        {
            movimientos.Add(Leer(lector));
        }

        return movimientos;
    }

    public async Task<int> ContarAsync(FiltroDeMovimientos filtro)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"SELECT count(*)::int FROM movimiento {Condicion}",
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        AgregarFiltro(comando, filtro);

        var resultado = await comando.ExecuteScalarAsync();
        return resultado is int total ? total : 0;
    }

    public async Task<DineroDelMes> ObtenerDineroDelMesAsync(
        DateOnly mes,
        decimal mensualidadDeCochera)
    {
        var inicio = new DateOnly(mes.Year, mes.Month, 1);
        var fin = inicio.AddMonths(1);
        var conexion = await _contexto.ObtenerConexionAsync();

        var ambitos = new Dictionary<(AmbitoDelMovimiento, TipoDeMovimientoDeDinero), decimal>();
        await using (var comando = new NpgsqlCommand(
            """
            SELECT ambito, tipo, COALESCE(SUM(importe), 0)
            FROM movimiento
            WHERE fecha >= @inicio AND fecha < @fin
            GROUP BY ambito, tipo
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        })
        {
            comando.Parameters.Add("inicio", NpgsqlDbType.Date).Value = inicio;
            comando.Parameters.Add("fin", NpgsqlDbType.Date).Value = fin;
            await using var lector = await comando.ExecuteReaderAsync();
            while (await lector.ReadAsync())
            {
                if (lector.IsDBNull(0) || lector.IsDBNull(1))
                {
                    continue;
                }

                ambitos[(
                    Enum.Parse<AmbitoDelMovimiento>(lector.GetString(0)),
                    Enum.Parse<TipoDeMovimientoDeDinero>(lector.GetString(1)))] = lector.GetDecimal(2);
            }
        }

        decimal LeerEscalar(
            string sql,
            Action<NpgsqlCommand>? parametros = null,
            string? texto = null)
        {
            using var comando = new NpgsqlCommand(sql, conexion)
            {
                Transaction = _contexto.TransaccionActual
            };
            parametros?.Invoke(comando);
            if (texto is not null)
            {
                comando.Parameters.Add("texto", NpgsqlDbType.Text).Value = texto;
            }

            var valor = comando.ExecuteScalar();
            return valor is decimal numero ? numero : 0;
        }

        decimal EscalarDelMes(string condicion) =>
            LeerEscalar(
                $"""
                 SELECT COALESCE(SUM(importe), 0)
                 FROM movimiento
                 WHERE origen = 'Automatico' AND fecha >= @inicio AND fecha < @fin
                   AND {condicion}
                 """,
                comando =>
                {
                    comando.Parameters.Add("inicio", NpgsqlDbType.Date).Value = inicio;
                    comando.Parameters.Add("fin", NpgsqlDbType.Date).Value = fin;
                });

        // Reingresos y multas: movimientos automáticos cuyo concepto empieza con esa palabra.
        var reingresos = LeerEscalar(
            """
            SELECT COALESCE(SUM(importe), 0)
            FROM movimiento
            WHERE origen = 'Automatico' AND fecha >= @inicio AND fecha < @fin
              AND concepto ILIKE 'Reingreso%'
            """,
            comando =>
            {
                comando.Parameters.Add("inicio", NpgsqlDbType.Date).Value = inicio;
                comando.Parameters.Add("fin", NpgsqlDbType.Date).Value = fin;
            });

        var multas = LeerEscalar(
            """
            SELECT COALESCE(SUM(importe), 0)
            FROM movimiento
            WHERE origen = 'Automatico' AND fecha >= @inicio AND fecha < @fin
              AND concepto ILIKE 'Multa%'
            """,
            comando =>
            {
                comando.Parameters.Add("inicio", NpgsqlDbType.Date).Value = inicio;
                comando.Parameters.Add("fin", NpgsqlDbType.Date).Value = fin;
            });

        var comisiones = EscalarDelMes("concepto ILIKE 'Comisión%'");

        var cocheraCobrada = LeerEscalar(
            "SELECT COALESCE(SUM(importe), 0) FROM pago_cochera WHERE mes = @mes",
            comando => comando.Parameters.Add("mes", NpgsqlDbType.Date).Value = inicio);

        var cocheraPendienteCantidad = LeerEscalar(
            """
            SELECT count(*)::int
            FROM vehiculo v
            WHERE v.estado = 'Activo'
              AND v.titular = 'Propio'
              AND NOT (
                  EXISTS (
                      SELECT 1 FROM conductor c
                      WHERE c.vehiculo_id = v.id AND c.estado = 'Retirado')
                  AND NOT EXISTS (
                      SELECT 1 FROM conductor c
                      WHERE c.vehiculo_id = v.id AND c.estado <> 'Retirado'))
              AND NOT EXISTS (
                  SELECT 1 FROM pago_cochera p
                  WHERE p.vehiculo_id = v.id AND p.mes = @mes)
            """,
            comando => comando.Parameters.Add("mes", NpgsqlDbType.Date).Value = inicio);

        var comisionesPorVehiculo = new List<ComisionPorVehiculoDelMes>();
        await using (var comando = new NpgsqlCommand(
            """
            SELECT m.vehiculo_id, v.placa, COALESCE(SUM(m.importe), 0)
            FROM movimiento m
            INNER JOIN vehiculo v ON v.id = m.vehiculo_id
            WHERE m.origen = 'Automatico' AND m.fecha >= @inicio AND m.fecha < @fin
              AND m.concepto ILIKE 'Comisión%'
            GROUP BY m.vehiculo_id, v.placa
            ORDER BY v.placa
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        })
        {
            comando.Parameters.Add("inicio", NpgsqlDbType.Date).Value = inicio;
            comando.Parameters.Add("fin", NpgsqlDbType.Date).Value = fin;
            await using var lector = await comando.ExecuteReaderAsync();
            while (await lector.ReadAsync())
            {
                comisionesPorVehiculo.Add(new ComisionPorVehiculoDelMes(
                    lector.GetInt32(0),
                    lector.IsDBNull(1) ? string.Empty : lector.GetString(1),
                    lector.GetDecimal(2)));
            }
        }

        var porMedio = new Dictionary<(MedioPago, TipoDeMovimientoDeDinero), decimal>();
        await using (var comando = new NpgsqlCommand(
            """
            SELECT medio, tipo, COALESCE(SUM(importe), 0)
            FROM movimiento
            WHERE fecha >= @inicio AND fecha < @fin
            GROUP BY medio, tipo
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        })
        {
            comando.Parameters.Add("inicio", NpgsqlDbType.Date).Value = inicio;
            comando.Parameters.Add("fin", NpgsqlDbType.Date).Value = fin;
            await using var lector = await comando.ExecuteReaderAsync();
            while (await lector.ReadAsync())
            {
                if (lector.IsDBNull(0) || lector.IsDBNull(1))
                {
                    continue;
                }

                porMedio[(
                    Enum.Parse<MedioPago>(lector.GetString(0)),
                    Enum.Parse<TipoDeMovimientoDeDinero>(lector.GetString(1)))] = lector.GetDecimal(2);
            }
        }

        return new DineroDelMes(
            inicio,
            Enum.GetValues<AmbitoDelMovimiento>()
                .Select(ambito => new ResumenPorAmbitoDelMes(
                    ambito,
                    ambitos.GetValueOrDefault((ambito, TipoDeMovimientoDeDinero.Ingreso)),
                    ambitos.GetValueOrDefault((ambito, TipoDeMovimientoDeDinero.Egreso))))
                .ToList(),
            cocheraCobrada,
            cocheraPendienteCantidad * mensualidadDeCochera,
            reingresos,
            multas,
            comisiones,
            comisionesPorVehiculo,
            Enum.GetValues<MedioPago>()
                .Where(medio => medio is MedioPago.Efectivo or MedioPago.Yape or MedioPago.Plin)
                .Select(medio => new ResumenPorMedioDelMes(
                    medio,
                    porMedio.GetValueOrDefault((medio, TipoDeMovimientoDeDinero.Ingreso)),
                    porMedio.GetValueOrDefault((medio, TipoDeMovimientoDeDinero.Egreso))))
                .ToList());
    }

    private static void AgregarFiltro(NpgsqlCommand comando, FiltroDeMovimientos filtro)
    {
        comando.Parameters.Add("desde", NpgsqlDbType.Date).Value = filtro.Desde;
        comando.Parameters.Add("hasta", NpgsqlDbType.Date).Value = filtro.Hasta;
        comando.Parameters.Add("ambito", NpgsqlDbType.Varchar).Value =
            filtro.Ambito is null ? DBNull.Value : filtro.Ambito.Value.ToString();
        comando.Parameters.Add("tipo", NpgsqlDbType.Varchar).Value =
            filtro.Tipo is null ? DBNull.Value : filtro.Tipo.Value.ToString();
        comando.Parameters.Add("offset", NpgsqlDbType.Integer).Value =
            (Math.Max(1, filtro.Pagina) - 1) * 50;
    }

    private static MovimientoDeDinero Leer(NpgsqlDataReader lector) =>
        MovimientoDeDinero.Reconstruir(new MovimientoDeDineroGuardado(
            lector.GetInt64(0),
            Enum.Parse<AmbitoDelMovimiento>(lector.GetString(1)),
            Enum.Parse<TipoDeMovimientoDeDinero>(lector.GetString(2)),
            lector.GetString(3),
            lector.GetDecimal(4),
            lector.GetFieldValue<DateOnly>(5),
            Enum.Parse<MedioPago>(lector.GetString(6)),
            Enum.Parse<OrigenDelMovimiento>(lector.GetString(7)),
            lector.IsDBNull(8) ? null : lector.GetInt32(8),
            lector.IsDBNull(9) ? null : lector.GetInt32(9),
            lector.GetInt32(10)));
}

public sealed class RepositorioCochera : IRepositorioCochera
{
    private const string Columnas = "id, vehiculo_id, mes, importe, fecha_hora, medio, usuario_id";

    private readonly ContextoDeBaseDeDatos _contexto;

    public RepositorioCochera(ContextoDeBaseDeDatos contexto) =>
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));

    public async Task<IReadOnlyList<PagoDeCochera>> ListarDelMesAsync(DateOnly mes)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"""
             SELECT {Columnas}
             FROM pago_cochera
             WHERE mes = @mes
             ORDER BY vehiculo_id
             """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("mes", NpgsqlDbType.Date).Value = PagoDeCochera.MesDe(mes);

        var pagos = new List<PagoDeCochera>();
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
        {
            pagos.Add(Leer(lector));
        }

        return pagos;
    }

    public async Task<PagoDeCochera?> BuscarAsync(int vehiculoId, DateOnly mes)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"""
             SELECT {Columnas}
             FROM pago_cochera
             WHERE vehiculo_id = @vehiculo_id AND mes = @mes
             """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("vehiculo_id", NpgsqlDbType.Integer).Value = vehiculoId;
        comando.Parameters.Add("mes", NpgsqlDbType.Date).Value = PagoDeCochera.MesDe(mes);

        await using var lector = await comando.ExecuteReaderAsync();
        return await lector.ReadAsync() ? Leer(lector) : null;
    }

    public async Task<DateOnly?> BuscarMesImpagoAsync(int vehiculoId, DateOnly hastaMes)
    {
        var mes = PagoDeCochera.MesDe(hastaMes);
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            SELECT NOT EXISTS (
                SELECT 1 FROM pago_cochera
                WHERE vehiculo_id = @vehiculo_id AND mes = @mes)
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("vehiculo_id", NpgsqlDbType.Integer).Value = vehiculoId;
        comando.Parameters.Add("mes", NpgsqlDbType.Date).Value = mes;

        return await comando.ExecuteScalarAsync() is true ? mes : null;
    }

    public async Task<long> RegistrarAsync(PagoDeCochera pago)
    {
        ArgumentNullException.ThrowIfNull(pago);

        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            INSERT INTO pago_cochera
                (vehiculo_id, mes, importe, fecha_hora, medio, usuario_id)
            VALUES
                (@vehiculo_id, @mes, @importe, @fecha_hora, @medio, @usuario_id)
            RETURNING id
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("vehiculo_id", NpgsqlDbType.Integer).Value = pago.VehiculoId;
        comando.Parameters.Add("mes", NpgsqlDbType.Date).Value = pago.Mes;
        comando.Parameters.Add("importe", NpgsqlDbType.Numeric).Value = pago.Importe;
        comando.Parameters.Add("fecha_hora", NpgsqlDbType.TimestampTz).Value = pago.FechaHora;
        comando.Parameters.Add("medio", NpgsqlDbType.Varchar).Value = pago.Medio.ToString();
        comando.Parameters.Add("usuario_id", NpgsqlDbType.Integer).Value = pago.UsuarioId;

        var resultado = await comando.ExecuteScalarAsync();
        return resultado is long id ? id : 0;
    }

    private static PagoDeCochera Leer(NpgsqlDataReader lector) =>
        PagoDeCochera.Reconstruir(new PagoDeCocheraGuardado(
            lector.GetInt64(0),
            lector.GetInt32(1),
            lector.GetFieldValue<DateOnly>(2),
            lector.GetDecimal(3),
            lector.GetFieldValue<DateTime>(4),
            Enum.Parse<MedioPago>(lector.GetString(5)),
            lector.GetInt32(6)));
}

public sealed class RepositorioSanciones : IRepositorioSanciones
{
    private const string Columnas = """
        id, conductor_id, tipo, motivo, fecha, importe, dias,
        multa_pagada, turno_id, usuario_id
        """;

    private readonly ContextoDeBaseDeDatos _contexto;

    public RepositorioSanciones(ContextoDeBaseDeDatos contexto) =>
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));

    public async Task<IReadOnlyList<Sancion>> ListarPorConductorAsync(int conductorId, int pagina)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"""
             SELECT {Columnas}
             FROM sancion
             WHERE conductor_id = @conductor_id
             ORDER BY fecha DESC, id DESC
             LIMIT 50 OFFSET @offset
             """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("conductor_id", NpgsqlDbType.Integer).Value = conductorId;
        comando.Parameters.Add("offset", NpgsqlDbType.Integer).Value =
            (Math.Max(1, pagina) - 1) * 50;

        var sanciones = new List<Sancion>();
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
        {
            sanciones.Add(Leer(lector));
        }

        return sanciones;
    }

    public async Task<int> ContarPorConductorAsync(int conductorId)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            "SELECT count(*)::int FROM sancion WHERE conductor_id = @conductor_id",
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("conductor_id", NpgsqlDbType.Integer).Value = conductorId;

        var resultado = await comando.ExecuteScalarAsync();
        return resultado is int total ? total : 0;
    }

    public async Task<Sancion?> BuscarAsync(long id)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            $"SELECT {Columnas} FROM sancion WHERE id = @id",
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("id", NpgsqlDbType.Bigint).Value = id;

        await using var lector = await comando.ExecuteReaderAsync();
        return await lector.ReadAsync() ? Leer(lector) : null;
    }

    public async Task<long> RegistrarAsync(Sancion sancion)
    {
        ArgumentNullException.ThrowIfNull(sancion);

        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            INSERT INTO sancion
                (conductor_id, tipo, motivo, fecha, importe, dias,
                 multa_pagada, turno_id, usuario_id)
            VALUES
                (@conductor_id, @tipo, @motivo, @fecha, @importe, @dias,
                 @multa_pagada, @turno_id, @usuario_id)
            RETURNING id
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        AgregarParametros(comando, sancion);

        var resultado = await comando.ExecuteScalarAsync();
        return resultado is long id ? id : 0;
    }

    public async Task ActualizarAsync(Sancion sancion)
    {
        ArgumentNullException.ThrowIfNull(sancion);

        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            UPDATE sancion
            SET conductor_id = @conductor_id,
                tipo = @tipo,
                motivo = @motivo,
                fecha = @fecha,
                importe = @importe,
                dias = @dias,
                multa_pagada = @multa_pagada,
                turno_id = @turno_id,
                usuario_id = @usuario_id
            WHERE id = @id
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        AgregarParametros(comando, sancion);
        comando.Parameters.Add("id", NpgsqlDbType.Bigint).Value = sancion.Id;

        await comando.ExecuteNonQueryAsync();
    }

    private static void AgregarParametros(NpgsqlCommand comando, Sancion sancion)
    {
        comando.Parameters.Add("conductor_id", NpgsqlDbType.Integer).Value = sancion.ConductorId;
        comando.Parameters.Add("tipo", NpgsqlDbType.Varchar).Value = sancion.Tipo.ToString();
        comando.Parameters.Add("motivo", NpgsqlDbType.Text).Value = sancion.Motivo;
        comando.Parameters.Add("fecha", NpgsqlDbType.Date).Value = sancion.Fecha;
        comando.Parameters.Add("importe", NpgsqlDbType.Numeric).Value =
            (object?)sancion.Importe ?? DBNull.Value;
        comando.Parameters.Add("dias", NpgsqlDbType.Smallint).Value =
            (object?)sancion.Dias ?? DBNull.Value;
        comando.Parameters.Add("multa_pagada", NpgsqlDbType.Boolean).Value = sancion.MultaPagada;
        comando.Parameters.Add("turno_id", NpgsqlDbType.Bigint).Value =
            (object?)sancion.TurnoId ?? DBNull.Value;
        comando.Parameters.Add("usuario_id", NpgsqlDbType.Integer).Value = sancion.UsuarioId;
    }

    private static Sancion Leer(NpgsqlDataReader lector) =>
        Sancion.Reconstruir(new SancionGuardada(
            lector.GetInt64(0),
            lector.IsDBNull(1) ? 0 : lector.GetInt32(1),
            lector.IsDBNull(2)
                ? TipoDeSancion.Amonestacion
                : Enum.Parse<TipoDeSancion>(lector.GetString(2)),
            lector.IsDBNull(3) ? string.Empty : lector.GetString(3),
            lector.IsDBNull(4) ? default : lector.GetFieldValue<DateOnly>(4),
            lector.IsDBNull(5) ? null : lector.GetDecimal(5),
            lector.IsDBNull(6) ? null : lector.GetInt16(6),
            !lector.IsDBNull(7) && lector.GetBoolean(7),
            lector.IsDBNull(8) ? null : lector.GetInt64(8),
            lector.IsDBNull(9) ? 0 : lector.GetInt32(9)));
}

public sealed class RepositorioAvisos : IRepositorioAvisos
{
    private readonly ContextoDeBaseDeDatos _contexto;

    public RepositorioAvisos(ContextoDeBaseDeDatos contexto) =>
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));

    public async Task<long> RegistrarAsync(Aviso aviso)
    {
        ArgumentNullException.ThrowIfNull(aviso);

        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            INSERT INTO aviso
                (tipo, fecha_hora, texto, unidad_salida_id, conductor_id)
            VALUES
                (@tipo, @fecha_hora, @texto, @unidad_salida_id, @conductor_id)
            RETURNING id
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("tipo", NpgsqlDbType.Varchar).Value = aviso.Tipo.ToString();
        comando.Parameters.Add("fecha_hora", NpgsqlDbType.TimestampTz).Value = aviso.FechaHora;
        comando.Parameters.Add("texto", NpgsqlDbType.Text).Value = aviso.Texto;
        comando.Parameters.Add("unidad_salida_id", NpgsqlDbType.Bigint).Value =
            (object?)aviso.UnidadSalidaId ?? DBNull.Value;
        comando.Parameters.Add("conductor_id", NpgsqlDbType.Integer).Value =
            (object?)aviso.ConductorId ?? DBNull.Value;

        var resultado = await comando.ExecuteScalarAsync();
        return resultado is long id ? id : 0;
    }

    public async Task<bool> ExisteAsync(
        TipoDeAviso tipo,
        int? conductorId,
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            SELECT EXISTS (
                SELECT 1 FROM aviso
                WHERE tipo = @tipo
                  AND (@conductor_id IS NULL OR conductor_id = @conductor_id)
                  AND fecha_hora >= @desde AND fecha_hora < @hasta)
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("tipo", NpgsqlDbType.Varchar).Value = tipo.ToString();
        comando.Parameters.Add("conductor_id", NpgsqlDbType.Integer).Value =
            (object?)conductorId ?? DBNull.Value;
        comando.Parameters.Add("desde", NpgsqlDbType.TimestampTz).Value = desdeUtc;
        comando.Parameters.Add("hasta", NpgsqlDbType.TimestampTz).Value = hastaUtcExclusivo;

        return await comando.ExecuteScalarAsync() is true;
    }
}

public sealed class RepositorioDispositivos : IRepositorioDispositivos
{
    private readonly ContextoDeBaseDeDatos _contexto;

    public RepositorioDispositivos(ContextoDeBaseDeDatos contexto) =>
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));

    public async Task RegistrarAsync(int usuarioId, string token, DateTime fechaHora)
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            """
            INSERT INTO dispositivo (usuario_id, token, fecha_hora)
            VALUES (@usuario_id, @token, @fecha_hora)
            ON CONFLICT (token) DO UPDATE
            SET usuario_id = EXCLUDED.usuario_id,
                fecha_hora = EXCLUDED.fecha_hora
            """,
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };
        comando.Parameters.Add("usuario_id", NpgsqlDbType.Integer).Value = usuarioId;
        comando.Parameters.Add("token", NpgsqlDbType.Text).Value = token;
        comando.Parameters.Add("fecha_hora", NpgsqlDbType.TimestampTz).Value = fechaHora;

        await comando.ExecuteNonQueryAsync();
    }

    public async Task<IReadOnlyList<string>> ListarTokensAsync()
    {
        var conexion = await _contexto.ObtenerConexionAsync();
        await using var comando = new NpgsqlCommand(
            "SELECT token FROM dispositivo WHERE token IS NOT NULL AND token <> ''",
            conexion)
        {
            Transaction = _contexto.TransaccionActual
        };

        var tokens = new List<string>();
        await using var lector = await comando.ExecuteReaderAsync();
        while (await lector.ReadAsync())
        {
            tokens.Add(lector.GetString(0));
        }

        return tokens;
    }
}
