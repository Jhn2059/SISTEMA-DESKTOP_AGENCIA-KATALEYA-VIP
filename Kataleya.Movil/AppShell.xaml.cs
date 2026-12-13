using Kataleya.Movil.Features.InicioDeSesion;

namespace Kataleya.Movil;

public partial class AppShell : Shell
{
    public AppShell(InicioDeSesionPage inicio)
    {
        InitializeComponent();
        ContenidoInicial.Content = inicio;
    }
}
