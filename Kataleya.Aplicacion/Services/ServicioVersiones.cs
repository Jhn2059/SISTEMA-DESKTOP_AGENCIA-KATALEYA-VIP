using Kataleya.Contratos.Versiones;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

public sealed class ServicioVersiones
{
    private readonly IFuenteDeInstaladores _fuente;

    public ServicioVersiones(IFuenteDeInstaladores fuente) =>
        _fuente = fuente ?? throw new ArgumentNullException(nameof(fuente));

    public async Task<VersionDisponible?> ObtenerUltimaAsync(
        Plataforma plataforma,
        CancellationToken cancelacion = default)
    {
        var clave = plataforma == Plataforma.Android ? "android" : "windows";
        var disponible = await _fuente.ObtenerUltimaAsync(clave, cancelacion);
        return disponible is null
            ? null
            : new VersionDisponible(disponible.Numero, plataforma, disponible.HuellaSha256);
    }

    public Task<byte[]> DescargarInstaladorAsync(
        Plataforma plataforma,
        CancellationToken cancelacion = default)
    {
        var clave = plataforma == Plataforma.Android ? "android" : "windows";
        return _fuente.DescargarInstaladorAsync(clave, cancelacion);
    }
}
