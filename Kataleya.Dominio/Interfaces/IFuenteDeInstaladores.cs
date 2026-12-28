namespace Kataleya.Dominio.Interfaces;

public interface IFuenteDeInstaladores
{
    Task<InstaladorDisponible?> ObtenerUltimaAsync(
        string plataforma,
        CancellationToken cancelacion = default);

    Task<Stream> DescargarInstaladorAsync(
        string plataforma,
        CancellationToken cancelacion = default);
}

public sealed record InstaladorDisponible(
    string Numero,
    string Plataforma,
    string HuellaSha256);
