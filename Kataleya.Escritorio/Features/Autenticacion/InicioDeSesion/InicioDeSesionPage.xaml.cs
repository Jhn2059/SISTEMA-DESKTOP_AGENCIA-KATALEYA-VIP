using Kataleya.Escritorio.Servicios;
using Kataleya.Escritorio.UIHelpers;
using Microsoft.Maui.Graphics;

namespace Kataleya.Escritorio.Features.Autenticacion.InicioDeSesion;

public partial class InicioDeSesionPage : ContentPage
{
    private static Color FondoBoton => ColorDe("BotonPrimario", "#2563EB");

    private static Color FondoBotonHover => ColorDe("BotonPrimarioHover", "#1D4ED8");

    private static Color ColorDe(string clave, string respaldo)
    {
        var servicio = TemaServicio.Actual;
        return servicio is null ? Color.FromArgb(respaldo) : servicio.ColorDe(clave);
    }

    public InicioDeSesionPage(InicioDeSesionViewModel modelo)
    {
        InitializeComponent();
        BindingContext = modelo;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        BarraDeTitulo.ModoInicioDeSesion();
        CampoContrasena.RestablecerContrasena();
        Dispatcher.Dispatch(() => CampoUsuario.Enfocar());
    }

    private void AlEntrarBoton(object? remitente, PointerEventArgs argumentos)
    {
        if (BotonIngresar.IsEnabled)
        {
            BotonIngresar.BackgroundColor = FondoBotonHover;
        }
    }

    private void AlSalirBoton(object? remitente, PointerEventArgs argumentos)
    {
        BotonIngresar.BackgroundColor = FondoBoton;
    }
}

