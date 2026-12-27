using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;

namespace Kataleya.Dominio.Entities;

public sealed class Averia
{
    public const int LongitudMaximaDescripcion = 500;

    public Averia(
        long unidadSalidaId,
        string descripcion,
        int? conductorAveriadoId,
        int? vehiculoAveriadoId,
        int usuarioId,
        DateTime fechaHora)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(unidadSalidaId);
        var texto = descripcion?.Trim() ?? string.Empty;

        if (texto.Length == 0)
        {
            throw new ArgumentException("Escriba la descripción de la avería.");
        }

        if (texto.Length > LongitudMaximaDescripcion)
        {
            throw new ArgumentException(
                $"La descripción no puede superar los {LongitudMaximaDescripcion} caracteres.");
        }

        UnidadSalidaId = unidadSalidaId;
        Descripcion = texto;
        ConductorAveriadoId = conductorAveriadoId;
        VehiculoAveriadoId = vehiculoAveriadoId;
        UsuarioId = usuarioId;
        FechaHora = fechaHora;
    }

    internal Averia(AveriaGuardada guardado)
    {
        ArgumentNullException.ThrowIfNull(guardado);

        Id = guardado.Id;
        UnidadSalidaId = guardado.UnidadSalidaId;
        FechaHora = guardado.FechaHora;
        Descripcion = guardado.Descripcion;
        Destino = guardado.Destino;
        ConductorAveriadoId = guardado.ConductorAveriadoId;
        VehiculoAveriadoId = guardado.VehiculoAveriadoId;
        UsuarioId = guardado.UsuarioId;
    }

    public long Id { get; private set; }

    public long UnidadSalidaId { get; private set; }

    public DateTime FechaHora { get; private set; }

    public string Descripcion { get; private set; }

    public DestinoDeLosPasajeros? Destino { get; private set; }

    public int? ConductorAveriadoId { get; private set; }

    public int? VehiculoAveriadoId { get; private set; }

    public int UsuarioId { get; private set; }

    public bool EstaResuelta => Destino is not null;

    public void AsignarId(long id)
    {
        if (Id != 0)
        {
            throw new InvalidOperationException("La avería ya tiene identificador.");
        }

        Id = id;
    }

    public void ResolverConApoyo()
    {
        if (Destino is not null)
        {
            throw new InvalidOperationException("La avería ya fue resuelta.");
        }

        Destino = DestinoDeLosPasajeros.Apoyo;
    }

    public void ResolverConCarrosAjenos()
    {
        if (Destino is not null)
        {
            throw new InvalidOperationException("La avería ya fue resuelta.");
        }

        Destino = DestinoDeLosPasajeros.CarrosAjenos;
    }

    public static Averia Reconstruir(AveriaGuardada guardado) => new(guardado);
}
