using Kataleya.Dominio.Entities;

namespace Kataleya.Dominio.Interfaces;

public interface IRepositorioBitacora
{
    Task AgregarAsync(RegistroDeBitacora registro);

    Task<bool> ExisteClaveAsync(Guid clave);

    /// <summary>Lista una página de 50 registros (OP-2).</summary>
    Task<IReadOnlyList<RegistroDeBitacora>> ListarAsync(
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo,
        int? usuarioId,
        int pagina = 1,
        long? pasajeId = null);

    Task<IReadOnlyList<RegistroDeBitacora>> ListarHistoriaDeAsync(IReadOnlyCollection<long> pasajeIds);

    Task EliminarHistoriaDeAsync(IReadOnlyCollection<long> pasajeIds);

    Task<IReadOnlyList<RegistroDeBitacora>> BuscarBloqueosAsync(
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo);
}
