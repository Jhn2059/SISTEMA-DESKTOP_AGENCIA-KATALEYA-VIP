using Kataleya.Dominio.Entities;

namespace Kataleya.Dominio.DataObjects;

public sealed record RegistroDeBitacoraGuardado(
    long Id,
    DateTime FechaHora,
    string Operacion,
    Usuario Usuario,
    string? ValorAnterior,
    string? ValorNuevo,
    Guid? ClaveDeOperacion,
    long? PasajeId,
    int? CuentaAfectadaId,
    string? CuentaAfectada);
