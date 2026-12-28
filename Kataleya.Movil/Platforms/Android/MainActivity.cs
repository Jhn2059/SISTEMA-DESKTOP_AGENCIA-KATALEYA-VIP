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
    // CDU-15 A11: cada toque o tecla cuenta como uso de la sesión.
    public override void OnUserInteraction()
    {
        base.OnUserInteraction();
        Kataleya.Escritorio.Servicios.VigilanteDeSesion.Actual?.AnotarUso();
    }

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

        if (Kataleya.Escritorio.Servicios.TemaServicio.Actual is { } tema)
        {
            tema.TemaCambiado += (_, _) => PintarFondoDeLaVentana(tema);
            PintarFondoDeLaVentana(tema);
        }
    }

    // El fondo de la ventana quedaba con el color de la pantalla de carga (casi negro). Al cambiar
    // de pantalla, mientras se dibujaba la nueva, se veía ese fondo y la pantalla se oscurecía un
    // momento, sobre todo en el tema claro. Ahora es el «Fondo» del tema elegido.
    private void PintarFondoDeLaVentana(Kataleya.Escritorio.Servicios.TemaServicio tema)
    {
        if (Window is null)
        {
            return;
        }

        var fondo = tema.ColorDe("Fondo");
        Window.SetBackgroundDrawable(new Android.Graphics.Drawables.ColorDrawable(
            Android.Graphics.Color.Argb(
                (int)(fondo.Alpha * 255),
                (int)(fondo.Red * 255),
                (int)(fondo.Green * 255),
                (int)(fondo.Blue * 255))));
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
