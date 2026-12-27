using Kataleya.Aplicacion.Excepciones;
using Kataleya.Dominio.DataObjects;

namespace Kataleya.Aplicacion.Services;

/// <summary>Comprueba la foto que manda el celular del conductor antes de subirla.</summary>
internal static class FotoDelReporte
{
    private const int TamanoMaximo = 5 * 1024 * 1024;

    /// <summary>Devuelve la extensión con la que se guarda la foto.</summary>
    public static string Validar(ReporteDelConductor reporte)
    {
        if (reporte.Foto is not { Length: > 0 } foto)
        {
            throw new ReglaDeNegocioException("Tome la foto para continuar.", "foto");
        }

        if (foto.Length > TamanoMaximo)
        {
            throw new ReglaDeNegocioException("La foto es demasiado grande.", "foto");
        }

        var extension = string.IsNullOrWhiteSpace(reporte.ExtensionDeFoto)
            ? "jpg"
            : reporte.ExtensionDeFoto.Trim().TrimStart('.').ToLowerInvariant();

        return extension is "jpg" or "jpeg" or "png" or "webp"
            ? extension
            : throw new ReglaDeNegocioException("La foto debe ser JPG, PNG o WebP.", "foto");
    }
}
