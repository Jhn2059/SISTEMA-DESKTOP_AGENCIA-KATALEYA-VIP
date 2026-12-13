using Kataleya.Escritorio.Features.GestionDeUsuarios.CrearCuenta;

namespace Kataleya.Movil.Features.Cuentas;

public partial class DialogoDeCuentaPage : ContentPage
{
    public DialogoDeCuentaPage(DialogoDeCuentaViewModel modelo)
    {
        InitializeComponent();
        Modelo = modelo;
        BindingContext = modelo;
    }

    public DialogoDeCuentaViewModel Modelo { get; }
}
