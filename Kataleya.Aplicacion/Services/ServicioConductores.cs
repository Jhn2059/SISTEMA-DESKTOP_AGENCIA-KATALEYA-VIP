using System.Text.Json;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

/// <summary>
/// Punto 69 (CDU-40): listado y búsqueda de conductores.
/// </summary>
public sealed class ServicioConductores
{
    private const string OperacionListarConductores = "Listar conductores";
    private const string OperacionBuscarConductor = "Buscar conductor";

    private readonly IRepositorioConductores _conductores;
    private readonly ServicioBitacora _bitacora;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IReloj _reloj;
    private readonly ContextoDeOperacion _contexto;

    public ServicioConductores(
        IRepositorioConductores conductores,
        ServicioBitacora bitacora,
        IUnidadDeTrabajo unidadDeTrabajo,
        IReloj reloj,
        ContextoDeOperacion contexto)
    {
        _conductores = conductores ?? throw new ArgumentNullException(nameof(conductores));
        _bitacora = bitacora ?? throw new ArgumentNullException(nameof(bitacora));
        _unidadDeTrabajo = unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    public async Task<IReadOnlyList<Conductor>> ListarAsync()
    {
        return await _conductores.ListarAsync();
    }

    public async Task<Conductor?> BuscarPorDocumentoAsync(TipoDocumento tipo, string numeroDocumento)
    {
        return await _conductores.BuscarPorDocumentoAsync(tipo, numeroDocumento);
    }

    public async Task<Conductor?> BuscarDelDiaAsync(DateOnly fecha, short sedeId)
    {
        // El repositorio no tiene este método directamente, usamos Listar y filtramos
        var conductores = await _conductores.ListarAsync();
        return conductores.FirstOrDefault(c => c.EstaActivo);
    }

    public async Task<(IReadOnlyList<Conductor> Items, int Total)> ListarPaginadoAsync(
        int pagina = 1,
        int tamano = 20)
    {
        var items = await _conductores.ListarAsync();
        var total = items.Count;
        var skip = (pagina - 1) * tamano;
        return (items.Skip(skip).Take(tamano).ToList().AsReadOnly(), total);
    }

    public async Task ActualizarEstadoAsync(int conductorId, EstadoConductor nuevoEstado)
    {
        var conductor = await _conductores.BuscarAsync(conductorId)
            ?? throw new ReglaDeNegocioException("No se encontró el conductor.", "conductorId");

        var conductorActualizado = new Conductor(
            conductor.NombreCompleto,
            conductor.TipoDocumento,
            conductor.NumeroDocumento,
            conductor.Telefono,
            conductor.Tipo,
            conductor.LicenciaNumero,
            conductor.LicenciaCategoria,
            conductor.LicenciaVencimiento,
            conductor.ContratoHasta,
            conductor.VehiculoId);

        await _conductores.ActualizarAsync(conductorActualizado);

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
                OperacionListarConductores,
                null,
                null,
                null,
                JsonSerializer.Serialize(new { conductorId, nuevoEstado })));
        });
    }
}
