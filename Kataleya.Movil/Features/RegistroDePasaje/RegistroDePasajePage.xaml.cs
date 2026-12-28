using Kataleya.Escritorio.Components.Common;
using Kataleya.Escritorio.Features.RegistroDePasaje;
using Kataleya.Movil.Components;

namespace Kataleya.Movil.Features.RegistroDePasaje;

public partial class RegistroDePasajePage : PaginaMovil
{
    private readonly RegistroDePasajeViewModel _modelo;

    public RegistroDePasajePage(RegistroDePasajeViewModel modelo)
    {
        InitializeComponent();
        _modelo = modelo;
        BindingContext = modelo;
        modelo.DialogoSolicitado += AlSolicitarDialogo;
        MostrarElPrimerError(modelo, Desplazamiento);
        modelo.PropertyChanged += (_, argumentos) =>
        {
            // Al cambiar de paso o registrar, la pantalla vuelve arriba para ver el aviso.
            if (argumentos.PropertyName is nameof(RegistroDePasajeViewModel.PasoActual)
                or nameof(RegistroDePasajeViewModel.MensajeDeExito))
            {
                _ = Desplazamiento.ScrollToAsync(0, 0, true);
            }
        };
    }

    // Errores con código (VAL-01, VAL-02, VAL-06, PAG-01, PAG-02, CON-03): diálogo del diseño.
    private async void AlSolicitarDialogo(object? remitente, SolicitudDeDialogo solicitud)
    {
        if (!solicitud.ConReintento)
        {
            await Dialogo.MostrarErrorAsync(solicitud.TituloCompleto, solicitud.Mensaje);
            return;
        }

        if (await Dialogo.MostrarErrorConOpcionAsync(solicitud.TituloCompleto, solicitud.Mensaje, "Reintentar", "Cancelar"))
        {
            await _modelo.ReintentarRegistroAsync();
        }
    }

    private async void AlCambiarOrigen(object? remitente, EventArgs argumentos) =>
        await _modelo.CambiarOrigenODestinoAsync(cambioElOrigen: true);

    private async void AlCambiarDestino(object? remitente, EventArgs argumentos) =>
        await _modelo.CambiarOrigenODestinoAsync(cambioElOrigen: false);

    private async void AlCambiarFecha(object? remitente, DateChangedEventArgs argumentos) =>
        await _modelo.CambiarFechaAsync();

    private async void AlCambiarHora(object? remitente, EventArgs argumentos) =>
        await _modelo.CambiarSalidaAsync();

    private void AlVolver(object? remitente, EventArgs argumentos) => _modelo.IrAlPaso1Command.Execute(null);

    protected override bool VolverDentroDeLaPagina()
    {
        if (!_modelo.EsPaso2)
        {
            return false;
        }

        _modelo.IrAlPaso1Command.Execute(null);
        return true;
    }

    private void AlTocarAsiento(object? remitente, TappedEventArgs argumentos)
    {
        if (argumentos.Parameter is CeldaDeAsiento celda)
        {
            _modelo.SeleccionarAsiento(celda);
        }
    }
}
