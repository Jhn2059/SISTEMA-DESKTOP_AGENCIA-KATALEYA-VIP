using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;

namespace Kataleya.Dominio.Entities;

public sealed class PagoDeCochera
{
    public PagoDeCochera(
        int vehiculoId,
        DateOnly mes,
        decimal importe,
        DateTime fechaHora,
        MedioPago medio,
        int usuarioId)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(vehiculoId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(usuarioId);

        if (importe <= 0 || decimal.Round(importe, 2) != importe)
        {
            throw new ArgumentException("El importe debe ser mayor que cero, con dos decimales.", nameof(importe));
        }

        if (medio is not (MedioPago.Efectivo or MedioPago.Yape or MedioPago.Plin or MedioPago.Tarjeta))
        {
            throw new ArgumentException("Elija un medio de pago válido.", nameof(medio));
        }

        VehiculoId = vehiculoId;
        Mes = new DateOnly(mes.Year, mes.Month, 1);
        Importe = importe;
        FechaHora = fechaHora;
        Medio = medio;
        UsuarioId = usuarioId;
    }

    internal PagoDeCochera(PagoDeCocheraGuardado guardado)
    {
        ArgumentNullException.ThrowIfNull(guardado);

        Id = guardado.Id;
        VehiculoId = guardado.VehiculoId;
        Mes = guardado.Mes;
        Importe = guardado.Importe;
        FechaHora = guardado.FechaHora;
        Medio = guardado.Medio;
        UsuarioId = guardado.UsuarioId;
    }

    public long Id { get; private set; }

    public int VehiculoId { get; private set; }

    public DateOnly Mes { get; private set; }

    public decimal Importe { get; private set; }

    public DateTime FechaHora { get; private set; }

    public MedioPago Medio { get; private set; }

    public int UsuarioId { get; private set; }

    public static DateOnly MesDe(DateOnly fecha) => new(fecha.Year, fecha.Month, 1);

    public void AsignarId(long id)
    {
        if (Id != 0)
        {
            throw new InvalidOperationException("El pago de cochera ya tiene identificador.");
        }

        Id = id;
    }

    public static PagoDeCochera Reconstruir(PagoDeCocheraGuardado guardado) => new(guardado);
}
