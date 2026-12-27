using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kataleya.Contratos;
using Kataleya.Dominio.DataObjects;

namespace Kataleya.Escritorio.Servicios;

/// <summary>
/// Cola de los registros diferidos escritos sin conexión (punto 47). Cada registro es un archivo
/// en %LOCALAPPDATA%\Kataleya\diferidos\, que se conserva aunque se cierre el programa. Solo el
/// número del talonario y la hora en que se escribió van a la vista; lo demás va sellado con la
/// llave pública de la Web API (RSA-OAEP SHA-256 + AES-256-GCM, el formato que abre
/// SelloDeDiferidos en la Web API), así que la laptop no puede leer lo que guardó.
/// </summary>
public sealed class ColaDeDiferidos : IColaDeDiferidos
{
    /// <summary>
    /// Llave pública de los diferidos (diferidos_publica.pem). Su par, la llave privada, va solo
    /// en la Web API (Sello__ClavePrivada en Render). No es un secreto: con ella solo se sella.
    /// </summary>
    public const string LlavePublicaPem = """
        -----BEGIN PUBLIC KEY-----
        MIIBIjANBgkqhkiG9w0BAQEFAAOCAQ8AMIIBCgKCAQEAy8s0nGIiw1VkwrxclbkU
        bFLqKHwVbpu47fY67/SnW0dzmjxc8F31TjiICPwvpniOa/u1f6UCxBX61unEjro+
        JU8IRpFnyZ0T8EKXVtJRa1FLNEhV5V/MU4lLK+y0VEZU+X71IZmwELrFOx3/2i9/
        teYuJvlOJkQJ0LBJLmEM3O1fNllOHO63mhFk4JMrARfDKzH0DBWNkV+rn2hK4/U+
        0eX6/ggJ1f6W1zfBs+4VnBN0R6mFk3FDzqz5lpmncMMgO1MGbQ+etnRrMdmgEf/C
        hl29I4uxnfhNCz3bEegbsdbcFu5iHA1w0rkyZxsgAT2ONgDcc+ZKkQP1OFOo0igU
        rQIDAQAB
        -----END PUBLIC KEY-----
        """;

    private const int LongitudDeNonce = 12;
    private const int LongitudDeEtiqueta = 16;
    private const string PorEnviar = "por-enviar";
    private const string PorResolver = "por-resolver";

    // El mismo formato que lee SelloDeDiferidos en la Web API.
    private static readonly JsonSerializerOptions FormatoDelContenido = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private static readonly JsonSerializerOptions FormatoDelArchivo = new(JsonSerializerDefaults.Web);

    private readonly string _carpeta;
    private readonly string _llavePublicaPem;
    private readonly Func<DateTime> _ahora;
    private readonly SemaphoreSlim _acceso = new(1, 1);

    public event EventHandler? Cambio;

    public ColaDeDiferidos()
        : this(
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Kataleya",
                "diferidos"),
            LlavePublicaDelPrograma(),
            () => DateTime.Now)
    {
    }

    // Solo en la compilación de prueba (Debug): permite probar con una Web API local que tiene una
    // llave privada de prueba. El instalador se compila en Release y siempre usa la llave de arriba.
    private static string LlavePublicaDelPrograma()
    {
#if DEBUG
        var ruta = Environment.GetEnvironmentVariable("KATALEYA_LLAVE_DIFERIDOS_PRUEBA");
        if (!string.IsNullOrWhiteSpace(ruta) && File.Exists(ruta))
        {
            return File.ReadAllText(ruta);
        }
#endif
        return LlavePublicaPem;
    }

    public ColaDeDiferidos(string carpeta, string llavePublicaPem, Func<DateTime> ahora)
    {
        _carpeta = carpeta ?? throw new ArgumentNullException(nameof(carpeta));
        _llavePublicaPem = llavePublicaPem ?? throw new ArgumentNullException(nameof(llavePublicaPem));
        _ahora = ahora ?? throw new ArgumentNullException(nameof(ahora));
    }

    public DiferidoSellado Preparar(SolicitudDePasaje solicitud, DateTime fechaHoraEscritura)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var talonario = solicitud.Talonario
            ?? throw new ArgumentException("El registro diferido necesita el número del talonario.", nameof(solicitud));

        return new DiferidoSellado(
            talonario.Texto,
            fechaHoraEscritura,
            Sellar(solicitud with { EscritoSinConexion = true }, _llavePublicaPem),
            Guid.NewGuid());
    }

    public async Task<DiferidoSellado> GuardarAsync(SolicitudDePasaje solicitud, DateTime? fechaHoraEscritura = null)
    {
        var sellado = Preparar(solicitud, fechaHoraEscritura ?? _ahora());

        await _acceso.WaitAsync();
        try
        {
            await EscribirAsync(PorEnviar, sellado);
        }
        finally
        {
            _acceso.Release();
        }

        Cambio?.Invoke(this, EventArgs.Empty);
        return sellado;
    }

    public Task<List<DiferidoSellado>> ListarPorEnviarAsync() => ListarAsync(PorEnviar);

    public Task<List<DiferidoSellado>> ListarPorResolverAsync() => ListarAsync(PorResolver);

    public async Task PasarAPorResolverAsync(DiferidoSellado sellado, string motivo)
    {
        ArgumentNullException.ThrowIfNull(sellado);

        await _acceso.WaitAsync();
        try
        {
            await EscribirAsync(PorResolver, sellado with { Motivo = motivo });
            BorrarSiExiste(RutaDe(PorEnviar, sellado));
        }
        finally
        {
            _acceso.Release();
        }

        Cambio?.Invoke(this, EventArgs.Empty);
    }

    public async Task QuitarAsync(DiferidoSellado sellado)
    {
        ArgumentNullException.ThrowIfNull(sellado);

        await _acceso.WaitAsync();
        try
        {
            BorrarSiExiste(RutaDe(PorEnviar, sellado));
            BorrarSiExiste(RutaDe(PorResolver, sellado));
        }
        finally
        {
            _acceso.Release();
        }

        Cambio?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Sella la solicitud: una clave AES-256 nueva por registro, cifrada con la llave pública.
    /// Formato: longitud de la clave sellada (4 bytes, big-endian), clave sellada, nonce (12),
    /// etiqueta GCM (16) y el JSON cifrado.
    /// </summary>
    public static byte[] Sellar(SolicitudDePasaje solicitud, string llavePublicaPem)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        using var llavePublica = RSA.Create();
        llavePublica.ImportFromPem(llavePublicaPem);

        var datos = JsonSerializer.SerializeToUtf8Bytes(solicitud, FormatoDelContenido);
        var clave = RandomNumberGenerator.GetBytes(32);
        var nonce = RandomNumberGenerator.GetBytes(LongitudDeNonce);
        var etiqueta = new byte[LongitudDeEtiqueta];
        var cifrado = new byte[datos.Length];

        try
        {
            using (var aes = new AesGcm(clave, LongitudDeEtiqueta))
            {
                aes.Encrypt(nonce, datos, cifrado, etiqueta);
            }

            var claveSellada = llavePublica.Encrypt(clave, RSAEncryptionPadding.OaepSHA256);
            var resultado = new byte[4 + claveSellada.Length + LongitudDeNonce + LongitudDeEtiqueta + cifrado.Length];
            BinaryPrimitives.WriteInt32BigEndian(resultado.AsSpan(0, 4), claveSellada.Length);
            var posicion = 4;
            claveSellada.CopyTo(resultado, posicion);
            posicion += claveSellada.Length;
            nonce.CopyTo(resultado, posicion);
            posicion += LongitudDeNonce;
            etiqueta.CopyTo(resultado, posicion);
            posicion += LongitudDeEtiqueta;
            cifrado.CopyTo(resultado, posicion);
            return resultado;
        }
        finally
        {
            // Ni la clave ni lo escrito quedan en la memoria de la laptop.
            CryptographicOperations.ZeroMemory(clave);
            CryptographicOperations.ZeroMemory(datos);
        }
    }

    private async Task<List<DiferidoSellado>> ListarAsync(string estado)
    {
        await _acceso.WaitAsync();
        try
        {
            var carpeta = Path.Combine(_carpeta, estado);
            if (!Directory.Exists(carpeta))
            {
                return [];
            }

            var registros = new List<DiferidoSellado>();
            foreach (var archivo in Directory.EnumerateFiles(carpeta, "*.json"))
            {
                try
                {
                    await using var lectura = File.OpenRead(archivo);
                    if (await JsonSerializer.DeserializeAsync<DiferidoSellado>(lectura, FormatoDelArchivo) is { } sellado)
                    {
                        registros.Add(sellado);
                    }
                }
                catch (JsonException)
                {
                    // Un archivo dañado no impide enviar los demás.
                }
            }

            return registros.OrderBy(r => r.FechaHoraEscritura).ToList();
        }
        finally
        {
            _acceso.Release();
        }
    }

    private async Task EscribirAsync(string estado, DiferidoSellado sellado)
    {
        var ruta = RutaDe(estado, sellado);
        Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);

        // Se escribe aparte y luego se reemplaza: si el programa se cierra a medias,
        // el registro anterior no se pierde.
        var temporal = ruta + ".tmp";
        await File.WriteAllBytesAsync(temporal, JsonSerializer.SerializeToUtf8Bytes(sellado, FormatoDelArchivo));
        File.Move(temporal, ruta, overwrite: true);
    }

    private string RutaDe(string estado, DiferidoSellado sellado) =>
        Path.Combine(_carpeta, estado, $"{sellado.ClaveDeOperacion:N}.json");

    private static void BorrarSiExiste(string ruta)
    {
        if (File.Exists(ruta))
        {
            File.Delete(ruta);
        }
    }
}
