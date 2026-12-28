namespace Kataleya.Dominio.DataObjects;

/// <summary>
/// Cancelación de un grupo antes de su salida. <paramref name="MontoADevolver"/> solo se indica
/// cuando ya no hay aviso previo suficiente: la agencia decide cuánto devuelve y cuánto retiene.
/// </summary>
public sealed record SolicitudDeCancelacionDeGrupo(
    string Motivo,
    decimal? MontoADevolver = null);
