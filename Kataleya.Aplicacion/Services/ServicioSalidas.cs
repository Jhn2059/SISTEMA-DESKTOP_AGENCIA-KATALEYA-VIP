using System.Globalization;
using System.Text.Json;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Aplicacion.Time;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

/// <summary>
/// CDU-27, CDU-28 y CDU-29 (puntos 62 y 63): las salidas del día, el conductor de cada unidad, la
/// autorización, y la salida y la llegada con foto.
/// </summary>
public sealed class ServicioSalidas
{
    private const string OperacionAsignar = "Asignar conductor";
    private const string OperacionAutorizar = "Autorizar salida";
    private const string OperacionSalida = "Reportar salida";
    private const string OperacionLlegada = "Reportar llegada";

    private static readonly TimeSpan VigenciaDelEnlace = TimeSpan.FromMinutes(10);

    private readonly IRepositorioUnidadesSalida _unidades;
    private readonly IRepositorioConductores _conductores;
    private readonly IRepositorioVehiculos _vehiculos;
    private readonly IRepositorioAverias _averias;
    private readonly IRepositorioParametros _parametros;
    private readonly IRepositorioUsuarios _usuarios;
    private readonly ServicioParametros _servicioParametros;
    private readonly LectorDePasajeros _lector;
    private readonly ColaDeTurnos _cola;
    private readonly IAlmacenDeFotos _fotos;
    private readonly ServicioAvisos _avisos;
    private readonly ServicioBitacora _bitacora;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IReloj _reloj;
    private readonly ContextoDeOperacion _contexto;

    public ServicioSalidas(
        IRepositorioUnidadesSalida unidades,
        IRepositorioConductores conductores,
        IRepositorioVehiculos vehiculos,
        IRepositorioAverias averias,
        IRepositorioParametros parametros,
        IRepositorioUsuarios usuarios,
        ServicioParametros servicioParametros,
        LectorDePasajeros lector,
        ColaDeTurnos cola,
        IAlmacenDeFotos fotos,
        ServicioAvisos avisos,
        ServicioBitacora bitacora,
        IUnidadDeTrabajo unidadDeTrabajo,
        IReloj reloj,
        ContextoDeOperacion contexto)
    {
        _unidades = unidades ?? throw new ArgumentNullException(nameof(unidades));
        _conductores = conductores ?? throw new ArgumentNullException(nameof(conductores));
        _vehiculos = vehiculos ?? throw new ArgumentNullException(nameof(vehiculos));
        _averias = averias ?? throw new ArgumentNullException(nameof(averias));
        _parametros = parametros ?? throw new ArgumentNullException(nameof(parametros));
        _usuarios = usuarios ?? throw new ArgumentNullException(nameof(usuarios));
        _servicioParametros = servicioParametros ?? throw new ArgumentNullException(nameof(servicioParametros));
        _lector = lector ?? throw new ArgumentNullException(nameof(lector));
        _cola = cola ?? throw new ArgumentNullException(nameof(cola));
        _fotos = fotos ?? throw new ArgumentNullException(nameof(fotos));
        _avisos = avisos ?? throw new ArgumentNullException(nameof(avisos));
        _bitacora = bitacora ?? throw new ArgumentNullException(nameof(bitacora));
        _unidadDeTrabajo = unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    /// <summary>
    /// Las unidades del día por horario y sentido. A cada unidad sin conductor le propone el
    /// siguiente de la cola de su sede de origen, con su vehículo (S-1).
    /// </summary>
    public async Task<IReadOnlyList<SalidaDelDia>> ListarDelDiaAsync(DateOnly? fecha = null)
    {
        var dia = fecha ?? ZonaHorariaLima.FechaLocal(_reloj.Ahora);
        var unidades = await _unidades.ListarDelDiaAsync(
            ZonaHorariaLima.ALocalAUtc(dia.ToDateTime(TimeOnly.MinValue)),
            ZonaHorariaLima.ALocalAUtc(dia.AddDays(1).ToDateTime(TimeOnly.MinValue)));
        var padron = await LeerPadronAsync();
        var colas = new Dictionary<Sentido, Queue<Turno>>();
        var salidas = new List<SalidaDelDia>();

        foreach (var unidad in unidades)
        {
            var pasajeros = await _lector.LeerAsync(unidad);
            Conductor? propuesto = null;

            if (unidad.Estado == EstadoUnidadDeSalida.Abierta && pasajeros.Sentido is Sentido sentido)
            {
                if (!colas.TryGetValue(sentido, out var cola))
                {
                    cola = new Queue<Turno>(await _cola.ListarEnColaAsync(sentido, dia));
                    colas[sentido] = cola;
                }

                while (propuesto is null && cola.TryDequeue(out var turno))
                {
                    var candidato = padron.Conductores.GetValueOrDefault(turno.ConductorId);
                    propuesto = candidato is not null && PuedeSalir(candidato, dia) ? candidato : null;
                }
            }

            salidas.Add(await MapearAsync(unidad, pasajeros, padron, propuesto));
        }

        return salidas
            .OrderBy(salida => salida.FechaHoraSalida)
            .ThenBy(salida => salida.Sentido)
            .ThenBy(salida => salida.Numero)
            .ToList();
    }

    public async Task<SalidaDelDia> AsignarConductorAsync(long unidadId, AsignacionDeConductor asignacion)
    {
        ArgumentNullException.ThrowIfNull(asignacion);

        var unidad = await BuscarUnidadAsync(unidadId);
        if (await YaSeRegistroAsync())
        {
            return await MapearAsync(unidad);
        }

        var conductor = await _conductores.BuscarAsync(asignacion.ConductorId)
            ?? throw new ReglaDeNegocioException("Elija un conductor válido.", "conductorId");
        var vehiculo = await ResolverVehiculoAsync(conductor, asignacion.VehiculoId);
        var hoy = ZonaHorariaLima.FechaLocal(_reloj.Ahora);
        ExigirQueNoEsteSuspendido(conductor, hoy);
        var levantada = conductor.LevantarSuspensionVencida(hoy);

        var pasajeros = await _lector.LeerAsync(unidad);
        await ExigirAsientosAsync(unidad, vehiculo, pasajeros.Cantidad);

        var mismaHora = await _unidades.ListarDelDiaAsync(
            unidad.FechaHoraSalida,
            unidad.FechaHoraSalida.AddMinutes(1));
        if (mismaHora.Any(otra =>
                otra.Id != unidad.Id &&
                (otra.ConductorId == conductor.Id || otra.VehiculoId == vehiculo.Id)))
        {
            throw new ReglaDeNegocioException(
                "El conductor o el vehículo ya tiene otra unidad en ese horario.",
                "conductorId");
        }

        var anterior = Serializar(unidad);
        var conductorAnterior = unidad.ConductorId;
        ReglasDelDominio.Aplicar(() => unidad.AsignarConductor(conductor, vehiculo), "conductorId");

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            if (levantada)
            {
                await _conductores.ActualizarAsync(conductor);
            }

            if (conductorAnterior is int previo && previo != conductor.Id)
            {
                await _cola.DevolverAsync(previo, pasajeros.Sentido, unidad.FechaHoraSalida);
            }

            await _cola.TomarAsync(conductor.Id, pasajeros.Sentido, unidad.FechaHoraSalida);
            await _unidades.ActualizarAsync(unidad);
            await RegistrarBitacoraAsync(OperacionAsignar, anterior, unidad);
        });

        return await MapearAsync(unidad);
    }

    /// <summary>Lo que la pantalla advierte antes de confirmar la autorización (RN-01, RN-02).</summary>
    public async Task<RevisionDeAutorizacion> RevisarAutorizacionAsync(long unidadId)
    {
        var unidad = await BuscarUnidadAsync(unidadId);
        var pasajeros = await _lector.LeerAsync(unidad);
        var vehiculo = unidad.VehiculoId is int vehiculoId
            ? await _vehiculos.BuscarAsync(vehiculoId)
            : null;
        var minimo = await _servicioParametros.ObtenerMinimoDePasajerosAsync(
            vehiculo?.TipoVehiculoId ?? unidad.TipoVehiculoId);
        var advertencias = new List<string>();

        if (!unidad.TieneConductor)
        {
            advertencias.Add("La salida no tiene conductor y vehículo asignados.");
        }

        if (unidad.FaltanPasajeros(minimo, pasajeros.Cantidad))
        {
            advertencias.Add(pasajeros.Cantidad == 1
                ? $"Sale 1 pasajero; el mínimo es {minimo}."
                : $"Salen {pasajeros.Cantidad} pasajeros; el mínimo es {minimo}.");
        }

        if (vehiculo is not null &&
            await AsientosQueFaltanAsync(unidad, vehiculo, pasajeros.Cantidad) is > 0 and var faltan)
        {
            advertencias.Add(MensajeDeAsientos(faltan));
        }

        return new RevisionDeAutorizacion(
            unidad.Id,
            unidad.Numero,
            pasajeros.Cantidad,
            minimo,
            unidad.TieneConductor,
            advertencias);
    }

    public async Task<SalidaDelDia> AutorizarAsync(long unidadId)
    {
        var unidad = await BuscarUnidadAsync(unidadId);
        if (await YaSeRegistroAsync())
        {
            return await MapearAsync(unidad);
        }

        if (unidad.VehiculoId is int vehiculoId &&
            await _vehiculos.BuscarAsync(vehiculoId) is Vehiculo vehiculo)
        {
            // Pudieron venderse más asientos después de asignar el vehículo (RN-73).
            await ExigirAsientosAsync(unidad, vehiculo, (await _lector.LeerAsync(unidad)).Cantidad);
        }

        var anterior = Serializar(unidad);
        ReglasDelDominio.Aplicar(() => unidad.Autorizar(Actor, _reloj.Ahora), "unidad");

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            await _unidades.ActualizarAsync(unidad);
            await RegistrarBitacoraAsync(OperacionAutorizar, anterior, unidad);
        });

        return await MapearAsync(unidad);
    }

    /// <summary>
    /// CDU-29: el conductor de la sesión marca la salida o la llegada de su unidad, con la foto y la
    /// hora que marcó el celular aunque el pedido llegue después (CD-4).
    /// </summary>
    public async Task<SalidaDelConductor> RegistrarReporteAsync(long unidadId, ReporteDelConductor reporte)
    {
        ArgumentNullException.ThrowIfNull(reporte);

        var conductor = await _conductores.BuscarPorUsuarioAsync(Actor.Id)
            ?? throw new SinPermisoException("La cuenta no está vinculada a un conductor.");
        var unidad = await _unidades.BuscarAsync(unidadId);
        if (unidad is null || unidad.ConductorId != conductor.Id)
        {
            throw new SinPermisoException("Esa unidad no es suya.");
        }

        var pasajeros = await _lector.LeerAsync(unidad);
        var vehiculo = unidad.VehiculoId is int vehiculoId
            ? await _vehiculos.BuscarAsync(vehiculoId)
            : null;

        if (await YaSeRegistroAsync())
        {
            return MapeadorDelConductor.Salida(unidad, pasajeros, conductor, vehiculo);
        }

        var esSalida = reporte.Tipo switch
        {
            TipoDeReporte.Salida => true,
            TipoDeReporte.Llegada => false,
            _ => throw new ReglaDeNegocioException("Indique si es la salida o la llegada.", "tipo")
        };
        ExigirEstadoParaReportar(unidad, esSalida);

        var marcada = ZonaHorariaLima.AUtc(reporte.FechaHoraMarcada);
        var ahora = _reloj.Ahora;
        if (marcada > ahora)
        {
            marcada = ahora;
        }

        if (!esSalida && marcada < unidad.FechaHoraSalidaReal)
        {
            throw new ReglaDeNegocioException(
                "La llegada no puede ser anterior a la salida. Revise la hora del celular.",
                "fechaHoraMarcada");
        }

        var extension = FotoDelReporte.Validar(reporte);
        var ruta = await _fotos.SubirAsync(reporte.Foto!, extension, esSalida ? "salidas" : "llegadas");
        var anterior = Serializar(unidad);

        if (esSalida)
        {
            unidad.RegistrarSalida(marcada, ruta, pasajeros.Cantidad);
        }
        else
        {
            unidad.RegistrarLlegada(marcada, ruta);
        }

        Aviso? aviso = null;
        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            await _unidades.ActualizarAsync(unidad);
            if (!esSalida)
            {
                await _cola.TerminarAsync(conductor.Id, pasajeros.Sentido, unidad.FechaHoraSalida);
            }

            aviso = await _avisos.RegistrarAsync(
                esSalida ? TipoDeAviso.Salida : TipoDeAviso.Llegada,
                TextoDelAviso(unidad, pasajeros, conductor, vehiculo, esSalida),
                unidad.Id,
                conductor.Id);
            await RegistrarBitacoraAsync(esSalida ? OperacionSalida : OperacionLlegada, anterior, unidad);
        });

        await _avisos.EnviarAsync(aviso!);
        return MapeadorDelConductor.Salida(unidad, pasajeros, conductor, vehiculo);
    }

    /// <summary>Enlaces de las dos fotos, que vencen a los 10 minutos (RN-26).</summary>
    public async Task<FotosDeLaUnidad> ObtenerFotosAsync(long unidadId)
    {
        var unidad = await BuscarUnidadAsync(unidadId);

        return new FotosDeLaUnidad(
            unidad.Id,
            unidad.RutaFotoSalida is string salida
                ? await _fotos.ObtenerEnlaceAsync(salida, VigenciaDelEnlace)
                : null,
            unidad.RutaFotoLlegada is string llegada
                ? await _fotos.ObtenerEnlaceAsync(llegada, VigenciaDelEnlace)
                : null);
    }

    private async Task<Vehiculo> ResolverVehiculoAsync(Conductor conductor, int? vehiculoId)
    {
        var id = vehiculoId ?? conductor.VehiculoId
            ?? throw new ReglaDeNegocioException(
                "El conductor no tiene vehículo: elija uno de la empresa.",
                "vehiculoId");
        var vehiculo = await _vehiculos.BuscarAsync(id)
            ?? throw new ReglaDeNegocioException("Elija un vehículo válido.", "vehiculoId");

        if (vehiculo.Id != conductor.VehiculoId && vehiculo.Titular != TitularDelVehiculo.DeLaEmpresa)
        {
            throw new ReglaDeNegocioException(
                "Ese vehículo es de otro conductor: elija uno de la empresa.",
                "vehiculoId");
        }

        return vehiculo;
    }

    private async Task ExigirAsientosAsync(UnidadDeSalida unidad, Vehiculo vehiculo, int pasajeros)
    {
        var faltan = await AsientosQueFaltanAsync(unidad, vehiculo, pasajeros);
        if (faltan > 0)
        {
            throw new ReglaDeNegocioException(MensajeDeAsientos(faltan), "vehiculoId", "RN-73");
        }
    }

    private async Task<int> AsientosQueFaltanAsync(UnidadDeSalida unidad, Vehiculo vehiculo, int pasajeros)
    {
        var tipo = await _parametros.BuscarTipoDeVehiculoAsync(vehiculo.TipoVehiculoId);
        return unidad.AsientosQueFaltan(tipo?.CantidadDeAsientos ?? 0, pasajeros);
    }

    internal static string MensajeDeAsientos(int faltan) =>
        faltan == 1 ? "Falta 1 asiento en el vehículo." : $"Faltan {faltan} asientos en el vehículo.";

    internal static void ExigirQueNoEsteSuspendido(Conductor conductor, DateOnly dia)
    {
        if (conductor.EstaSuspendido(dia))
        {
            throw new ReglaDeNegocioException(
                conductor.FinSuspension is DateOnly fin
                    ? $"El conductor está suspendido hasta el {fin.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}."
                    : "El conductor está suspendido.",
                "conductorId",
                "RN-77");
        }
    }

    private static bool PuedeSalir(Conductor conductor, DateOnly dia) =>
        conductor.Estado != EstadoConductor.Retirado && !conductor.EstaSuspendido(dia);

    private static void ExigirEstadoParaReportar(UnidadDeSalida unidad, bool esSalida)
    {
        var mensaje = (esSalida, unidad.Estado) switch
        {
            (true, EstadoUnidadDeSalida.Autorizada) => null,
            (true, EstadoUnidadDeSalida.Abierta or EstadoUnidadDeSalida.ConConductor) =>
                "La salida no está autorizada.",
            (true, _) => "La salida ya se registró.",
            (false, EstadoUnidadDeSalida.EnViaje) => null,
            (false, EstadoUnidadDeSalida.Llego) => "La llegada ya se registró.",
            _ => "La unidad no está en viaje."
        };

        if (mensaje is not null)
        {
            throw new ReglaDeNegocioException(mensaje, "tipo", esSalida ? "RN-05" : null);
        }
    }

    private static string TextoDelAviso(
        UnidadDeSalida unidad,
        PasajerosDeLaUnidad pasajeros,
        Conductor conductor,
        Vehiculo? vehiculo,
        bool esSalida)
    {
        var hora = ZonaHorariaLima.AHoraLocal(unidad.FechaHoraSalida)
            .ToString("H:mm", CultureInfo.InvariantCulture);
        var texto = $"{(esSalida ? "Salió" : "Llegó")} la Unidad {unidad.Numero} de las {hora} " +
            $"({pasajeros.Origen} → {pasajeros.Destino}): {ConVehiculo(conductor, vehiculo)}";

        return esSalida
            ? $"{texto}, {pasajeros.Cantidad} {(pasajeros.Cantidad == 1 ? "pasajero" : "pasajeros")}."
            : $"{texto}.";
    }

    /// <summary>CV-5: el nombre de un conductor sale siempre con su vehículo.</summary>
    internal static string ConVehiculo(Conductor conductor, Vehiculo? vehiculo) =>
        vehiculo is null ? conductor.NombreCompleto : $"{conductor.NombreCompleto} — {vehiculo.Placa}";

    private async Task<SalidaDelDia> MapearAsync(UnidadDeSalida unidad) =>
        await MapearAsync(unidad, await _lector.LeerAsync(unidad), await LeerPadronAsync(), null);

    private async Task<SalidaDelDia> MapearAsync(
        UnidadDeSalida unidad,
        PasajerosDeLaUnidad pasajeros,
        Padron padron,
        Conductor? propuesto)
    {
        var conductor = unidad.ConductorId is int conductorId
            ? padron.Conductores.GetValueOrDefault(conductorId)
            : null;
        var vehiculo = unidad.VehiculoId is int vehiculoId
            ? padron.Vehiculos.GetValueOrDefault(vehiculoId)
            : null;
        var vehiculoPropuesto = propuesto?.VehiculoId is int propuestoId &&
            padron.Vehiculos.GetValueOrDefault(propuestoId) is { EstaActivo: true } activo
                ? activo
                : null;
        var tipo = padron.Tipos.GetValueOrDefault(unidad.TipoVehiculoId);
        var averia = (await _averias.ListarPorUnidadAsync(unidad.Id)).LastOrDefault();
        var autorizadaPor = unidad.AutorizadaPorId is int usuarioId
            ? (await _usuarios.BuscarPorIdAsync(usuarioId))?.NombrePersona
            : null;

        return new SalidaDelDia(
            unidad.Id,
            unidad.Numero,
            unidad.GrupoId,
            pasajeros.Sentido,
            unidad.FechaHoraSalida,
            unidad.Estado,
            unidad.TipoVehiculoId,
            tipo?.Nombre ?? string.Empty,
            tipo?.CantidadDeAsientos ?? 0,
            pasajeros.Cantidad,
            unidad.ConductorId,
            conductor?.NombreCompleto,
            conductor is null ? null : Describir(conductor, vehiculo, padron),
            unidad.VehiculoId,
            vehiculo?.Placa,
            propuesto is null ? null : Describir(propuesto, vehiculoPropuesto, padron),
            propuesto?.Id,
            vehiculoPropuesto?.Id,
            vehiculoPropuesto is null ? null : Describir(vehiculoPropuesto, padron),
            autorizadaPor,
            unidad.FechaHoraAutorizacion,
            unidad.FechaHoraSalidaReal,
            unidad.FechaHoraLlegada,
            unidad.RutaFotoSalida,
            unidad.RutaFotoLlegada,
            unidad.PasajerosAlSalir,
            averia?.Id,
            averia?.Destino,
            pasajeros.Lista);
    }

    private static string Describir(Conductor conductor, Vehiculo? vehiculo, Padron padron) =>
        vehiculo is null
            ? $"{conductor.NombreCompleto} — sin vehículo"
            : $"{conductor.NombreCompleto} — {Describir(vehiculo, padron)}";

    private static string Describir(Vehiculo vehiculo, Padron padron)
    {
        var tipo = padron.Tipos.GetValueOrDefault(vehiculo.TipoVehiculoId)?.Nombre.ToLowerInvariant();
        var titular = vehiculo.Titular == TitularDelVehiculo.Propio ? "propio" : "de la empresa";
        return $"{vehiculo.Placa} · {tipo} · {titular}";
    }

    private async Task<Padron> LeerPadronAsync() =>
        new(
            (await _conductores.ListarAsync()).ToDictionary(conductor => conductor.Id),
            (await _vehiculos.ListarAsync()).ToDictionary(vehiculo => vehiculo.Id),
            (await _parametros.ListarTiposDeVehiculoAsync()).ToDictionary(tipo => tipo.Id));

    private async Task<UnidadDeSalida> BuscarUnidadAsync(long id) =>
        await _unidades.BuscarAsync(id)
            ?? throw new ReglaDeNegocioException("No se encontró la unidad de salida.", "id");

    private Task RegistrarBitacoraAsync(string operacion, string anterior, UnidadDeSalida unidad) =>
        _bitacora.RegistrarAsync(new MovimientoDeBitacora(
            operacion,
            null,
            null,
            anterior,
            Serializar(unidad)));

    internal static string Serializar(UnidadDeSalida unidad) =>
        JsonSerializer.Serialize(new
        {
            unidad.Id,
            unidad.Numero,
            Estado = unidad.Estado.ToString(),
            unidad.ConductorId,
            unidad.VehiculoId,
            unidad.AutorizadaPorId,
            unidad.FechaHoraAutorizacion,
            unidad.FechaHoraSalidaReal,
            unidad.FechaHoraLlegada,
            unidad.PasajerosAlSalir
        });

    private Usuario Actor =>
        _contexto.Usuario ?? throw new InvalidOperationException("No hay un usuario autenticado.");

    private Task<bool> YaSeRegistroAsync() =>
        _contexto.ClaveDeOperacion is Guid clave
            ? _bitacora.ExisteAsync(clave)
            : Task.FromResult(false);

    private sealed record Padron(
        IReadOnlyDictionary<int, Conductor> Conductores,
        IReadOnlyDictionary<int, Vehiculo> Vehiculos,
        IReadOnlyDictionary<short, TipoDeVehiculo> Tipos);
}
