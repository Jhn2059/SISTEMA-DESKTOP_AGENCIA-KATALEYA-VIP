using System.Net.Http.Json;
using System.Security.Cryptography;
using Kataleya.Contratos.Versiones;
using Kataleya.Dominio.DataObjects;

namespace Kataleya.Cliente;

/// <summary>La versión nueva del sistema (CDU-24): preguntar si la hay, descargarla y comprobar su huella.</summary>
public sealed partial class ClienteApi
{
    // Preguntar no debe demorar el ingreso: si no responde pronto, se sigue como siempre (CDU-24 A4).
    private static readonly TimeSpan EsperaDeLaVersion = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan EsperaDelInstalador = TimeSpan.FromMinutes(20);

    /// <summary>
    /// Conexión con más tiempo de espera para el instalador, que pesa decenas de MB; sin ella se usa
    /// la de siempre.
    /// </summary>
    public HttpClient? ConexionDeDescargas { get; init; }

    /// <summary>Compara «1.10.0» con «1.9.2» por números; un texto que no es una versión nunca es más nuevo.</summary>
    public static bool EsMasNueva(string? disponible, string? instalada) =>
        LeerVersion(disponible) is { } nueva && LeerVersion(instalada) is { } actual && nueva > actual;

    private static Version? LeerVersion(string? texto) =>
        Version.TryParse(texto?.Trim(), out var version)
            ? new Version(version.Major, version.Minor, Math.Max(0, version.Build))
            : null;

    /// <summary>La última versión publicada, o null si no hay o no se pudo preguntar.</summary>
    public async Task<VersionDisponible?> ObtenerUltimaVersionAsync(Plataforma plataforma)
    {
        try
        {
            using var limite = new CancellationTokenSource(EsperaDeLaVersion);
            using var respuesta = await _http.SendAsync(
                CrearSolicitud(
                    HttpMethod.Get,
                    $"versiones/{plataforma.ToString().ToLowerInvariant()}/ultima",
                    null,
                    null),
                limite.Token);

            return respuesta.IsSuccessStatusCode
                ? await respuesta.Content.ReadFromJsonAsync<VersionDisponible>(Formato, limite.Token)
                : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Descarga el instalador y comprueba que su huella SHA-256 sea la publicada. Devuelve la ruta, o
    /// null si falló, se canceló o la huella no coincide: en ese caso borra lo descargado (ACT-01).
    /// </summary>
    public async Task<string?> DescargarInstaladorAsync(
        VersionDisponible version,
        CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(version);

        string? ruta = null;
        try
        {
            var numero = LeerVersion(version.Numero)
                ?? throw new InvalidDataException("El número de la versión no es válido.");
            ruta = Path.Combine(
                Path.GetTempPath(),
                $"kataleya-{numero}{(version.Plataforma == Plataforma.Android ? ".apk" : ".exe")}");

            using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancelacion);
            limite.CancelAfter(EsperaDelInstalador);

            using var respuesta = await (ConexionDeDescargas ?? _http).SendAsync(
                CrearSolicitud(
                    HttpMethod.Get,
                    $"versiones/{version.Plataforma.ToString().ToLowerInvariant()}/instalador",
                    null,
                    null),
                HttpCompletionOption.ResponseHeadersRead,
                limite.Token);
            respuesta.EnsureSuccessStatusCode();

            string huella;
            await using (var archivo = new FileStream(ruta, FileMode.Create, FileAccess.ReadWrite))
            {
                await respuesta.Content.CopyToAsync(archivo, limite.Token);
                archivo.Position = 0;
                huella = "sha256:" + Convert.ToHexString(await SHA256.HashDataAsync(archivo, limite.Token));
            }

            if (!string.Equals(huella, version.HuellaSha256?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("La huella SHA-256 del instalador no coincide.");
            }

            return ruta;
        }
        catch (Exception error)
        {
            BorrarDescarga(ruta);
            if (!cancelacion.IsCancellationRequested)
            {
                await AnotarFallaDeActualizacionAsync(version.Numero, error.Message);
            }

            return null;
        }
    }

    /// <summary>Anota en el registro técnico por qué no se instaló la versión (ACT-01).</summary>
    public async Task AnotarFallaDeActualizacionAsync(string numero, string detalle)
    {
        try
        {
            await _registro.RegistrarAsync(new ErrorTecnico(
                "ACT-01",
                DateTime.UtcNow,
                $"Instalar la versión {numero}",
                detalle));
        }
        catch
        {
            // El registro técnico no debe impedir el ingreso.
        }
    }

    private static void BorrarDescarga(string? ruta)
    {
        try
        {
            if (ruta is not null)
            {
                File.Delete(ruta);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
