using Kataleya.Cliente;
using Kataleya.Dominio.Enums;
using Microsoft.Maui.ApplicationModel;

namespace Kataleya.Escritorio.Servicios;

public static class MenuDeCuenta
{
    private const string AcercaDelSistema = "Acerca del sistema";
    private const string CerrarSesion = "Cerrar sesión";

    /// <summary>
    /// Menú de la cuenta (arriba a la derecha): «Acerca del sistema» y «Cerrar sesión», cada una con
    /// su ícono y con los colores de los diálogos de Kataleya. El tema se cambia con el interruptor
    /// claro/oscuro que está al lado, así que ya no se repite aquí.
    /// </summary>
    public static async Task MostrarAsync(
        Page pagina,
        ClienteApi cliente,
        TemaServicio tema,
        Func<Task> cerrarSesion)
    {
#if WINDOWS
        var barra = pagina.GetVisualTreeDescendants()
            .OfType<Components.Layout.BarraSuperior>()
            .FirstOrDefault();
        if (barra is null)
        {
            return;
        }

        var opcion = await Plataforma.MenuDeCuentaKataleya.MostrarAsync(
            barra.AnclaDeCuenta,
            [
                (AcercaDelSistema, "IconoInfo"),
                (CerrarSesion, "IconoSalir")
            ]);
#else
        var opcion = await pagina.DisplayActionSheetAsync(
            "Cuenta",
            "Cancelar",
            null,
            AcercaDelSistema,
            CerrarSesion);
#endif

        switch (opcion)
        {
            case AcercaDelSistema:
                await Components.Common.Dialogo.MostrarAcercaDelSistemaAsync();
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
