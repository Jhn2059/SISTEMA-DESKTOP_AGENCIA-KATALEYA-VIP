using Kataleya.Cliente;
using Kataleya.Escritorio.Components.Layout;
using Kataleya.Escritorio.Features.Comun;
using Kataleya.Escritorio.Servicios;

namespace Kataleya.Escritorio.Features.SalidasDelDia;

public partial class SalidasDelDiaPage : PaginaDeModulo
{
    private readonly SalidasDelDiaViewModel _modelo;

    public SalidasDelDiaPage(SalidasDelDiaViewModel modelo, ClienteApi cliente, INavegacion navegacion, TemaServicio tema)
        : base(modelo, cliente, navegacion, tema)
    {
        _modelo = modelo;
        InitializeComponent();
    }

    private void AlElegir(object? remitente, FilaDeTabla fila) => _modelo.Elegir(fila);
}
