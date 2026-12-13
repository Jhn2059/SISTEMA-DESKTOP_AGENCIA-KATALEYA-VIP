using Kataleya.Contratos;
using Kataleya.Escritorio.Features.RegistroDePasaje;
using Kataleya.Movil.Components;

namespace Kataleya.Movil.Features.RegistroDiferido;

/// <summary>Registro diferido (RF-17) en el celular: usa el mismo modelo que el registro de pasaje.</summary>
public partial class RegistroDiferidoPage : PaginaMovil
{
    private readonly RegistroDePasajeViewModel _modelo;

    public RegistroDiferidoPage(RegistroDePasajeViewModel modelo)
    {
        InitializeComponent();
        _modelo = modelo;
        BindingContext = modelo;
        modelo.PropertyChanged += (_, argumentos) =>
        {
            if (argumentos.PropertyName is nameof(RegistroDePasajeViewModel.MensajeDeExito)
                or nameof(RegistroDePasajeViewModel.MensajeDeError))
            {
                _ = Desplazamiento.ScrollToAsync(0, 0, true);
            }
        };
    }

    private async void AlCambiarOrigen(object? remitente, EventArgs argumentos)
    {
        if (OrigenPicker.SelectedItem is not DatosDeDestino origen)
        {
            return;
        }

        var sentido = string.Equals(origen.Nombre, "Huancayo", StringComparison.OrdinalIgnoreCase)
            ? _modelo.Sentidos[0]
            : _modelo.Sentidos[1];

        if (ReferenceEquals(_modelo.SentidoSeleccionado, sentido))
        {
            return;
        }

        _modelo.SentidoSeleccionado = sentido;
        await _modelo.CambiarSentidoAsync();
    }

    private async void AlCambiarFecha(object? remitente, DateChangedEventArgs argumentos) =>
        await _modelo.CambiarSalidaAsync();

    private async void AlCambiarHorario(object? remitente, EventArgs argumentos) =>
        await _modelo.CambiarSalidaAsync();
}
