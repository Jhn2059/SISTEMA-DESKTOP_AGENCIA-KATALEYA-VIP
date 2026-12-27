using System.Globalization;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;

namespace Kataleya.Aplicacion.Services;

/// <summary>
/// PR-3: en todo el dinero se paga en efectivo, por Yape o por Plin, con uno o dos medios; cada
/// medio va una sola vez y con un monto mayor que cero.
/// </summary>
internal static class PagosDelDinero
{
    public static IReadOnlyList<PagoSolicitado> Validar(
        IReadOnlyList<PagoSolicitado>? pagos,
        string campo = "pagos")
    {
        var lista = pagos ?? [];

        if (lista.Count > 2)
        {
            throw new ReglaDeNegocioException(
                "Use uno o dos medios de pago: Efectivo, Yape o Plin.",
                campo);
        }

        var medios = new HashSet<MedioPago>();
        foreach (var pago in lista)
        {
            if (pago is null)
            {
                throw new ReglaDeNegocioException("Complete los datos del pago.", campo);
            }

            ValidarMedio(pago.Medio, campo);

            if (!medios.Add(pago.Medio))
            {
                throw new ReglaDeNegocioException(
                    "Cada medio de pago se registra una sola vez.",
                    campo);
            }

            if (pago.Importe <= 0 || decimal.Round(pago.Importe, 2) != pago.Importe)
            {
                throw new ReglaDeNegocioException(
                    "Escriba un monto mayor que cero, con dos decimales como máximo.",
                    campo);
            }
        }

        return lista;
    }

    public static void ValidarMedio(MedioPago medio, string campo = "medio")
    {
        if (medio is not (MedioPago.Efectivo or MedioPago.Yape or MedioPago.Plin))
        {
            throw new ReglaDeNegocioException("Elija Efectivo, Yape o Plin.", campo);
        }
    }

    /// <summary>Exige que los pagos sumen el total e indica cuánto falta o sobra.</summary>
    public static void ExigirSuma(
        IReadOnlyList<PagoSolicitado> pagos,
        decimal total,
        string mensaje,
        string campo = "pagos")
    {
        var diferencia = total - pagos.Sum(pago => pago.Importe);
        if (diferencia != 0)
        {
            throw new ReglaDeNegocioException(
                diferencia > 0
                    ? $"{mensaje} Faltan {Soles(diferencia)}."
                    : $"{mensaje} Sobran {Soles(-diferencia)}.",
                campo);
        }
    }

    public static decimal De(IEnumerable<PagoSolicitado> pagos, MedioPago medio) =>
        pagos.Where(pago => pago.Medio == medio).Sum(pago => pago.Importe);

    public static string Soles(decimal importe) =>
        string.Create(CultureInfo.InvariantCulture, $"S/ {importe:0.00}");
}
