using Kataleya.Cliente;
using Kataleya.Contratos;
using Kataleya.Escritorio.Components.Layout;
using Kataleya.Escritorio.Features.RegistroDePasaje;
using Kataleya.Escritorio.Servicios;
using Kataleya.Escritorio.UIHelpers;

namespace Kataleya.Escritorio.Features.RegistroDiferido;

public partial class RegistroDiferidoPage : ContentPage
{
    private readonly ClienteApi _cliente;
    private readonly INavegacion _navegacion;
    private readonly TemaServicio _tema;
    private readonly IColaDeDiferidos _cola;
    private readonly EnvioDeDiferidos _envio;
    private bool _resolviendo;

    public RegistroDiferidoPage(
        RegistroDePasajeViewModel modelo,
        ClienteApi cliente,
        INavegacion navegacion,
        TemaServicio tema,
        IColaDeDiferidos cola,
        EnvioDeDiferidos envio)
    {
        InitializeComponent();
        _cliente = cliente;
        _navegacion = navegacion;
        _tema = tema;
        _cola = cola;
        _envio = envio;
        BindingContext = modelo;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Lateral.AjustarA(Raiz);

        // Punto 47: «Por enviar» y «Por resolver» siguen a la cola mientras la pantalla está abierta.
        _cola.Cambio -= AlCambiarLaCola;
        _cola.Cambio += AlCambiarLaCola;
        _envio.EnvioTerminado -= AlTerminarElEnvio;
        _envio.EnvioTerminado += AlTerminarElEnvio;
        if (_envio.TomarAvisoPendiente() is { } aviso && BindingContext is RegistroDePasajeViewModel modelo)
        {
            modelo.MostrarAviso(aviso.Texto);
        }

        _ = AlAbrirAsync();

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

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _cola.Cambio -= AlCambiarLaCola;
        _envio.EnvioTerminado -= AlTerminarElEnvio;
    }

    private async Task AlAbrirAsync()
    {
        if (BindingContext is not RegistroDePasajeViewModel modelo)
        {
            return;
        }

        await modelo.ActualizarColaAsync();

        // Lo que quedó por enviar (p. ej., si se volvió a abrir el programa con internet).
        await _envio.EnviarAsync();
        await ResolverSiguienteAsync();
    }

    private void AlCambiarLaCola(object? remitente, EventArgs argumentos) =>
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            if (BindingContext is RegistroDePasajeViewModel modelo)
            {
                await modelo.ActualizarColaAsync();
            }
        });

    // «Conexión restablecida: se enviaron 3 registros diferidos; 1 por resolver.» (IU-P07).
    private async void AlTerminarElEnvio(object? remitente, ResumenDeEnvio resumen)
    {
        if (BindingContext is RegistroDePasajeViewModel modelo)
        {
            modelo.MostrarAviso(resumen.Texto);
            await modelo.ActualizarColaAsync();
        }

        await ResolverSiguienteAsync();
    }

    /// <summary>
    /// CDU-08 A4: con el formulario sin tocar, vuelve a enviar el primer registro de «Por
    /// resolver»; si la Web API lo vuelve a rechazar, devuelve lo escrito y se carga en el
    /// formulario, con el número del talonario, para que el Administrador corrija lo que falló.
    /// </summary>
    private async Task ResolverSiguienteAsync()
    {
        if (_resolviendo ||
            BindingContext is not RegistroDePasajeViewModel modelo ||
            !modelo.FormularioVacio ||
            !_cliente.SesionActiva)
        {
            return;
        }

        _resolviendo = true;
        try
        {
            var pendiente = (await _cola.ListarPorResolverAsync()).FirstOrDefault();
            if (pendiente is null)
            {
                return;
            }

            var resultado = await _envio.ReenviarAsync(pendiente);
            if (resultado.Exito || resultado.SolicitudEscrita is not { } escrita)
            {
                return;
            }

            await modelo.CargarEscritoAsync(pendiente, escrita, resultado.AsientoOcupado is not null);
            await Kataleya.Escritorio.Components.Common.Dialogo.MostrarErrorAsync(
                "Registro diferido por resolver",
                $"N.º {pendiente.NumeroTalonario.Replace("001-", string.Empty)}: {EnvioDeDiferidos.Motivo(resultado)}. " +
                "Lo escrito sin conexión ya está en el formulario: corrija lo que falló y regístrelo; el número del talonario se conserva.");
        }
        finally
        {
            _resolviendo = false;
        }
    }

    private void AlSolicitarMenu(object? remitente, EventArgs argumentos) =>
        AlternarLateral();

    private void AlternarLateral() =>
        Lateral.Alternar(Raiz);

    private async void AlCambiarOrigen(object? remitente, EventArgs argumentos)
    {
        if (OrigenPicker.SelectedItem is not DatosDeDestino origen ||
            BindingContext is not RegistroDePasajeViewModel modelo)
        {
            return;
        }

        var sentido = string.Equals(origen.Nombre, "Huancayo", StringComparison.OrdinalIgnoreCase)
            ? modelo.Sentidos[0]
            : modelo.Sentidos[1];

        if (ReferenceEquals(modelo.SentidoSeleccionado, sentido))
        {
            return;
        }

        modelo.SentidoSeleccionado = sentido;
        await modelo.CambiarSentidoAsync();
    }

    private async void AlCambiarFecha(object? remitente, DateChangedEventArgs argumentos)
    {
        if (BindingContext is RegistroDePasajeViewModel modelo)
        {
            await modelo.CambiarSalidaAsync();
        }
    }

    private async void AlCambiarHorario(object? remitente, EventArgs argumentos)
    {
        if (BindingContext is RegistroDePasajeViewModel modelo)
        {
            await modelo.CambiarSalidaAsync();
        }
    }

    private async void AlTocarOpcion(object? remitente, OpcionSeleccionadaEventArgs argumentos)
    {
        switch (argumentos.Opcion)
        {
            case "registro-diferido":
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
        var confirmar = await Kataleya.Escritorio.Components.Common.Dialogo.ConfirmarCierreDeSesionAsync();

        if (confirmar && BindingContext is RegistroDePasajeViewModel modelo)
        {
            await modelo.CerrarSesionAsync();
        }
    }
}
