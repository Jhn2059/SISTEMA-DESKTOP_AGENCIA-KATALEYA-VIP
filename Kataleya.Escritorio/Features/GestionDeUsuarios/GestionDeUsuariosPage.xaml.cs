using Kataleya.Cliente;
using Kataleya.Escritorio.Components.Layout;
using Kataleya.Escritorio.Servicios;
using Kataleya.Escritorio.UIHelpers;
using Microsoft.Maui.Graphics;

namespace Kataleya.Escritorio.Features.GestionDeUsuarios;

public partial class GestionDeUsuariosPage : ContentPage
{
    private readonly ClienteApi _cliente;
    private readonly INavegacion _navegacion;
    private readonly TemaServicio _tema;
    private bool _lateralVisible = true;

    public GestionDeUsuariosPage(
        GestionDeUsuariosViewModel modelo,
        ClienteApi cliente,
        INavegacion navegacion,
        TemaServicio tema)
    {
        InitializeComponent();
        _cliente = cliente;
        _navegacion = navegacion;
        _tema = tema;
        BindingContext = modelo;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();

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

    private void AlternarLateral()
    {
        _lateralVisible = !_lateralVisible;
        Raiz.ColumnDefinitions[0].Width = _lateralVisible ? new GridLength(232) : new GridLength(0);
        Lateral.IsVisible = _lateralVisible;
    }

    private async void AlTocarOpcion(object? remitente, OpcionSeleccionadaEventArgs argumentos)
    {
        if (BindingContext is not GestionDeUsuariosViewModel modelo)
        {
            return;
        }

        if (argumentos.Opcion == "panel")
        {
            await modelo.VolverCommand.ExecuteAsync(null);
            return;
        }

        if (argumentos.Opcion == "configuracion")
        {
            return;
        }

        if (argumentos.Opcion == "registrar-pasaje")
        {
            await _navegacion.IrARegistroDePasajeAsync();
            return;
        }

        if (argumentos.Opcion == "pasajes")
        {
            await _navegacion.IrAListaDePasajesAsync();
            return;
        }

        if (argumentos.Opcion == "cuadre-ventas")
        {
            await _navegacion.IrACuadreDeVentasAsync();
            return;
        }

        if (argumentos.Opcion == "registro-diferido")
        {
            await _navegacion.IrARegistroDiferidoAsync();
            return;
        }

        if (argumentos.Opcion == "bitacora" && _cliente.EsAdministrador)
        {
            await _navegacion.IrABitacoraAsync();
            return;
        }

        await DisplayAlertAsync(
            "Próximamente",
            $"La pantalla «{NombreDeOpcion(argumentos.Opcion)}» se implementará en la siguiente entrega.",
            "Entendido");
    }

    private static string NombreDeOpcion(string opcion) => opcion switch
    {
        "registrar-pasaje" => "Registrar pasaje",
        "pasajes" => "Pasajes",
        "cuadre-ventas" => "Cuadre de ventas",
        "registro-diferido" => "Registro diferido",
        "bitacora" => "Bitácora",
        "configuracion" => "Configuración",
        _ => opcion
    };

    private void AlEntrarBotonClaro(object? remitente, PointerEventArgs argumentos) =>
        BotonCrear.BackgroundColor = _tema.ColorDe("BotonClaroHover");

    private void AlSalirBotonClaro(object? remitente, PointerEventArgs argumentos) =>
        BotonCrear.BackgroundColor = _tema.ColorDe("BotonClaro");

    private void AlEntrarBotonOscuro(object? remitente, PointerEventArgs argumentos)
    {
        if (remitente is not Border borde)
        {
            return;
        }

        borde.BackgroundColor = _tema.ColorDe("BotonOscuroHover");
        borde.Stroke = new SolidColorBrush(_tema.ColorDe("BordeControlHover"));
    }

    private void AlSalirBotonOscuro(object? remitente, PointerEventArgs argumentos)
    {
        if (remitente is not Border borde)
        {
            return;
        }

        borde.BackgroundColor = _tema.ColorDe("BotonOscuro");
        borde.Stroke = new SolidColorBrush(_tema.ColorDe("BordeControl"));
    }

    private void AlEntrarBotonPeligro(object? remitente, PointerEventArgs argumentos)
    {
        BotonDesactivar.BackgroundColor = _tema.ColorDe("AcentoFondo");
        BotonDesactivar.Stroke = new SolidColorBrush(_tema.ColorDe("AcentoBorde"));
    }

    private void AlSalirBotonPeligro(object? remitente, PointerEventArgs argumentos)
    {
        BotonDesactivar.BackgroundColor = _tema.ColorDe("BotonOscuro");
        BotonDesactivar.Stroke = new SolidColorBrush(_tema.ColorDe("Peligro"));
    }

    private void AlSolicitarMenuDeCuenta(object? remitente, EventArgs argumentos) =>
        _ = AbrirMenuDeCuentaAsync();

    private void AlSolicitarCierreDeSesion(object? remitente, EventArgs argumentos) =>
        _ = ConfirmarCierreDeSesionAsync();

    private Task AbrirMenuDeCuentaAsync() =>
        MenuDeCuenta.MostrarAsync(this, _cliente, _tema, ConfirmarCierreDeSesionAsync);

    private async Task ConfirmarCierreDeSesionAsync()
    {
        var confirmar = await DisplayAlertAsync(
            "Cerrar sesión",
            "¿Desea cerrar la sesión actual?",
            "Cerrar sesión",
            "Cancelar");

        if (confirmar && BindingContext is GestionDeUsuariosViewModel modelo)
        {
            await modelo.CerrarSesionCommand.ExecuteAsync(null);
        }
    }
}
