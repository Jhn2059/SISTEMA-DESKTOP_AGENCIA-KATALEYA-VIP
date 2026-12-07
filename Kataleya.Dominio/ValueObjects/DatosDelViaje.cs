using System.Globalization;
using System.Text;
using Kataleya.Dominio.Enums;

namespace Kataleya.Dominio.ValueObjects;

public sealed record DatosDelViaje(
    string Origen,
    string Destino,
    DateTime FechaHoraSalida)
{
    public const int LongitudMaximaOrigenDestino = 50;
    public const int LongitudMaximaLugarDeRecojo = 100;

    private static readonly string[] RutaHuancayoIca =
    [
        "huancayo",
        "canete",
        "chincha",
        "barrio chino",
        "pisco",
        "paracas",
        "expansion",
        "ica"
    ];

    public DatosDelViaje Normalizar() =>
        new(
            Origen?.Trim() ?? string.Empty,
            Destino?.Trim() ?? string.Empty,
            FechaHoraSalida);

    public static bool SonElMismoLugar(string? origen, string? destino) =>
        string.Equals(
            NormalizarTexto(origen),
            NormalizarTexto(destino),
            StringComparison.Ordinal);

    public static bool TryDeterminarSentido(
        string? origen,
        string? destino,
        out Sentido sentido)
    {
        var rutaOrigen = NormalizarTexto(origen);
        var rutaDestino = NormalizarTexto(destino);

        var posicionOrigen = PosicionEnLaRuta(rutaOrigen);
        var posicionDestino = PosicionEnLaRuta(rutaDestino);

        if (posicionOrigen >= 0 &&
            posicionDestino >= 0 &&
            posicionOrigen != posicionDestino)
        {
            sentido = posicionOrigen < posicionDestino
                ? Sentido.HuancayoIca
                : Sentido.IcaHuancayo;
            return true;
        }

        if (rutaOrigen.Contains("huancayo", StringComparison.Ordinal))
        {
            sentido = Sentido.HuancayoIca;
            return true;
        }

        if (rutaOrigen.Contains("ica", StringComparison.Ordinal))
        {
            sentido = Sentido.IcaHuancayo;
            return true;
        }

        if (rutaDestino.Contains("huancayo", StringComparison.Ordinal))
        {
            sentido = Sentido.IcaHuancayo;
            return true;
        }

        if (rutaDestino.Contains("ica", StringComparison.Ordinal))
        {
            sentido = Sentido.HuancayoIca;
            return true;
        }

        sentido = default;
        return false;
    }

    private static int PosicionEnLaRuta(string texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return -1;
        }

        for (var indice = 0; indice < RutaHuancayoIca.Length; indice++)
        {
            if (texto.Equals(RutaHuancayoIca[indice], StringComparison.Ordinal) ||
                texto.Contains(RutaHuancayoIca[indice], StringComparison.Ordinal))
            {
                return indice;
            }
        }

        return -1;
    }

    private static string NormalizarTexto(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return string.Empty;
        }

        var descompuesto = texto.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var constructor = new StringBuilder(descompuesto.Length);

        foreach (var caracter in descompuesto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(caracter) != UnicodeCategory.NonSpacingMark)
            {
                constructor.Append(caracter);
            }
        }

        return constructor.ToString().Normalize(NormalizationForm.FormC);
    }
}
