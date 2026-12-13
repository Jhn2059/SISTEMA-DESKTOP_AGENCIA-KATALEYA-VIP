using Kataleya.Cliente;
using Kataleya.Escritorio.Components.Layout;
using Kataleya.Escritorio.Servicios;
using Kataleya.Escritorio.UIHelpers;

namespace Kataleya.Escritorio.Features.CuadreDeVentas;

public partial class CuadreDeVentasPage : ContentPage
{
    private readonly ClienteApi _cliente;
    private readonly INavegacion _navegacion;
    private readonly TemaServicio _tema;
    private bool _lateralVisible = true;

    public CuadreDeVentasPage(
        CuadreDeVentasViewModel modelo,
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

    private void AlternarLateral()
    {
        _lateralVisible = !_lateralVisible;
        Raiz.ColumnDefinitions[0].Width = _lateralVisible ? new GridLength(232) : new GridLength(0);
        Lateral.IsVisible = _lateralVisible;
    }

    private void AlSeleccionarFila(object? remitente, TappedEventArgs argumentos)
    {
        if (argumentos.Parameter is FilaDeCuadre fila &&
            BindingContext is CuadreDeVentasViewModel modelo)
        {
            modelo.SeleccionarFila(fila);
        }
    }

    private void AlCambiarFecha(object? remitente, DateChangedEventArgs argumentos)
    {
        if (BindingContext is CuadreDeVentasViewModel modelo)
        {
            _ = modelo.CargarCommand.ExecuteAsync(null);
        }
    }

    private async void AlTocarOpcion(object? remitente, OpcionSeleccionadaEventArgs argumentos)
    {
        switch (argumentos.Opcion)
        {
            case "cuadre-ventas":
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
            case "registro-diferido":
                await _navegacion.IrARegistroDiferidoAsync();
                return;
            case "bitacora":
                await _navegacion.IrABitacoraAsync();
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
        var confirmar = await DisplayAlertAsync(
            "Cerrar sesión",
            "¿Desea cerrar la sesión actual?",
            "Cerrar sesión",
            "Cancelar");

        if (confirmar && BindingContext is CuadreDeVentasViewModel modelo)
        {
            await modelo.CerrarSesionAsync();
        }
    }
}
