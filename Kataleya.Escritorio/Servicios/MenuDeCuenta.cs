using Kataleya.Cliente;
using Kataleya.Dominio.Enums;
using Microsoft.Maui.ApplicationModel;

namespace Kataleya.Escritorio.Servicios;

public static class MenuDeCuenta
{
    private const string TemaClaro = "Tema claro";
    private const string TemaOscuro = "Tema oscuro";
    private const string AcercaDelSistema = "Acerca del sistema";
    private const string CerrarSesion = "Cerrar sesión";

    public static async Task MostrarAsync(
        Page pagina,
        ClienteApi cliente,
        TemaServicio tema,
        Func<Task> cerrarSesion)
    {
        var opcion = await pagina.DisplayActionSheetAsync(
            "Cuenta",
            "Cancelar",
            null,
            TemaClaro,
            TemaOscuro,
            AcercaDelSistema,
            CerrarSesion);

        switch (opcion)
        {
            case TemaClaro:
                await CambiarTemaAsync(pagina, cliente, tema, Tema.Claro);
                break;
            case TemaOscuro:
                await CambiarTemaAsync(pagina, cliente, tema, Tema.Oscuro);
                break;
            case AcercaDelSistema:
                await pagina.DisplayAlertAsync(
                    "Acerca del sistema",
                    $"Sistema de la Agencia Kataleya VIP{Environment.NewLine}" +
                    $"Versión {AppInfo.Current.VersionString} ({AppInfo.Current.BuildString}){Environment.NewLine}{Environment.NewLine}" +
                    "Empresa Turismo VIP Kataleya S.V. E.I.R.L.",
                    "Aceptar");
                break;
            case CerrarSesion:
                await cerrarSesion();
                break;
        }
    }

    public static async Task CambiarTemaAsync(
        Page pagina,
        ClienteApi cliente,
        TemaServicio tema,
        Tema nuevo)
    {
        tema.Aplicar(nuevo);

        var cuenta = cliente.CuentaActual;
        if (cuenta is null)
        {
            return;
        }

        var resultado = await cliente.GuardarTemaAsync(cuenta.Id, nuevo);

        if (resultado.Exito)
        {
            cuenta.Tema = nuevo;
            return;
        }

        var codigo = string.IsNullOrWhiteSpace(resultado.CodigoDeError)
            ? string.Empty
            : $" [{resultado.CodigoDeError}]";

        await pagina.DisplayAlertAsync(
            "No se guardó el tema",
            $"El tema cambió en este equipo, pero no se pudo guardar en su cuenta.{codigo}",
            "Aceptar");
    }
}
