using Kataleya.Cliente;
using Kataleya.Escritorio.Components.Layout;
using Kataleya.Escritorio.Servicios;
using Kataleya.Escritorio.UIHelpers;

namespace Kataleya.Escritorio.Features.Bitacora;

public partial class BitacoraPage : ContentPage
{
    private readonly ClienteApi _cliente;
    private readonly INavegacion _navegacion;
    private readonly TemaServicio _tema;

    public BitacoraPage(
        BitacoraViewModel modelo,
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

    private async void AlTocarOpcion(object? remitente, OpcionSeleccionadaEventArgs argumentos)
    {
        switch (argumentos.Opcion)
        {
            case "bitacora":
                return;
            case "panel":
                await _navegacion.IrAlPanelAsync();
                return;
            case "registrar-pasaje":
                await _navegacion.IrARegistroDePasajeAsync();
                return;
            case "pasajes":
                await _navegacion.IrAListaDePasajesAsync();
                return;
            case "cuadre-ventas":
                await _navegacion.IrACuadreDeVentasAsync();
                return;
            case "registro-diferido":
                await _navegacion.IrARegistroDiferidoAsync();
                return;
            case "configuracion" when _cliente.EsAdministrador:
                await _navegacion.IrAConfiguracionAsync();
                return;
        }

        await DisplayAlertAsync(
            "Próximamente",
            $"La pantalla «{argumentos.Opcion}» se implementará en la siguiente entrega.",
            "Entendido");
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

        if (confirmar && BindingContext is BitacoraViewModel modelo)
        {
            await modelo.CerrarSesionAsync();
        }
    }
}
