using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;

namespace Kataleya.Escritorio.Features.Comun;

/// <summary>Colores de las insignias de estado y de los avisos (SDD 0107, 3.9.3).</summary>
public enum Tono
{
    Ninguno,
    Neutro,
    Azul,
    Verde,
    Ambar,
    Rojo
}

/// <summary>Una celda: texto simple o, con <see cref="Tono"/>, una insignia; con acción, un enlace.</summary>
public sealed record Celda(string Texto, Tono Tono = Tono.Ninguno, Func<Task>? Accion = null)
{
    public static implicit operator Celda(string texto) => new(texto);
}

/// <summary>Opción que la lista del celular muestra con un detalle o, si no se puede elegir, en gris.</summary>
public interface IOpcionDeLista
{
    bool SePuedeElegir { get; }

    string? Detalle { get; }
}

public sealed partial class FilaDeTabla : ObservableObject
{
    public FilaDeTabla(object dato, params Celda[] celdas)
    {
        Dato = dato;
        Celdas = celdas;
    }

    public object Dato { get; }

    public IReadOnlyList<Celda> Celdas { get; }

    [ObservableProperty]
    private bool estaSeleccionada;
}

/// <summary>Textos con el formato del diseño: «S/ 1,130.00», «05:42», «24/09/2026» y «septiembre 2026».</summary>
public static class Formato
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-PE");

    public static string Soles(decimal importe) =>
        $"S/ {importe.ToString("N2", CultureInfo.InvariantCulture)}";

    public static string Hora(DateTime? fecha) =>
        fecha?.ToString("HH:mm", CultureInfo.InvariantCulture) ?? "—";

    public static string Dia(DateOnly fecha) => fecha.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    public static string Mes(DateOnly fecha) => fecha.ToString("MMMM yyyy", Cultura).ToLower(Cultura);

    public static string DiaDeLaSemana(DateTime fecha)
    {
        var texto = fecha.ToString("dddd", Cultura);
        return char.ToUpper(texto[0], Cultura) + texto[1..];
    }

    public static string FechaLarga(DateTime fecha) => fecha.ToString("d 'de' MMMM 'de' yyyy", Cultura);

    public static string Ruta(Sentido? sentido) => sentido switch
    {
        Sentido.HuancayoIca => "Huancayo → Ica",
        Sentido.IcaHuancayo => "Ica → Huancayo",
        _ => "Sin ruta"
    };

    public static string Pasajeros(int cantidad) => cantidad == 1 ? "1 pasajero" : $"{cantidad} pasajeros";

    public static string Titular(TitularDelVehiculo titular) =>
        titular == TitularDelVehiculo.Propio ? "propio" : "de la empresa";

    public static string Documento(TipoDocumento tipo) =>
        tipo == TipoDocumento.CarneExtranjeria ? "C. E." : tipo.ToString();

    public static bool LeerMonto(string? texto, out decimal monto)
    {
        var limpio = (texto ?? string.Empty).Replace("S/", string.Empty).Trim().Replace(',', '.');
        return decimal.TryParse(limpio, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out monto) &&
               decimal.Round(monto, 2) == monto;
    }
}

/// <summary>Los seis medios de pago del diseño (punto 83): uno solo, o dos con sus montos.</summary>
public static class Medios
{
    private static readonly MedioPago[][] Combinaciones =
    [
        [MedioPago.Efectivo],
        [MedioPago.Yape],
        [MedioPago.Plin],
        [MedioPago.Efectivo, MedioPago.Yape],
        [MedioPago.Efectivo, MedioPago.Plin],
        [MedioPago.Yape, MedioPago.Plin]
    ];

    public static IReadOnlyList<string> Simples { get; } = ["Efectivo", "Yape", "Plin"];

    public static IReadOnlyList<string> Todos { get; } =
        Combinaciones.Select(medios => string.Join(" y ", medios)).ToList();

    public static bool SonDos(int indice) => indice >= 3;

    public static MedioPago Simple(int indice) => Combinaciones[indice][0];

    /// <summary>
    /// Reparte <paramref name="total"/>: con un medio va entero; con dos, <paramref name="primerMonto"/>
    /// es lo del primero y el resto va al segundo. Devuelve el mensaje si los montos no sirven.
    /// </summary>
    public static string? Repartir(int indice, decimal total, string? primerMonto, out List<PagoSolicitado> pagos)
    {
        pagos = [];
        if (indice < 0)
        {
            return "Elija el medio de pago.";
        }

        if (total <= 0)
        {
            return null;
        }

        var medios = Combinaciones[indice];
        if (medios.Length == 1)
        {
            pagos.Add(new PagoSolicitado(medios[0], total));
            return null;
        }

        if (!Formato.LeerMonto(primerMonto, out var primero) || primero <= 0 || primero >= total)
        {
            return $"Con dos medios, escriba lo que va en {medios[0]}: mayor que cero y menor que {Formato.Soles(total)}.";
        }

        pagos.Add(new PagoSolicitado(medios[0], primero));
        pagos.Add(new PagoSolicitado(medios[1], total - primero));
        return null;
    }
}
