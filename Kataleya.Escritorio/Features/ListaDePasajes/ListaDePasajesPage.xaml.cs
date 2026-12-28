using Kataleya.Cliente;
using Kataleya.Escritorio.Components.Layout;
using Kataleya.Escritorio.Servicios;
using Kataleya.Escritorio.UIHelpers;

namespace Kataleya.Escritorio.Features.ListaDePasajes;

public partial class ListaDePasajesPage : ContentPage
{
    private const double AltoMinimoDeTabla = 280;

    private readonly ClienteApi _cliente;
    private readonly INavegacion _navegacion;
    private readonly TemaServicio _tema;

    public ListaDePasajesPage(
        ListaDePasajesViewModel modelo,
        ClienteApi cliente,
        INavegacion navegacion,
        TemaServicio tema)
    {
        InitializeComponent();
        _cliente = cliente;
        _navegacion = navegacion;
        _tema = tema;
        BindingContext = modelo;
        Zona.SizeChanged += (_, _) => AjustarTabla();
        Contenido.SizeChanged += (_, _) => AjustarTabla();
        NotaDeImpresion.SizeChanged += (_, _) => AjustarTabla();
    }

    // La tabla usa el alto que deja libre el resto de la página; en ventanas bajas, 280 como mínimo.
    private void AjustarTabla()
    {
        if (Zona.Height <= 0 || Contenido.Height <= 0 || Tabla.Height <= 0)
        {
            return;
        }

        // Contenido se estira al alto de la zona: lo ocupado se mide por su último elemento visible.
        var ocupado = Contenido.Children.OfType<View>().Where(vista => vista.IsVisible).Max(vista => vista.Y + vista.Height)
            + Contenido.Padding.Bottom;
        var alto = Math.Max(AltoMinimoDeTabla, Math.Floor(Zona.Height - (ocupado - Tabla.Height)));
        if (Math.Abs(alto - Tabla.HeightRequest) > 1)
        {
            Tabla.HeightRequest = alto;
        }
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Lateral.AjustarA(Raiz);

        var cuenta = _cliente.CuentaActual;

        Superior.Nombre = cuenta?.NombreUsuario ?? string.Empty;
        Superior.Rol = cuenta?.Rol ?? string.Empty;
        Superior.Sede = cuenta?.Sede ?? string.Empty;
        BarraDeTitulo.ModoAplicacion(
            cuenta?.NombreUsuario ?? string.Empty,
            cuenta?.Rol ?? string.Empty,
            cuenta?.Sede ?? string.Empty,
            AlternarLateral,
            AbrirMenuDeCuentaAsync);
    }

    private void AlSolicitarMenu(object? remitente, EventArgs argumentos) =>
        AlternarLateral();

    private void AlternarLateral() =>
        Lateral.Alternar(Raiz);

    private void AlSeleccionarFila(object? remitente, TappedEventArgs argumentos)
    {
        if (argumentos.Parameter is FilaDePasaje fila &&
            BindingContext is ListaDePasajesViewModel modelo)
        {
            modelo.SeleccionarFila(fila);
        }
    }

    private async void AlTocarOpcion(object? remitente, OpcionSeleccionadaEventArgs argumentos) =>
        await _navegacion.IrAOpcionAsync(argumentos.Opcion);

    private void AlSolicitarMenuDeCuenta(object? remitente, EventArgs argumentos) =>
        _ = AbrirMenuDeCuentaAsync();

    private void AlSolicitarCierreDeSesion(object? remitente, EventArgs argumentos) =>
        _ = ConfirmarCierreDeSesionAsync();

    private Task AbrirMenuDeCuentaAsync() =>
        MenuDeCuenta.MostrarAsync(this, _cliente, _tema, ConfirmarCierreDeSesionAsync);

    private async Task ConfirmarCierreDeSesionAsync()
    {
        var confirmar = await Kataleya.Escritorio.Components.Common.Dialogo.ConfirmarCierreDeSesionAsync();

        if (confirmar && BindingContext is ListaDePasajesViewModel modelo)
        {
            await modelo.CerrarSesionAsync();
        }
    }
}
