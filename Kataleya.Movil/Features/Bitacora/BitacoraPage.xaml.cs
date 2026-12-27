using Kataleya.Escritorio.Features.Bitacora;
using Kataleya.Movil.Components;

namespace Kataleya.Movil.Features.Bitacora;

public partial class BitacoraPage : PaginaMovil
{
    public BitacoraPage(BitacoraViewModel modelo)
    {
        InitializeComponent();
        BindingContext = modelo;
    }
}
