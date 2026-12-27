using Kataleya.Dominio.Enums;

namespace Kataleya.Dominio.DataObjects;

public sealed record ResumenPorAmbitoDelMes(
    AmbitoDelMovimiento Ambito,
    decimal Ingresos,
    decimal Egresos)
{
    public decimal Neto => Ingresos - Egresos;
}

public sealed record ResumenPorMedioDelMes(
    MedioPago Medio,
    decimal Ingresos,
    decimal Egresos);

public sealed record ComisionPorVehiculoDelMes(
    int VehiculoId,
    string Placa,
    decimal Comision);

public sealed record DineroDelMes(
    DateOnly Mes,
    IReadOnlyList<ResumenPorAmbitoDelMes> Ambitos,
    decimal CocheraCobrada,
    decimal CocheraPendiente,
    decimal Reingresos,
    decimal Multas,
    decimal Comisiones,
    IReadOnlyList<ComisionPorVehiculoDelMes> ComisionesPorVehiculo,
    IReadOnlyList<ResumenPorMedioDelMes> PorMedio);
