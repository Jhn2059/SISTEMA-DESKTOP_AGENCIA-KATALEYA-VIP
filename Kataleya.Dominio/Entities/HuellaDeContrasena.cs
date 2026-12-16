using System.Security.Cryptography;

namespace Kataleya.Dominio.Entities;

internal static class HuellaDeContrasena
{
    internal const int Iteraciones = 600_000;
    internal const int IteracionesAntes = 100_000;
    private const int LongitudDeSal = 16;
    private const int LongitudDeResumen = 32;
    private static readonly HashAlgorithmName Algoritmo = HashAlgorithmName.SHA256;

    public static (string Resumen, string Sal) Crear(string contrasena)
    {
        var sal = RandomNumberGenerator.GetBytes(LongitudDeSal);
        var resumen = Rfc2898DeriveBytes.Pbkdf2(contrasena, sal, Iteraciones, Algoritmo, LongitudDeResumen);
        return (Convert.ToBase64String(resumen), Convert.ToBase64String(sal));
    }

    public static bool Verificar(
        string contrasena,
        string resumenBase64,
        string salBase64,
        out bool requiereActualizacion)
    {
        requiereActualizacion = false;

        if (string.IsNullOrEmpty(contrasena))
        {
            return false;
        }

        try
        {
            var sal = Convert.FromBase64String(salBase64);
            var esperado = Convert.FromBase64String(resumenBase64);
            var actual = Rfc2898DeriveBytes.Pbkdf2(contrasena, sal, Iteraciones, Algoritmo, esperado.Length);

            if (CryptographicOperations.FixedTimeEquals(actual, esperado))
            {
                return true;
            }

            var anterior = Rfc2898DeriveBytes.Pbkdf2(contrasena, sal, IteracionesAntes, Algoritmo, esperado.Length);
            if (CryptographicOperations.FixedTimeEquals(anterior, esperado))
            {
                requiereActualizacion = true;
                return true;
            }

            return false;
        }
        catch (Exception excepcion)
            when (excepcion is FormatException or ArgumentException or CryptographicException)
        {
            return false;
        }
    }
}
