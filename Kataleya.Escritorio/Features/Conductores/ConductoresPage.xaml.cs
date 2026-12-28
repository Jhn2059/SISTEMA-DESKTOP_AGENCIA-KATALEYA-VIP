using Kataleya.Cliente;
using Kataleya.Escritorio.Components.Layout;
using Kataleya.Escritorio.Features.Comun;
using Kataleya.Escritorio.Servicios;

namespace Kataleya.Escritorio.Features.Conductores;

public partial class ConductoresPage : PaginaDeModulo
{
    private readonly ConductoresViewModel _modelo;

    public ConductoresPage(ConductoresViewModel modelo, ClienteApi cliente, INavegacion navegacion, TemaServicio tema)
        : base(modelo, cliente, navegacion, tema)
    {
        _modelo = modelo;
        InitializeComponent();
    }

    private void AlElegirConductor(object? remitente, FilaDeTabla fila) => _modelo.ElegirConductor(fila);

    private void AlElegirVehiculo(object? remitente, FilaDeTabla fila) => _modelo.ElegirVehiculo(fila);
}
