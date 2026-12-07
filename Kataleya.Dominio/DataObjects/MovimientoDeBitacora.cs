namespace Kataleya.Dominio.DataObjects;

public sealed record MovimientoDeBitacora(
    string Operacion,
    long? IdPasaje,
    string? ValorAnterior,
    string? ValorNuevo);
