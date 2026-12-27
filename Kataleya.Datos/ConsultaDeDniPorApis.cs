using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Datos;

public sealed class OpcionesDeConsultaDeDni
{
    public const string Seccion = "ConsultaDeDni";

    /// <summary>Las API en el orden en que se prueban; la que no tiene token se salta.</summary>
    public List<ApiDeDni> Apis { get; set; } = [];
}

public sealed class ApiDeDni
{
    public string Nombre { get; set; } = string.Empty;

    /// <summary>La dirección; si lleva «{dni}», se reemplaza por el número.</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>GET, o POST con el cuerpo {"dni": "…"}.</summary>
    public string Metodo { get; set; } = "GET";

    public string Token { get; set; } = string.Empty;
}

/// <summary>
/// Punto 77: prueba las API configuradas una tras otra. Si una falla, tarda o ya no tiene cupo,
/// sigue con la siguiente; si ninguna responde, devuelve nulo y el nombre se escribe a mano.
/// </summary>
public sealed class ConsultaDeDniPorApis : IConsultaDeDni
{
    private readonly HttpClient _http;
    private readonly IReadOnlyList<ApiDeDni> _apis;

    public ConsultaDeDniPorApis(HttpClient http, OpcionesDeConsultaDeDni opciones)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        ArgumentNullException.ThrowIfNull(opciones);
        _apis = opciones.Apis
            .Where(api => !string.IsNullOrWhiteSpace(api.Url) && !string.IsNullOrWhiteSpace(api.Token))
            .ToList();
    }

    public async Task<string?> ObtenerNombreAsync(string dni)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dni);

        foreach (var api in _apis)
        {
            try
            {
                if (await ConsultarAsync(api, dni) is string nombre)
                {
                    return nombre;
                }
            }
            catch (Exception excepcion) when (excepcion
                is HttpRequestException or OperationCanceledException or JsonException or UriFormatException)
            {
                // Sigue con la siguiente API.
            }
        }

        return null;
    }

    private async Task<string?> ConsultarAsync(ApiDeDni api, string dni)
    {
        var url = api.Url.Replace("{dni}", Uri.EscapeDataString(dni), StringComparison.Ordinal);
        using var solicitud = new HttpRequestMessage(new HttpMethod(api.Metodo.ToUpperInvariant()), url);
        solicitud.Headers.Authorization = new AuthenticationHeaderValue("Bearer", api.Token);
        solicitud.Headers.Accept.ParseAdd("application/json");
        if (solicitud.Method == HttpMethod.Post)
        {
            solicitud.Content = JsonContent.Create(new { dni });
        }

        using var respuesta = await _http.SendAsync(solicitud);
        if (!respuesta.IsSuccessStatusCode)
        {
            return null;
        }

        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        return LeerNombre(documento.RootElement);
    }

    /// <summary>
    /// Cada API nombra los campos a su manera: arma «nombres apellidos» si vienen por separado o
    /// usa el nombre completo.
    /// </summary>
    internal static string? LeerNombre(JsonElement raiz)
    {
        if (raiz.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var datos = raiz.TryGetProperty("data", out var interior) &&
            interior.ValueKind == JsonValueKind.Object
                ? interior
                : raiz;
        var campos = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var propiedad in datos.EnumerateObject())
        {
            if (propiedad.Value.ValueKind == JsonValueKind.String &&
                !string.IsNullOrWhiteSpace(propiedad.Value.GetString()))
            {
                campos[propiedad.Name.Replace("_", string.Empty, StringComparison.Ordinal).ToLowerInvariant()] =
                    propiedad.Value.GetString()!.Trim();
            }
        }

        var nombres = campos.GetValueOrDefault("nombres");
        var paterno = campos.GetValueOrDefault("apellidopaterno");
        if (nombres is not null && paterno is not null)
        {
            return $"{nombres} {paterno} {campos.GetValueOrDefault("apellidomaterno")}".TrimEnd();
        }

        return campos.GetValueOrDefault("nombrecompleto");
    }
}
