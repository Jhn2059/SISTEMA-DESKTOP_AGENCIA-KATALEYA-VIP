using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;

namespace Kataleya.Dominio.Entities;

public sealed class Sancion
{
    public Sancion(
        int conductorId,
        TipoDeSancion tipo,
        string motivo,
        DateOnly fecha,
        decimal? importe,
        short? dias,
        bool multaPagada,
        long? turnoId,
        int usuarioId)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(conductorId);

        var texto = motivo?.Trim() ?? string.Empty;
        if (texto.Length == 0)
        {
            throw new ArgumentException("Escriba el motivo de la sanción.", nameof(motivo));
        }

        if (tipo == TipoDeSancion.Multa && (importe is null || importe <= 0))
        {
            throw new ArgumentException("La multa necesita un importe mayor que cero.", nameof(importe));
        }

        if (tipo == TipoDeSancion.Suspension && (dias is null || dias <= 0))
        {
            throw new ArgumentException("La suspensión necesita los días.", nameof(dias));
        }

        ConductorId = conductorId;
        Tipo = tipo;
        Motivo = texto;
        Fecha = fecha;
        Importe = importe;
        Dias = dias;
        MultaPagada = multaPagada;
        TurnoId = turnoId;
        UsuarioId = usuarioId;
    }

    internal Sancion(SancionGuardada guardado)
    {
        ArgumentNullException.ThrowIfNull(guardado);

        Id = guardado.Id;
        ConductorId = guardado.ConductorId;
        Tipo = guardado.Tipo;
        Motivo = guardado.Motivo;
        Fecha = guardado.Fecha;
        Importe = guardado.Importe;
        Dias = guardado.Dias;
        MultaPagada = guardado.MultaPagada;
        TurnoId = guardado.TurnoId;
        UsuarioId = guardado.UsuarioId;
    }

    public long Id { get; private set; }

    public int ConductorId { get; private set; }

    public TipoDeSancion Tipo { get; private set; }

    public string Motivo { get; private set; }

    public DateOnly Fecha { get; private set; }

    public decimal? Importe { get; private set; }

    public short? Dias { get; private set; }

    public bool MultaPagada { get; private set; }

    public long? TurnoId { get; private set; }

    public int UsuarioId { get; private set; }

    public void AsignarId(long id)
    {
        if (Id != 0)
        {
            throw new InvalidOperationException("La sanción ya tiene identificador.");
        }

        Id = id;
    }

    public void MarcarMultaPagada() => MultaPagada = true;

    public static Sancion Reconstruir(SancionGuardada guardado) => new(guardado);
}
