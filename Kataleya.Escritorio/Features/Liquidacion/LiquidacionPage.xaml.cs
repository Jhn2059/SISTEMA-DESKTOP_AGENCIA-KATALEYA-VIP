using Kataleya.Cliente;
using Kataleya.Escritorio.Components.Layout;
using Kataleya.Escritorio.Features.Comun;
using Kataleya.Escritorio.Servicios;

namespace Kataleya.Escritorio.Features.Liquidacion;

public partial class LiquidacionPage : PaginaDeModulo
{
    private readonly LiquidacionViewModel _modelo;

    public LiquidacionPage(LiquidacionViewModel modelo, ClienteApi cliente, INavegacion navegacion, TemaServicio tema)
        : base(modelo, cliente, navegacion, tema)
    {
        _modelo = modelo;
        InitializeComponent();
    }

    private async void AlElegir(object? remitente, FilaDeTabla fila) => await _modelo.ElegirAsync(fila);
}
