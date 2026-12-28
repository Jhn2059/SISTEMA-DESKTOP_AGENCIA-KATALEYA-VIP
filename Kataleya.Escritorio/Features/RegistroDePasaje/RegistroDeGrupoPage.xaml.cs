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

    public bool EsModificacion => ((RegistroDeGrupoViewModel)BindingContext).EsModificacion;

    /// <summary>Modificar un grupo guardado con los mismos pasos de su registro (RF-31).</summary>
    public void PrepararModificacion(long grupoId, Action<string>? alGuardar)
    {
        Lateral.OpcionActiva = "pasajes";
        ((RegistroDeGrupoViewModel)BindingContext).PrepararModificacion(grupoId, alGuardar);
    }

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

        if (confirmar && BindingContext is RegistroDeGrupoViewModel modelo)
        {
            await modelo.CerrarSesionAsync();
        }
    }
}
