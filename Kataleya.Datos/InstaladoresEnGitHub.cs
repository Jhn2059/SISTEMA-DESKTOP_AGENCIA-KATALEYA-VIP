using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Datos;

public sealed class InstaladoresEnGitHub : IFuenteDeInstaladores
{
    private readonly HttpClient _http;
    private readonly string _repositorio;
    private readonly string _token;
    private readonly string _direccion;

    public InstaladoresEnGitHub(HttpClient http, string repositorio, string token, string? direccion = null)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _repositorio = repositorio?.Trim() ?? string.Empty;
        _token = token?.Trim() ?? string.Empty;
        _direccion = string.IsNullOrWhiteSpace(direccion) ? "https://api.github.com" : direccion.Trim().TrimEnd('/');
    }

    public async Task<InstaladorDisponible?> ObtenerUltimaAsync(
        string plataforma,
        CancellationToken cancelacion = default)
    {
        var info = await ObtenerReleaseYAssetAsync(plataforma, cancelacion);
        return info is null
            ? null
            : new InstaladorDisponible(info.Value.Numero, plataforma, info.Value.HuellaSha256);
    }

    // El archivo pesa decenas de MB: se va pasando a la laptop o al celular sin cargarlo en la memoria.
    public async Task<Stream> DescargarInstaladorAsync(
        string plataforma,
        CancellationToken cancelacion = default)
    {
        var info = await ObtenerReleaseYAssetAsync(plataforma, cancelacion)
            ?? throw new InvalidOperationException($"No se encontró un instalador disponible para {plataforma}.");

        using var solicitud = CrearSolicitud(
            $"{_direccion}/repos/{_repositorio}/releases/assets/{info.AssetId}");
        solicitud.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream"));

        var respuesta = await _http.SendAsync(solicitud, HttpCompletionOption.ResponseHeadersRead, cancelacion);
        try
        {
            respuesta.EnsureSuccessStatusCode();
            return await respuesta.Content.ReadAsStreamAsync(cancelacion);
        }
        catch
        {
            respuesta.Dispose();
            throw;
        }
    }

    private async Task<(string Numero, long AssetId, string HuellaSha256)?> ObtenerReleaseYAssetAsync(
        string plataforma,
        CancellationToken cancelacion)
    {
        if (string.IsNullOrWhiteSpace(_repositorio) || string.IsNullOrWhiteSpace(_token))
        {
            throw new InvalidOperationException(
                "Falta configurar el repositorio de instaladores (Versiones:Repositorio y Versiones:Token).");
        }

        var extension = plataforma.Equals("android", StringComparison.OrdinalIgnoreCase)
            ? ".apk"
            : ".exe";

        using var solicitud = CrearSolicitud(
            $"{_direccion}/repos/{_repositorio}/releases/latest");
        solicitud.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

        using var respuesta = await _http.SendAsync(solicitud, cancelacion);
        if (respuesta.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }

        respuesta.EnsureSuccessStatusCode();
        var release = await respuesta.Content.ReadFromJsonAsync<JsonElement>(cancelacion);
        if (!release.TryGetProperty("tag_name", out var tagProp) ||
            !release.TryGetProperty("assets", out var assetsProp) ||
            assetsProp.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var numero = (tagProp.GetString() ?? string.Empty).Trim();
        if (numero.StartsWith('v') || numero.StartsWith('V'))
        {
            numero = numero[1..];
        }

        foreach (var asset in assetsProp.EnumerateArray())
        {
            var nombre = asset.TryGetProperty("name", out var n) ? n.GetString() ?? string.Empty : string.Empty;
            if (!nombre.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!asset.TryGetProperty("id", out var idProp))
            {
                continue;
            }

            var huella = asset.TryGetProperty("digest", out var digestProp)
                ? digestProp.GetString() ?? string.Empty
                : string.Empty;

            return (numero, idProp.GetInt64(), huella);
        }

        return null;
    }

    private HttpRequestMessage CrearSolicitud(string url)
    {
        var solicitud = new HttpRequestMessage(HttpMethod.Get, url);
        solicitud.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        solicitud.Headers.UserAgent.ParseAdd("Kataleya-Api");
        return solicitud;
    }
}
