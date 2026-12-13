using Kataleya.Escritorio.Components.Layout;
using Kataleya.Escritorio.Features.Autenticacion.InicioDeSesion;
using Kataleya.Escritorio.Features.PanelPrincipal;
using Kataleya.Escritorio.Features.RegistroDePasaje;
using Kataleya.Escritorio.Features.RegistroDiferido;
using Kataleya.Escritorio.Servicios;
using Microsoft.Extensions.DependencyInjection;

namespace Kataleya.Escritorio;

public partial class AppShell : Shell
{
    public AppShell(InicioDeSesionPage inicioDeSesion, IServiceProvider servicios, INavegacion navegacion)
    {
        InitializeComponent();

        var depuracion = Environment.GetEnvironmentVariable("KATALEYA_DEBUG");
        if (depuracion?.ToLowerInvariant() == "auto")
        {
            var panel = servicios.GetRequiredService<PanelPrincipalPage>();
            LienzoEscalado.Adaptar(panel);
            ContenidoInicial.Content = panel;
            Dispatcher.DispatchDelayed(TimeSpan.FromSeconds(3), async () =>
                await navegacion.IrARegistroDePasajeAsync());
            return;
        }

        if (!string.IsNullOrWhiteSpace(depuracion))
        {
            ContentPage? pagina = depuracion.ToLowerInvariant() switch
            {
                "registro" => servicios.GetRequiredService<RegistroDePasajePage>(),
                "grupo" => servicios.GetRequiredService<RegistroDeGrupoPage>(),
                "diferido" => servicios.GetRequiredService<RegistroDiferidoPage>(),
                _ => null
            };

            if (pagina is not null)
            {
                if (Environment.GetEnvironmentVariable("KATALEYA_ESCALA") != "0")
                {
                    LienzoEscalado.Adaptar(pagina);
                }

                ContenidoInicial.Content = pagina;
                return;
            }
        }

        ContenidoInicial.Content = inicioDeSesion;
        LienzoEscalado.Adaptar(inicioDeSesion);
    }
}
