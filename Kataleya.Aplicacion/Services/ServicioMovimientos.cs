using System.Text.Json;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

/// <summary>
/// Punto 73 (CDU-45): registrar y consultar movimientos de dinero.
/// </summary>
public sealed class ServicioMovimientos
{
    private const string OperacionRegistrarMovimiento = "Registrar movimiento";
    private const string OperacionListarMovimientos = "Listar movimientos";

    private readonly IRepositorioMovimientos _movimientos;
    private readonly ServicioBitacora _bitacora;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IReloj _reloj;
    private readonly ContextoDeOperacion _contexto;

    public ServicioMovimientos(
        IRepositorioMovimientos movimientos,
        ServicioBitacora bitacora,
        IUnidadDeTrabajo unidadDeTrabajo,
        IReloj reloj,
        ContextoDeOperacion contexto)
    {
        _movimientos = movimientos ?? throw new ArgumentNullException(nameof(movimientos));
        _bitacora = bitacora ?? throw new ArgumentNullException(nameof(bitacora));
        _unidadDeTrabajo = unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    public async Task<MovimientoDeDinero> RegistrarAsync(
        AmbitoDelMovimiento ambito,
        TipoDeMovimientoDeDinero tipo,
        string concepto,
        decimal monto,
        MedioPago medio,
        OrigenDelMovimiento origen,
        int conductorId,
        int usuarioId)
    {
        if (conductorId <= 0 && ambito == AmbitoDelMovimiento.Conductor)
        {
            throw new ReglaDeNegocioException(
                "El movimiento de conductor requiere el conductor.",
                "conductorId");
        }

        var movimiento = new MovimientoDeDinero(
            ambito,
            tipo,
            concepto,
            monto,
            DateOnly.FromDateTime(DateTime.UtcNow),
            medio,
            origen,
            conductorId,
            conductorId, // vehiculoId
            usuarioId);

        await _movimientos.RegistrarAsync(movimiento);

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
                OperacionRegistrarMovimiento,
                null,
                null,
                null,
                JsonSerializer.Serialize(new { movimiento.Id, movimiento.Tipo, movimiento.Importe })));
        });

        return movimiento;
    }

    public async Task<(IReadOnlyList<MovimientoDeDinero> Items, int Total)> ListarPaginadoAsync(
        FiltroDeMovimientos filtro)
    {
        var items = await _movimientos.ListarAsync(filtro);
        var total = await _movimientos.ContarAsync(filtro);
        return (items, total);
    }
}
