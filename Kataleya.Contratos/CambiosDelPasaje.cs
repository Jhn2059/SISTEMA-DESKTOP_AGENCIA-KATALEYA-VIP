using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;

namespace Kataleya.Contratos;

public sealed record CambiosDelPasaje(
    long? IdUnidadDeSalida = null,
    int? NumeroAsiento = null,
    DateTime? FechaHoraSalida = null,
    string? NombrePasajero = null,
    TipoDocumento? TipoDocumento = null,
    string? NumeroDocumento = null,
    string? Telefono = null,
    bool? EsMenorSinPadres = null,
    string? NombrePadre = null,
    string? NombreMadre = null,
    string? MotivoViajeMenor = null,
    IReadOnlyList<PagoSolicitado>? PagosAdicionales = null);
