using System.Text.Json;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Aplicacion.Time;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

/// <summary>CDU-33 y CDU-36 (punto 66): los ingresos y egresos, y el dinero del mes.</summary>
public sealed class ServicioMovimientos
{
    private const string OperacionRegistrar = "Registrar movimiento";

    private readonly IRepositorioMovimientos _movimientos;
    private readonly IRepositorioConductores _conductores;
    private readonly IRepositorioVehiculos _vehiculos;
    private readonly ServicioParametros _servicioParametros;
    private readonly ServicioBitacora _bitacora;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IReloj _reloj;
    private readonly ContextoDeOperacion _contexto;

    public ServicioMovimientos(
        IRepositorioMovimientos movimientos,
        IRepositorioConductores conductores,
        IRepositorioVehiculos vehiculos,
        ServicioParametros servicioParametros,
        ServicioBitacora bitacora,
        IUnidadDeTrabajo unidadDeTrabajo,
        IReloj reloj,
        ContextoDeOperacion contexto)
    {
        _movimientos = movimientos ?? throw new ArgumentNullException(nameof(movimientos));
        _conductores = conductores ?? throw new ArgumentNullException(nameof(conductores));
        _vehiculos = vehiculos ?? throw new ArgumentNullException(nameof(vehiculos));
        _servicioParametros = servicioParametros ?? throw new ArgumentNullException(nameof(servicioParametros));
        _bitacora = bitacora ?? throw new ArgumentNullException(nameof(bitacora));
        _unidadDeTrabajo = unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    /// <summary>Registra un movimiento a mano: monto mayor que cero y fecha no futura.</summary>
    public async Task<MovimientoDelDinero> RegistrarAsync(SolicitudDeMovimiento solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        PagosDelDinero.ValidarMedio(solicitud.Medio);
        var movimiento = Construir(solicitud, OrigenDelMovimiento.Manual);

        if (solicitud.Fecha > ZonaHorariaLima.FechaLocal(_reloj.Ahora))
        {
            throw new ReglaDeNegocioException("La fecha no puede ser futura.", "fecha");
        }

        if (solicitud.ConductorId is int conductorId &&
            await _conductores.BuscarAsync(conductorId) is null)
        {
            throw new ReglaDeNegocioException("Elija un conductor válido.", "conductorId");
        }

        if (solicitud.VehiculoId is int vehiculoId)
        {
            var vehiculo = await _vehiculos.BuscarAsync(vehiculoId)
                ?? throw new ReglaDeNegocioException("Elija un vehículo válido.", "vehiculoId");
            if (solicitud.Ambito == AmbitoDelMovimiento.VehiculoDeLaEmpresa &&
                vehiculo.Titular != TitularDelVehiculo.DeLaEmpresa)
            {
                throw new ReglaDeNegocioException("Elija un vehículo de la empresa.", "vehiculoId");
            }
        }

        if (await YaSeRegistroAsync() && await BuscarRegistradoAsync(movimiento) is { } registrado)
        {
            return Mapear(registrado);
        }

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            movimiento.AsignarId(await _movimientos.RegistrarAsync(movimiento));
            await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
                OperacionRegistrar,
                null,
                null,
                null,
                JsonSerializer.Serialize(Mapear(movimiento))));
        });

        return Mapear(movimiento);
    }

    /// <summary>
    /// IE-2: las comisiones, la cochera, los reingresos y las multas entran solos. Se llama dentro
    /// de la transacción de la operación que lo origina, que es la que queda en la bitácora.
    /// </summary>
    public async Task RegistrarAutomaticoAsync(SolicitudDeMovimiento solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var concepto = solicitud.Concepto.Length > MovimientoDeDinero.LongitudMaximaConcepto
            ? solicitud.Concepto[..MovimientoDeDinero.LongitudMaximaConcepto]
            : solicitud.Concepto;
        await _movimientos.RegistrarAsync(
            Construir(solicitud with { Concepto = concepto }, OrigenDelMovimiento.Automatico));
    }

    /// <summary>Los movimientos del periodo, de 50 en 50 (OP-2).</summary>
    public async Task<IReadOnlyList<MovimientoDelDinero>> ConsultarAsync(FiltroDeMovimientos filtro)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        if (filtro.Desde > filtro.Hasta)
        {
            throw new ReglaDeNegocioException(
                "La fecha 'Desde' no puede ser posterior a 'Hasta'.",
                "desde");
        }

        if (filtro.Pagina < 1)
        {
            throw new ReglaDeNegocioException("La página debe ser mayor que cero.", "pagina");
        }

        return (await _movimientos.ListarAsync(filtro)).Select(Mapear).ToList();
    }

    /// <summary>OP-3 y OP-4: lo suma la base al pedirlo; no se guarda.</summary>
    public async Task<DineroDelMes> ObtenerDineroDelMesAsync(DateOnly mes) =>
        await _movimientos.ObtenerDineroDelMesAsync(
            PagoDeCochera.MesDe(mes),
            await _servicioParametros.ObtenerMensualidadDeCocheraAsync());

    private MovimientoDeDinero Construir(SolicitudDeMovimiento solicitud, OrigenDelMovimiento origen) =>
        ReglasDelDominio.Aplicar(() => new MovimientoDeDinero(
            solicitud.Ambito,
            solicitud.Tipo,
            solicitud.Concepto,
            solicitud.Importe,
            solicitud.Fecha,
            solicitud.Medio,
            origen,
            solicitud.ConductorId,
            solicitud.VehiculoId,
            Actor.Id));

    private async Task<MovimientoDeDinero?> BuscarRegistradoAsync(MovimientoDeDinero movimiento)
    {
        var delDia = await _movimientos.ListarAsync(new FiltroDeMovimientos(
            movimiento.Fecha,
            movimiento.Fecha,
            movimiento.Ambito,
            movimiento.Tipo));
        return delDia.FirstOrDefault(item =>
            item.Concepto == movimiento.Concepto &&
            item.Importe == movimiento.Importe &&
            item.Medio == movimiento.Medio);
    }

    private static MovimientoDelDinero Mapear(MovimientoDeDinero movimiento) =>
        new(
            movimiento.Id,
            movimiento.Ambito,
            movimiento.Tipo,
            movimiento.Concepto,
            movimiento.Importe,
            movimiento.Fecha,
            movimiento.Medio,
            movimiento.Origen,
            movimiento.ConductorId,
            movimiento.VehiculoId);

    private Usuario Actor =>
        _contexto.Usuario ?? throw new InvalidOperationException("No hay un usuario autenticado.");

    private Task<bool> YaSeRegistroAsync() =>
        _contexto.ClaveDeOperacion is Guid clave
            ? _bitacora.ExisteAsync(clave)
            : Task.FromResult(false);
}
