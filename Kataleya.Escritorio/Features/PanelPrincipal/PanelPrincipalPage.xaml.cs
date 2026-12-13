using System.Globalization;
using Kataleya.Cliente;
using Kataleya.Dominio.Enums;
using Kataleya.Escritorio.Components.Layout;
using Kataleya.Escritorio.Servicios;
using Kataleya.Escritorio.UIHelpers;
using Microsoft.Maui.Graphics;

namespace Kataleya.Escritorio.Features.PanelPrincipal;

public partial class PanelPrincipalPage : ContentPage
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-PE");

    private readonly ClienteApi _cliente;
    private readonly TemaServicio _tema;
    private readonly INavegacion _navegacion;
    private bool _lateralVisible = true;

    public PanelPrincipalPage(
        PanelPrincipalViewModel modelo,
        ClienteApi cliente,
        TemaServicio tema,
        INavegacion navegacion)
    {
        InitializeComponent();
        _cliente = cliente;
        _tema = tema;
        _navegacion = navegacion;
        BindingContext = modelo;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();

        var modelo = (PanelPrincipalViewModel)BindingContext;
        var nombre = _cliente.CuentaActual?.NombreUsuario;
        nombre = string.IsNullOrWhiteSpace(nombre) ? modelo.Nombre : nombre;

        ActualizarEncabezado(nombre);
        Superior.Nombre = nombre;
        Superior.Rol = modelo.Rol;
        Superior.Sede = modelo.Sede;
        BarraDeTitulo.ModoAplicacion(
            nombre,
            modelo.Rol,
            modelo.Sede,
            AlternarLateral,
            AbrirMenuDeCuentaAsync);
    }

    private void ActualizarEncabezado(string nombre)
    {
        var hora = DateTime.Now.Hour;
        var saludo = hora < 12
            ? "Buenos días"
            : hora < 19
                ? "Buenas tardes"
                : "Buenas noches";

        LblSaludo.Text = $"¡{saludo}, {nombre}!";

        var ahora = DateTime.Now;
        LblDia.Text = Capitalizar(ahora.ToString("dddd", Cultura));
        LblFecha.Text = ahora.ToString("d 'de' MMMM 'de' yyyy", Cultura);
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
        var opcion = argumentos.Opcion;

        if (opcion == "panel")
        {
            return;
        }

        if (opcion == "registrar-pasaje")
        {
            if (BindingContext is PanelPrincipalViewModel modelo)
            {
                await modelo.RegistrarPasajeCommand.ExecuteAsync(null);
            }

            return;
        }

        if (opcion == "pasajes")
        {
            if (BindingContext is PanelPrincipalViewModel modelo)
            {
                await modelo.AbrirListaDePasajesCommand.ExecuteAsync(null);
            }

            return;
        }

        if (opcion == "cuadre-ventas")
        {
            await _navegacion.IrACuadreDeVentasAsync();
            return;
        }

        if (opcion == "registro-diferido")
        {
            await _navegacion.IrARegistroDiferidoAsync();
            return;
        }

        if (opcion == "bitacora" && _cliente.EsAdministrador)
        {
            await _navegacion.IrABitacoraAsync();
            return;
        }

        if (opcion == "configuracion" && _cliente.EsAdministrador)
        {
            await _navegacion.IrAConfiguracionAsync();
            return;
        }

        await DisplayAlertAsync(
            "Próximamente",
            $"La pantalla «{NombreDeOpcion(opcion)}» se implementará en la siguiente entrega.",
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
        BotonRegistrarPasaje.BackgroundColor = _tema.ColorDe("BotonClaroHover");

    private void AlSalirBotonClaro(object? remitente, PointerEventArgs argumentos) =>
        BotonRegistrarPasaje.BackgroundColor = _tema.ColorDe("BotonClaro");

    private void AlEntrarBotonOscuro(object? remitente, PointerEventArgs argumentos)
    {
        BotonVerPasajes.BackgroundColor = _tema.ColorDe("BotonOscuroHover");
        BotonVerPasajes.Stroke = new SolidColorBrush(_tema.ColorDe("BordeControlHover"));
    }

    private void AlSalirBotonOscuro(object? remitente, PointerEventArgs argumentos)
    {
        BotonVerPasajes.BackgroundColor = _tema.ColorDe("BotonOscuro");
        BotonVerPasajes.Stroke = new SolidColorBrush(_tema.ColorDe("BordeControl"));
    }

    private async void AlTocarRegistrarPasaje(object? remitente, TappedEventArgs argumentos)
    {
        if (BindingContext is PanelPrincipalViewModel modelo)
        {
            await modelo.RegistrarPasajeCommand.ExecuteAsync(null);
        }
    }

    private async void AlTocarVerPasajes(object? remitente, TappedEventArgs argumentos)
    {
        if (BindingContext is PanelPrincipalViewModel modelo)
        {
            await modelo.AbrirListaDePasajesCommand.ExecuteAsync(null);
        }
    }

    private async void AlGenerarReporte(object? remitente, EventArgs argumentos)
    {
        if (BindingContext is not PanelPrincipalViewModel modelo)
        {
            return;
        }

        var indicacion = $"Contraseña del PDF del reporte de {modelo.AnioDelReporte}.";

        while (true)
        {
            var contrasena = await DisplayPromptAsync(
                "Generar reporte anual",
                indicacion,
                "Generar reporte",
                "Cancelar",
                "Contraseña del PDF",
                100,
                Keyboard.Text);

            if (contrasena is null)
            {
                return; // canceló
            }

            if (!string.IsNullOrEmpty(contrasena))
            {
                await modelo.GenerarReporteAnualAsync(contrasena);
                return;
            }

            indicacion = "Escriba una contraseña para el PDF.";
        }
    }

    private void AlSolicitarMenuDeCuenta(object? remitente, EventArgs argumentos) =>
        _ = AbrirMenuDeCuentaAsync();

    private void AlSolicitarTema(object? remitente, Tema tema) =>
        _ = MenuDeCuenta.CambiarTemaAsync(this, _cliente, _tema, tema);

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

        if (confirmar && BindingContext is PanelPrincipalViewModel modelo)
        {
            await modelo.CerrarSesionCommand.ExecuteAsync(null);
        }
    }

    private static string Capitalizar(string texto) =>
        string.IsNullOrEmpty(texto)
            ? texto
            : char.ToUpper(texto[0], Cultura) + texto[1..];
}
