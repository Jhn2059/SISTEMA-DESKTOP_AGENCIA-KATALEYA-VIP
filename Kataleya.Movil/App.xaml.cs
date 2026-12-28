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

        servicios.GetRequiredService<VigilanteDeSesion>().Iniciar(Dispatcher);
        _shell = servicios.GetRequiredService<AppShell>();
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var ventana = new Window(_shell) { Title = "Kataleya" };
        // En segundo plano el reloj se detiene: al volver se revisa si la sesión ya debía cerrarse.
        ventana.Resumed += async (_, _) => await (VigilanteDeSesion.Actual?.RevisarAsync() ?? Task.CompletedTask);
        return ventana;
    }
}
