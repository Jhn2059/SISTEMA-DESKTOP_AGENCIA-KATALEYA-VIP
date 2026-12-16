using Kataleya.Escritorio.Servicios;
using Kataleya.Movil.Features.Bitacora;
using Kataleya.Movil.Features.Configuracion;
using Kataleya.Movil.Features.CuadreDeVentas;
using Kataleya.Movil.Features.DetalleDePasaje;
using Kataleya.Movil.Features.ListaDePasajes;
using Kataleya.Movil.Features.PanelPrincipal;
using Kataleya.Movil.Features.RegistroDePasaje;
using Kataleya.Movil.Features.RegistroDiferido;
using Microsoft.Extensions.DependencyInjection;

namespace Kataleya.Movil.Servicios;

/// <summary>
/// Navegación del celular (Figura 94): el inicio de sesión es la raíz y encima va una sola
/// pantalla de la barra inferior (Panel, Registrar, Pasajes, Cuadre o una de «Más opciones»);
/// el detalle del pasaje se abre encima de la lista y «atrás» vuelve a ella.
/// </summary>
public sealed class NavegacionMovil : INavegacion
{
    private readonly IServiceProvider _servicios;

    public NavegacionMovil(IServiceProvider servicios) =>
        _servicios = servicios ?? throw new ArgumentNullException(nameof(servicios));

    private static INavigation Pila => Shell.Current.Navigation;

    public Task IrAlPanelAsync() => IrAPrincipalAsync<PanelPrincipalPage>();

    public Task IrAlInicioDeSesionAsync() => Pila.PopToRootAsync(false);

    // En el celular, las cuentas de usuario son una pestaña de Configuración.
    public Task IrAGestionDeUsuariosAsync() => IrAPrincipalAsync<ConfiguracionPage>();

    public Task IrARegistroDePasajeAsync() => IrAPrincipalAsync<RegistroDePasajePage>();

    public Task IrARegistroDeGrupoAsync() => IrAPrincipalAsync<RegistroDeGrupoPage>();

    public Task IrAListaDePasajesAsync() => IrAPrincipalAsync<ListaDePasajesPage>();

    public Task IrACuadreDeVentasAsync() => IrAPrincipalAsync<CuadreDeVentasPage>();

    public Task IrARegistroDiferidoAsync() => IrAPrincipalAsync<RegistroDiferidoPage>();

    public Task IrABitacoraAsync() => IrAPrincipalAsync<BitacoraPage>();

    public Task IrAConfiguracionAsync() => IrAPrincipalAsync<ConfiguracionPage>();

    public async Task IrADetalleDePasajeAsync(long idPasaje, long? grupoId)
    {
        var pagina = _servicios.GetRequiredService<DetalleDePasajePage>();
        pagina.Preparar(idPasaje, grupoId);
        await Pila.PushAsync(pagina);
    }

    public async Task IrAModificarGrupoAsync(long grupoId, Action<string>? alGuardar)
    {
        var pagina = _servicios.GetRequiredService<RegistroDeGrupoPage>();
        pagina.PrepararModificacion(grupoId, alGuardar);
        await Pila.PushAsync(pagina);
    }

    public Task VolverAsync() =>
        Pila.NavigationStack.Count > 1 ? Pila.PopAsync() : Task.CompletedTask;

    public Task CerrarModalAsync() =>
        Pila.ModalStack.Count > 0 ? Pila.PopModalAsync() : Task.CompletedTask;

    private async Task IrAPrincipalAsync<TPagina>() where TPagina : Page
    {
        var pila = Pila.NavigationStack;
        if (pila.Count == 2 && pila[1] is TPagina)
        {
            return; // ya está en esa pantalla
        }

        var pagina = _servicios.GetRequiredService<TPagina>();
        await Pila.PushAsync(pagina, false);

        // Cambia la pantalla principal como una pestaña: quedan solo el inicio de sesión y la nueva.
        foreach (var anterior in Pila.NavigationStack.Skip(1).Where(p => !ReferenceEquals(p, pagina)).ToList())
        {
            Pila.RemovePage(anterior);
        }
    }
}
