using Kataleya.Dominio.Enums;

namespace Kataleya.Dominio.DataObjects;

public sealed record FiltroDeMovimientos(
    DateOnly Desde,
    DateOnly Hasta,
    AmbitoDelMovimiento? Ambito = null,
    TipoDeMovimientoDeDinero? Tipo = null,
    int Pagina = 1);
