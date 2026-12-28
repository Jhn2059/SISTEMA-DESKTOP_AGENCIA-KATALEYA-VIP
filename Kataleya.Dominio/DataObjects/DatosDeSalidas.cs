using Kataleya.Dominio.Enums;

namespace Kataleya.Dominio.DataObjects;

/// <summary>Reporte que envía el celular del conductor (turno, salida o llegada).</summary>
public sealed record ReporteDelConductor(
    TipoDeReporte Tipo,
    byte[]? Foto,
    decimal? Latitud,
    decimal? Longitud,
    DateTime FechaHoraMarcada,
    long? UnidadSalidaId = null,
    string? ExtensionDeFoto = null);

public sealed record AsignacionDeConductor(
    int ConductorId,
    int? VehiculoId);

public sealed record SolicitudDeAveria(
    long UnidadSalidaId,
    string Descripcion);

public sealed record AsignacionDeApoyo(
    int ConductorId,
    int VehiculoId);

public sealed record SolicitudDeLiquidacion(
    IReadOnlyList<PagoSolicitado>? Pagos);

public sealed record PasajeroDeSalida(
    long PasajeId,
    string Nombre,
    int? NumeroAsiento,
    string? Documento,
    string? Celular,
    string Origen,
    string Destino,
    decimal Importe,
    decimal Pagado,
    decimal Saldo,
    EstadoPasaje Estado,
    bool EsResponsable = false);

public sealed record SalidaDelDia(
    long Id,
    int Numero,
    long? GrupoId,
    Sentido? Sentido,
    DateTime FechaHoraSalida,
    EstadoUnidadDeSalida Estado,
    short TipoVehiculoId,
    string TipoVehiculo,
    int CantidadAsientos,
    int Pasajeros,
    int? ConductorId,
    string? Conductor,
    string? ConductorVehiculo,
    int? VehiculoId,
    string? VehiculoPlaca,
    string? Propuesta,
    int? PropuestaConductorId,
    int? PropuestaVehiculoId,
    string? PropuestaVehiculo,
    string? AutorizadaPor,
    DateTime? FechaHoraAutorizacion,
    DateTime? FechaHoraSalidaReal,
    DateTime? FechaHoraLlegada,
    string? RutaFotoSalida,
    string? RutaFotoLlegada,
    int? PasajerosAlSalir,
    long? AveriaId,
    DestinoDeLosPasajeros? DestinoDeLaAveria,
    IReadOnlyList<PasajeroDeSalida> PasajerosLista);

public sealed record RevisionDeAutorizacion(
    long UnidadId,
    int Numero,
    int Pasajeros,
    int MinimoDePasajeros,
    bool TieneConductor,
    IReadOnlyList<string> Advertencias);

public sealed record FotosDeLaUnidad(
    long UnidadId,
    string? EnlaceSalida,
    string? EnlaceLlegada);

public sealed record TurnoListado(
    long Id,
    int ConductorId,
    string Conductor,
    string? VehiculoPlaca,
    short SedeId,
    string Sede,
    DateOnly Fecha,
    short? Lugar,
    DateTime? FechaHoraLlegada,
    bool FueraDeHora,
    EstadoTurno Estado,
    string? RutaFoto);

/// <summary>Enlace de la foto del turno, que vence, y la ubicación en que se marcó.</summary>
public sealed record FotoDelTurno(long TurnoId, string? Enlace, decimal? Latitud, decimal? Longitud);

public sealed record UnidadPorLiquidar(
    long UnidadId,
    int Numero,
    Sentido? Sentido,
    DateTime FechaHoraSalida,
    DateTime? FechaHoraSalidaReal,
    int ConductorId,
    string Conductor,
    string? VehiculoPlaca,
    int PasajerosAlSalir);

public sealed record CobradoDeLaUnidad(
    decimal Efectivo,
    decimal Yape,
    decimal Plin,
    int CantidadPasajeros);

public sealed record PreparacionDeLiquidacion(
    long UnidadId,
    int Numero,
    int ConductorId,
    string Conductor,
    DateTime FechaHoraSalida,
    DateTime? FechaHoraSalidaReal,
    int CantidadPasajeros,
    decimal CobradoEfectivo,
    decimal CobradoYape,
    decimal CobradoPlin,
    decimal ComisionPorPasajero,
    decimal Comision,
    decimal Diferencia,
    IReadOnlyList<PasajeroDeSalida> Pasajeros);

public sealed record PropuestaDeSancion(
    int ConductorId,
    string Conductor,
    int Ausencias,
    TipoDeSancion? Tipo,
    string Motivo,
    decimal? Importe,
    short? Dias);

public sealed record SolicitudDeMovimiento(
    AmbitoDelMovimiento Ambito,
    TipoDeMovimientoDeDinero Tipo,
    string Concepto,
    decimal Importe,
    DateOnly Fecha,
    MedioPago Medio,
    int? ConductorId = null,
    int? VehiculoId = null);

public sealed record SolicitudDePagoDeCochera(
    int VehiculoId,
    DateOnly Mes,
    decimal Importe,
    MedioPago Medio);

public sealed record SolicitudDeSancion(
    int ConductorId,
    TipoDeSancion Tipo,
    string Motivo,
    decimal? Importe,
    short? Dias,
    long? TurnoId = null,
    IReadOnlyList<PagoSolicitado>? Pagos = null);

public sealed record SolicitudDeConductor(
    string NombreCompleto,
    TipoDocumento TipoDocumento,
    string NumeroDocumento,
    string Telefono,
    TipoDeConductor Tipo,
    string LicenciaNumero,
    string LicenciaCategoria,
    DateOnly LicenciaVencimiento,
    DateOnly? ContratoHasta,
    int? VehiculoId);

public sealed record SolicitudDeVehiculo(
    string Placa,
    short TipoVehiculoId,
    TitularDelVehiculo Titular);

public sealed record ConductorDelPadron(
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
    string? VehiculoPlaca,
    int? UsuarioId,
    bool LicenciaPorVencer,
    bool Suspendido);

public sealed record VehiculoDelPadron(
    int Id,
    string Placa,
    short TipoVehiculoId,
    TitularDelVehiculo Titular,
    EstadoVehiculo Estado);

public sealed record PagoDeCocheraDelMes(
    long Id,
    int VehiculoId,
    DateOnly Mes,
    decimal Importe,
    DateTime FechaHora,
    MedioPago Medio,
    int UsuarioId);

public sealed record EstadoCocheraDelVehiculo(
    int VehiculoId,
    string Placa,
    TitularDelVehiculo Titular,
    int? ConductorId,
    string? Conductor,
    bool ConductorRetirado,
    decimal? Importe,
    PagoDeCocheraDelMes? Pago,
    SituacionDeLaCochera Situacion);

public enum SituacionDeLaCochera
{
    Pagado,
    Pendiente,
    NoPaga
}

public sealed record EstadoDeLaCocheraDelMes(
    DateOnly Mes,
    decimal Mensualidad,
    IReadOnlyList<EstadoCocheraDelVehiculo> Vehiculos)
{
    public decimal TotalCobrado => Vehiculos.Sum(v => v.Pago?.Importe ?? 0);

    public decimal TotalPendiente => Vehiculos
        .Where(v => v.Situacion == SituacionDeLaCochera.Pendiente)
        .Sum(v => v.Importe ?? 0);
}

public sealed record MovimientoDelDinero(
    long Id,
    AmbitoDelMovimiento Ambito,
    TipoDeMovimientoDeDinero Tipo,
    string Concepto,
    decimal Importe,
    DateOnly Fecha,
    MedioPago Medio,
    OrigenDelMovimiento Origen,
    int? ConductorId,
    int? VehiculoId);

public sealed record SancionDelConductor(
    long Id,
    int ConductorId,
    TipoDeSancion Tipo,
    string Motivo,
    DateOnly Fecha,
    decimal? Importe,
    short? Dias,
    bool MultaPagada,
    long? TurnoId);

public sealed record AveriaRegistrada(
    long Id,
    long UnidadSalidaId,
    DateTime FechaHora,
    string Descripcion,
    DestinoDeLosPasajeros? Destino,
    int? ConductorAveriadoId,
    int? VehiculoAveriadoId,
    bool EstaResuelta);

public sealed record HorarioDelDia(TimeOnly Hora, int AsientosLibres, bool YaSalio);

public sealed record SolicitudDeDestino(string Nombre, short? Orden = null);

public sealed record SolicitudDeDispositivo(string Token);
