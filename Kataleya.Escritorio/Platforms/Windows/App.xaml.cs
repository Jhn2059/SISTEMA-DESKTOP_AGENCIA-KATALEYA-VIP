using System.Text;
using Microsoft.Maui;
using Microsoft.UI.Xaml;

namespace Kataleya.Escritorio.WinUI;

public partial class App : MauiWinUIApplication
{
    private static readonly string Registro =
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Kataleya",
            "crash.log");

    public App()
    {
        InitializeComponent();
        UnhandledException += (_, e) =>
        {
            Escribir("XAML", e.Exception, e.Message);
            e.Handled = false;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Escribir("AppDomain", e.ExceptionObject as Exception, null);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Escribir("Task", e.Exception, null);
            e.SetObserved();
        };
    }

    private static void Escribir(string origen, Exception? excepcion, string? mensaje)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Registro)!);
            var texto = new StringBuilder()
                .AppendLine($"[{DateTime.Now:O}] {origen} {(mensaje ?? string.Empty)}")
                .AppendLine(excepcion?.ToString() ?? "(sin excepción)")
                .AppendLine(new string('-', 60))
                .ToString();
            File.AppendAllText(Registro, texto);
        }
        catch
        {
        }
    }

    protected override MauiApp CreateMauiApp() =>
        global::Kataleya.Escritorio.MauiProgram.CreateMauiApp();
}
