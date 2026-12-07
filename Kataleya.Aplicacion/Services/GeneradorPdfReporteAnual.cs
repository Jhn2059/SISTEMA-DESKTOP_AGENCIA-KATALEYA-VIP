using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;

namespace Kataleya.Aplicacion.Services;

internal static class GeneradorPdfReporteAnual
{
    private static readonly byte[] RellenoPdf =
    [
        0x28, 0xBF, 0x4E, 0x5E, 0x4E, 0x75, 0x8A, 0x41,
        0x64, 0x00, 0x4E, 0x56, 0xFF, 0xFA, 0x01, 0x08,
        0x2E, 0x2E, 0x00, 0xB6, 0xD0, 0x68, 0x3E, 0x80,
        0x2F, 0x0C, 0xA9, 0xFE, 0x64, 0x53, 0x69, 0x7A
    ];

    public static ArchivoProtegido Generar(
        int anio,
        IReadOnlyList<Pasaje> pasajes,
        IReadOnlyList<RegistroDeBitacora> historia,
        string contrasenaPdf)
    {
        var lineas = ConstruirLineas(anio, pasajes, historia);
        var contenidoStream = ConstruirStreamTexto(lineas);

        var fileId = MD5.HashData(Encoding.UTF8.GetBytes($"kataleya-{anio}-{pasajes.Count}-{historia.Count}"));
        var claveUsuario = AjustarClave(contrasenaPdf);
        var clavePropietario = AjustarClave(contrasenaPdf + "-admin");
        var entradaO = CalcularEntradaO(claveUsuario, clavePropietario);
        var claveCifrado = CalcularClaveCifrado(claveUsuario, entradaO, -4, fileId);
        var entradaU = CalcularEntradaU(claveCifrado);

        var streamCifrado = AplicarRc4(claveObjeto(claveCifrado, 4, 0), contenidoStream);

        using var memoria = new MemoryStream();
        void EscribirAscii(string texto)
        {
            var bytes = Encoding.ASCII.GetBytes(texto);
            memoria.Write(bytes, 0, bytes.Length);
        }

        EscribirAscii("%PDF-1.4\n%\xE2\xE3\xCF\xD3\n");

        var offsets = new List<long> { 0 };

        void IniciarObjeto(int numero)
        {
            offsets.Add(memoria.Position);
            EscribirAscii($"{numero} 0 obj\n");
        }

        // 1: Catalog
        IniciarObjeto(1);
        EscribirAscii("<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");

        // 2: Pages
        IniciarObjeto(2);
        EscribirAscii("<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n");

        // 3: Page
        IniciarObjeto(3);
        EscribirAscii("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 5 0 R >> >> /Contents 4 0 R >>\nendobj\n");

        // 4: Contents stream (encrypted)
        IniciarObjeto(4);
        EscribirAscii($"<< /Length {streamCifrado.Length} >>\nstream\n");
        memoria.Write(streamCifrado, 0, streamCifrado.Length);
        EscribirAscii("\nendstream\nendobj\n");

        // 5: Font
        IniciarObjeto(5);
        EscribirAscii("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>\nendobj\n");

        // 6: Encrypt dictionary (Standard RC4 40-bit, R=2)
        IniciarObjeto(6);
        EscribirAscii($"<< /Filter /Standard /V 1 /R 2 /P -4 /O <{Convert.ToHexString(entradaO)}> /U <{Convert.ToHexString(entradaU)}> >>\nendobj\n");

        var xrefInicio = memoria.Position;
        EscribirAscii($"xref\n0 {offsets.Count}\n0000000000 65535 f \n");
        for (var i = 1; i < offsets.Count; i++)
        {
            EscribirAscii($"{offsets[i]:D10} 00000 n \n");
        }

        EscribirAscii($"trailer\n<< /Size {offsets.Count} /Root 1 0 R /Encrypt 6 0 R /ID [<{Convert.ToHexString(fileId)}> <{Convert.ToHexString(fileId)}>] >>\nstartxref\n{xrefInicio}\n%%EOF\n");

        return new ArchivoProtegido(
            $"kataleya-reporte-{anio}.pdf",
            memoria.ToArray());
    }

    private static List<string> ConstruirLineas(
        int anio,
        IReadOnlyList<Pasaje> pasajes,
        IReadOnlyList<RegistroDeBitacora> historia)
    {
        var lineas = new List<string>
        {
            $"AGENCIA KATALEYA VIP - REPORTE ANUAL {anio}",
            $"Total de pasajes: {pasajes.Count} | Registros de bitacora: {historia.Count}",
            "----------------------------------------------------------------"
        };

        foreach (var p in pasajes.Take(40))
        {
            lineas.Add(
                $"P-{p.Id:D4} | {p.FechaHoraSalida:dd/MM/yyyy HH:mm} | {p.NombrePasajero} | {p.Origen}->{p.Destino} | S/ {p.Importe:0.00} | {p.Estado}");
        }

        if (pasajes.Count > 40)
        {
            lineas.Add($"... y {pasajes.Count - 40} pasajes adicionales.");
        }

        return lineas;
    }

    private static byte[] ConstruirStreamTexto(IReadOnlyList<string> lineas)
    {
        var sb = new StringBuilder();
        sb.AppendLine("BT");
        sb.AppendLine("/F1 10 Tf");
        sb.AppendLine("40 800 Td");
        sb.AppendLine("14 TL");

        foreach (var linea in lineas)
        {
            var limpia = linea
                .Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("(", "\\(", StringComparison.Ordinal)
                .Replace(")", "\\)", StringComparison.Ordinal);
            sb.AppendLine($"({limpia}) Tj T*");
        }

        sb.AppendLine("ET");
        return Encoding.ASCII.GetBytes(sb.ToString());
    }

    private static byte[] AjustarClave(string contrasena)
    {
        var origen = Encoding.ASCII.GetBytes(contrasena);
        var salida = new byte[32];
        var copia = Math.Min(origen.Length, 32);
        Array.Copy(origen, 0, salida, 0, copia);
        if (copia < 32)
        {
            Array.Copy(RellenoPdf, 0, salida, copia, 32 - copia);
        }

        return salida;
    }

    private static byte[] CalcularEntradaO(byte[] claveUsuario, byte[] clavePropietario)
    {
        var hash = MD5.HashData(clavePropietario);
        return AplicarRc4(hash[..5], claveUsuario);
    }

    private static byte[] CalcularClaveCifrado(byte[] claveUsuario, byte[] entradaO, int permisos, byte[] fileId)
    {
        var entrada = new byte[32 + 32 + 4 + fileId.Length];
        Array.Copy(claveUsuario, 0, entrada, 0, 32);
        Array.Copy(entradaO, 0, entrada, 32, 32);
        var pBytes = BitConverter.GetBytes(permisos);
        Array.Copy(pBytes, 0, entrada, 64, 4);
        Array.Copy(fileId, 0, entrada, 68, fileId.Length);

        var hash = MD5.HashData(entrada);
        return hash[..5];
    }

    private static byte[] CalcularEntradaU(byte[] claveCifrado) =>
        AplicarRc4(claveCifrado, RellenoPdf);

    private static byte[] claveObjeto(byte[] claveBase, int numeroObjeto, int generacion)
    {
        var entrada = new byte[claveBase.Length + 5];
        Array.Copy(claveBase, 0, entrada, 0, claveBase.Length);
        entrada[claveBase.Length] = (byte)(numeroObjeto & 0xFF);
        entrada[claveBase.Length + 1] = (byte)((numeroObjeto >> 8) & 0xFF);
        entrada[claveBase.Length + 2] = (byte)((numeroObjeto >> 16) & 0xFF);
        entrada[claveBase.Length + 3] = (byte)(generacion & 0xFF);
        entrada[claveBase.Length + 4] = (byte)((generacion >> 8) & 0xFF);
        return MD5.HashData(entrada)[..10];
    }

    private static byte[] AplicarRc4(byte[] clave, byte[] datos)
    {
        var s = new byte[256];
        for (var i = 0; i < 256; i++)
        {
            s[i] = (byte)i;
        }

        var j = 0;
        for (var i = 0; i < 256; i++)
        {
            j = (j + s[i] + clave[i % clave.Length]) & 0xFF;
            (s[i], s[j]) = (s[j], s[i]);
        }

        var salida = new byte[datos.Length];
        var x = 0;
        var y = 0;
        for (var k = 0; k < datos.Length; k++)
        {
            x = (x + 1) & 0xFF;
            y = (y + s[x]) & 0xFF;
            (s[x], s[y]) = (s[y], s[x]);
            salida[k] = (byte)(datos[k] ^ s[(s[x] + s[y]) & 0xFF]);
        }

        return salida;
    }
}
