namespace Kataleya.Dominio.Interfaces;

/// <summary>Punto 70: las fotos van a Supabase Storage; en la base solo queda su ruta.</summary>
public interface IAlmacenDeFotos
{
    /// <summary>Sube la foto comprimida y devuelve su ruta dentro del bucket.</summary>
    Task<string> SubirAsync(
        byte[] contenido,
        string extension,
        string carpeta,
        CancellationToken cancelacion = default);

    /// <summary>Devuelve un enlace temporal para ver la foto, o nulo si no existe.</summary>
    Task<string?> ObtenerEnlaceAsync(
        string ruta,
        TimeSpan vigencia,
        CancellationToken cancelacion = default);

    /// <summary>Borra las fotos de una carpeta anteriores a la fecha (UTC). Devuelve cuántas borró.</summary>
    Task<int> BorrarAnterioresAsync(
        string carpeta,
        DateTime corteUtc,
        CancellationToken cancelacion = default);
}

/// <summary>Punto 71: envía el aviso al celular de la empresa (Firebase Cloud Messaging).</summary>
public interface IEnviadorDeAvisos
{
    Task EnviarAsync(
        IReadOnlyCollection<string> tokens,
        string titulo,
        string texto,
        CancellationToken cancelacion = default);
}

/// <summary>Punto 77: consulta del nombre de una persona a partir de su DNI.</summary>
public interface IConsultaDeDni
{
    /// <summary>Devuelve el nombre completo, o nulo si no lo encontró.</summary>
    Task<string?> ObtenerNombreAsync(string dni);
}
