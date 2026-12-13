using Kataleya.Escritorio.Features.ListaDePasajes;
using Kataleya.Movil.Components;

namespace Kataleya.Movil.Features.ListaDePasajes;

public partial class ListaDePasajesPage : PaginaMovil
{
    private readonly ListaDePasajesViewModel _modelo;

    public ListaDePasajesPage(ListaDePasajesViewModel modelo)
    {
        InitializeComponent();
        _modelo = modelo;
        BindingContext = modelo;
    }

    private void AlAlternarFiltros(object? remitente, TappedEventArgs argumentos)
    {
        MasFiltros.IsVisible = !MasFiltros.IsVisible;
        ChevronFiltros.Rotation = MasFiltros.IsVisible ? 180 : 0;
    }

    // En el celular cada tarjeta trae sus botones: se elige la fila y se usa el mismo comando de la laptop.
    private async void AlAbrirDetalle(object? remitente, EventArgs argumentos)
    {
        if (Seleccionar(remitente))
        {
            await _modelo.AbrirDetalleCommand.ExecuteAsync(null);
        }
    }

    private async void AlCopiarDatos(object? remitente, EventArgs argumentos)
    {
        if (Seleccionar(remitente))
        {
            await _modelo.CopiarDatosCommand.ExecuteAsync(null);
        }
    }

    private bool Seleccionar(object? remitente)
    {
        if (remitente is not Button { CommandParameter: FilaDePasaje fila })
        {
            return false;
        }

        _modelo.SeleccionarFila(fila);
        return true;
    }
}
