namespace Kataleya.Escritorio.Features.Comun;

public enum TipoDeCampo
{
    Texto,
    Lista,
    Fecha
}

/// <summary>Un campo de <see cref="Formulario"/>. Conserva lo escrito mientras el diálogo está abierto.</summary>
public sealed class Campo
{
    public Campo(string etiqueta, TipoDeCampo tipo = TipoDeCampo.Texto)
    {
        Etiqueta = etiqueta;
        Tipo = tipo;
    }

    public string Etiqueta { get; }

    public TipoDeCampo Tipo { get; }

    public bool Obligatorio { get; init; } = true;

    public int LongitudMaxima { get; init; } = 100;

    public bool Numerico { get; init; }

    public string Ayuda { get; init; } = string.Empty;

    public IReadOnlyList<string> Opciones { get; init; } = [];

    public string Texto { get; set; } = string.Empty;

    public int Indice { get; set; } = -1;

    public DateTime Fecha { get; set; } = DateTime.Today;

    public DateTime? FechaMaxima { get; init; }

    /// <summary>Ocupa todo el ancho; si no, media fila.</summary>
    public bool Ancho { get; init; }

    /// <summary>El campo solo se ve mientras esto se cumple (por ejemplo, el monto con dos medios).</summary>
    public Func<bool>? VisibleSi { get; init; }

    public bool SeVe => VisibleSi?.Invoke() ?? true;
}

/// <summary>Una foto del reporte; sin enlace, la foto ya se borró o no se tomó.</summary>
public sealed record FotoParaVer(string Titulo, string? Enlace);

/// <summary>Medio de pago con los seis del diseño y, si son dos, lo que va en el primero.</summary>
public static class CamposDePago
{
    public static (Campo Medio, Campo Monto) Crear()
    {
        var medio = new Campo("Medio de pago", TipoDeCampo.Lista) { Opciones = Medios.Todos, Indice = 0 };
        var monto = new Campo("Monto en el primero (S/)")
        {
            Numerico = true,
            LongitudMaxima = 10,
            Ayuda = "El resto va en el segundo",
            VisibleSi = () => Medios.SonDos(medio.Indice)
        };
        return (medio, monto);
    }
}