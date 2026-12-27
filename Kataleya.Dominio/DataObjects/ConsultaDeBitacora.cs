namespace Kataleya.Dominio.DataObjects;

public sealed record ConsultaDeBitacora(
    DateOnly Desde,
    DateOnly Hasta,
    int Pagina = 1);
