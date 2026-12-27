using Kataleya.Escritorio.Features.GestionDeUsuarios.RestablecerContrasena;

namespace Kataleya.Movil.Features.Cuentas;

public partial class DialogoDeContrasenaPage : ContentPage
{
    public DialogoDeContrasenaPage(DialogoDeContrasenaViewModel modelo)
    {
        InitializeComponent();
        Modelo = modelo;
        BindingContext = modelo;
    }

    public DialogoDeContrasenaViewModel Modelo { get; }
}
