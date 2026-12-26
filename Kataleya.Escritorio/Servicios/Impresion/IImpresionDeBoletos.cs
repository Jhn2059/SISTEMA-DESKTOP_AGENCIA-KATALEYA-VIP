using Kataleya.Contratos;

namespace Kataleya.Escritorio.Servicios.Impresion;

/// <summary>
/// Impresión del boleto en el equipo: en la laptop, la impresora de etiquetas de Windows
/// (<see cref="ServicioImpresion"/>); en el celular, una impresora térmica Bluetooth emparejada.
/// </summary>
public interface IImpresionDeBoletos
{
    /// <summary>
    /// Si el equipo imprime. La laptop siempre (si falta la impresora avisa IMP-03); el celular
    /// solo cuando se eligió una impresora Bluetooth en Configuración › Equipo.
    /// </summary>
    bool EstaDisponible => true;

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
