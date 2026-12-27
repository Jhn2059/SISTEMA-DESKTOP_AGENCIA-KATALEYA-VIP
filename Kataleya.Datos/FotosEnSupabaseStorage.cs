using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Datos;

public sealed class OpcionesDeSupabaseStorage
{
    public const string Seccion = "SupabaseStorage";

    /// <summary>La dirección del proyecto, por ejemplo https://xxxx.supabase.co.</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>La clave de servicio: solo vive en el servidor.</summary>
    public string ClaveDeServicio { get; set; } = string.Empty;

    /// <summary>El bucket privado de las fotos.</summary>
    public string Bucket { get; set; } = "fotos";
}

/// <summary>
/// Punto 70: guarda las fotos en un bucket privado de Supabase Storage. En la base queda la ruta y
/// se ven con enlaces que vencen.
/// </summary>
public sealed class FotosEnSupabaseStorage : IAlmacenDeFotos
{
    private const int TamanoDelLote = 100;
    private const string NoDisponible =
        "No se pudo guardar la foto. Revise la conexión e intente de nuevo.";

    private readonly HttpClient _http;
    private readonly OpcionesDeSupabaseStorage _opciones;

    public FotosEnSupabaseStorage(HttpClient http, OpcionesDeSupabaseStorage opciones)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _opciones = opciones ?? throw new ArgumentNullException(nameof(opciones));
    }

    public bool EstaConfigurado =>
        !string.IsNullOrWhiteSpace(_opciones.Url) &&
        !string.IsNullOrWhiteSpace(_opciones.ClaveDeServicio) &&
        !string.IsNullOrWhiteSpace(_opciones.Bucket);

    public async Task<string> SubirAsync(
        byte[] contenido,
        string extension,
        string carpeta,
        CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(contenido);
        ArgumentException.ThrowIfNullOrWhiteSpace(extension);
        ArgumentException.ThrowIfNullOrWhiteSpace(carpeta);

        if (!EstaConfigurado)
        {
            throw new ServicioExternoNoDisponibleException(
                "El almacén de fotos todavía no está configurado en el servidor.");
        }

        var marca = DateTime.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        var ruta = $"{carpeta}/{marca}-{Guid.NewGuid():N}.{extension}";
        using var cuerpo = new ByteArrayContent(contenido);
        cuerpo.Headers.ContentType = new MediaTypeHeaderValue(extension switch
        {
            "png" => "image/png",
            "webp" => "image/webp",
            _ => "image/jpeg"
        });

        try
        {
            using var respuesta = await EnviarAsync(
                HttpMethod.Post,
                $"object/{_opciones.Bucket}/{ruta}",
                cuerpo,
                cancelacion);
            respuesta.EnsureSuccessStatusCode();
        }
        catch (HttpRequestException excepcion)
        {
            throw new ServicioExternoNoDisponibleException(NoDisponible, excepcion);
        }
        catch (OperationCanceledException excepcion) when (!cancelacion.IsCancellationRequested)
        {
            throw new ServicioExternoNoDisponibleException(NoDisponible, excepcion);
        }

        return ruta;
    }

    public async Task<string?> ObtenerEnlaceAsync(
        string ruta,
        TimeSpan vigencia,
        CancellationToken cancelacion = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ruta);

        if (!EstaConfigurado)
        {
            return null;
        }

        using var cuerpo = JsonContent.Create(new { expiresIn = (int)vigencia.TotalSeconds });
        using var respuesta = await EnviarAsync(
            HttpMethod.Post,
            $"object/sign/{_opciones.Bucket}/{ruta}",
            cuerpo,
            cancelacion);

        // Storage responde 400 o 404 cuando la foto ya se borró.
        if (respuesta.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest)
        {
            return null;
        }

        respuesta.EnsureSuccessStatusCode();
        var firmado = await respuesta.Content.ReadFromJsonAsync<EnlaceFirmado>(cancelacion);
        return string.IsNullOrWhiteSpace(firmado?.Enlace)
            ? null
            : $"{Raiz}/{firmado.Enlace.TrimStart('/')}";
    }

    public async Task<int> BorrarAnterioresAsync(
        string carpeta,
        DateTime corteUtc,
        CancellationToken cancelacion = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(carpeta);

        if (!EstaConfigurado)
        {
            return 0;
        }

        var borradas = 0;
        while (true)
        {
            // Las más antiguas primero: al borrar un lote, el siguiente pasa a ser el primero.
            using var consulta = JsonContent.Create(new
            {
                prefix = carpeta,
                limit = TamanoDelLote,
                offset = 0,
                sortBy = new { column = "created_at", order = "asc" }
            });
            using var listado = await EnviarAsync(
                HttpMethod.Post,
                $"object/list/{_opciones.Bucket}",
                consulta,
                cancelacion);
            listado.EnsureSuccessStatusCode();

            var antiguas = (await listado.Content
                    .ReadFromJsonAsync<List<ObjetoGuardado>>(cancelacion) ?? [])
                .Where(objeto => objeto.CreadoEn is DateTimeOffset creado &&
                    creado.UtcDateTime < corteUtc)
                .Select(objeto => $"{carpeta}/{objeto.Nombre}")
                .ToList();
            if (antiguas.Count == 0)
            {
                return borradas;
            }

            using var lote = JsonContent.Create(new { prefixes = antiguas });
            using var borrado = await EnviarAsync(
                HttpMethod.Delete,
                $"object/{_opciones.Bucket}",
                lote,
                cancelacion);
            borrado.EnsureSuccessStatusCode();

            var quitadas = (await borrado.Content
                .ReadFromJsonAsync<List<JsonElement>>(cancelacion))?.Count ?? 0;
            borradas += quitadas;
            if (quitadas == 0 || antiguas.Count < TamanoDelLote)
            {
                return borradas;
            }
        }
    }

    private string Raiz => $"{_opciones.Url.TrimEnd('/')}/storage/v1";

    private async Task<HttpResponseMessage> EnviarAsync(
        HttpMethod metodo,
        string ruta,
        HttpContent cuerpo,
        CancellationToken cancelacion)
    {
        using var solicitud = new HttpRequestMessage(metodo, $"{Raiz}/{ruta}") { Content = cuerpo };
        solicitud.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _opciones.ClaveDeServicio);
        solicitud.Headers.Add("apikey", _opciones.ClaveDeServicio);
        return await _http.SendAsync(solicitud, cancelacion);
    }

    private sealed record EnlaceFirmado([property: JsonPropertyName("signedURL")] string? Enlace);

    private sealed record ObjetoGuardado(
        [property: JsonPropertyName("name")] string Nombre,
        [property: JsonPropertyName("created_at")] DateTimeOffset? CreadoEn);
}
