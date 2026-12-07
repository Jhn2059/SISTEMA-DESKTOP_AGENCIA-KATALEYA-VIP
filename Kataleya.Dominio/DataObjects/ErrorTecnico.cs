namespace Kataleya.Dominio.DataObjects;

public sealed record ErrorTecnico(
    string Codigo,
    DateTime FechaHora,
    string Operacion,
    string Detalle);
