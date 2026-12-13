namespace Kataleya.Escritorio.Servicios.Impresion;

/// <summary>Ancho del papel térmico (punto 32): 57 mm por defecto; 80 mm queda como opción.</summary>
public enum AnchoDePapel
{
    Mm57,
    Mm80
}

/// <summary>Estado con que responde la impresora al imprimir (IMP-01, IMP-02, IMP-03).</summary>
public enum EstadoImpresora
{
    Impreso,
    NoConfigurada,
    NoResponde,
    SinPapel
}

/// <summary>La impresora elegida en «Equipo» (IU-P10). Se guarda solo en esta laptop.</summary>
public sealed record ConfiguracionDeImpresora(
    string NombreImpresora,
    AnchoDePapel AnchoDePapel = AnchoDePapel.Mm57)
{
    private const string ClaveImpresora = "impresora_etiquetas";
    private const string ClaveAncho = "ancho_papel_etiqueta";

    /// <summary>Caracteres por línea con la fuente A (12 × 24) y la fuente B (9 × 17).</summary>
    public int CaracteresPorLinea => AnchoDePapel == AnchoDePapel.Mm80 ? 48 : 32;

    public int CaracteresPorLineaPequena => AnchoDePapel == AnchoDePapel.Mm80 ? 64 : 42;

    public static ConfiguracionDeImpresora Leer()
    {
        var nombre = Preferences.Default.Get(ClaveImpresora, string.Empty);
        var ancho = Preferences.Default.Get(ClaveAncho, "57");

        // Versiones anteriores guardaban «50» o «58»: todo lo que no sea 80 es el papel de 57 mm.
        return new ConfiguracionDeImpresora(
            nombre.Trim(),
            ancho.Trim() == "80" ? AnchoDePapel.Mm80 : AnchoDePapel.Mm57);
    }

    public void Guardar()
    {
        Preferences.Default.Set(ClaveImpresora, NombreImpresora.Trim());
        Preferences.Default.Set(ClaveAncho, AnchoDePapel == AnchoDePapel.Mm80 ? "80" : "57");
    }
}
