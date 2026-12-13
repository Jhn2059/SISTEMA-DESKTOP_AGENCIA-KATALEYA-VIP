using Android.App;
using Android.Content.PM;
using Android.OS;
using AndroidX.Core.View;

namespace Kataleya.Movil;

// Vertical: las pantallas del celular son de 360 × 800 (punto 27).
[Activity(
    Theme = "@style/Maui.SplashTheme",
    MainLauncher = true,
    LaunchMode = LaunchMode.SingleTop,
    ScreenOrientation = ScreenOrientation.Portrait,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode |
                           ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? estado)
    {
        base.OnCreate(estado);

        // La hora y la batería del sistema siguen el tema elegido en la aplicación,
        // no el del celular: en tema claro se ven oscuras sobre el fondo claro.
        if (Microsoft.Maui.Controls.Application.Current is { } aplicacion)
        {
            aplicacion.RequestedThemeChanged += (_, argumentos) => AjustarBarrasDelSistema(argumentos.RequestedTheme);
            AjustarBarrasDelSistema(aplicacion.RequestedTheme);
        }
    }

    private void AjustarBarrasDelSistema(AppTheme tema)
    {
        if (Window is null)
        {
            return;
        }

        var controlador = WindowCompat.GetInsetsController(Window, Window.DecorView);
        var claro = tema != AppTheme.Dark;
        controlador.AppearanceLightStatusBars = claro;
        controlador.AppearanceLightNavigationBars = claro;
    }
}
