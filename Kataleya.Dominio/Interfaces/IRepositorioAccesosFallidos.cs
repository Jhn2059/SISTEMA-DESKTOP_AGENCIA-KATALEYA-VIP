using Kataleya.Dominio.Entities;

namespace Kataleya.Dominio.Interfaces;

public interface IRepositorioAccesosFallidos
{
    Task AgregarAsync(AccesoFallido acceso, CancellationToken cancelacion = default);

    Task<bool> ExisteFrenadoRecienteAsync(
        string direccionIp,
        DateTime desdeUtc,
        CancellationToken cancelacion = default);

    Task<IReadOnlyList<AccesoFallido>> ListarAsync(
        DateTime desdeUtc,
        DateTime hastaUtc,
        CancellationToken cancelacion = default);

    Task<IReadOnlyList<DireccionSospechosa>> BuscarDireccionesSospechosasAsync(
        DateTime desdeUtc,
        DateTime hastaUtc,
        int limitePorHora,
        CancellationToken cancelacion = default);
}

public sealed record DireccionSospechosa(
    string DireccionIp,
    DateTime HoraUtc,
    int Cantidad);
