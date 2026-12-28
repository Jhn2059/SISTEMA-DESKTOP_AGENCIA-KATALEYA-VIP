using Kataleya.Contratos.Cuentas;
using Kataleya.Dominio.DataObjects;
using Kataleya.Escritorio.Components.Common;
using Kataleya.Escritorio.Features.Comun;
using Kataleya.Escritorio.Servicios;
using Kataleya.Movil.Features.Cuentas;
using Microsoft.Extensions.DependencyInjection;

namespace Kataleya.Movil.Servicios;

/// <summary>IDialogos del celular: los mismos diálogos que en la laptop, con páginas a 360 de ancho.</summary>
public sealed class DialogosMovil : IDialogos
{
    private readonly IServiceProvider _servicios;

    public DialogosMovil(IServiceProvider servicios) =>
        _servicios = servicios ?? throw new ArgumentNullException(nameof(servicios));

    public async Task<SolicitudDeCuenta?> PedirDatosDeCuentaAsync(
        IReadOnlyList<DatosDeRol> roles,
        IReadOnlyList<DatosDeSede> sedes,
        IReadOnlyDictionary<string, string>? errores = null,
        SolicitudDeCuenta? anterior = null,
        IReadOnlyList<ConductorDelPadron>? conductores = null)
    {
        var pagina = _servicios.GetRequiredService<DialogoDeCuentaPage>();
        pagina.Modelo.Inicializar(roles, sedes, errores, anterior, conductores);
        await Shell.Current.Navigation.PushModalAsync(pagina);
        return await pagina.Modelo.Resultado;
    }

    public async Task<string?> PedirContrasenaAsync(
        string nombreUsuario,
        IReadOnlyDictionary<string, string>? errores = null)
    {
        var pagina = _servicios.GetRequiredService<DialogoDeContrasenaPage>();
        pagina.Modelo.Inicializar(nombreUsuario, errores);
        await Shell.Current.Navigation.PushModalAsync(pagina);
        return await pagina.Modelo.Resultado;
    }

    public Task<bool> ConfirmarAsync(
        string titulo,
        string mensaje,
        string textoAceptar,
        string textoCancelar) =>
        Dialogo.ConfirmarAsync(titulo, mensaje, textoAceptar, textoCancelar);

    public Task MostrarMensajeAsync(string titulo, string mensaje) =>
        Shell.Current.CurrentPage.DisplayAlertAsync(titulo, mensaje, "Aceptar");

    public Task<bool> ConfirmarAccionAsync(
        string titulo,
        string mensaje,
        string textoAceptar,
        string textoCancelar,
        string icono) =>
        Dialogo.ConfirmarAccionAsync(titulo, mensaje, textoAceptar, textoCancelar, icono);

    public Task<bool> PedirDatosAsync(
        string titulo,
        string textoGuardar,
        IReadOnlyList<Campo> campos,
        Func<Task<string?>> guardar,
        string? nota = null) =>
        Formulario.MostrarAsync(titulo, textoGuardar, campos, guardar, nota);

    public Task MostrarFotosAsync(string titulo, IReadOnlyList<FotoParaVer> fotos, string? nota = null) =>
        Formulario.MostrarFotosAsync(titulo, fotos, nota);
}