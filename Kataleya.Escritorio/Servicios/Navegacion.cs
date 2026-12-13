using Kataleya.Escritorio.Components.Layout;
using Kataleya.Escritorio.Features.Bitacora;
using Kataleya.Escritorio.Features.Configuracion;
using Kataleya.Escritorio.Features.CuadreDeVentas;
using Kataleya.Escritorio.Features.DetalleDePasaje;
using Kataleya.Escritorio.Features.GestionDeUsuarios;
using Kataleya.Escritorio.Features.ListaDePasajes;
using Kataleya.Escritorio.Features.PanelPrincipal;
using Kataleya.Escritorio.Features.RegistroDePasaje;
using Kataleya.Escritorio.Features.RegistroDiferido;
using Microsoft.Extensions.DependencyInjection;

namespace Kataleya.Escritorio.Servicios;

public sealed class Navegacion : INavegacion
{
    private readonly IServiceProvider _servicios;

    public Navegacion(IServiceProvider servicios) =>
        _servicios = servicios ?? throw new ArgumentNullException(nameof(servicios));

    public async Task IrAlPanelAsync()
    {
        var existente = Shell.Current.Navigation.NavigationStack
            .OfType<PanelPrincipalPage>()
            .LastOrDefault();

        if (existente is not null)
        {
            await LlevarAlTopeAsync(existente);
            return;
        }

        var pagina = _servicios.GetRequiredService<PanelPrincipalPage>();
        Preparar(pagina);

        await Shell.Current.Navigation.PushAsync(pagina);
    }

    public Task IrAlInicioDeSesionAsync() =>
        Shell.Current.Navigation.PopToRootAsync();

    public async Task IrAGestionDeUsuariosAsync()
    {
        var pagina = _servicios.GetRequiredService<GestionDeUsuariosPage>();
        Preparar(pagina);
        await Shell.Current.Navigation.PushAsync(pagina);
    }

    public Task IrARegistroDePasajeAsync() =>
        NavegarAsync<RegistroDePasajePage>();

    public Task IrARegistroDeGrupoAsync() =>
        NavegarAsync<RegistroDeGrupoPage>();

    public Task IrAListaDePasajesAsync() =>
        NavegarAsync<ListaDePasajesPage>();

    public Task IrACuadreDeVentasAsync() =>
        NavegarAsync<CuadreDeVentasPage>();

    public Task IrARegistroDiferidoAsync() =>
        NavegarAsync<RegistroDiferidoPage>();

    public Task IrABitacoraAsync() =>
        NavegarAsync<BitacoraPage>();

    public Task IrAConfiguracionAsync() =>
        NavegarAsync<ConfiguracionPage>();

    public async Task IrADetalleDePasajeAsync(long idPasaje, long? grupoId)
    {
        var pagina = _servicios.GetRequiredService<DetalleDePasajePage>();
        pagina.Preparar(idPasaje, grupoId);
        Preparar(pagina);
        await Shell.Current.Navigation.PushAsync(pagina);
    }

    private async Task NavegarAsync<TPagina>() where TPagina : ContentPage
    {
        var existente = Shell.Current.Navigation.NavigationStack
            .OfType<TPagina>()
            .LastOrDefault();

        if (existente is not null)
        {
            await LlevarAlTopeAsync(existente);
            return;
        }

        var pagina = _servicios.GetRequiredService<TPagina>();
        Preparar(pagina);
        await Shell.Current.Navigation.PushAsync(pagina);
    }

    // Las pantallas navegan con su propia barra lateral: el botón «atrás» de Shell
    // aparecía sobre el logo, así que se oculta en todas, como ya se hacía en el panel.
    private static void Preparar(ContentPage pagina)
    {
        Shell.SetBackButtonBehavior(pagina, new BackButtonBehavior
        {
            IsVisible = false,
            IsEnabled = false
        });
        LienzoEscalado.Adaptar(pagina);
    }

    private static async Task LlevarAlTopeAsync(Page pagina)
    {
        while (Shell.Current.Navigation.NavigationStack.Count > 1)
        {
            var pila = Shell.Current.Navigation.NavigationStack;

            if (ReferenceEquals(pila[^1], pagina))
            {
                return;
            }

            await Shell.Current.Navigation.PopAsync();
        }
    }

    public Task VolverAsync() =>
        Shell.Current.Navigation.PopAsync();

    public Task CerrarModalAsync() =>
        Shell.Current.Navigation.PopModalAsync();
}
