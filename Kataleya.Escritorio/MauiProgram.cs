using Kataleya.Cliente;
using Kataleya.Dominio.Interfaces;
using Kataleya.Escritorio.Servicios;
using Kataleya.Escritorio.UIHelpers.Extensions;
using Microsoft.Extensions.DependencyInjection;
#if WINDOWS
using Microsoft.Maui.Handlers;
#endif

namespace Kataleya.Escritorio;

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

#if WINDOWS
        // LD-1 y CAL-1: las listas y los calendarios del escritorio usan los del sistema
        // Kataleya, no los de Windows (mismos Picker y DatePicker, con sus enlaces).
        PickerHandler.PlatformViewFactory = _ => new Plataforma.ListaKataleya();
        DatePickerHandler.PlatformViewFactory = _ => new Plataforma.CalendarioKataleya();

        EntryHandler.Mapper.AppendToMapping("Kataleya.SinBorde", (handler, _) =>
        {
            handler.PlatformView.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
            handler.PlatformView.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                Microsoft.UI.Colors.Transparent);
            handler.PlatformView.Padding = new Microsoft.UI.Xaml.Thickness(0);
        });

        PickerHandler.Mapper.AppendToMapping("Kataleya.SinBorde", (handler, _) =>
        {
            handler.PlatformView.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
            handler.PlatformView.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                Microsoft.UI.Colors.Transparent);
            handler.PlatformView.Padding = new Microsoft.UI.Xaml.Thickness(0);
        });
#endif

        builder.Services.AddSingleton(_ => ConexionHttp.Crear(
            Configuracion.DireccionApi,
            TimeSpan.FromSeconds(10)));
        builder.Services.AddSingleton<IRegistroTecnico, RegistroTecnico>();
        builder.Services.AddSingleton(sp => new ClienteApi(
            sp.GetRequiredService<HttpClient>(),
            sp.GetRequiredService<IRegistroTecnico>(),
            Configuracion.Reintentos,
            Configuracion.PermitirHttpSinTls)
        {
            ConexionDeDescargas = ConexionHttp.Crear(Configuracion.DireccionApi, TimeSpan.FromMinutes(2)),
            ArchivoDeCatalogos = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kataleya", "catalogos.json")
        });
        builder.Services.AddSingleton<INavegacion, Navegacion>();
        builder.Services.AddSingleton<IDialogos, DialogosDeMaui>();
        builder.Services.AddSingleton<TemaServicio>();
        builder.Services.AddSingleton<IInstaladorDeVersiones, InstaladorDeWindows>();
        builder.Services.AddSingleton<ActualizacionDelSistema>();
        builder.Services.AddSingleton<VigilanteDeSesion>();
        builder.Services.AddSingleton<IColaDeDiferidos, ColaDeDiferidos>();
        builder.Services.AddSingleton<EnvioDeDiferidos>();
        builder.Services.AddSingleton<Servicios.Impresion.IImpresora, Servicios.Impresion.ImpresoraWindows>();
        builder.Services.AddSingleton<Servicios.Impresion.IImpresionDeBoletos, Servicios.Impresion.ServicioImpresion>();

        builder.Services.AgregarVistasDeKataleya();

        return builder.Build();
    }
}
