namespace Kataleya.Dominio.DataObjects;

public sealed record MovimientoDeBitacora(
    string Operacion,
    long? IdPasaje,
    int? IdCuentaAfectada,
    string? ValorAnterior,
    string? ValorNuevo);
