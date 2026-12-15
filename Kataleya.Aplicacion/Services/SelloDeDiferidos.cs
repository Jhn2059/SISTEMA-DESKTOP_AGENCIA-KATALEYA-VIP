using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

public sealed class SelloDeDiferidos : ISelloDeDiferidos
{
    private const int LongitudDeNonce = 12;
    private const int LongitudDeEtiqueta = 16;

    private static readonly JsonSerializerOptions Formato = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string? _clavePrivadaPem;

    public SelloDeDiferidos(string? clavePrivadaPem)
    {
        _clavePrivadaPem = clavePrivadaPem;
    }

    public Task<SolicitudDePasaje> AbrirAsync(byte[] contenido, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(contenido);
        cancelacion.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(_clavePrivadaPem))
        {
            throw new InvalidOperationException("Falta configurar la llave privada de diferidos (Sello:ClavePrivada).");
        }

        if (contenido.Length < 4 + LongitudDeNonce + LongitudDeEtiqueta)
        {
            throw new ReglaDeNegocioException("El registro diferido sellado no tiene un formato válido.", null);
        }

        try
        {
            var longitudClave = BinaryPrimitives.ReadInt32BigEndian(contenido.AsSpan(0, 4));
            if (longitudClave <= 0 || contenido.Length < 4 + longitudClave + LongitudDeNonce + LongitudDeEtiqueta)
            {
                throw new ReglaDeNegocioException("El registro diferido sellado no tiene un formato válido.", null);
            }

            var posicion = 4;
            var claveSellada = contenido.AsSpan(posicion, longitudClave);
            posicion += longitudClave;
            var nonce = contenido.AsSpan(posicion, LongitudDeNonce);
            posicion += LongitudDeNonce;
            var etiqueta = contenido.AsSpan(posicion, LongitudDeEtiqueta);
            posicion += LongitudDeEtiqueta;
            var cifrado = contenido.AsSpan(posicion);

            using var rsa = RSA.Create();
            ImportarClavePrivada(rsa, _clavePrivadaPem);

            var clave = rsa.Decrypt(claveSellada, RSAEncryptionPadding.OaepSHA256);
            var escrito = new byte[cifrado.Length];
            using (var aes = new AesGcm(clave, LongitudDeEtiqueta))
            {
                aes.Decrypt(nonce, cifrado, etiqueta, escrito);
            }

            var solicitud = JsonSerializer.Deserialize<SolicitudDePasaje>(escrito, Formato)
                ?? throw new ReglaDeNegocioException("No se pudo leer el contenido del registro diferido.", null);

            return Task.FromResult(solicitud);
        }
        catch (CryptographicException)
        {
            throw new ReglaDeNegocioException("No se pudo abrir el registro diferido sellado.", null);
        }
        catch (JsonException)
        {
            throw new ReglaDeNegocioException("El contenido del registro diferido sellado no es válido.", null);
        }
    }

    public static byte[] Sellar(SolicitudDePasaje solicitud, RSA llavePublica)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        ArgumentNullException.ThrowIfNull(llavePublica);

        var datos = JsonSerializer.SerializeToUtf8Bytes(solicitud, Formato);
        var clave = RandomNumberGenerator.GetBytes(32);
        var claveSellada = llavePublica.Encrypt(clave, RSAEncryptionPadding.OaepSHA256);
        var nonce = RandomNumberGenerator.GetBytes(LongitudDeNonce);
        var etiqueta = new byte[LongitudDeEtiqueta];
        var cifrado = new byte[datos.Length];

        using (var aes = new AesGcm(clave, LongitudDeEtiqueta))
        {
            aes.Encrypt(nonce, datos, cifrado, etiqueta);
        }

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

    private static void ImportarClavePrivada(RSA rsa, string clavePrivada)
    {
        var limpia = clavePrivada.Trim().Replace("\\n", "\n", StringComparison.Ordinal);
        if (limpia.Contains("-----BEGIN", StringComparison.Ordinal))
        {
            rsa.ImportFromPem(limpia);
        }
        else
        {
            rsa.ImportPkcs8PrivateKey(Convert.FromBase64String(limpia), out _);
        }
    }
}
