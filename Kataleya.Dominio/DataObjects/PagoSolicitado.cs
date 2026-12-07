using Kataleya.Dominio.Enums;

namespace Kataleya.Dominio.DataObjects;

public sealed record PagoSolicitado(MedioPago Medio, decimal Importe);
