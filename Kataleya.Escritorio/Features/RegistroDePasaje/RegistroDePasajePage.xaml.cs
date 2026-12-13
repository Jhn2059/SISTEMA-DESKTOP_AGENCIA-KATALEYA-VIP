using Kataleya.Cliente;
using Kataleya.Escritorio.Components.Common;
using Kataleya.Escritorio.Components.Layout;
using Kataleya.Escritorio.Servicios;
using Kataleya.Escritorio.UIHelpers;

namespace Kataleya.Escritorio.Features.RegistroDePasaje;

public partial class RegistroDePasajePage : ContentPage
{
    private readonly ClienteApi _cliente;
    private readonly INavegacion _navegacion;
    private readonly TemaServicio _tema;
    private bool _lateralVisible = true;

    public RegistroDePasajePage(
        RegistroDePasajeViewModel modelo,
        ClienteApi cliente,
        INavegacion navegacion,
        TemaServicio tema)
    {
        InitializeComponent();
        _cliente = cliente;
        _navegacion = navegacion;
        _tema = tema;
        BindingContext = modelo;
        modelo.DialogoSolicitado += AlSolicitarDialogo;
    }

    // Errores con código (VAL-01, VAL-02, PAG-01, PAG-02, CON-03): diálogo del diseño.
    private async void AlSolicitarDialogo(object? remitente, SolicitudDeDialogo solicitud)
    {
        if (!solicitud.ConReintento)
        {
            await Dialogo.MostrarErrorAsync(solicitud.TituloCompleto, solicitud.Mensaje);
            return;
        }

        var reintentar = await Dialogo.MostrarErrorConOpcionAsync(
            solicitud.TituloCompleto,
            solicitud.Mensaje,
            "Reintentar",
            "Cancelar");

        if (reintentar && remitente is RegistroDePasajeViewModel modelo)
        {
            await modelo.ReintentarRegistroAsync();
        }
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

    private async void AlCambiarSentido(object? remitente, EventArgs argumentos)
    {
        if (BindingContext is RegistroDePasajeViewModel modelo)
        {
            await modelo.CambiarSentidoAsync();
        }
    }

    private async void AlCambiarFecha(object? remitente, DateChangedEventArgs argumentos)
    {
        if (BindingContext is RegistroDePasajeViewModel modelo)
        {
            await modelo.CambiarSalidaAsync();
        }
    }

    private async void AlCambiarHora(object? remitente, EventArgs argumentos)
    {
        if (BindingContext is RegistroDePasajeViewModel modelo)
        {
            await modelo.CambiarSalidaAsync();
        }
    }

    private void AlTocarAsiento(object? remitente, TappedEventArgs argumentos)
    {
        if (argumentos.Parameter is CeldaDeAsiento celda &&
            BindingContext is RegistroDePasajeViewModel modelo)
        {
            modelo.SeleccionarAsiento(celda);
        }
    }

    private async void AlTocarOpcion(object? remitente, OpcionSeleccionadaEventArgs argumentos)
    {
        if (argumentos.Opcion == "registrar-pasaje")
        {
            return;
        }

        if (argumentos.Opcion == "panel")
        {
            await _navegacion.IrAlPanelAsync();
            return;
        }

        if (argumentos.Opcion == "pasajes")
        {
            await _navegacion.IrAListaDePasajesAsync();
            return;
        }

        if (argumentos.Opcion == "cuadre-ventas")
        {
            await _navegacion.IrACuadreDeVentasAsync();
            return;
        }

        if (argumentos.Opcion == "registro-diferido")
        {
            await _navegacion.IrARegistroDiferidoAsync();
            return;
        }

        if (argumentos.Opcion == "bitacora" && _cliente.EsAdministrador)
        {
            await _navegacion.IrABitacoraAsync();
            return;
        }

        if (argumentos.Opcion == "configuracion" && _cliente.EsAdministrador)
        {
            await _navegacion.IrAConfiguracionAsync();
            return;
        }

        await DisplayAlertAsync(
            "Próximamente",
            $"La pantalla «{NombreDeOpcion(argumentos.Opcion)}» se implementará en la siguiente entrega.",
            "Entendido");
    }

    private static string NombreDeOpcion(string opcion) => opcion switch
    {
        "pasajes" => "Pasajes",
        "cuadre-ventas" => "Cuadre de ventas",
        "registro-diferido" => "Registro diferido",
        "bitacora" => "Bitácora",
        "configuracion" => "Configuración",
        _ => opcion
    };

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

        if (confirmar && BindingContext is RegistroDePasajeViewModel modelo)
        {
            await modelo.CerrarSesionAsync();
        }
    }
}
