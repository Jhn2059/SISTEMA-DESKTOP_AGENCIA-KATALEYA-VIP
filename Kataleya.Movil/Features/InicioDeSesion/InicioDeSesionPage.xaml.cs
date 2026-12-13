using Kataleya.Escritorio.Features.Autenticacion.InicioDeSesion;
using Kataleya.Movil.Components;
using Microsoft.Maui.Controls.Shapes;

namespace Kataleya.Movil.Features.InicioDeSesion;

public partial class InicioDeSesionPage : PaginaMovil
{
    private readonly InicioDeSesionViewModel _modelo;

    public InicioDeSesionPage(InicioDeSesionViewModel modelo)
    {
        InitializeComponent();
        _modelo = modelo;
        BindingContext = modelo;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();

        // Al volver de «Cerrar sesión», la contraseña no queda escrita.
        _modelo.Contrasena = string.Empty;
        CampoContrasena.IsPassword = true;
        IconoVer.Data = (Geometry)Application.Current!.Resources["IconoOjo"];
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();

        // Al entrar con la tecla «Ir» del teclado, el teclado no queda abierto sobre el panel.
        _ = CampoContrasena.HideSoftInputAsync(CancellationToken.None);
        CampoUsuario.Unfocus();
        CampoContrasena.Unfocus();
    }

    private void AlCompletarUsuario(object? remitente, EventArgs argumentos) =>
        CampoContrasena.Focus();

    private void AlAlternarContrasena(object? remitente, TappedEventArgs argumentos)
    {
        CampoContrasena.IsPassword = !CampoContrasena.IsPassword;
        IconoVer.Data = (Geometry)Application.Current!.Resources[
            CampoContrasena.IsPassword ? "IconoOjo" : "IconoOjoCerrado"];
    }
}
