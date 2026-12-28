using Kataleya.Dominio.Enums;

namespace Kataleya.Dominio.DataObjects;

public sealed record PasajeroDelConductor(
    long PasajeId,
    string Nombre,
    int? NumeroAsiento,
    string Origen,
    string Destino,
    string? LugarDeRecojo,
    decimal Saldo,
    bool PendienteDePago);

public sealed record TurnoDelConductor(
    long Id,
    int ConductorId,
    short SedeId,
    DateOnly Fecha,
    DateTime? FechaHoraLlegada,
    short? Lugar,
    bool FueraDeHora,
    EstadoTurno Estado,
    string? RutaFoto,
    decimal? Latitud,
    decimal? Longitud);

public sealed record LiquidacionDelConductor(
    long Id,
    long UnidadSalidaId,
    int ConductorId,
    DateTime FechaHora,
    decimal CobradoEfectivo,
    decimal CobradoYape,
    decimal CobradoPlin,
    int CantidadPasajeros,
    decimal ComisionPorPasajero,
    decimal Comision,
    decimal EntregadoEfectivo,
    decimal EntregadoYape,
    decimal EntregadoPlin,
    decimal TotalCobrado,
    decimal TotalEntregado,
    decimal Diferencia);

public sealed record SalidaDelConductor(
    long UnidadId,
    int Numero,
    Sentido Sentido,
    DateTime FechaHoraSalida,
    EstadoUnidadDeSalida Estado,
    string Origen,
    string Destino,
    DateTime? FechaHoraSalidaReal,
    DateTime? FechaHoraLlegada,
    int? ConductorId,
    string? Conductor,
    string? VehiculoPlaca,
    IReadOnlyList<PasajeroDelConductor> Pasajeros,
    LiquidacionDelConductor? Liquidacion);

public sealed record DatosDelInicioDelConductor(
    MomentoDelConductor Momento,
    DateOnly Fecha,
    TurnoDelConductor? Turno,
    short? LugarEnCola,
    bool FueraDeHora,
    DateTime? FechaHoraEstimadaDeSalida,
    short? SedeId,
    string? Sede,
    SalidaDelConductor? Salida,
    LiquidacionDelConductor? Liquidacion,
    DetalleDelInicioDelConductor? Detalle = null);

/// <summary>Lo demás que muestra IU-P18: la hora límite de su sede, su vehículo, su licencia y su unidad.</summary>
public sealed record DetalleDelInicioDelConductor(
    TimeOnly HoraLimite,
    string? Vehiculo,
    DateOnly LicenciaVencimiento,
    int? NumeroEstimado,
    string? VehiculoDeLaSalida,
    DateTime? FechaHoraAutorizacion,
    int? PasajerosAlSalir,
    bool AveriaPorResolver);

public sealed record NombrePorDni(string NumeroDocumento, string? Nombre);
