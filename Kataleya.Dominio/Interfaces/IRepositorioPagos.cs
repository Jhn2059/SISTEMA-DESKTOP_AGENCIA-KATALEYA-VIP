using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;

namespace Kataleya.Dominio.Interfaces;

public interface IRepositorioPagos
{
    Task<long> RegistrarAsync(Pago pago);

    Task<IReadOnlyList<Pago>> ListarPorPasajeAsync(long pasajeId);

    Task<IReadOnlyList<Pago>> ListarPorGrupoAsync(long grupoId);

    /// <summary>Lo pagado por cada pasaje (menos lo devuelto), en una sola consulta.</summary>
    Task<IReadOnlyDictionary<long, decimal>> SumarPorPasajeAsync(IReadOnlyCollection<long> pasajeIds);

    /// <summary>OP-3: los totales del cuadre de cada emisor, sumados por PostgreSQL en una consulta.</summary>
    Task<IReadOnlyList<TotalesPorEmisor>> SumarCuadreAsync(
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo,
        int? emisorId);

    Task<IReadOnlyList<MovimientoDeCuadre>> ListarMovimientosDeCuadreAsync(
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo,
        int? emisorId);
}
