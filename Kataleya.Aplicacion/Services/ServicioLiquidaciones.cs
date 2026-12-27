using System.Globalization;
using System.Text.Json;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Aplicacion.Time;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

/// <summary>CDU-32 (punto 65): lo cobrado menos la comisión, que se entrega al conductor.</summary>
public sealed class ServicioLiquidaciones
{
    private const string OperacionLiquidar = "Liquidar al conductor";

    private readonly IRepositorioLiquidaciones _liquidaciones;
    private readonly IRepositorioUnidadesSalida _unidades;
    private readonly IRepositorioConductores _conductores;
    private readonly IRepositorioVehiculos _vehiculos;
    private readonly ServicioParametros _servicioParametros;
    private readonly LectorDePasajeros _lector;
    private readonly ServicioMovimientos _movimientos;
    private readonly ServicioBitacora _bitacora;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IReloj _reloj;
    private readonly ContextoDeOperacion _contexto;

    public ServicioLiquidaciones(
        IRepositorioLiquidaciones liquidaciones,
        IRepositorioUnidadesSalida unidades,
        IRepositorioConductores conductores,
        IRepositorioVehiculos vehiculos,
        ServicioParametros servicioParametros,
        LectorDePasajeros lector,
        ServicioMovimientos movimientos,
        ServicioBitacora bitacora,
        IUnidadDeTrabajo unidadDeTrabajo,
        IReloj reloj,
        ContextoDeOperacion contexto)
    {
        _liquidaciones = liquidaciones ?? throw new ArgumentNullException(nameof(liquidaciones));
        _unidades = unidades ?? throw new ArgumentNullException(nameof(unidades));
        _conductores = conductores ?? throw new ArgumentNullException(nameof(conductores));
        _vehiculos = vehiculos ?? throw new ArgumentNullException(nameof(vehiculos));
        _servicioParametros = servicioParametros ?? throw new ArgumentNullException(nameof(servicioParametros));
        _lector = lector ?? throw new ArgumentNullException(nameof(lector));
        _movimientos = movimientos ?? throw new ArgumentNullException(nameof(movimientos));
        _bitacora = bitacora ?? throw new ArgumentNullException(nameof(bitacora));
        _unidadDeTrabajo = unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    /// <summary>Las unidades que ya salieron y todavía no tienen liquidación.</summary>
    public Task<IReadOnlyList<UnidadPorLiquidar>> ListarPorLiquidarAsync() =>
        _liquidaciones.ListarUnidadesPorLiquidarAsync();

    /// <summary>
    /// Calcula la liquidación sin guardarla. Si ya se liquidó, devuelve lo que se guardó, que no se
    /// recalcula (OP-4).
    /// </summary>
    public async Task<PreparacionDeLiquidacion> PrepararAsync(long unidadId)
    {
        var calculo = await CalcularAsync(unidadId);
        var datos = await _liquidaciones.BuscarPorUnidadAsync(unidadId) ?? Construir(calculo, []);

        return new PreparacionDeLiquidacion(
            calculo.Unidad.Id,
            calculo.Unidad.Numero,
            calculo.Conductor.Id,
            ServicioSalidas.ConVehiculo(calculo.Conductor, calculo.Vehiculo),
            calculo.Unidad.FechaHoraSalida,
            calculo.Unidad.FechaHoraSalidaReal,
            datos.CantidadPasajeros,
            datos.CobradoEfectivo,
            datos.CobradoYape,
            datos.CobradoPlin,
            datos.ComisionPorPasajero,
            datos.Comision,
            datos.Diferencia,
            calculo.Pasajeros.Lista);
    }

    /// <summary>
    /// Guarda la liquidación, que ya no cambia (RN-75), y la comisión como ingreso de la oficina.
    /// </summary>
    public async Task<LiquidacionDelConductor> LiquidarAsync(
        long unidadId,
        IReadOnlyList<PagoSolicitado>? entregas)
    {
        if (await _liquidaciones.BuscarPorUnidadAsync(unidadId) is Liquidacion guardada)
        {
            return await YaSeRegistroAsync()
                ? MapeadorDelConductor.Liquidacion(guardada)
                : throw new ReglaDeNegocioException(
                    "La salida ya se liquidó y no cambia.",
                    "unidad",
                    "RN-75");
        }

        var pagos = PagosDelDinero.Validar(entregas);
        var calculo = await CalcularAsync(unidadId);
        var liquidacion = Construir(calculo, pagos);

        if (liquidacion.Diferencia >= 0)
        {
            PagosDelDinero.ExigirSuma(
                pagos,
                liquidacion.Diferencia,
                "La entrega no suma la diferencia.");
        }
        else if (pagos.Count > 0)
        {
            throw new ReglaDeNegocioException(
                $"El conductor debe {PagosDelDinero.Soles(-liquidacion.Diferencia)}: no hay nada que entregarle.",
                "pagos",
                "PA-66");
        }

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            liquidacion.AsignarId(await _liquidaciones.RegistrarAsync(liquidacion));

            var concepto = ConceptoDeLaComision(calculo);
            foreach (var (medio, importe) in RepartirComision(liquidacion))
            {
                await _movimientos.RegistrarAutomaticoAsync(new SolicitudDeMovimiento(
                    AmbitoDelMovimiento.Oficina,
                    TipoDeMovimientoDeDinero.Ingreso,
                    concepto,
                    importe,
                    ZonaHorariaLima.FechaLocal(liquidacion.FechaHora),
                    medio,
                    calculo.Conductor.Id,
                    calculo.Vehiculo?.Id));
            }

            await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
                OperacionLiquidar,
                null,
                null,
                null,
                JsonSerializer.Serialize(MapeadorDelConductor.Liquidacion(liquidacion))));
        });

        return MapeadorDelConductor.Liquidacion(liquidacion);
    }

    private async Task<Calculo> CalcularAsync(long unidadId)
    {
        var unidad = await _unidades.BuscarAsync(unidadId)
            ?? throw new ReglaDeNegocioException("No se encontró la unidad de salida.", "unidad");
        if (unidad.FechaHoraSalidaReal is null || unidad.ConductorId is not int conductorId)
        {
            throw new ReglaDeNegocioException(
                "La unidad todavía no salió: no se puede liquidar.",
                "unidad",
                "RN-58");
        }

        var conductor = await _conductores.BuscarAsync(conductorId)
            ?? throw new ReglaDeNegocioException("No se encontró el conductor.", "conductorId");
        var vehiculo = unidad.VehiculoId is int vehiculoId
            ? await _vehiculos.BuscarAsync(vehiculoId)
            : null;

        return new Calculo(
            unidad,
            conductor,
            vehiculo,
            await _lector.LeerAsync(unidad),
            await _liquidaciones.ObtenerCobradoDeLaUnidadAsync(unidadId),
            await _servicioParametros.ObtenerComisionPorPasajeroAsync());
    }

    private Liquidacion Construir(Calculo calculo, IReadOnlyList<PagoSolicitado> pagos) =>
        new(
            calculo.Unidad.Id,
            calculo.Conductor.Id,
            _reloj.Ahora,
            calculo.Pasajeros.Repartir(calculo.Cobrado.Efectivo),
            calculo.Pasajeros.Repartir(calculo.Cobrado.Yape),
            calculo.Pasajeros.Repartir(calculo.Cobrado.Plin),
            calculo.Unidad.PasajerosAlSalir ?? 0,
            calculo.ComisionPorPasajero,
            PagosDelDinero.De(pagos, MedioPago.Efectivo),
            PagosDelDinero.De(pagos, MedioPago.Yape),
            PagosDelDinero.De(pagos, MedioPago.Plin),
            Actor.Id);

    /// <summary>
    /// La comisión queda en el medio en que la agencia la retuvo: lo cobrado menos lo entregado por
    /// cada uno. Si se entregó por un medio más de lo cobrado en él, va entera en efectivo.
    /// </summary>
    private static IReadOnlyList<(MedioPago Medio, decimal Importe)> RepartirComision(
        Liquidacion liquidacion)
    {
        if (liquidacion.Comision <= 0)
        {
            return [];
        }

        (MedioPago Medio, decimal Importe)[] retenido =
        [
            (MedioPago.Efectivo, liquidacion.CobradoEfectivo - liquidacion.EntregadoEfectivo),
            (MedioPago.Yape, liquidacion.CobradoYape - liquidacion.EntregadoYape),
            (MedioPago.Plin, liquidacion.CobradoPlin - liquidacion.EntregadoPlin)
        ];

        return retenido.All(item => item.Importe >= 0) &&
               retenido.Sum(item => item.Importe) == liquidacion.Comision
            ? retenido.Where(item => item.Importe > 0).ToList()
            : [(MedioPago.Efectivo, liquidacion.Comision)];
    }

    private static string ConceptoDeLaComision(Calculo calculo)
    {
        var salida = ZonaHorariaLima.AHoraLocal(calculo.Unidad.FechaHoraSalida)
            .ToString("dd/MM/yyyy H:mm", CultureInfo.InvariantCulture);
        return $"Comisión de la Unidad {calculo.Unidad.Numero} del {salida}: " +
            ServicioSalidas.ConVehiculo(calculo.Conductor, calculo.Vehiculo);
    }

    private sealed record Calculo(
        UnidadDeSalida Unidad,
        Conductor Conductor,
        Vehiculo? Vehiculo,
        PasajerosDeLaUnidad Pasajeros,
        CobradoDeLaUnidad Cobrado,
        decimal ComisionPorPasajero);

    private Usuario Actor =>
        _contexto.Usuario ?? throw new InvalidOperationException("No hay un usuario autenticado.");

    private Task<bool> YaSeRegistroAsync() =>
        _contexto.ClaveDeOperacion is Guid clave
            ? _bitacora.ExisteAsync(clave)
            : Task.FromResult(false);
}
