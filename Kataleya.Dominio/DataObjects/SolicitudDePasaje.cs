using Kataleya.Dominio.Enums;
using Kataleya.Dominio.ValueObjects;

namespace Kataleya.Dominio.DataObjects;

public sealed record SolicitudDePasaje(
    long? UnidadDeSalidaId,
    int NumeroAsiento,
    string NombrePasajero,
    TipoDocumento TipoDocumento,
    string NumeroDocumento,
    string? Celular,
    string Origen,
    string Destino,
    bool EsMenor,
    string? NombrePadreMadre,
    string? MotivoMenor,
    IReadOnlyList<PagoSolicitado>? Pagos,
    NumeroDeBoleto? Talonario = null,
    DateTime? FechaHoraEmisionTalonario = null,
    DateTime? FechaHoraSalida = null,
    bool EscritoSinConexion = false,
    // Monto total cobrado por el pasaje. Sin valor, se usa la tarifa vigente.
    decimal? ImporteAcordado = null);
