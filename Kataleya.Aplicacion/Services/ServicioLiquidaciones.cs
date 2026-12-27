using System.Text.Json;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

/// <summary>
/// Punto 71-72 (CDU-43, CDU-44): procesar liquidaciones y cuadre de pagos.
/// </summary>
public sealed class ServicioLiquidaciones
{
    private const string OperacionGenerarLiquidacion = "Generar liquidacion";
    private const string OperacionProcesarCuadre = "Procesar cuadre";

    private readonly IRepositorioLiquidaciones _liquidaciones;
    private readonly IRepositorioConductores _conductores;
    private readonly IRepositorioUnidadesSalida _unidades;
    private readonly ServicioBitacora _bitacora;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IReloj _reloj;
    private readonly ContextoDeOperacion _contexto;

    public ServicioLiquidaciones(
        IRepositorioLiquidaciones liquidaciones,
        IRepositorioConductores conductores,
        IRepositorioUnidadesSalida unidades,
        ServicioBitacora bitacora,
        IUnidadDeTrabajo unidadDeTrabajo,
        IReloj reloj,
        ContextoDeOperacion contexto)
    {
        _liquidaciones = liquidaciones ?? throw new ArgumentNullException(nameof(liquidaciones));
        _conductores = conductores ?? throw new ArgumentNullException(nameof(conductores));
        _unidades = unidades ?? throw new ArgumentNullException(nameof(unidades));
        _bitacora = bitacora ?? throw new ArgumentNullException(nameof(bitacora));
        _unidadDeTrabajo = unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    public async Task<Liquidacion> GenerarAsync(long unidadSalidaId, int conductorId)
    {
        var unidad = await _unidades.BuscarAsync(unidadSalidaId)
            ?? throw new ReglaDeNegocioException("No se encontró la unidad de salida.", "unidadSalidaId");

        var conductor = await _conductores.BuscarAsync(conductorId)
            ?? throw new ReglaDeNegocioException("No se encontró el conductor.", "conductorId");

        var liquidacion = new Liquidacion(
            unidadSalidaId,
            conductorId,
            DateTime.UtcNow,
            0, 0, 0,      // cobradoEfectivo, cobradoYape, cobradoPlin
            0,              // cantidadPasajeros
            0, 0, 0, 0,    // comisionPorPasajero, entregadoEfectivo, entregadoYape, entregadoPlin
            conductorId);   // usuarioId

        var existente = await _liquidaciones.BuscarPorUnidadAsync(unidadSalidaId);
        if (existente != null)
        {
            throw new ReglaDeNegocioException(
                "Ya existe una liquidación para esta unidad.",
                "unidadSalidaId");
        }

        var id = await _liquidaciones.RegistrarAsync(liquidacion);

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
                OperacionGenerarLiquidacion,
                null,
                null,
                null,
                JsonSerializer.Serialize(new { liquidacion.Id, unidadSalidaId, conductorId })));
        });

        return liquidacion;
    }

    public async Task<(IReadOnlyList<Liquidacion> Items, int TotalConductor)> ListarPorConductorAsync(
        int conductorId,
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo)
    {
        var items = await _liquidaciones.ListarPorConductorAsync(conductorId, desdeUtc, hastaUtcExclusivo);
        var total = items.Count;
        return (items, total);
    }

    public async Task<(IReadOnlyList<(string NombreConductor, decimal Total)> Items, int TotalRegistro)> ProcesarCuadreAsync(DateOnly fecha)
    {
        var unidades = await _liquidaciones.ListarUnidadesPorLiquidarAsync();
        var totalReg = unidades.Count;
        var listas = new List<(string NombreConductor, decimal Total)>();

        foreach (var item in unidades)
        {
            var conductor = await _conductores.BuscarAsync(item.ConductorId);
            if (conductor == null) continue;

            listas.Add((conductor.NombreCompleto, 0)); // Placeholder
        }

        return (listas.AsReadOnly(), totalReg);
    }
}
