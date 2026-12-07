namespace Kataleya.Contratos;

public sealed record AsientoOcupado(
    int NumeroAsiento,
    string CodigoPasaje,
    DateTime FechaHoraRegistro);
