using Kataleya.Escritorio.Components.Common;
using Kataleya.Escritorio.Features.DetalleDePasaje;
using Kataleya.Movil.Components;

namespace Kataleya.Movil.Features.DetalleDePasaje;

public partial class DetalleDePasajePage : PaginaMovil
{
    private readonly DetalleDePasajeViewModel _modelo;

    public DetalleDePasajePage(DetalleDePasajeViewModel modelo)
    {
        InitializeComponent();
        _modelo = modelo;
        BindingContext = modelo;
        modelo.Pagos.CollectionChanged += (_, _) => SinPagos.IsVisible = modelo.Pagos.Count == 0;
        modelo.PropertyChanged += (_, argumentos) =>
        {
            // Cobro y modificación se abren dentro de la pantalla: se lleva la vista hasta ellos.
            if (argumentos.PropertyName is nameof(DetalleDePasajeViewModel.MostrarCobro) && modelo.MostrarCobro)
            {
                _ = Desplazamiento.ScrollToAsync(TarjetaDeCobro, ScrollToPosition.Start, true);
            }
            else if (argumentos.PropertyName is nameof(DetalleDePasajeViewModel.MostrarModificacion) && modelo.MostrarModificacion)
            {
                _ = Desplazamiento.ScrollToAsync(TarjetaDeModificacion, ScrollToPosition.Start, true);
            }
            else if (argumentos.PropertyName is nameof(DetalleDePasajeViewModel.MensajeDeExito)
                     or nameof(DetalleDePasajeViewModel.MensajeDeError))
            {
                _ = Desplazamiento.ScrollToAsync(0, 0, true);
            }
        };
    }

    public void Preparar(long idPasaje, long? grupoId) =>
        _modelo.Preparar(idPasaje, grupoId);

    private async void AlTocarImprimir(object? remitente, EventArgs argumentos)
    {
        if (_modelo.PuedeImprimir)
        {
            await MostrarResultadoAsync("No se pudo imprimir el boleto", await _modelo.ImprimirAsync());
        }
    }

    private async void AlTocarReimprimir(object? remitente, EventArgs argumentos)
    {
        if (_modelo.PuedeReimprimir)
        {
            await MostrarResultadoAsync("No se pudo reimprimir el boleto", await _modelo.ImprimirAsync());
        }
    }

    private async void AlTocarImprimirDelGrupo(object? remitente, EventArgs argumentos) =>
        await MostrarResultadoAsync("No se pudo imprimir el boleto", await _modelo.ImprimirAsync());

    private async void AlTocarImprimirConIntegrantes(object? remitente, EventArgs argumentos) =>
        await MostrarResultadoAsync("No se pudo imprimir el boleto", await _modelo.ImprimirAsync(conIntegrantes: true));

    // Como en la laptop: los errores con código («[IMP-01] …») llevan el código en el título.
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

    // IU-P05 anular: confirmación con el motivo obligatorio en el mismo diálogo.
    private async void AlTocarAnular(object? remitente, EventArgs argumentos)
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

    private async void AlTocarNoSePresento(object? remitente, EventArgs argumentos)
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

    private void AlTocarModificar(object? remitente, EventArgs argumentos) =>
        _modelo.AbrirModificacion();

    private async void AlTocarModificarGrupo(object? remitente, EventArgs argumentos) =>
        await _modelo.AbrirModificacionDelGrupoAsync();

    private async void AlTocarCambiarAsiento(object? remitente, EventArgs argumentos)
    {
        var texto = await DisplayPromptAsync(
            "Cambiar asiento",
            "Escriba el número del nuevo asiento. El servidor verificará que esté libre.",
            "Cambiar",
            "Cancelar",
            "Número de asiento",
            maxLength: 3,
            keyboard: Keyboard.Numeric);

        if (!int.TryParse(texto, out var asiento) || asiento <= 0)
        {
            return;
        }

        var mensaje = await _modelo.CambiarAsientoAsync(asiento);
        if (mensaje != _modelo.MensajeDeExito && !string.IsNullOrWhiteSpace(mensaje))
        {
            await Dialogo.MostrarErrorAsync("No se cambió el asiento", mensaje);
        }
    }
}
