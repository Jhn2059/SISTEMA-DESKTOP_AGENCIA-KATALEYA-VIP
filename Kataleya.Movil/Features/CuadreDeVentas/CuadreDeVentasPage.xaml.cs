using Kataleya.Escritorio.Features.CuadreDeVentas;
using Kataleya.Movil.Components;

namespace Kataleya.Movil.Features.CuadreDeVentas;

public partial class CuadreDeVentasPage : PaginaMovil
{
    private readonly CuadreDeVentasViewModel _modelo;

    public CuadreDeVentasPage(CuadreDeVentasViewModel modelo)
    {
        InitializeComponent();
        _modelo = modelo;
        BindingContext = modelo;
    }

    private void AlCambiarFecha(object? remitente, DateChangedEventArgs argumentos) =>
        _ = _modelo.CargarCommand.ExecuteAsync(null);

    // Cada tarjeta trae su «Ver detalle»: se elige el emisor y se usa el comando de la laptop.
    private async void AlVerDetalle(object? remitente, EventArgs argumentos)
    {
        if (remitente is Button { CommandParameter: FilaDeCuadre fila })
        {
            _modelo.SeleccionarFila(fila);
            await _modelo.VerDetalleCommand.ExecuteAsync(null);
        }
    }
}
