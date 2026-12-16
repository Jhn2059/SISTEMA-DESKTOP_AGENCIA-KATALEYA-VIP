using Kataleya.Cliente;
using Kataleya.Escritorio.Components.Common;
using Kataleya.Escritorio.Components.Layout;
using Kataleya.Escritorio.Servicios;
using Kataleya.Escritorio.UIHelpers;

namespace Kataleya.Escritorio.Features.RegistroDePasaje;

public partial class RegistroDeGrupoPage : ContentPage
{
    private readonly ClienteApi _cliente;
    private readonly INavegacion _navegacion;
    private readonly TemaServicio _tema;

    public RegistroDeGrupoPage(
        RegistroDeGrupoViewModel modelo,
        ClienteApi cliente,
        INavegacion navegacion,
        TemaServicio tema)
    {
        InitializeComponent();
        _cliente = cliente;
        _navegacion = navegacion;
        _tema = tema;
        BindingContext = modelo;
        modelo.DialogoSolicitado += AlSolicitarDialogo;
    }

    /// <summary>Modificar un grupo guardado con los mismos pasos de su registro (RF-31).</summary>
    public void PrepararModificacion(long grupoId, Action<string>? alGuardar) =>
        ((RegistroDeGrupoViewModel)BindingContext).PrepararModificacion(grupoId, alGuardar);

    // VAL-04: diálogo del diseño en lugar de un texto suelto.
    private async void AlSolicitarDialogo(object? remitente, SolicitudDeDialogo solicitud) =>
        await Dialogo.MostrarErrorAsync(solicitud.TituloCompleto, solicitud.Mensaje);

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

    private async void AlTocarOpcion(object? remitente, OpcionSeleccionadaEventArgs argumentos)
    {
        if (argumentos.Opcion == "registrar-pasaje")
        {
            return;
        }

        if (argumentos.Opcion == "panel")
        {
            await _navegacion.IrAlPanelAsync();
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

        if (argumentos.Opcion == "configuracion" && _cliente.EsAdministrador)
        {
            await _navegacion.IrAConfiguracionAsync();
            return;
        }

        await DisplayAlertAsync(
            "Próximamente",
            $"La pantalla «{NombreDeOpcion(argumentos.Opcion)}» se implementará en la siguiente entrega.",
            "Entendido");
    }

    private static string NombreDeOpcion(string opcion) => opcion switch
    {
        "pasajes" => "Pasajes",
        "cuadre-ventas" => "Cuadre de ventas",
        "registro-diferido" => "Registro diferido",
        "bitacora" => "Bitácora",
        "configuracion" => "Configuración",
        _ => opcion
    };

    private void AlSolicitarMenuDeCuenta(object? remitente, EventArgs argumentos) =>
        _ = AbrirMenuDeCuentaAsync();

    private void AlSolicitarCierreDeSesion(object? remitente, EventArgs argumentos) =>
        _ = ConfirmarCierreDeSesionAsync();

    private Task AbrirMenuDeCuentaAsync() =>
        MenuDeCuenta.MostrarAsync(this, _cliente, _tema, ConfirmarCierreDeSesionAsync);

    private async Task ConfirmarCierreDeSesionAsync()
    {
        var confirmar = await Kataleya.Escritorio.Components.Common.Dialogo.ConfirmarCierreDeSesionAsync();

        if (confirmar && BindingContext is RegistroDeGrupoViewModel modelo)
        {
            await modelo.CerrarSesionAsync();
        }
    }
}
