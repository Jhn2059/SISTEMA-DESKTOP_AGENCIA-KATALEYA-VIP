using Kataleya.Dominio.DataObjects;

namespace Kataleya.Dominio.Interfaces;

public interface ISelloDeDiferidos
{
    Task<SolicitudDePasaje> AbrirAsync(byte[] contenido, CancellationToken cancelacion = default);
}
