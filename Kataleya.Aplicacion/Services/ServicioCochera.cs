using System.Globalization;
using System.Text.Json;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Aplicacion.Time;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

/// <summary>CDU-34 (punto 67): el estado de la cochera del mes y el pago de la mensualidad.</summary>
public sealed class ServicioCochera
{
    private const string OperacionPago = "Registrar pago de cochera";

    private readonly IRepositorioCochera _cochera;
    private readonly IRepositorioVehiculos _vehiculos;
    private readonly IRepositorioConductores _conductores;
    private readonly ServicioParametros _servicioParametros;
    private readonly ServicioMovimientos _movimientos;
    private readonly ServicioBitacora _bitacora;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IReloj _reloj;
    private readonly ContextoDeOperacion _contexto;

    public ServicioCochera(
        IRepositorioCochera cochera,
        IRepositorioVehiculos vehiculos,
        IRepositorioConductores conductores,
        ServicioParametros servicioParametros,
        ServicioMovimientos movimientos,
        ServicioBitacora bitacora,
        IUnidadDeTrabajo unidadDeTrabajo,
        IReloj reloj,
        ContextoDeOperacion contexto)
    {
        _cochera = cochera ?? throw new ArgumentNullException(nameof(cochera));
        _vehiculos = vehiculos ?? throw new ArgumentNullException(nameof(vehiculos));
        _conductores = conductores ?? throw new ArgumentNullException(nameof(conductores));
        _servicioParametros = servicioParametros ?? throw new ArgumentNullException(nameof(servicioParametros));
        _movimientos = movimientos ?? throw new ArgumentNullException(nameof(movimientos));
        _bitacora = bitacora ?? throw new ArgumentNullException(nameof(bitacora));
        _unidadDeTrabajo = unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    /// <summary>
    /// Los vehículos del mes con su pago o «Pendiente». El de un conductor retirado no paga
    /// mientras está fuera (RN-66).
    /// </summary>
    public async Task<EstadoDeLaCocheraDelMes> ObtenerEstadoDelMesAsync(DateOnly mes)
    {
        var inicio = PagoDeCochera.MesDe(mes);
        var mensualidad = await _servicioParametros.ObtenerMensualidadDeCocheraAsync();
        var pagos = (await _cochera.ListarDelMesAsync(inicio)).ToDictionary(pago => pago.VehiculoId);
        var conductores = (await _conductores.ListarAsync())
            .Where(conductor => conductor.VehiculoId is not null)
            .ToLookup(conductor => conductor.VehiculoId!.Value);

        var vehiculos = (await _vehiculos.ListarAsync())
            .Where(vehiculo => vehiculo.EstaActivo || pagos.ContainsKey(vehiculo.Id))
            .OrderBy(vehiculo => vehiculo.Placa, StringComparer.OrdinalIgnoreCase)
            .Select(vehiculo =>
            {
                var conductor = conductores[vehiculo.Id]
                    .OrderBy(item => item.Estado == EstadoConductor.Retirado)
                    .ThenBy(item => item.Tipo)
                    .FirstOrDefault();
                var retirado = conductor?.Estado == EstadoConductor.Retirado;
                var pago = pagos.GetValueOrDefault(vehiculo.Id);
                var situacion = pago is not null
                    ? SituacionDeLaCochera.Pagado
                    : vehiculo.Titular == TitularDelVehiculo.Propio && !retirado
                        ? SituacionDeLaCochera.Pendiente
                        : SituacionDeLaCochera.NoPaga;

                return new EstadoCocheraDelVehiculo(
                    vehiculo.Id,
                    vehiculo.Placa,
                    vehiculo.Titular,
                    conductor?.Id,
                    conductor?.NombreCompleto,
                    retirado,
                    situacion switch
                    {
                        SituacionDeLaCochera.Pagado => pago!.Importe,
                        SituacionDeLaCochera.Pendiente => mensualidad,
                        _ => null
                    },
                    pago is null ? null : Mapear(pago),
                    situacion);
            })
            .ToList();

        return new EstadoDeLaCocheraDelMes(inicio, mensualidad, vehiculos);
    }

    /// <summary>Guarda una mensualidad por vehículo y mes (RN-20) y su ingreso de la oficina.</summary>
    public async Task<PagoDeCocheraDelMes> RegistrarPagoAsync(SolicitudDePagoDeCochera solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        PagosDelDinero.ValidarMedio(solicitud.Medio);
        var vehiculo = await _vehiculos.BuscarAsync(solicitud.VehiculoId)
            ?? throw new ReglaDeNegocioException("Elija un vehículo válido.", "vehiculoId");
        var ahora = _reloj.Ahora;
        var pago = ReglasDelDominio.Aplicar(() => new PagoDeCochera(
            vehiculo.Id,
            solicitud.Mes,
            solicitud.Importe,
            ahora,
            solicitud.Medio,
            Actor.Id));

        if (await _cochera.BuscarAsync(vehiculo.Id, pago.Mes) is PagoDeCochera existente)
        {
            return await YaSeRegistroAsync()
                ? Mapear(existente)
                : throw new ReglaDeNegocioException(
                    "La cochera de ese vehículo ya está pagada ese mes.",
                    "mes",
                    "RN-20");
        }

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            pago.AsignarId(await _cochera.RegistrarAsync(pago));
            await _movimientos.RegistrarAutomaticoAsync(new SolicitudDeMovimiento(
                AmbitoDelMovimiento.Oficina,
                TipoDeMovimientoDeDinero.Ingreso,
                $"Cochera de {pago.Mes.ToString("MM/yyyy", CultureInfo.InvariantCulture)}: {vehiculo.Placa}",
                pago.Importe,
                ZonaHorariaLima.FechaLocal(ahora),
                pago.Medio,
                null,
                vehiculo.Id));
            await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
                OperacionPago,
                null,
                null,
                null,
                JsonSerializer.Serialize(Mapear(pago))));
        });

        return Mapear(pago);
    }

    private static PagoDeCocheraDelMes Mapear(PagoDeCochera pago) =>
        new(pago.Id, pago.VehiculoId, pago.Mes, pago.Importe, pago.FechaHora, pago.Medio, pago.UsuarioId);

    private Usuario Actor =>
        _contexto.Usuario ?? throw new InvalidOperationException("No hay un usuario autenticado.");

    private Task<bool> YaSeRegistroAsync() =>
        _contexto.ClaveDeOperacion is Guid clave
            ? _bitacora.ExisteAsync(clave)
            : Task.FromResult(false);
}
