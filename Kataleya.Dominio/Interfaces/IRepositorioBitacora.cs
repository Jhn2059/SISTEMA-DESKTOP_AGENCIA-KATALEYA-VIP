using Kataleya.Dominio.Entities;

namespace Kataleya.Dominio.Interfaces;

public interface IRepositorioBitacora
{
    Task AgregarAsync(RegistroDeBitacora registro);

    Task<bool> ExisteClaveAsync(Guid clave);

    Task<IReadOnlyList<RegistroDeBitacora>> ListarAsync(
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo,
        int? usuarioId);

    Task<IReadOnlyList<RegistroDeBitacora>> ListarHistoriaDeAsync(IReadOnlyCollection<long> pasajeIds);

    Task EliminarHistoriaDeAsync(IReadOnlyCollection<long> pasajeIds);

    Task<IReadOnlyList<RegistroDeBitacora>> BuscarBloqueosAsync(
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo);
}
