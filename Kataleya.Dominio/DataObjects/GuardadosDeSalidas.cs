using Kataleya.Dominio.Enums;

namespace Kataleya.Dominio.DataObjects;

public sealed record VehiculoGuardado(
    int Id,
    string Placa,
    short TipoVehiculoId,
    TitularDelVehiculo Titular,
    EstadoVehiculo Estado);

public sealed record ConductorGuardado(
    int Id,
    string NombreCompleto,
    TipoDocumento TipoDocumento,
    string NumeroDocumento,
    string Telefono,
    TipoDeConductor Tipo,
    EstadoConductor Estado,
    string LicenciaNumero,
    string LicenciaCategoria,
    DateOnly LicenciaVencimiento,
    DateOnly? ContratoHasta,
    DateOnly? FinSuspension,
    int? VehiculoId,
    int? UsuarioId);

public sealed record TurnoGuardado(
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

public sealed record AveriaGuardada(
    long Id,
    long UnidadSalidaId,
    DateTime FechaHora,
    string Descripcion,
    DestinoDeLosPasajeros? Destino,
    int? ConductorAveriadoId,
    int? VehiculoAveriadoId,
    int UsuarioId);

public sealed record LiquidacionGuardada(
    long Id,
    long UnidadSalidaId,
    int ConductorId,
    DateTime FechaHora,
    decimal CobradoEfectivo,
    decimal CobradoYape,
    decimal CobradoPlin,
    int CantidadPasajeros,
    decimal ComisionPorPasajero,
    decimal EntregadoEfectivo,
    decimal EntregadoYape,
    decimal EntregadoPlin,
    int UsuarioId);

public sealed record MovimientoDeDineroGuardado(
    long Id,
    AmbitoDelMovimiento Ambito,
    TipoDeMovimientoDeDinero Tipo,
    string Concepto,
    decimal Importe,
    DateOnly Fecha,
    MedioPago Medio,
    OrigenDelMovimiento Origen,
    int? ConductorId,
    int? VehiculoId,
    int UsuarioId);

public sealed record PagoDeCocheraGuardado(
    long Id,
    int VehiculoId,
    DateOnly Mes,
    decimal Importe,
    DateTime FechaHora,
    MedioPago Medio,
    int UsuarioId);

public sealed record SancionGuardada(
    long Id,
    int ConductorId,
    TipoDeSancion Tipo,
    string Motivo,
    DateOnly Fecha,
    decimal? Importe,
    short? Dias,
    bool MultaPagada,
    long? TurnoId,
    int UsuarioId);

public sealed record AvisoGuardado(
    long Id,
    TipoDeAviso Tipo,
    DateTime FechaHora,
    string Texto,
    long? UnidadSalidaId,
    int? ConductorId);
