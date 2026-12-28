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
/// CDU-26 (punto 61): el conductor marca su turno; el Administrador ve la cola del día
/// y marca ausentes.
/// </summary>
public sealed class ServicioTurnos
{
    private const string OperacionMarcarTurno = "Marcar turno";
    private const string OperacionMarcarAusente = "Marcar ausente en turno";

    private readonly IRepositorioConductores _conductores;
    private readonly IRepositorioTurnos _turnos;
    private readonly IRepositorioCochera _cochera;
    private readonly IRepositorioVehiculos _vehiculos;
    private readonly IRepositorioCatalogos _catalogos;
    private readonly ServicioParametros _servicioParametros;
    private readonly IAlmacenDeFotos _fotos;
    private readonly ServicioBitacora _bitacora;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IReloj _reloj;
    private readonly ContextoDeOperacion _contexto;

    public ServicioTurnos(
        IRepositorioConductores conductores,
        IRepositorioTurnos turnos,
        IRepositorioCochera cochera,
        IRepositorioVehiculos vehiculos,
        IRepositorioCatalogos catalogos,
        ServicioParametros servicioParametros,
        IAlmacenDeFotos fotos,
        ServicioBitacora bitacora,
        IUnidadDeTrabajo unidadDeTrabajo,
        IReloj reloj,
        ContextoDeOperacion contexto)
    {
        _conductores = conductores ?? throw new ArgumentNullException(nameof(conductores));
        _turnos = turnos ?? throw new ArgumentNullException(nameof(turnos));
        _cochera = cochera ?? throw new ArgumentNullException(nameof(cochera));
        _vehiculos = vehiculos ?? throw new ArgumentNullException(nameof(vehiculos));
        _catalogos = catalogos ?? throw new ArgumentNullException(nameof(catalogos));
        _servicioParametros = servicioParametros ?? throw new ArgumentNullException(nameof(servicioParametros));
        _fotos = fotos ?? throw new ArgumentNullException(nameof(fotos));
        _bitacora = bitacora ?? throw new ArgumentNullException(nameof(bitacora));
        _unidadDeTrabajo = unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    /// <summary>
    /// Marca el turno del conductor de la sesión. La hora es la que marcó el celular, aunque
    /// el pedido llegue después sin señal (CD-4).
    /// </summary>
    public async Task<TurnoDelConductor> MarcarTurnoAsync(ReporteDelConductor reporte)
    {
        ArgumentNullException.ThrowIfNull(reporte);

        var actor = Actor;
        var conductor = await _conductores.BuscarPorUsuarioAsync(actor.Id)
            ?? throw new ReglaDeNegocioException(
                "La cuenta no está vinculada a un conductor.",
                "conductor");
        var marcadaUtc = ZonaHorariaLima.AUtc(reporte.FechaHoraMarcada);
        if (marcadaUtc > _reloj.Ahora)
        {
            marcadaUtc = _reloj.Ahora;
        }

        var fecha = ZonaHorariaLima.FechaLocal(marcadaUtc);
        var hora = TimeOnly.FromDateTime(ZonaHorariaLima.AHoraLocal(marcadaUtc));
        var sedeId = actor.Sede.Id;

        if (conductor.Estado == EstadoConductor.Retirado)
        {
            throw new ReglaDeNegocioException("El conductor está retirado.", "conductor");
        }

        if (conductor.EstaSuspendido(fecha))
        {
            var mensaje = conductor.FinSuspension is DateOnly fin
                ? $"Está suspendido hasta el {fin.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}."
                : "Está suspendido.";
            throw new ReglaDeNegocioException(mensaje, "conductor", "RN-77");
        }

        var levantada = conductor.LevantarSuspensionVencida(fecha);

        var existente = await _turnos.BuscarDelDiaAsync(conductor.Id, sedeId, fecha);
        if (existente is not null)
        {
            return MapeadorDelConductor.Turno(existente);
        }

        if (await DebeLaCocheraAsync(conductor, fecha))
        {
            var mesAnterior = new DateOnly(fecha.Year, fecha.Month, 1).AddMonths(-1);
            throw new ReglaDeNegocioException(
                $"Debe la cochera de {mesAnterior.ToString("MM/yyyy", CultureInfo.InvariantCulture)}.",
                "conductor",
                "RN-65");
        }

        if (await YaSeRegistroAsync())
        {
            var registrado = await _turnos.BuscarDelDiaAsync(conductor.Id, sedeId, fecha);
            if (registrado is not null)
            {
                return MapeadorDelConductor.Turno(registrado);
            }
        }

        var horaLimite = await _servicioParametros.ObtenerHoraLimiteAsync(actor.Sede.Nombre);
        var fueraDeHora = hora > horaLimite;

        var extension = FotoDelReporte.Validar(reporte);
        var ruta = await _fotos.SubirAsync(reporte.Foto!, extension, "turnos");

        Turno? turno = null;
        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            if (levantada)
            {
                await _conductores.ActualizarAsync(conductor);
            }

            var lugar = await _turnos.SiguienteLugarAsync(sedeId, fecha);
            turno = new Turno(
                conductor.Id,
                sedeId,
                fecha,
                marcadaUtc,
                lugar,
                fueraDeHora,
                ruta,
                reporte.Latitud,
                reporte.Longitud);
            var id = await _turnos.RegistrarAsync(turno);
            turno.AsignarId(id);

            await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
                OperacionMarcarTurno,
                null,
                null,
                null,
                JsonSerializer.Serialize(new
                {
                    turno.Id,
                    ConductorId = conductor.Id,
                    SedeId = sedeId,
                    Fecha = fecha,
                    turno.Lugar,
                    turno.FueraDeHora
                })));
        });

        return MapeadorDelConductor.Turno(turno!);
    }

    /// <summary>El Administrador marca ausente al conductor que no está: pierde su lugar.</summary>
    public async Task<TurnoListado> MarcarAusenteAsync(long id)
    {
        var turno = await _turnos.BuscarAsync(id)
            ?? throw new ReglaDeNegocioException("No se encontró el turno.", "id");

        if (turno.Estado == EstadoTurno.Ausente)
        {
            return await MapearListadoAsync(turno);
        }

        if (turno.Estado != EstadoTurno.EnCola)
        {
            throw new ReglaDeNegocioException(
                "Solo se marca ausente un turno que está en la cola.",
                "id");
        }

        if (await YaSeRegistroAsync())
        {
            return await MapearListadoAsync(turno);
        }

        var anterior = Serializar(turno);
        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            turno.MarcarAusente();
            await _turnos.ActualizarAsync(turno);
            await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
                OperacionMarcarAusente,
                null,
                null,
                anterior,
                Serializar(turno)));
        });

        return await MapearListadoAsync(turno);
    }

    /// <summary>Cola del día por sede y orden de llegada (HU-P13).</summary>
    public async Task<IReadOnlyList<TurnoListado>> ListarDelDiaAsync(
        DateOnly? fecha = null,
        short? sedeId = null)
    {
        var dia = fecha ?? ZonaHorariaLima.FechaLocal(_reloj.Ahora);
        var turnos = await _turnos.ListarDelDiaAsync(dia, sedeId);
        var conductores = (await _conductores.ListarAsync()).ToDictionary(c => c.Id);
        var vehiculos = (await _vehiculos.ListarAsync()).ToDictionary(v => v.Id);
        var sedes = (await _catalogos.ListarSedesAsync()).ToDictionary(s => s.Id);

        return turnos
            .Select(turno => MapearListado(
                turno,
                conductores.GetValueOrDefault(turno.ConductorId),
                vehiculos,
                sedes.GetValueOrDefault(turno.SedeId)))
            .ToList();
    }

    /// <summary>La foto del turno, con un enlace que vence a los 10 minutos, y su ubicación.</summary>
    public async Task<FotoDelTurno> ObtenerFotoAsync(long id)
    {
        var turno = await _turnos.BuscarAsync(id)
            ?? throw new ReglaDeNegocioException("No se encontró el turno.", "id");

        return new FotoDelTurno(
            turno.Id,
            turno.RutaFoto is string ruta
                ? await _fotos.ObtenerEnlaceAsync(ruta, TimeSpan.FromMinutes(10))
                : null,
            turno.Latitud,
            turno.Longitud);
    }

    private async Task<bool> DebeLaCocheraAsync(Conductor conductor, DateOnly fecha)
    {
        if (conductor.VehiculoId is not int vehiculoId)
        {
            return false;
        }

        var vehiculo = await _vehiculos.BuscarAsync(vehiculoId);
        if (vehiculo is null || vehiculo.Titular != TitularDelVehiculo.Propio)
        {
            return false;
        }

        var mesAnterior = new DateOnly(fecha.Year, fecha.Month, 1).AddMonths(-1);
        return await _cochera.BuscarMesImpagoAsync(vehiculoId, mesAnterior) is not null;
    }

    private async Task<TurnoListado> MapearListadoAsync(Turno turno)
    {
        var conductor = await _conductores.BuscarAsync(turno.ConductorId);
        var vehiculo = conductor?.VehiculoId is int vehiculoId
            ? await _vehiculos.BuscarAsync(vehiculoId)
            : null;
        var sedes = await _catalogos.ListarSedesAsync();
        var sede = sedes.FirstOrDefault(item => item.Id == turno.SedeId);

        return new TurnoListado(
            turno.Id,
            turno.ConductorId,
            conductor?.NombreCompleto ?? string.Empty,
            vehiculo?.Placa,
            turno.SedeId,
            sede?.Nombre ?? string.Empty,
            turno.Fecha,
            turno.Lugar,
            turno.FechaHoraLlegada,
            turno.FueraDeHora,
            turno.Estado,
            turno.RutaFoto);
    }

    private static TurnoListado MapearListado(
        Turno turno,
        Conductor? conductor,
        IReadOnlyDictionary<int, Vehiculo> vehiculos,
        Sede? sede)
    {
        var placa = conductor?.VehiculoId is int vehiculoId &&
                    vehiculos.TryGetValue(vehiculoId, out var vehiculo)
            ? vehiculo.Placa
            : null;

        return new TurnoListado(
            turno.Id,
            turno.ConductorId,
            conductor?.NombreCompleto ?? string.Empty,
            placa,
            turno.SedeId,
            sede?.Nombre ?? string.Empty,
            turno.Fecha,
            turno.Lugar,
            turno.FechaHoraLlegada,
            turno.FueraDeHora,
            turno.Estado,
            turno.RutaFoto);
    }

    private static string Serializar(Turno turno) =>
        JsonSerializer.Serialize(new
        {
            turno.Id,
            turno.ConductorId,
            turno.SedeId,
            turno.Fecha,
            turno.Lugar,
            turno.FueraDeHora,
            Estado = turno.Estado.ToString()
        });

    private Usuario Actor =>
        _contexto.Usuario ?? throw new InvalidOperationException("No hay un usuario autenticado.");

    private Task<bool> YaSeRegistroAsync() =>
        _contexto.ClaveDeOperacion is Guid clave
            ? _bitacora.ExisteAsync(clave)
            : Task.FromResult(false);
}
