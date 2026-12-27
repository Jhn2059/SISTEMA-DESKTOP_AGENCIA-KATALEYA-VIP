using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;

namespace Kataleya.Aplicacion.Services;

/// <summary>CD-3: lo único que se le devuelve al conductor; nada de ventas, tarifas ni otros conductores.</summary>
internal static class MapeadorDelConductor
{
    public static SalidaDelConductor Salida(
        UnidadDeSalida unidad,
        PasajerosDeLaUnidad pasajeros,
        Conductor conductor,
        Vehiculo? vehiculo,
        Liquidacion? liquidacion = null) =>
        Salida(
            unidad,
            pasajeros.Sentido,
            pasajeros.Origen,
            pasajeros.Destino,
            conductor,
            vehiculo,
            pasajeros.Lista
                .Select(pasajero => new PasajeroDelConductor(
                    pasajero.PasajeId,
                    pasajero.Nombre,
                    pasajero.NumeroAsiento,
                    pasajero.Origen,
                    pasajero.Destino,
                    pasajeros.LugarDeRecojo,
                    pasajero.Saldo,
                    pasajero.Saldo > 0))
                .ToList(),
            liquidacion);

    public static SalidaDelConductor Salida(
        UnidadDeSalida unidad,
        Sentido? sentido,
        string origen,
        string destino,
        Conductor conductor,
        Vehiculo? vehiculo,
        IReadOnlyList<PasajeroDelConductor> pasajeros,
        Liquidacion? liquidacion) =>
        new(
            unidad.Id,
            unidad.Numero,
            sentido ?? Sentido.HuancayoIca,
            unidad.FechaHoraSalida,
            unidad.Estado,
            origen,
            destino,
            unidad.FechaHoraSalidaReal,
            unidad.FechaHoraLlegada,
            unidad.ConductorId,
            conductor.NombreCompleto,
            vehiculo?.Placa,
            pasajeros,
            liquidacion is null ? null : Liquidacion(liquidacion));

    public static LiquidacionDelConductor Liquidacion(Liquidacion liquidacion) =>
        new(
            liquidacion.Id,
            liquidacion.UnidadSalidaId,
            liquidacion.ConductorId,
            liquidacion.FechaHora,
            liquidacion.CobradoEfectivo,
            liquidacion.CobradoYape,
            liquidacion.CobradoPlin,
            liquidacion.CantidadPasajeros,
            liquidacion.ComisionPorPasajero,
            liquidacion.Comision,
            liquidacion.EntregadoEfectivo,
            liquidacion.EntregadoYape,
            liquidacion.EntregadoPlin,
            liquidacion.TotalCobrado,
            liquidacion.TotalEntregado,
            liquidacion.Diferencia);

    public static TurnoDelConductor Turno(Turno turno) =>
        new(
            turno.Id,
            turno.ConductorId,
            turno.SedeId,
            turno.Fecha,
            turno.FechaHoraLlegada,
            turno.Lugar,
            turno.FueraDeHora,
            turno.Estado,
            turno.RutaFoto,
            turno.Latitud,
            turno.Longitud);
}
