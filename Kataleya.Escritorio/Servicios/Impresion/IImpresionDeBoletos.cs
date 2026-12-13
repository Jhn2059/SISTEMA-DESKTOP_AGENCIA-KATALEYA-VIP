using Kataleya.Contratos;

namespace Kataleya.Escritorio.Servicios.Impresion;

/// <summary>
/// Impresión del boleto en el equipo. La laptop la tiene (<see cref="ServicioImpresion"/>);
/// el celular no imprime (IH-07, punto 27): allí no se registra ninguna implementación y los
/// modelos de vista reciben <c>null</c>.
/// </summary>
public interface IImpresionDeBoletos
{
    IReadOnlyList<string> ListarImpresoras();

    Task<ResultadoDeImpresion> ImprimirBoletoAsync(DatosDePasaje pasaje);

    Task<ResultadoDeImpresion> ImprimirBoletoDelGrupoAsync(DatosDeGrupo grupo, bool conIntegrantes);

    Task<ResultadoDeImpresion> ImprimirPruebaAsync(ConfiguracionDeImpresora configuracion);
}

/// <summary>Lo que respondió la impresión: si salió y, si no, el mensaje con su código.</summary>
public sealed record ResultadoDeImpresion(EstadoImpresora Estado, string Mensaje)
{
    public bool Impreso => Estado == EstadoImpresora.Impreso;

    /// <summary>«IMP-01» o «IMP-02»; vacío si se imprimió o falta configurar la impresora.</summary>
    public string Codigo => Estado switch
    {
        EstadoImpresora.NoResponde => "IMP-01",
        EstadoImpresora.SinPapel => "IMP-02",
        _ => string.Empty
    };
}
