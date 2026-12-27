using Kataleya.Dominio.Enums;

namespace Kataleya.Dominio.DataObjects;

public sealed record UnidadDeSalidaGuardada(
    long Id,
    int Numero,
    long? GrupoId,
    Sentido? Sentido,
    short TipoVehiculoId,
    DateTime FechaHoraSalida,
    EstadoUnidadDeSalida Estado,
    int AbiertaPorId,
    string AbiertaPor,
    int? ConductorId = null,
    int? VehiculoId = null,
    int? AutorizadaPorId = null,
    DateTime? FechaHoraAutorizacion = null,
    DateTime? FechaHoraSalidaReal = null,
    string? RutaFotoSalida = null,
    DateTime? FechaHoraLlegada = null,
    string? RutaFotoLlegada = null,
    int? PasajerosAlSalir = null);
