using Kataleya.Cliente;
using Kataleya.Escritorio.Components.Layout;
using Kataleya.Escritorio.Features.Comun;
using Kataleya.Escritorio.Servicios;

namespace Kataleya.Escritorio.Features.Turnos;

public partial class TurnosPage : PaginaDeModulo
{
    private readonly TurnosViewModel _modelo;

    public TurnosPage(TurnosViewModel modelo, ClienteApi cliente, INavegacion navegacion, TemaServicio tema)
        : base(modelo, cliente, navegacion, tema)
    {
        _modelo = modelo;
        InitializeComponent();
    }
}
