using Kataleya.Cliente;
using Kataleya.Escritorio.Components.Common;
using Kataleya.Escritorio.Components.Layout;
using Kataleya.Escritorio.Servicios;
using Kataleya.Escritorio.UIHelpers;

namespace Kataleya.Escritorio.Features.DetalleDePasaje;

public partial class DetalleDePasajePage : ContentPage
{
    private readonly DetalleDePasajeViewModel _modelo;
    private readonly ClienteApi _cliente;
    private readonly INavegacion _navegacion;
    private readonly TemaServicio _tema;

    public DetalleDePasajePage(
        DetalleDePasajeViewModel modelo,
        ClienteApi cliente,
        INavegacion navegacion,
        TemaServicio tema)
    {
        InitializeComponent();
        _modelo = modelo;
        _cliente = cliente;
        _navegacion = navegacion;
        _tema = tema;
        BindingContext = modelo;
    }

    public void Preparar(long idPasaje, long? grupoId) =>
        _modelo.Preparar(idPasaje, grupoId);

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
        if (argumentos.Opcion == "pasajes")
        {
            await _navegacion.IrAListaDePasajesAsync();
            return;
        }

        if (argumentos.Opcion == "panel")
        {
            await _navegacion.IrAlPanelAsync();
            return;
        }

        if (argumentos.Opcion == "registrar-pasaje")
        {
            await _navegacion.IrARegistroDePasajeAsync();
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
        "cuadre-ventas" => "Cuadre de ventas",
        "registro-diferido" => "Registro diferido",
        "bitacora" => "Bitácora",
        "configuracion" => "Configuración",
        _ => opcion
    };

    // IU-P05 anular (Penpot): diálogo de confirmación con el motivo obligatorio en el mismo diálogo.
    private async void AlTocarAnular(object? remitente, TappedEventArgs argumentos)
    {
        var aviso = _modelo.FaltanMenosDeTresHoras
            ? "Faltan menos de 3 horas: el adelanto queda retenido. Puede devolverlo solo como excepción, con su motivo."
            : null;

        var motivo = await Dialogo.ConfirmarConMotivoAsync(
            $"¿Anular el pasaje {_modelo.CodigoDelPasaje}?",
            "No se puede deshacer.",
            "Motivo de la anulación",
            "Sí, anular",
            "Escriba el motivo de la anulación.",
            aviso);

        if (motivo is not null)
        {
            await _modelo.AnularAsync(motivo);
        }
    }

    private async void AlTocarNoSePresento(object? remitente, TappedEventArgs argumentos)
    {
        var confirmar = await Dialogo.ConfirmarAsync(
            "¿Marcar «No se presentó»?",
            "El pasajero no se presentó a la salida. El pasaje no tendrá devolución.",
            "Sí, marcar");

        if (confirmar)
        {
            await _modelo.MarcarNoSePresentoAsync();
        }
    }

    private async void AlGuardarCambios(object? remitente, EventArgs argumentos)
    {
        if (!_modelo.ValidarModificacion())
        {
            return;
        }

        var confirmar = await Dialogo.ConfirmarAsync(
            "¿Guardar los cambios del pasaje?",
            "Se actualizarán los datos del pasaje.",
            "Sí, guardar");

        if (confirmar && _modelo.ConfirmarModificacionCommand.CanExecute(null))
        {
            await _modelo.ConfirmarModificacionCommand.ExecuteAsync(null);
        }
    }

    private void AlTocarModificar(object? remitente, TappedEventArgs argumentos) =>
        _modelo.AbrirModificacion();

    private async void AlTocarModificarGrupo(object? remitente, TappedEventArgs argumentos) =>
        await _modelo.AbrirModificacionDelGrupoAsync();

    private async void AlTocarCambiarAsiento(object? remitente, TappedEventArgs argumentos) =>
        await _modelo.AbrirCambioDeAsientoAsync();

    private void AlTocarAsientoDelCambio(object? remitente, TappedEventArgs argumentos)
    {
        if (argumentos.Parameter is Kataleya.Escritorio.Features.RegistroDePasaje.CeldaDeAsiento celda)
        {
            _modelo.ElegirAsientoParaCambio(celda);
        }
    }

    private void AlCancelarCambioDeAsiento(object? remitente, EventArgs argumentos) =>
        _modelo.CerrarCambioDeAsiento();

    // IU-P05 confirmar asiento: «¿Cambiar el asiento de N.º 1 a N.º 3?» antes de guardar.
    private async void AlConfirmarCambioDeAsiento(object? remitente, EventArgs argumentos)
    {
        if (_modelo.TextosDeConfirmacionDelAsiento() is not { } textos)
        {
            return;
        }

        var confirmado = await Kataleya.Escritorio.Components.Common.Dialogo.ConfirmarAccionAsync(
            textos.Titulo,
            textos.Mensaje,
            "Sí, cambiar",
            "No, volver",
            "IconoCambiar");

        if (confirmado)
        {
            await _modelo.ConfirmarCambioDeAsientoAsync();
        }
    }

    private async void AlTocarImprimir(object? remitente, TappedEventArgs argumentos)
    {
        if (!_modelo.PuedeImprimir)
        {
            return;
        }

        await MostrarResultadoAsync("No se pudo imprimir el boleto", await _modelo.ImprimirAsync());
    }

    private async void AlTocarReimprimir(object? remitente, TappedEventArgs argumentos)
    {
        if (!_modelo.PuedeReimprimir)
        {
            return;
        }

        await MostrarResultadoAsync("No se pudo reimprimir el boleto", await _modelo.ImprimirAsync());
    }

    private async void AlTocarImprimirDelGrupo(object? remitente, TappedEventArgs argumentos) =>
        await MostrarResultadoAsync("No se pudo imprimir el boleto", await _modelo.ImprimirAsync());

    private async void AlTocarImprimirConIntegrantes(object? remitente, TappedEventArgs argumentos) =>
        await MostrarResultadoAsync("No se pudo imprimir el boleto", await _modelo.ImprimirAsync(conIntegrantes: true));

    // Los errores con código («[IMP-01] …») van al diálogo del diseño con el código en el título.
    private static async Task MostrarResultadoAsync(string tituloDeError, string mensaje)
    {
        if (string.IsNullOrWhiteSpace(mensaje))
        {
            return;
        }

        var fin = mensaje.StartsWith('[') ? mensaje.IndexOf(']') : -1;
        if (fin is > 0 and < 12)
        {
            var codigo = mensaje[..(fin + 1)];
            var cuerpo = mensaje[(fin + 1)..].TrimStart();
            var titulo = codigo switch
            {
                "[IMP-01]" => "No se pudo imprimir el boleto",
                "[IMP-02]" => "No se imprimió el boleto",
                _ => tituloDeError
            };
            await Dialogo.MostrarErrorAsync($"{codigo} {titulo}", cuerpo);
            return;
        }

        await Dialogo.MostrarErrorAsync(tituloDeError, mensaje);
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

        if (confirmar)
        {
            await _modelo.CerrarSesionAsync();
        }
    }
}
