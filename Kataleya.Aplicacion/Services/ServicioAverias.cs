using System.Text.Json;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Aplicacion.Time;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

/// <summary>CDU-30 (punto 64): registra las averías y resuelve qué pasa con los pasajeros.</summary>
public sealed class ServicioAverias
{
    private const string OperacionRegistrar = "Registrar avería";
    private const string OperacionApoyo = "Resolver avería con apoyo";
    private const string OperacionCarrosAjenos = "Resolver avería con carros ajenos";

    private readonly IRepositorioAverias _averias;
    private readonly IRepositorioUnidadesSalida _unidades;
    private readonly IRepositorioConductores _conductores;
    private readonly IRepositorioVehiculos _vehiculos;
    private readonly IRepositorioLiquidaciones _liquidaciones;
    private readonly IRepositorioParametros _parametros;
    private readonly LectorDePasajeros _lector;
    private readonly ColaDeTurnos _cola;
    private readonly ServicioBitacora _bitacora;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IReloj _reloj;
    private readonly ContextoDeOperacion _contexto;

    public ServicioAverias(
        IRepositorioAverias averias,
        IRepositorioUnidadesSalida unidades,
        IRepositorioConductores conductores,
        IRepositorioVehiculos vehiculos,
        IRepositorioLiquidaciones liquidaciones,
        IRepositorioParametros parametros,
        LectorDePasajeros lector,
        ColaDeTurnos cola,
        ServicioBitacora bitacora,
        IUnidadDeTrabajo unidadDeTrabajo,
        IReloj reloj,
        ContextoDeOperacion contexto)
    {
        _averias = averias ?? throw new ArgumentNullException(nameof(averias));
        _unidades = unidades ?? throw new ArgumentNullException(nameof(unidades));
        _conductores = conductores ?? throw new ArgumentNullException(nameof(conductores));
        _vehiculos = vehiculos ?? throw new ArgumentNullException(nameof(vehiculos));
        _liquidaciones = liquidaciones ?? throw new ArgumentNullException(nameof(liquidaciones));
        _parametros = parametros ?? throw new ArgumentNullException(nameof(parametros));
        _lector = lector ?? throw new ArgumentNullException(nameof(lector));
        _cola = cola ?? throw new ArgumentNullException(nameof(cola));
        _bitacora = bitacora ?? throw new ArgumentNullException(nameof(bitacora));
        _unidadDeTrabajo = unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    /// <summary>La registra el Administrador o el conductor de la unidad, solo de la suya (CD-3).</summary>
    public async Task<AveriaRegistrada> RegistrarAveriaAsync(SolicitudDeAveria solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var actor = Actor;
        var unidad = await _unidades.BuscarAsync(solicitud.UnidadSalidaId);

        if (!actor.Rol.Nombre.Equals("Administrador", StringComparison.OrdinalIgnoreCase))
        {
            var propio = await _conductores.BuscarPorUsuarioAsync(actor.Id);
            if (propio is null || unidad?.ConductorId != propio.Id)
            {
                throw new SinPermisoException("Esa unidad no es suya.");
            }
        }

        if (unidad is null)
        {
            throw new ReglaDeNegocioException("No se encontró la unidad de salida.", "unidadSalidaId");
        }

        var activa = await _averias.BuscarActivaPorUnidadAsync(unidad.Id);
        if (activa is not null)
        {
            return await YaSeRegistroAsync()
                ? Mapear(activa)
                : throw new ReglaDeNegocioException(
                    "La unidad ya tiene una avería por resolver.",
                    "unidadSalidaId");
        }

        if (unidad.Estado is not (EstadoUnidadDeSalida.Autorizada or EstadoUnidadDeSalida.EnViaje))
        {
            throw new ReglaDeNegocioException(
                "Solo se registra la avería de una unidad autorizada o en viaje.",
                "unidadSalidaId");
        }

        var averia = ReglasDelDominio.Aplicar(
            () => new Averia(
                unidad.Id,
                solicitud.Descripcion,
                unidad.ConductorId,
                unidad.VehiculoId,
                actor.Id,
                _reloj.Ahora),
            "descripcion");

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            averia.AsignarId(await _averias.RegistrarAsync(averia));
            await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
                OperacionRegistrar,
                null,
                null,
                null,
                JsonSerializer.Serialize(Mapear(averia))));
        });

        return Mapear(averia);
    }

    /// <summary>RN-61: la unidad y su liquidación pasan al conductor y al vehículo de apoyo.</summary>
    public async Task<AveriaRegistrada> ResolverConApoyoAsync(long id, AsignacionDeApoyo apoyo)
    {
        ArgumentNullException.ThrowIfNull(apoyo);

        var averia = await BuscarAsync(id);
        if (await YaSeRegistroAsync())
        {
            return Mapear(averia);
        }

        var unidad = await BuscarUnidadPorResolverAsync(averia);
        var conductor = await _conductores.BuscarAsync(apoyo.ConductorId)
            ?? throw new ReglaDeNegocioException("Elija un conductor válido.", "conductorId");
        var vehiculo = await _vehiculos.BuscarAsync(apoyo.VehiculoId)
            ?? throw new ReglaDeNegocioException("Elija un vehículo válido.", "vehiculoId");

        if (vehiculo.Id == averia.VehiculoAveriadoId)
        {
            throw new ReglaDeNegocioException("Elija un vehículo distinto del averiado.", "vehiculoId");
        }

        var hoy = ZonaHorariaLima.FechaLocal(_reloj.Ahora);
        ServicioSalidas.ExigirQueNoEsteSuspendido(conductor, hoy);
        var levantada = conductor.LevantarSuspensionVencida(hoy);

        var pasajeros = await _lector.LeerAsync(unidad);
        var tipo = await _parametros.BuscarTipoDeVehiculoAsync(vehiculo.TipoVehiculoId);
        var faltan = unidad.AsientosQueFaltan(
            tipo?.CantidadDeAsientos ?? 0,
            unidad.PasajerosAlSalir ?? pasajeros.Cantidad);
        if (faltan > 0)
        {
            throw new ReglaDeNegocioException(
                ServicioSalidas.MensajeDeAsientos(faltan),
                "vehiculoId",
                "RN-73");
        }

        var anterior = ServicioSalidas.Serializar(unidad);
        ReglasDelDominio.Aplicar(
            () =>
            {
                unidad.CambiarAlApoyo(conductor, vehiculo);
                averia.ResolverConApoyo();
            },
            "conductorId");

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            if (levantada)
            {
                await _conductores.ActualizarAsync(conductor);
            }

            await _cola.TomarAsync(conductor.Id, pasajeros.Sentido, unidad.FechaHoraSalida);
            await GuardarResolucionAsync(OperacionApoyo, anterior, averia, unidad);
        });

        return Mapear(averia);
    }

    /// <summary>RN-60: los pasajeros siguen en carros ajenos y la unidad queda «Perdida».</summary>
    public async Task<AveriaRegistrada> ResolverConCarrosAjenosAsync(long id)
    {
        var averia = await BuscarAsync(id);
        if (await YaSeRegistroAsync())
        {
            return Mapear(averia);
        }

        var unidad = await BuscarUnidadPorResolverAsync(averia);
        var anterior = ServicioSalidas.Serializar(unidad);
        ReglasDelDominio.Aplicar(
            () =>
            {
                unidad.MarcarPerdida();
                averia.ResolverConCarrosAjenos();
            },
            "id");

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(() =>
            GuardarResolucionAsync(OperacionCarrosAjenos, anterior, averia, unidad));

        return Mapear(averia);
    }

    private async Task GuardarResolucionAsync(
        string operacion,
        string anterior,
        Averia averia,
        UnidadDeSalida unidad)
    {
        await _averias.ActualizarAsync(averia);
        await _unidades.ActualizarAsync(unidad);
        await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
            operacion,
            null,
            null,
            anterior,
            ServicioSalidas.Serializar(unidad)));
    }

    private async Task<Averia> BuscarAsync(long id) =>
        await _averias.BuscarAsync(id)
            ?? throw new ReglaDeNegocioException("No se encontró la avería.", "id");

    private async Task<UnidadDeSalida> BuscarUnidadPorResolverAsync(Averia averia)
    {
        if (averia.EstaResuelta)
        {
            throw new ReglaDeNegocioException("La avería ya fue resuelta.", "id");
        }

        if (await _liquidaciones.BuscarPorUnidadAsync(averia.UnidadSalidaId) is not null)
        {
            throw new ReglaDeNegocioException("La salida ya se liquidó y no cambia.", "id", "RN-75");
        }

        return await _unidades.BuscarAsync(averia.UnidadSalidaId)
            ?? throw new ReglaDeNegocioException("No se encontró la unidad de salida.", "id");
    }

    private static AveriaRegistrada Mapear(Averia averia) =>
        new(
            averia.Id,
            averia.UnidadSalidaId,
            averia.FechaHora,
            averia.Descripcion,
            averia.Destino,
            averia.ConductorAveriadoId,
            averia.VehiculoAveriadoId,
            averia.EstaResuelta);

    private Usuario Actor =>
        _contexto.Usuario ?? throw new InvalidOperationException("No hay un usuario autenticado.");

    private Task<bool> YaSeRegistroAsync() =>
        _contexto.ClaveDeOperacion is Guid clave
            ? _bitacora.ExisteAsync(clave)
            : Task.FromResult(false);
}
