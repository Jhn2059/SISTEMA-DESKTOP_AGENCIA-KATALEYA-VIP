using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;

namespace Kataleya.Dominio.Entities;

public sealed class Aviso
{
    public Aviso(
        TipoDeAviso tipo,
        DateTime fechaHora,
        string texto,
        long? unidadSalidaId,
        int? conductorId)
    {
        var contenido = texto?.Trim() ?? string.Empty;
        if (contenido.Length == 0)
        {
            throw new ArgumentException("Escriba el texto del aviso.", nameof(texto));
        }

        Tipo = tipo;
        FechaHora = fechaHora;
        Texto = contenido;
        UnidadSalidaId = unidadSalidaId;
        ConductorId = conductorId;
    }

    internal Aviso(AvisoGuardado guardado)
    {
        ArgumentNullException.ThrowIfNull(guardado);

        Id = guardado.Id;
        Tipo = guardado.Tipo;
        FechaHora = guardado.FechaHora;
        Texto = guardado.Texto;
        UnidadSalidaId = guardado.UnidadSalidaId;
        ConductorId = guardado.ConductorId;
    }

    public long Id { get; private set; }

    public TipoDeAviso Tipo { get; private set; }

    public DateTime FechaHora { get; private set; }

    public string Texto { get; private set; }

    public long? UnidadSalidaId { get; private set; }

    public int? ConductorId { get; private set; }

    public void AsignarId(long id)
    {
        if (Id != 0)
        {
            throw new InvalidOperationException("El aviso ya tiene identificador.");
        }

        Id = id;
    }

    public static Aviso Reconstruir(AvisoGuardado guardado) => new(guardado);
}
