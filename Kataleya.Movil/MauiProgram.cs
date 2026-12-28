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
        Kataleya.Escritorio.Components.Common.Formulario.ControlDelCelular = Components.CamposDeFormulario.Crear;

        // Las dependencias del cliente, como en la laptop. La impresión va a una impresora
        // térmica Bluetooth; mientras no se elija una, el celular no imprime.
        builder.Services.AddSingleton(_ => ConexionHttp.Crear(
            ConfiguracionMovil.DireccionApi,
            ConfiguracionMovil.TiempoDeEspera));
        builder.Services.AddSingleton<IRegistroTecnico, RegistroTecnico>();
        builder.Services.AddSingleton(sp => new ClienteApi(
            sp.GetRequiredService<HttpClient>(),
            sp.GetRequiredService<IRegistroTecnico>(),
            ConfiguracionMovil.Reintentos,
            ConfiguracionMovil.PermitirHttp)
        {
            ConexionDeDescargas = ConexionHttp.Crear(ConfiguracionMovil.DireccionApi, TimeSpan.FromMinutes(2)),
            ArchivoDeCatalogos = Path.Combine(FileSystem.AppDataDirectory, "catalogos.json")
        });
        builder.Services.AddSingleton<INavegacion, NavegacionMovil>();
        builder.Services.AddSingleton<IDialogos, DialogosMovil>();
        builder.Services.AddSingleton<TemaServicio>();
        builder.Services.AddSingleton<IInstaladorDeVersiones, InstaladorDelCelular>();
        builder.Services.AddSingleton<ActualizacionDelSistema>();
        builder.Services.AddSingleton<VigilanteDeSesion>();
        // Lo que marca el conductor: foto, ubicación y la cola para cuando no hay señal (punto 84).
        builder.Services.AddSingleton<ICamara, CamaraDelCelular>();
        builder.Services.AddSingleton<IUbicacion, UbicacionDelCelular>();
        builder.Services.AddSingleton<IColaDeReportes, ColaDeReportes>();
#if ANDROID
        builder.Services.AddSingleton<Kataleya.Escritorio.Servicios.Impresion.IImpresora, Kataleya.Movil.Impresion.ImpresoraBluetooth>();
        builder.Services.AddSingleton<Kataleya.Escritorio.Servicios.Impresion.IImpresionDeBoletos, ImpresionDelCelular>();
#endif

        builder.Services.AgregarPantallasDelCelular();

        var app = builder.Build();
        ServiciosMovil.Proveedor = app.Services;
        return app;
    }
}
