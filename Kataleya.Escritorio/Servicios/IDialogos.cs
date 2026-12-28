using Kataleya.Contratos.Cuentas;
using Kataleya.Dominio.DataObjects;
using Kataleya.Escritorio.Features.Comun;

namespace Kataleya.Escritorio.Servicios;

public interface IDialogos
{
    Task<SolicitudDeCuenta?> PedirDatosDeCuentaAsync(
        IReadOnlyList<DatosDeRol> roles,
        IReadOnlyList<DatosDeSede> sedes,
        IReadOnlyDictionary<string, string>? errores = null,
        SolicitudDeCuenta? anterior = null,
        IReadOnlyList<ConductorDelPadron>? conductores = null);

    Task<string?> PedirContrasenaAsync(
        string nombreUsuario,
        IReadOnlyDictionary<string, string>? errores = null);

    Task<bool> ConfirmarAsync(
        string titulo,
        string mensaje,
        string textoAceptar,
        string textoCancelar);

    Task MostrarMensajeAsync(string titulo, string mensaje);

    /// <summary>Confirmación de algo que no destruye nada: botón principal azul y el ícono indicado.</summary>
    Task<bool> ConfirmarAccionAsync(string titulo, string mensaje, string textoAceptar, string textoCancelar, string icono);

    /// <summary>
    /// Formulario con campos. <paramref name="guardar"/> devuelve null si se guardó, o el mensaje que
    /// se muestra sin cerrar el formulario. Devuelve false si se canceló.
    /// </summary>
    Task<bool> PedirDatosAsync(
        string titulo,
        string textoGuardar,
        IReadOnlyList<Campo> campos,
        Func<Task<string?>> guardar,
        string? nota = null);

    Task MostrarFotosAsync(string titulo, IReadOnlyList<FotoParaVer> fotos, string? nota = null);
}
