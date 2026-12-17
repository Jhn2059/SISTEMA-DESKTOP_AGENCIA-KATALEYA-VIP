using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;

namespace Kataleya.Dominio.Interfaces;

public interface IRepositorioUnidadesSalida
{
    Task<IReadOnlyList<UnidadDeSalidaDisponible>> ListarPorSalidaAsync(
        Sentido sentido,
        DateTime fechaHoraSalida);

    Task<UnidadDeSalida?> BuscarAsync(long id);

    Task<IReadOnlyList<UnidadDeSalida>> ListarPorGrupoAsync(long grupoId);

    Task<int> SiguienteNumeroAsync(Sentido sentido, DateTime fechaHoraSalida);

    Task<long> RegistrarAsync(UnidadDeSalida unidad);

    Task ActualizarAsync(UnidadDeSalida unidad);

    Task EliminarAsync(long id);
    /// <summary>Borra la unidad solo si ningún pasaje la usa (ni anulado); dice si la borró.</summary>
    Task<bool> EliminarSinPasajesAsync(long id);
    
    Task<int> ContarAsientosOcupadosAsync(long unidadDeSalidaId);
    
}
