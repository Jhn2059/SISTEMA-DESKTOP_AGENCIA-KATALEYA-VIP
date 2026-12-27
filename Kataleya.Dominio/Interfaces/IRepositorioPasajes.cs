using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;

namespace Kataleya.Dominio.Interfaces;

public interface IRepositorioPasajes
{
    Task<long> RegistrarAsync(Pasaje pasaje);

    Task<Pasaje?> BuscarAsync(long id);

    Task<Pasaje?> BuscarPorAsientoAsync(long unidadDeSalidaId, int numeroAsiento);

    Task<IReadOnlyList<Pasaje>> ListarAsync(FiltroDePasajes filtro);

    Task<IReadOnlyList<Pasaje>> ListarPorGrupoAsync(long grupoId);

    /// <summary>Pasajes no anulados de una unidad, por asiento e id.</summary>
    Task<IReadOnlyList<Pasaje>> ListarPorUnidadAsync(long unidadId);

    /// <summary>Nombre de un pasajero que ya viajó con ese documento (para no consultar el DNI afuera).</summary>
    Task<string?> BuscarNombrePorDocumentoAsync(TipoDocumento tipo, string numeroDocumento);

    Task ActualizarEstadoAsync(long id, EstadoPasaje estado);

    Task ActualizarAsync(Pasaje pasaje);

    Task<int> ContarPasajesDelHorarioAsync(TimeOnly hora);

    Task<bool> AsientoEstaOcupadoAsync(
        long unidadDeSalidaId,
        int numeroAsiento,
        long? excluirPasajeId = null);

    Task<IReadOnlyList<PasajeDeCuadre>> ListarAnuladosEnPeriodoAsync(
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo,
        int? emisorId);

    Task<IReadOnlyList<PasajeDeCuadre>> ListarPendientesDeSaldoAsync(int? emisorId);

    Task<IReadOnlyList<Pasaje>> ListarDelAnioAsync(
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo);

    Task<int> EliminarDelAnioAsync(
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo);

    Task<DateTime?> ObtenerPrimeraSalidaAntesDeAsync(DateTime hastaUtcExclusivo);
}
