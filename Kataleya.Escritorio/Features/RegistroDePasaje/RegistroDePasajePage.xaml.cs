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

    /// <summary>La misma pantalla con los datos de un pasaje guardado (IU-P03 modificar).</summary>
    public bool EsModificacion { get; private set; }

    public void PrepararModificacion(Kataleya.Contratos.DatosDePasaje pasaje, string estadoTexto, Action<string>? alGuardar)
    {
        EsModificacion = true;
        Lateral.OpcionActiva = "pasajes";
        ((RegistroDePasajeViewModel)BindingContext).PrepararModificacion(pasaje, estadoTexto, alGuardar);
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

    private async void AlCambiarOrigen(object? remitente, EventArgs argumentos)
    {
        if (BindingContext is RegistroDePasajeViewModel modelo)
        {
            await modelo.CambiarOrigenODestinoAsync(cambioElOrigen: true);
        }
    }

    private async void AlCambiarDestino(object? remitente, EventArgs argumentos)
    {
        if (BindingContext is RegistroDePasajeViewModel modelo)
        {
            await modelo.CambiarOrigenODestinoAsync(cambioElOrigen: false);
        }
    }

    private async void AlCambiarFecha(object? remitente, DateChangedEventArgs argumentos)
    {
        if (BindingContext is RegistroDePasajeViewModel modelo)
        {
            await modelo.CambiarFechaAsync();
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

    private async void AlTocarOpcion(object? remitente, OpcionSeleccionadaEventArgs argumentos) =>
        await _navegacion.IrAOpcionAsync(argumentos.Opcion);

    private void AlSolicitarMenuDeCuenta(object? remitente, EventArgs argumentos) =>
        _ = AbrirMenuDeCuentaAsync();

    private void AlSolicitarCierreDeSesion(object? remitente, EventArgs argumentos) =>
        _ = ConfirmarCierreDeSesionAsync();

    private Task AbrirMenuDeCuentaAsync() =>
        MenuDeCuenta.MostrarAsync(this, _cliente, _tema, ConfirmarCierreDeSesionAsync);

    private async Task ConfirmarCierreDeSesionAsync()
    {
        var confirmar = await Kataleya.Escritorio.Components.Common.Dialogo.ConfirmarCierreDeSesionAsync();

        if (confirmar && BindingContext is RegistroDePasajeViewModel modelo)
        {
            await modelo.CerrarSesionAsync();
        }
    }
}
