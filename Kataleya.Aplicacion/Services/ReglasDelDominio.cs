using Kataleya.Aplicacion.Excepciones;

namespace Kataleya.Aplicacion.Services;

/// <summary>Convierte los rechazos de las entidades en reglas de negocio con su mensaje y su campo.</summary>
internal static class ReglasDelDominio
{
    public static T Aplicar<T>(Func<T> accion, string? campo = null)
    {
        try
        {
            return accion();
        }
        catch (ArgumentException excepcion)
        {
            var mensaje = excepcion.Message;
            var sufijo = mensaje.IndexOf(" (Parameter '", StringComparison.Ordinal);
            throw new ReglaDeNegocioException(
                sufijo > 0 ? mensaje[..sufijo] : mensaje,
                excepcion.ParamName ?? campo);
        }
        catch (InvalidOperationException excepcion)
        {
            throw new ReglaDeNegocioException(excepcion.Message, campo);
        }
    }

    public static void Aplicar(Action accion, string? campo = null) =>
        Aplicar(
            () =>
            {
                accion();
                return true;
            },
            campo);
}
