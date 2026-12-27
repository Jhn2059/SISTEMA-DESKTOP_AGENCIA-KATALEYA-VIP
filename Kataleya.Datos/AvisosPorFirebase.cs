using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Datos;

public sealed class OpcionesDeFirebase
{
    public const string Seccion = "Firebase";

    public string ProyectoId { get; set; } = string.Empty;

    /// <summary>El correo de la cuenta de servicio (client_email del archivo de Firebase).</summary>
    public string CuentaDeServicio { get; set; } = string.Empty;

    /// <summary>La clave privada (private_key), con sus saltos de línea o con «\n» escrito.</summary>
    public string ClavePrivada { get; set; } = string.Empty;
}

/// <summary>
/// Punto 71: envía los avisos por Firebase Cloud Messaging (HTTP v1). Guarda el permiso de Google
/// hasta que vence, por eso se registra una sola vez. Sin configurar, no envía nada.
/// </summary>
public sealed class AvisosPorFirebase : IEnviadorDeAvisos, IDisposable
{
    private const string DireccionDelPermiso = "https://oauth2.googleapis.com/token";
    private const string Alcance = "https://www.googleapis.com/auth/firebase.messaging";

    private readonly Func<HttpClient> _crearCliente;
    private readonly OpcionesDeFirebase _opciones;
    private readonly SemaphoreSlim _turno = new(1, 1);
    private string? _permiso;
    private DateTimeOffset _venceElPermiso;

    public AvisosPorFirebase(Func<HttpClient> crearCliente, OpcionesDeFirebase opciones)
    {
        _crearCliente = crearCliente ?? throw new ArgumentNullException(nameof(crearCliente));
        _opciones = opciones ?? throw new ArgumentNullException(nameof(opciones));
    }

    public bool EstaConfigurado =>
        !string.IsNullOrWhiteSpace(_opciones.ProyectoId) &&
        !string.IsNullOrWhiteSpace(_opciones.CuentaDeServicio) &&
        !string.IsNullOrWhiteSpace(_opciones.ClavePrivada);

    public async Task EnviarAsync(
        IReadOnlyCollection<string> tokens,
        string titulo,
        string texto,
        CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(tokens);

        if (!EstaConfigurado || tokens.Count == 0)
        {
            return;
        }

        using var http = _crearCliente();
        var permiso = await ObtenerPermisoAsync(http, cancelacion);
        HttpRequestException? falla = null;

        foreach (var token in tokens)
        {
            using var solicitud = new HttpRequestMessage(
                HttpMethod.Post,
                $"https://fcm.googleapis.com/v1/projects/{_opciones.ProyectoId}/messages:send")
            {
                Content = JsonContent.Create(new
                {
                    message = new
                    {
                        token,
                        notification = new { title = titulo, body = texto },
                        android = new { priority = "HIGH" }
                    }
                })
            };
            solicitud.Headers.Authorization = new AuthenticationHeaderValue("Bearer", permiso);

            try
            {
                using var respuesta = await http.SendAsync(solicitud, cancelacion);
                // Un celular que ya no tiene la aplicación (404) no es una falla del envío.
                if (respuesta.StatusCode != HttpStatusCode.NotFound)
                {
                    respuesta.EnsureSuccessStatusCode();
                }
            }
            catch (HttpRequestException excepcion)
            {
                falla ??= excepcion; // los demás celulares reciben el aviso igual
            }
        }

        if (falla is not null)
        {
            throw falla;
        }
    }

    public void Dispose() => _turno.Dispose();

    private async Task<string> ObtenerPermisoAsync(HttpClient http, CancellationToken cancelacion)
    {
        await _turno.WaitAsync(cancelacion);
        try
        {
            var ahora = DateTimeOffset.UtcNow;
            if (_permiso is not null && ahora < _venceElPermiso)
            {
                return _permiso;
            }

            using var cuerpo = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
                ["assertion"] = FirmarSolicitud(ahora)
            });
            using var respuesta = await http.PostAsync(DireccionDelPermiso, cuerpo, cancelacion);
            respuesta.EnsureSuccessStatusCode();

            var permiso = await respuesta.Content.ReadFromJsonAsync<Permiso>(cancelacion);
            if (string.IsNullOrWhiteSpace(permiso?.Valor))
            {
                throw new HttpRequestException("Google no devolvió el permiso para enviar avisos.");
            }

            _permiso = permiso.Valor;
            _venceElPermiso = ahora.AddSeconds(Math.Max(0, permiso.Segundos - 60));
            return _permiso;
        }
        finally
        {
            _turno.Release();
        }
    }

    private string FirmarSolicitud(DateTimeOffset ahora)
    {
        var encabezado = Codificar(JsonSerializer.SerializeToUtf8Bytes(new { alg = "RS256", typ = "JWT" }));
        var datos = Codificar(JsonSerializer.SerializeToUtf8Bytes(new
        {
            iss = _opciones.CuentaDeServicio,
            scope = Alcance,
            aud = DireccionDelPermiso,
            iat = ahora.ToUnixTimeSeconds(),
            exp = ahora.AddHours(1).ToUnixTimeSeconds()
        }));

        using var rsa = RSA.Create();
        rsa.ImportFromPem(_opciones.ClavePrivada.Replace("\\n", "\n", StringComparison.Ordinal));
        var firma = rsa.SignData(
            Encoding.ASCII.GetBytes($"{encabezado}.{datos}"),
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        return $"{encabezado}.{datos}.{Codificar(firma)}";
    }

    private static string Codificar(byte[] datos) =>
        Convert.ToBase64String(datos).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private sealed record Permiso(
        [property: JsonPropertyName("access_token")] string? Valor,
        [property: JsonPropertyName("expires_in")] int Segundos);
}
