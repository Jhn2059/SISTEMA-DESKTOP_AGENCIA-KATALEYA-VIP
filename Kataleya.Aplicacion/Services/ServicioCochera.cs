using System.Text.Json;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

/// <summary>
/// Punto 75 (CDU-47): gestión de pagos de cochera.
/// </summary>
public sealed class ServicioCochera
{
    private const string OperacionRegistrarPago = "Registrar pago cochera";
    private const string OperacionListarPagos = "Listar pagos cochera";

    private readonly IRepositorioCochera _cochera;
    private readonly IRepositorioVehiculos _vehiculos;
    private readonly ServicioBitacora _bitacora;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IReloj _reloj;
    private readonly ContextoDeOperacion _contexto;

    public ServicioCochera(
        IRepositorioCochera cochera,
        IRepositorioVehiculos vehiculos,
        ServicioBitacora bitacora,
        IUnidadDeTrabajo unidadDeTrabajo,
        IReloj reloj,
        ContextoDeOperacion contexto)
    {
        _cochera = cochera ?? throw new ArgumentNullException(nameof(cochera));
        _vehiculos = vehiculos ?? throw new ArgumentNullException(nameof(vehiculos));
        _bitacora = bitacora ?? throw new ArgumentNullException(nameof(bitacora));
        _unidadDeTrabajo = unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    public async Task<PagoDeCochera> RegistrarPagoAsync(
        int vehiculoId,
        DateOnly mes,
        decimal monto,
        string formaPago,
        int usuarioId)
    {
        var vehiculo = await _vehiculos.BuscarAsync(vehiculoId)
            ?? throw new ReglaDeNegocioException("No se encontró el vehículo.", "vehiculoId");

        var medio = Enum.Parse<MedioPago>(formaPago, true);

        var pago = new PagoDeCochera(
            vehiculoId,
            mes,
            monto,
            DateTime.UtcNow,
            medio,
            usuarioId);

        await _cochera.RegistrarAsync(pago);

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
                OperacionRegistrarPago,
                null,
                null,
                null,
                JsonSerializer.Serialize(new { pago.Id, pago.VehiculoId, pago.Importe, pago.Medio })));
        });

        return pago;
    }

    public async Task<IReadOnlyList<PagoDeCochera>> ListarPagosDelMesAsync(
        DateOnly mes)
    {
        return await _cochera.ListarDelMesAsync(mes);
    }
}
