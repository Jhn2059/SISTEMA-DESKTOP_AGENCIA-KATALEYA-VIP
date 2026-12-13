namespace Kataleya.Contratos;

/// <summary>Cuerpo de POST /boletos/{serie}-{numero}/fallas: qué respondió la impresora.</summary>
public sealed class SolicitudDeFallaDeImpresion
{
    public string? Motivo { get; set; }
}
