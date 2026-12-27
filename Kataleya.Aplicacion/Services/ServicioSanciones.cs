using System.Text.Json;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

/// <summary>
/// Punto 76 (CDU-48): registro y consulta de sanciones a conductores.
/// </summary>
public sealed class ServicioSanciones
{
    private const string OperacionRegistrarSancion = "Registrar sancion";
    private const string OperacionListarSanciones = "Listar sanciones";

    private readonly IRepositorioSanciones _sanciones;
    private readonly IRepositorioConductores _conductores;
    private readonly ServicioBitacora _bitacora;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IReloj _reloj;
    private readonly ContextoDeOperacion _contexto;

    public ServicioSanciones(
        IRepositorioSanciones sanciones,
        IRepositorioConductores conductores,
        ServicioBitacora bitacora,
        IUnidadDeTrabajo unidadDeTrabajo,
        IReloj reloj,
        ContextoDeOperacion contexto)
    {
        _sanciones = sanciones ?? throw new ArgumentNullException(nameof(sanciones));
        _conductores = conductores ?? throw new ArgumentNullException(nameof(conductores));
        _bitacora = bitacora ?? throw new ArgumentNullException(nameof(bitacora));
        _unidadDeTrabajo = unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    public async Task<Sancion> RegistrarAsync(
        int conductorId,
        string motivo,
        TipoDeSancion tipo,
        short dias,
        decimal? importe,
        int usuarioId)
    {
        var conductor = await _conductores.BuscarAsync(conductorId)
            ?? throw new ReglaDeNegocioException("No se encontró el conductor.", "conductorId");

        var sancion = new Sancion(
            conductorId,
            tipo,
            motivo,
            DateOnly.FromDateTime(DateTime.UtcNow),
            importe,
            dias,
            false, // multaPagada
            null,  // turnoId
            usuarioId);

        await _sanciones.RegistrarAsync(sancion);

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
                OperacionRegistrarSancion,
                null,
                null,
                null,
                JsonSerializer.Serialize(new { sancion.Id, conductorId, sancion.Motivo, sancion.Tipo, sancion.Importe })));
        });

        return sancion;
    }

    public async Task<(IReadOnlyList<Sancion> Items, int Total)> ListarPorConductorAsync(
        int conductorId,
        int pagina = 1,
        int tamano = 20)
    {
        var items = await _sanciones.ListarPorConductorAsync(conductorId, pagina);
        var total = await _sanciones.ContarPorConductorAsync(conductorId);
        return (items, total);
    }
}
