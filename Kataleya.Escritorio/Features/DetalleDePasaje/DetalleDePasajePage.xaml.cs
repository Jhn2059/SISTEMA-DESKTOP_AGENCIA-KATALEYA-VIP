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

    private async void AlTocarOpcion(object? remitente, OpcionSeleccionadaEventArgs argumentos) =>
        await _navegacion.IrAOpcionAsync(argumentos.Opcion);

    // IU-P05 anular (Penpot): diálogo de confirmación con el motivo obligatorio en el mismo diálogo.
    private async void AlTocarAnular(object? remitente, TappedEventArgs argumentos)
    {
        var aviso = _modelo.FaltanMenosDeTresHoras
            ? "Faltan menos de 3 horas: el adelanto queda retenido. Puede devolverlo solo como excepción, con su motivo."
            : null;

        var devolver = false;
        var motivo = await Dialogo.ConfirmarConMotivoAsync(
            $"¿Anular el pasaje {_modelo.CodigoDelPasaje}?",
            "No se puede deshacer.",
            "Motivo de la anulación",
            "Sí, anular",
            "Escriba el motivo de la anulación.",
            aviso,
            casilla: _modelo.CasillaDeExcepcion,
            alMarcar: marcada => devolver = marcada);

        if (motivo is not null)
        {
            await _modelo.AnularAsync(motivo, devolver);
        }
    }

    private async void AlTocarNoSePresento(object? remitente, TappedEventArgs argumentos)
    {
        if (!_modelo.PuedeMarcarNoSePresento)
        {
            return;
        }

        var confirmar = await Dialogo.ConfirmarAsync(
            "¿Marcar «No se presentó»?",
            _modelo.MensajeDeNoSePresento,
            "Sí, marcar");

        if (confirmar)
        {
            await _modelo.MarcarNoSePresentoAsync();
        }
    }

    private void AlTocarIntegrante(object? remitente, TappedEventArgs argumentos)
    {
        if (argumentos.Parameter is FilaDeIntegrante fila)
        {
            _modelo.ElegirIntegrante(fila);
        }
    }

    // Un grupo no se anula: se cancela. A destiempo, la agencia escribe cuánto devuelve.
    private async void AlTocarCancelarGrupo(object? remitente, TappedEventArgs argumentos)
    {
        var monto = _modelo.CrearMontoADevolver();
        var motivo = await Dialogo.ConfirmarConMotivoYMontoAsync(
            $"¿Cancelar el grupo {_modelo.Grupo?.Codigo}?",
            _modelo.MensajeDeCancelacion,
            "Motivo de la cancelación",
            "Sí, cancelar grupo",
            "Escriba el motivo de la cancelación.",
            monto is null ? null : "Faltan menos de 3 horas para la salida: indique cuánto se devuelve.",
            monto);

        if (motivo is not null)
        {
            await _modelo.CancelarGrupoAsync(motivo, monto?.Valor);
        }
    }

    // IU-P03 modificar: los mismos dos pasos del registro, con los datos guardados.
    private async void AlTocarModificar(object? remitente, TappedEventArgs argumentos)
    {
        if (_modelo is { PuedeModificar: true, Pasaje: { } pasaje } && _navegacion is Navegacion laptop)
        {
            _modelo.MensajeDeExito = string.Empty;
            await laptop.IrAModificarPasajeAsync(pasaje, _modelo.EstadoTexto, mensaje => _modelo.MensajeDeExito = mensaje);
        }
    }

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
