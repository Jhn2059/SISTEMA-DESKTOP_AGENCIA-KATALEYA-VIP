using Kataleya.Cliente;
using Kataleya.Escritorio.Components.Layout;
using Kataleya.Escritorio.Features.Comun;
using Kataleya.Escritorio.Servicios;

namespace Kataleya.Escritorio.Features.IngresosYEgresos;

public partial class IngresosYEgresosPage : PaginaDeModulo
{
    private readonly IngresosYEgresosViewModel _modelo;

    public IngresosYEgresosPage(IngresosYEgresosViewModel modelo, ClienteApi cliente, INavegacion navegacion, TemaServicio tema)
        : base(modelo, cliente, navegacion, tema)
    {
        _modelo = modelo;
        InitializeComponent();
    }

    private void AlElegirAmbito(object? remitente, FilaDeTabla fila) => _modelo.VerMovimientosDe(fila);
}
