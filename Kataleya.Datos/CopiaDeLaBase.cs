using System.Data;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Datos;

// RNF-17: lee todas las tablas en una sola transacción, las comprime y las cifra con AES-256-GCM.
// El formato está explicado en sql/restaurar-copia.md, para el equipo de soporte.
public sealed class CopiaDeLaBase : ICopiaDeLaBase
{
    // En el orden en que se restauran, por las claves foráneas.
    public static readonly string[] Tablas =
    [
        "rol", "sede", "usuario", "preferencias", "tipo_vehiculo", "destino",
        "parametro_negocio", "tarifa", "boleto_correlativo", "grupo", "vehiculo",
        "conductor", "unidad_salida", "pasaje", "pago", "boleto", "registro_bitacora",
        "copia_respaldo", "acceso_fallido", "turno", "averia", "liquidacion", "movimiento",
        "pago_cochera", "sancion", "aviso", "dispositivo"
    ];

    private static readonly byte[] CabeceraV1 = "KTLY1"u8.ToArray();
    private static readonly byte[] CabeceraV2 = "KTLY2"u8.ToArray();
    private const int Iteraciones = 200_000;
    private const int LongitudDeClave = 32;
    private const int LongitudDeSal = 16;
    private const int LongitudDeNonce = 12;
    private const int LongitudDeEtiqueta = 16;

    private readonly FuenteDeDatos _fuente;
    private readonly string _claveBase64;
    private readonly string _claveDeCifradoLegacy;

    public CopiaDeLaBase(FuenteDeDatos fuente, string claveDeCifrado)
        : this(fuente, string.Empty, claveDeCifrado)
    {
    }

    public CopiaDeLaBase(FuenteDeDatos fuente, string claveBase64, string claveDeCifradoLegacy)
    {
        _fuente = fuente ?? throw new ArgumentNullException(nameof(fuente));
        _claveBase64 = claveBase64 ?? string.Empty;
        _claveDeCifradoLegacy = claveDeCifradoLegacy ?? string.Empty;
    }

    public async Task<CopiaCifrada> ExportarAsync(DateTime fechaHora)
    {
        var usaClaveDirecta = !string.IsNullOrWhiteSpace(_claveBase64);
        if (!usaClaveDirecta && string.IsNullOrWhiteSpace(_claveDeCifradoLegacy))
        {
            throw new InvalidOperationException("Falta la clave de cifrado de la copia (Copias:Clave).");
        }

        using var zip = new MemoryStream();

        await using (var conexion = await _fuente.AbrirConexionAsync())
        await using (var transaccion = await conexion.BeginTransactionAsync(IsolationLevel.RepeatableRead))
        using (var archivo = new ZipArchive(zip, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var tabla in Tablas)
            {
                var entrada = archivo.CreateEntry($"{tabla}.csv", CompressionLevel.Optimal);
                await using var destino = new StreamWriter(entrada.Open(), new UTF8Encoding(false));
                using var origen = await conexion.BeginTextExportAsync(
                    $"COPY (SELECT * FROM {tabla} ORDER BY 1) TO STDOUT WITH (FORMAT csv, HEADER)");
                await destino.WriteAsync(await origen.ReadToEndAsync());
            }

            await transaccion.CommitAsync();
        }

        var contenido = usaClaveDirecta
            ? Cifrar(zip.ToArray(), DecodificarClaveBase64(_claveBase64))
            : CifrarLegacy(zip.ToArray(), _claveDeCifradoLegacy);

        return new CopiaCifrada
        {
            NombreArchivo = $"kataleya-copia-{fechaHora:yyyy-MM-dd-HHmm}.cifrada",
            Contenido = contenido
        };
    }

    public static byte[] Cifrar(byte[] datos, byte[] clave)
    {
        ArgumentNullException.ThrowIfNull(datos);
        ArgumentNullException.ThrowIfNull(clave);

        if (clave.Length != LongitudDeClave)
        {
            throw new ArgumentException("La clave de cifrado de la copia debe tener 32 bytes.", nameof(clave));
        }

        var nonce = RandomNumberGenerator.GetBytes(LongitudDeNonce);
        var etiqueta = new byte[LongitudDeEtiqueta];
        var cifrado = new byte[datos.Length];

        using var aes = new AesGcm(clave, LongitudDeEtiqueta);
        aes.Encrypt(nonce, datos, cifrado, etiqueta);

        return [.. CabeceraV2, .. nonce, .. etiqueta, .. cifrado];
    }

    public static byte[] Cifrar(byte[] datos, string claveBase64) =>
        Cifrar(datos, DecodificarClaveBase64(claveBase64));

    public static byte[] CifrarLegacy(byte[] datos, string clave)
    {
        var sal = RandomNumberGenerator.GetBytes(LongitudDeSal);
        var nonce = RandomNumberGenerator.GetBytes(LongitudDeNonce);
        var etiqueta = new byte[LongitudDeEtiqueta];
        var cifrado = new byte[datos.Length];

        using var aes = new AesGcm(DerivarLlave(clave, sal), LongitudDeEtiqueta);
        aes.Encrypt(nonce, datos, cifrado, etiqueta);

        return [.. CabeceraV1, .. sal, .. nonce, .. etiqueta, .. cifrado];
    }

    public static byte[] Descifrar(byte[] contenido, string clave)
    {
        ArgumentNullException.ThrowIfNull(contenido);

        if (contenido.Length >= CabeceraV2.Length + LongitudDeNonce + LongitudDeEtiqueta &&
            contenido.AsSpan(0, CabeceraV2.Length).SequenceEqual(CabeceraV2))
        {
            return Descifrar(contenido, DecodificarClaveBase64(clave));
        }

        var inicio = CabeceraV1.Length;
        if (contenido.Length < inicio + LongitudDeSal + LongitudDeNonce + LongitudDeEtiqueta ||
            !contenido.AsSpan(0, inicio).SequenceEqual(CabeceraV1))
        {
            throw new InvalidDataException("El archivo no es una copia de Kataleya.");
        }

        var sal = contenido.AsSpan(inicio, LongitudDeSal);
        var nonce = contenido.AsSpan(inicio + LongitudDeSal, LongitudDeNonce);
        var etiqueta = contenido.AsSpan(inicio + LongitudDeSal + LongitudDeNonce, LongitudDeEtiqueta);
        var cifrado = contenido.AsSpan(inicio + LongitudDeSal + LongitudDeNonce + LongitudDeEtiqueta);
        var datos = new byte[cifrado.Length];

        using var aes = new AesGcm(DerivarLlave(clave, sal.ToArray()), LongitudDeEtiqueta);
        aes.Decrypt(nonce, cifrado, etiqueta, datos);

        return datos;
    }

    public static byte[] Descifrar(byte[] contenido, byte[] clave)
    {
        ArgumentNullException.ThrowIfNull(contenido);
        ArgumentNullException.ThrowIfNull(clave);

        if (clave.Length != LongitudDeClave)
        {
            throw new ArgumentException("La clave de cifrado de la copia debe tener 32 bytes.", nameof(clave));
        }

        var inicio = CabeceraV2.Length;
        if (contenido.Length < inicio + LongitudDeNonce + LongitudDeEtiqueta ||
            !contenido.AsSpan(0, inicio).SequenceEqual(CabeceraV2))
        {
            throw new InvalidDataException("El archivo no es una copia KTLY2 de Kataleya.");
        }

        var nonce = contenido.AsSpan(inicio, LongitudDeNonce);
        var etiqueta = contenido.AsSpan(inicio + LongitudDeNonce, LongitudDeEtiqueta);
        var cifrado = contenido.AsSpan(inicio + LongitudDeNonce + LongitudDeEtiqueta);
        var datos = new byte[cifrado.Length];

        using var aes = new AesGcm(clave, LongitudDeEtiqueta);
        aes.Decrypt(nonce, cifrado, etiqueta, datos);

        return datos;
    }

    private static byte[] DecodificarClaveBase64(string claveBase64)
    {
        if (string.IsNullOrWhiteSpace(claveBase64))
        {
            throw new InvalidOperationException("Falta la clave de cifrado de la copia (Copias:Clave).");
        }

        byte[] clave;
        try
        {
            clave = Convert.FromBase64String(claveBase64.Trim());
        }
        catch (FormatException excepcion)
        {
            throw new InvalidOperationException("La clave de cifrado de la copia (Copias:Clave) no es base64 válido.", excepcion);
        }

        if (clave.Length != LongitudDeClave)
        {
            throw new InvalidOperationException("La clave de cifrado de la copia (Copias:Clave) debe tener 32 bytes.");
        }

        return clave;
    }

    private static byte[] DerivarLlave(string clave, byte[] sal) =>
        Rfc2898DeriveBytes.Pbkdf2(clave, sal, Iteraciones, HashAlgorithmName.SHA256, LongitudDeClave);
}
