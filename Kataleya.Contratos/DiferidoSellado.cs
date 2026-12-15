namespace Kataleya.Contratos;

public sealed record DiferidoSellado(
    string NumeroTalonario,
    DateTime FechaHoraEscritura,
    byte[] Contenido,
    Guid ClaveDeOperacion,
    string? Motivo = null);
