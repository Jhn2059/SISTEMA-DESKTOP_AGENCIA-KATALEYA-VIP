namespace Kataleya.Escritorio.Servicios.Impresion;

/// <summary>El importe en letras del boleto (Tabla 16): «CIENTO VEINTE Y 00/100 SOLES».</summary>
public static class NumeroEnLetras
{
    private static readonly string[] Unidades =
    [
        "", "UNO", "DOS", "TRES", "CUATRO", "CINCO", "SEIS", "SIETE", "OCHO", "NUEVE",
        "DIEZ", "ONCE", "DOCE", "TRECE", "CATORCE", "QUINCE", "DIECISÉIS", "DIECISIETE",
        "DIECIOCHO", "DIECINUEVE", "VEINTE", "VEINTIUNO", "VEINTIDÓS", "VEINTITRÉS",
        "VEINTICUATRO", "VEINTICINCO", "VEINTISÉIS", "VEINTISIETE", "VEINTIOCHO", "VEINTINUEVE"
    ];

    private static readonly string[] Decenas =
        ["", "", "", "TREINTA", "CUARENTA", "CINCUENTA", "SESENTA", "SETENTA", "OCHENTA", "NOVENTA"];

    private static readonly string[] Centenas =
    [
        "", "CIENTO", "DOSCIENTOS", "TRESCIENTOS", "CUATROCIENTOS", "QUINIENTOS",
        "SEISCIENTOS", "SETECIENTOS", "OCHOCIENTOS", "NOVECIENTOS"
    ];

    public static string Soles(decimal importe)
    {
        importe = Math.Round(Math.Abs(importe), 2, MidpointRounding.AwayFromZero);
        var entero = (long)Math.Truncate(importe);
        var centimos = (int)((importe - entero) * 100);
        return $"{Convertir(entero)} Y {centimos:00}/100 SOLES";
    }

    public static string Convertir(long numero)
    {
        if (numero == 0)
        {
            return "CERO";
        }

        if (numero >= 1_000_000)
        {
            var millones = numero / 1_000_000;
            var resto = numero % 1_000_000;
            var texto = millones == 1 ? "UN MILLÓN" : $"{Apocopar(Convertir(millones))} MILLONES";
            return resto == 0 ? texto : $"{texto} {Convertir(resto)}";
        }

        if (numero >= 1000)
        {
            var miles = numero / 1000;
            var resto = numero % 1000;
            var texto = miles == 1 ? "MIL" : $"{Apocopar(Convertir(miles))} MIL";
            return resto == 0 ? texto : $"{texto} {Convertir(resto)}";
        }

        return Menor(numero);
    }

    private static string Menor(long numero)
    {
        if (numero == 100)
        {
            return "CIEN";
        }

        var centena = (int)(numero / 100);
        var resto = (int)(numero % 100);
        var partes = new List<string>();

        if (centena > 0)
        {
            partes.Add(Centenas[centena]);
        }

        if (resto > 0)
        {
            if (resto < 30)
            {
                partes.Add(Unidades[resto]);
            }
            else
            {
                var unidad = resto % 10;
                partes.Add(unidad == 0 ? Decenas[resto / 10] : $"{Decenas[resto / 10]} Y {Unidades[unidad]}");
            }
        }

        return string.Join(" ", partes);
    }

    // «VEINTIUNO MIL» → «VEINTIÚN MIL»; «UNO MIL» no ocurre (se trata aparte).
    private static string Apocopar(string texto) =>
        texto.EndsWith("VEINTIUNO", StringComparison.Ordinal)
            ? texto[..^"VEINTIUNO".Length] + "VEINTIÚN"
            : texto.EndsWith("UNO", StringComparison.Ordinal)
                ? texto[..^3] + "UN"
                : texto;
}
