using Kataleya.Cliente;
using Kataleya.Escritorio.Servicios;
using Kataleya.Escritorio.UIHelpers;
using Microsoft.Extensions.DependencyInjection;

namespace Kataleya.Escritorio;

public partial class App : Application
{
    private readonly AppShell _shell;

    public App(IServiceProvider servicios)
    {
        InitializeComponent();
        var tema = servicios.GetRequiredService<TemaServicio>();
        tema.Iniciar(this);
        tema.TemaCambiado += (_, _) =>
        {
            RefrescoDeTema.RefrescarPaginasAbiertas();

            var cuenta = servicios.GetRequiredService<ClienteApi>().CuentaActual;
            if (cuenta is not null && tema.TemaElegido is { } elegido)
            {
                _ = servicios.GetRequiredService<ClienteApi>()
                    .GuardarTemaAsync(cuenta.Id, elegido);
            }
        };
        // Punto 47: los registros diferidos escritos sin conexión se envían al volver el internet
        // o cuando inicia sesión un Administrador.
        servicios.GetRequiredService<EnvioDeDiferidos>().Iniciar();
        servicios.GetRequiredService<VigilanteDeSesion>().Iniciar(Dispatcher);
        _shell = servicios.GetRequiredService<AppShell>();
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        // Mínimo pensado para laptops de 1366x768 (con barra de tareas quedan ~720 px de alto);
        // el lienzo escalado ajusta el diseño a lo que haya disponible.
        var ventana = new Window(_shell)
        {
            Title = "Kataleya",
            Width = 1366,
            Height = 768,
            MinimumWidth = 1024,
            MinimumHeight = 600,
            TitleBar = BarraDeTitulo.Crear()
        };
#if WINDOWS
        ventana.HandlerChanged += (_, _) =>
        {
            if (ventana.Handler?.PlatformView is Microsoft.UI.Xaml.Window nativa &&
                nativa.AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presentador)
            {
                presentador.Maximize();
            }
        };

        // CDU-15 A11: cada clic o tecla cuenta como uso, aunque otro control ya lo haya atendido.
        ventana.Created += (_, _) =>
        {
            if (ventana.Handler?.PlatformView is Microsoft.UI.Xaml.Window { Content: { } contenido })
            {
                contenido.AddHandler(
                    Microsoft.UI.Xaml.UIElement.PointerPressedEvent,
                    new Microsoft.UI.Xaml.Input.PointerEventHandler((_, _) => VigilanteDeSesion.Actual?.AnotarUso()),
                    handledEventsToo: true);
                contenido.AddHandler(
                    Microsoft.UI.Xaml.UIElement.KeyDownEvent,
                    new Microsoft.UI.Xaml.Input.KeyEventHandler((_, _) => VigilanteDeSesion.Actual?.AnotarUso()),
                    handledEventsToo: true);
            }
        };
#endif
        return ventana;
    }
}
