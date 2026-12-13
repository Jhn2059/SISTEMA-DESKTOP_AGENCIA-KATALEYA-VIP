using Kataleya.Cliente;
using Kataleya.Dominio.Interfaces;
using Kataleya.Escritorio.Servicios;
using Kataleya.Movil.Servicios;
using Microsoft.Extensions.DependencyInjection;

namespace Kataleya.Movil;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();

        builder.UseMauiApp<App>();

        builder.ConfigureFonts(fonts =>
        {
            fonts.AddFont("Inter-Regular.ttf", "InterRegular");
            fonts.AddFont("Inter-Medium.ttf", "InterMedium");
            fonts.AddFont("Inter-SemiBold.ttf", "InterSemiBold");
            fonts.AddFont("Inter-Bold.ttf", "InterBold");
        });

        AjustesDeControles.Aplicar();

        // Las dependencias del cliente, como en la laptop, y nada de impresión (IH-07):
        // los modelos de vista reciben IImpresionDeBoletos nulo.
        builder.Services.AddSingleton(_ => new HttpClient
        {
            BaseAddress = ConfiguracionMovil.DireccionApi,
            Timeout = ConfiguracionMovil.TiempoDeEspera
        });
        builder.Services.AddSingleton<IRegistroTecnico, RegistroTecnico>();
        builder.Services.AddSingleton(sp => new ClienteApi(
            sp.GetRequiredService<HttpClient>(),
            sp.GetRequiredService<IRegistroTecnico>(),
            ConfiguracionMovil.Reintentos));
        builder.Services.AddSingleton<INavegacion, NavegacionMovil>();
        builder.Services.AddSingleton<IDialogos, DialogosMovil>();
        builder.Services.AddSingleton<TemaServicio>();

        builder.Services.AgregarPantallasDelCelular();

        var app = builder.Build();
        ServiciosMovil.Proveedor = app.Services;
        return app;
    }
}
