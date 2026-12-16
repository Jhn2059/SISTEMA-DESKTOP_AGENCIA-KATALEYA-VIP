namespace Kataleya.Escritorio.Servicios;

public interface INavegacion
{
    Task IrAlPanelAsync();

    Task IrAlInicioDeSesionAsync();

    Task IrAGestionDeUsuariosAsync();

    Task IrARegistroDePasajeAsync();

    Task IrARegistroDeGrupoAsync();

    Task IrAListaDePasajesAsync();

    Task IrACuadreDeVentasAsync();

    Task IrARegistroDiferidoAsync();

    Task IrABitacoraAsync();

    Task IrAConfiguracionAsync();

    Task IrADetalleDePasajeAsync(long idPasaje, long? grupoId);

    /// <summary>Abre el registro de grupo con los datos de un grupo guardado, para modificarlo (RF-31).</summary>
    Task IrAModificarGrupoAsync(long grupoId, Action<string>? alGuardar);

    Task VolverAsync();

    Task CerrarModalAsync();
}
