using Kataleya.Dominio.Enums;

namespace Kataleya.Dominio.DataObjects;

/// <summary>Con Pagina mayor que cero trae 50 pasajes; con cero, la lista completa.</summary>
public sealed record FiltroDePasajes(
    DateOnly Fecha,
    TimeOnly? Hora,
    Sentido? Sentido,
    EstadoPasaje? Estado,
    string? NumeroDocumento,
    int Pagina = 1);
