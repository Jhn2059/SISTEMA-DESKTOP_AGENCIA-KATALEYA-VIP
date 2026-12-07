namespace Kataleya.Dominio.DataObjects;

public sealed record SolicitudDeGrupo(
    string Origen,
    string Destino,
    string LugarDeRecojo,
    DateTime FechaHoraSalida,
    decimal PrecioAcordado,
    string? TelefonoContacto,
    IReadOnlyList<short> TiposDeVehiculo,
    IReadOnlyList<IntegranteDeGrupo> Integrantes,
    IReadOnlyList<PagoSolicitado>? Pagos);
