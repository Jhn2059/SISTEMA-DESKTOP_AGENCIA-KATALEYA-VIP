using Kataleya.Escritorio.Servicios;
using Kataleya.Escritorio.UIHelpers;
using Microsoft.Extensions.DependencyInjection;

namespace Kataleya.Movil;

public partial class App : Application
{
    private readonly AppShell _shell;

    public App(IServiceProvider servicios)
    {
        InitializeComponent();

        // Si la cuenta todavía no eligió tema, sigue el de Android (punto 27).
        var tema = servicios.GetRequiredService<TemaServicio>();
        tema.Iniciar(this);
        tema.TemaCambiado += (_, _) => RefrescoDeTema.RefrescarPaginasAbiertas();

        _shell = servicios.GetRequiredService<AppShell>();
    }

    protected override Window CreateWindow(IActivationState? activationState) =>
        new(_shell) { Title = "Kataleya" };
}
