using System.Text.Json;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

/// <summary>
/// Punto 70 (CDU-41): gestión de datos del conductor (consulta y actualización de perfil).
/// </summary>
public sealed class ServicioDelConductor
{
    private const string OperacionActualizarPerfil = "Actualizar perfil conductor";

    private readonly IRepositorioConductores _conductores;
    private readonly ServicioBitacora _bitacora;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IReloj _reloj;
    private readonly ContextoDeOperacion _contexto;

    public ServicioDelConductor(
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

    public async Task<Conductor> ObtenerPerfilAsync(int conductorId)
    {
        var conductor = await _conductores.BuscarAsync(conductorId)
            ?? throw new ReglaDeNegocioException("No se encontró el conductor.", "conductorId");
        return conductor;
    }

    public async Task ActualizarPerfilAsync(int conductorId, string nombreCompleto, TipoDocumento tipoDocumento, string numeroDocumento)
    {
        var conductor = await _conductores.BuscarAsync(conductorId)
            ?? throw new ReglaDeNegocioException("No se encontró el conductor.", "conductorId");

        // Crear un nuevo conductor con los datos actualizados usando el constructor interno
        // A través del repositorio, los cambios se persistirán en BD
        var conductorActualizado = new Conductor(
            nombreCompleto,
            tipoDocumento,
            numeroDocumento,
            conductor.Telefono, // Mantener el teléfono existente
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
                OperacionActualizarPerfil,
                null,
                null,
                null,
                JsonSerializer.Serialize(new { conductorId, nombreCompleto, tipoDocumento, numeroDocumento })));
        });
    }

    public async Task ActualizarDocumentoAsync(int conductorId, TipoDocumento tipoDocumento, string numeroDocumento)
    {
        var conductor = await _conductores.BuscarAsync(conductorId)
            ?? throw new ReglaDeNegocioException("No se encontró el conductor.", "conductorId");

        var conductorActualizado = new Conductor(
            conductor.NombreCompleto, // Mantener nombre completo existente
            tipoDocumento,
            numeroDocumento,
            conductor.Telefono, // Mantener teléfono existente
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
                "Actualizar documento conductor",
                null,
                null,
                null,
                JsonSerializer.Serialize(new { conductorId, tipoDocumento, numeroDocumento })));
        });
    }
}
