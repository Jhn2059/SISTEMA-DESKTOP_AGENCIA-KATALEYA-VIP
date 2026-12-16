namespace Kataleya.Contratos.Versiones;

public sealed record VersionDisponible(
    string Numero,
    Plataforma Plataforma,
    string HuellaSha256);
