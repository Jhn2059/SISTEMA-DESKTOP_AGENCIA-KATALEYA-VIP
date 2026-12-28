using Kataleya.Cliente;
using Kataleya.Escritorio.Components.Layout;
using Kataleya.Escritorio.Servicios;
using Kataleya.Escritorio.UIHelpers;
using Microsoft.Maui.Graphics;

namespace Kataleya.Escritorio.Features.GestionDeUsuarios;

public partial class GestionDeUsuariosPage : ContentPage
{
    private readonly ClienteApi _cliente;
    private readonly INavegacion _navegacion;
    private readonly TemaServicio _tema;

    public GestionDeUsuariosPage(
        GestionDeUsuariosViewModel modelo,
        ClienteApi cliente,
        INavegacion navegacion,
        TemaServicio tema)
    {
        InitializeComponent();
        _cliente = cliente;
        _navegacion = navegacion;
        _tema = tema;
        BindingContext = modelo;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Lateral.AjustarA(Raiz);

        var cuenta = _cliente.CuentaActual;

        Superior.Nombre = cuenta?.NombreUsuario ?? string.Empty;
        Superior.Rol = cuenta?.Rol ?? string.Empty;
        Superior.Sede = cuenta?.Sede ?? string.Empty;
        BarraDeTitulo.ModoAplicacion(
            cuenta?.NombreUsuario ?? string.Empty,
            cuenta?.Rol ?? string.Empty,
            cuenta?.Sede ?? string.Empty,
            AlternarLateral,
            AbrirMenuDeCuentaAsync);
    }

    private void AlSolicitarMenu(object? remitente, EventArgs argumentos) =>
        AlternarLateral();

    private void AlternarLateral() =>
        Lateral.Alternar(Raiz);

    private async void AlTocarOpcion(object? remitente, OpcionSeleccionadaEventArgs argumentos) =>
        await _navegacion.IrAOpcionAsync(argumentos.Opcion);

    private void AlEntrarBotonClaro(object? remitente, PointerEventArgs argumentos) =>
        BotonCrear.BackgroundColor = _tema.ColorDe("BotonClaroHover");

    private void AlSalirBotonClaro(object? remitente, PointerEventArgs argumentos) =>
        BotonCrear.BackgroundColor = _tema.ColorDe("BotonClaro");

    private void AlEntrarBotonOscuro(object? remitente, PointerEventArgs argumentos)
    {
        if (remitente is not Border borde)
        {
            return;
        }

        borde.BackgroundColor = _tema.ColorDe("BotonOscuroHover");
        borde.Stroke = new SolidColorBrush(_tema.ColorDe("BordeControlHover"));
    }

    private void AlSalirBotonOscuro(object? remitente, PointerEventArgs argumentos)
    {
        if (remitente is not Border borde)
        {
            return;
        }

        borde.BackgroundColor = _tema.ColorDe("BotonOscuro");
        borde.Stroke = new SolidColorBrush(_tema.ColorDe("BordeControl"));
    }

    private void AlEntrarBotonPeligro(object? remitente, PointerEventArgs argumentos)
    {
        BotonDesactivar.BackgroundColor = _tema.ColorDe("AcentoFondo");
        BotonDesactivar.Stroke = new SolidColorBrush(_tema.ColorDe("AcentoBorde"));
    }

    private void AlSalirBotonPeligro(object? remitente, PointerEventArgs argumentos)
    {
        BotonDesactivar.BackgroundColor = _tema.ColorDe("BotonOscuro");
        BotonDesactivar.Stroke = new SolidColorBrush(_tema.ColorDe("Peligro"));
    }

    private void AlSolicitarMenuDeCuenta(object? remitente, EventArgs argumentos) =>
        _ = AbrirMenuDeCuentaAsync();

    private void AlSolicitarCierreDeSesion(object? remitente, EventArgs argumentos) =>
        _ = ConfirmarCierreDeSesionAsync();

    private Task AbrirMenuDeCuentaAsync() =>
        MenuDeCuenta.MostrarAsync(this, _cliente, _tema, ConfirmarCierreDeSesionAsync);

    private async Task ConfirmarCierreDeSesionAsync()
    {
        var confirmar = await Kataleya.Escritorio.Components.Common.Dialogo.ConfirmarCierreDeSesionAsync();

        if (confirmar && BindingContext is GestionDeUsuariosViewModel modelo)
        {
            await modelo.CerrarSesionCommand.ExecuteAsync(null);
        }
    }
}
