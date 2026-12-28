using System.Text.Json;

namespace Kataleya.Cliente;

/// <summary>
/// Los destinos, los tipos de vehículo y los parámetros (con los horarios) quedan guardados en el
/// equipo y solo se vuelven a leer cuando cambian (OP-6, punto 85): se pide con la etiqueta de lo
/// guardado y la Web API contesta 304 si sigue igual. No llevan datos personales (RNF-06).
/// </summary>
public sealed partial class ClienteApi
{
    private sealed record CatalogoGuardado(string Etiqueta, string Texto);

    private Dictionary<string, CatalogoGuardado>? _catalogos;

    /// <summary>Dónde se guardan los catálogos; sin archivo, solo quedan en memoria.</summary>
    public string? ArchivoDeCatalogos { get; init; }

    private static bool EsCatalogo(HttpMethod metodo, string ruta) =>
        metodo == HttpMethod.Get && ruta is "tipos-de-vehiculo" or "destinos" or "parametros";

    private CatalogoGuardado? LeerCatalogo(HttpMethod metodo, string ruta) =>
        EsCatalogo(metodo, ruta) ? Catalogos.GetValueOrDefault(ruta) : null;

    private Dictionary<string, CatalogoGuardado> Catalogos => _catalogos ??= AbrirCatalogos();

    private Dictionary<string, CatalogoGuardado> AbrirCatalogos()
    {
        try
        {
            return ArchivoDeCatalogos is not null && File.Exists(ArchivoDeCatalogos)
                ? JsonSerializer.Deserialize<Dictionary<string, CatalogoGuardado>>(File.ReadAllText(ArchivoDeCatalogos)) ?? []
                : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return []; // Dañado o sin permiso: se vuelve a pedir todo.
        }
    }

    private void GuardarCatalogo(HttpMethod metodo, string ruta, string? etiqueta, string texto)
    {
        if (!EsCatalogo(metodo, ruta) || string.IsNullOrEmpty(etiqueta))
        {
            return;
        }

        Catalogos[ruta] = new CatalogoGuardado(etiqueta, texto);
        if (ArchivoDeCatalogos is null)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ArchivoDeCatalogos)!);
            File.WriteAllText(ArchivoDeCatalogos, JsonSerializer.Serialize(Catalogos));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Guardarlos solo ahorra lecturas: sin el archivo, todo funciona igual.
        }
    }
}