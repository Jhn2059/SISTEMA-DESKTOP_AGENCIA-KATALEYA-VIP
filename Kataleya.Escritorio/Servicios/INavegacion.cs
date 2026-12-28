namespace Kataleya.Escritorio.Servicios;

public interface INavegacion
{
    /// <summary>El conductor entra solo desde el celular (CD-3).</summary>
    bool AdmiteConductor { get; }

    /// <summary>El Soporte entra solo desde la laptop (IU-P11).</summary>
    bool AdmiteSoporte { get; }

    Task IrAlPanelAsync();

    /// <summary>Abre la pantalla de una opción del menú (panel, pasajes, salidas-del-dia…).</summary>
    Task IrAOpcionAsync(string opcion);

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
