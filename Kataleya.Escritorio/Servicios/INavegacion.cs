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

    Task VolverAsync();

    Task CerrarModalAsync();
}
