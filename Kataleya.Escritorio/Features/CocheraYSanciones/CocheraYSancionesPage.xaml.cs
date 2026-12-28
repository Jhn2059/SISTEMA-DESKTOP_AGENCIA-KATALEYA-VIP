using Kataleya.Cliente;
using Kataleya.Escritorio.Components.Layout;
using Kataleya.Escritorio.Features.Comun;
using Kataleya.Escritorio.Servicios;

namespace Kataleya.Escritorio.Features.CocheraYSanciones;

public partial class CocheraYSancionesPage : PaginaDeModulo
{
    private readonly CocheraYSancionesViewModel _modelo;

    public CocheraYSancionesPage(CocheraYSancionesViewModel modelo, ClienteApi cliente, INavegacion navegacion, TemaServicio tema)
        : base(modelo, cliente, navegacion, tema)
    {
        _modelo = modelo;
        InitializeComponent();
    }

    private void AlElegirVehiculo(object? remitente, FilaDeTabla fila) => _modelo.ElegirVehiculo(fila);

    private async void AlElegirConductor(object? remitente, FilaDeTabla fila) => await _modelo.ElegirConductorAsync(fila);
}
