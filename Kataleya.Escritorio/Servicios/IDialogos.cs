using Kataleya.Contratos.Cuentas;
using Kataleya.Dominio.DataObjects;

namespace Kataleya.Escritorio.Servicios;

public interface IDialogos
{
    Task<SolicitudDeCuenta?> PedirDatosDeCuentaAsync(
        IReadOnlyList<DatosDeRol> roles,
        IReadOnlyList<DatosDeSede> sedes,
        IReadOnlyDictionary<string, string>? errores = null,
        SolicitudDeCuenta? anterior = null);

    Task<string?> PedirContrasenaAsync(
        string nombreUsuario,
        IReadOnlyDictionary<string, string>? errores = null);

    Task<bool> ConfirmarAsync(
        string titulo,
        string mensaje,
        string textoAceptar,
        string textoCancelar);

    Task MostrarMensajeAsync(string titulo, string mensaje);
}
