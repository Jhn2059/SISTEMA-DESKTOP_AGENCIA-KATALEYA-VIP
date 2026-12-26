namespace Kataleya.Movil.Components;

/// <summary>
/// Base de las pantallas del celular: sin la barra de navegación de Shell. En las pantallas
/// principales (las de la barra inferior), «atrás» de Android deja la aplicación en segundo
/// plano en lugar de volver al inicio de sesión sin cerrarla.
/// </summary>
public class PaginaMovil : ContentPage
{
    public PaginaMovil()
    {
        Shell.SetNavBarIsVisible(this, false);
        Shell.SetTabBarIsVisible(this, false);
        SetDynamicResource(BackgroundColorProperty, "Fondo");
    }

    public bool EsPrincipal { get; set; } = true;

    protected override bool OnBackButtonPressed()
    {
        if (!EsPrincipal)
        {
            return base.OnBackButtonPressed();
        }

#if ANDROID
        Platform.CurrentActivity?.MoveTaskToBack(true);
#endif
        return true;
    }
}
