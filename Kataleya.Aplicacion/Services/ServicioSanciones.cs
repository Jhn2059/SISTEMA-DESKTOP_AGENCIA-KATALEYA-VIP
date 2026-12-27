using System.Text.Json;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Aplicacion.Time;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

/// <summary>CDU-35 (punto 67): propone, registra y lista las sanciones de un conductor.</summary>
public sealed class ServicioSanciones
{
    private const string OperacionRegistrar = "Registrar sanción";
    private const short DiasDeSuspension = 10;

    private readonly IRepositorioSanciones _sanciones;
    private readonly IRepositorioTurnos _turnos;
    private readonly IRepositorioConductores _conductores;
    private readonly ServicioParametros _servicioParametros;
    private readonly ServicioMovimientos _movimientos;
    private readonly ServicioBitacora _bitacora;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IReloj _reloj;
    private readonly ContextoDeOperacion _contexto;

    public ServicioSanciones(
        IRepositorioSanciones sanciones,
        IRepositorioTurnos turnos,
        IRepositorioConductores conductores,
        ServicioParametros servicioParametros,
        ServicioMovimientos movimientos,
        ServicioBitacora bitacora,
        IUnidadDeTrabajo unidadDeTrabajo,
        IReloj reloj,
        ContextoDeOperacion contexto)
    {
        _sanciones = sanciones ?? throw new ArgumentNullException(nameof(sanciones));
        _turnos = turnos ?? throw new ArgumentNullException(nameof(turnos));
        _conductores = conductores ?? throw new ArgumentNullException(nameof(conductores));
        _servicioParametros = servicioParametros ?? throw new ArgumentNullException(nameof(servicioParametros));
        _movimientos = movimientos ?? throw new ArgumentNullException(nameof(movimientos));
        _bitacora = bitacora ?? throw new ArgumentNullException(nameof(bitacora));
        _unidadDeTrabajo = unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    /// <summary>RN-08: primera ausencia, amonestación; segunda, multa; tercera, suspensión.</summary>
    public async Task<PropuestaDeSancion> ProponerSancionAsync(int conductorId)
    {
        var conductor = await BuscarConductorAsync(conductorId);
        var ausencias = await _turnos.ContarAusenciasAsync(conductorId);
        TipoDeSancion? tipo = ausencias switch
        {
            <= 0 => null,
            1 => TipoDeSancion.Amonestacion,
            2 => TipoDeSancion.Multa,
            _ => TipoDeSancion.Suspension
        };

        return new PropuestaDeSancion(
            conductor.Id,
            conductor.NombreCompleto,
            ausencias,
            tipo,
            tipo is null ? "No tiene ausencias en turno." : $"Ausencia en turno número {ausencias}.",
            tipo == TipoDeSancion.Multa ? await _servicioParametros.ObtenerMultaAsync() : null,
            tipo == TipoDeSancion.Suspension ? DiasDeSuspension : null);
    }

    /// <summary>
    /// Guarda la sanción que eligió el Administrador. La suspensión fija la fecha de fin (RN-77);
    /// la multa que llega con su pago entra como ingreso de la oficina (IE-2).
    /// </summary>
    public async Task<SancionDelConductor> RegistrarSancionAsync(SolicitudDeSancion solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var conductor = await BuscarConductorAsync(solicitud.ConductorId);
        if (await YaSeRegistroAsync() &&
            (await _sanciones.ListarPorConductorAsync(conductor.Id, 1))
                .OrderByDescending(item => item.Id)
                .FirstOrDefault(item => item.Tipo == solicitud.Tipo) is Sancion registrada)
        {
            return Mapear(registrada);
        }

        if (conductor.Estado == EstadoConductor.Retirado)
        {
            throw new ReglaDeNegocioException("El conductor está retirado.", "conductorId");
        }

        if (solicitud.TurnoId is long turnoId &&
            (await _turnos.BuscarAsync(turnoId))?.ConductorId != conductor.Id)
        {
            throw new ReglaDeNegocioException("El turno no es de ese conductor.", "turnoId");
        }

        var esMulta = solicitud.Tipo == TipoDeSancion.Multa;
        var pagos = PagosDelDinero.Validar(solicitud.Pagos);
        if (!esMulta && pagos.Count > 0)
        {
            throw new ReglaDeNegocioException("Solo la multa lleva pago.", "pagos");
        }

        var hoy = ZonaHorariaLima.FechaLocal(_reloj.Ahora);
        decimal? importe = esMulta
            ? solicitud.Importe ?? await _servicioParametros.ObtenerMultaAsync()
            : null;
        short? dias = solicitud.Tipo == TipoDeSancion.Suspension
            ? solicitud.Dias ?? DiasDeSuspension
            : null;
        var sancion = ReglasDelDominio.Aplicar(() => new Sancion(
            conductor.Id,
            solicitud.Tipo,
            solicitud.Motivo,
            hoy,
            importe,
            dias,
            pagos.Count > 0,
            solicitud.TurnoId,
            Actor.Id));

        if (pagos.Count > 0)
        {
            PagosDelDinero.ExigirSuma(pagos, importe!.Value, "El pago no suma la multa.");
        }

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            sancion.AsignarId(await _sanciones.RegistrarAsync(sancion));

            if (dias is short cantidad)
            {
                var hasta = hoy.AddDays(cantidad);
                if (conductor.FinSuspension is DateOnly actual &&
                    conductor.EstaSuspendido(hoy) &&
                    actual > hasta)
                {
                    hasta = actual;
                }

                conductor.Suspender(hasta);
                await _conductores.ActualizarAsync(conductor);
            }

            foreach (var pago in pagos)
            {
                await _movimientos.RegistrarAutomaticoAsync(new SolicitudDeMovimiento(
                    AmbitoDelMovimiento.Oficina,
                    TipoDeMovimientoDeDinero.Ingreso,
                    $"Multa de {conductor.NombreCompleto}",
                    pago.Importe,
                    hoy,
                    pago.Medio,
                    conductor.Id));
            }

            await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
                OperacionRegistrar,
                null,
                null,
                null,
                JsonSerializer.Serialize(new { Sancion = Mapear(sancion), conductor.FinSuspension })));
        });

        return Mapear(sancion);
    }

    public async Task<IReadOnlyList<SancionDelConductor>> ListarDelConductorAsync(
        int conductorId,
        int pagina = 1)
    {
        await BuscarConductorAsync(conductorId);
        return (await _sanciones.ListarPorConductorAsync(conductorId, pagina)).Select(Mapear).ToList();
    }

    private async Task<Conductor> BuscarConductorAsync(int id) =>
        await _conductores.BuscarAsync(id)
            ?? throw new ReglaDeNegocioException("No se encontró el conductor.", "conductorId");

    private static SancionDelConductor Mapear(Sancion sancion) =>
        new(
            sancion.Id,
            sancion.ConductorId,
            sancion.Tipo,
            sancion.Motivo,
            sancion.Fecha,
            sancion.Importe,
            sancion.Dias,
            sancion.MultaPagada,
            sancion.TurnoId);

    private Usuario Actor =>
        _contexto.Usuario ?? throw new InvalidOperationException("No hay un usuario autenticado.");

    private Task<bool> YaSeRegistroAsync() =>
        _contexto.ClaveDeOperacion is Guid clave
            ? _bitacora.ExisteAsync(clave)
            : Task.FromResult(false);
}
