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
        modelo.EsDiferido = true;
        BindingContext = modelo;
        MostrarElPrimerError(modelo, Desplazamiento);
        modelo.PropertyChanged += (_, argumentos) =>
        {
            if (argumentos.PropertyName is nameof(RegistroDePasajeViewModel.MensajeDeExito)
                or nameof(RegistroDePasajeViewModel.MensajeDeError))
            {
                _ = Desplazamiento.ScrollToAsync(0, 0, true);
            }
        };
    }

    private async void AlCambiarOrigen(object? remitente, EventArgs argumentos) =>
        await _modelo.CambiarOrigenODestinoAsync(cambioElOrigen: true);

    private async void AlCambiarDestino(object? remitente, EventArgs argumentos) =>
        await _modelo.CambiarOrigenODestinoAsync(cambioElOrigen: false);

    private async void AlCambiarFecha(object? remitente, DateChangedEventArgs argumentos) =>
        await _modelo.CambiarFechaAsync();

    private async void AlCambiarHorario(object? remitente, EventArgs argumentos) =>
        await _modelo.CambiarSalidaAsync();
}
