using Kataleya.Dominio.DataObjects;

namespace Kataleya.Dominio.Entities;

public sealed class Liquidacion
{
    public Liquidacion(
        long unidadSalidaId,
        int conductorId,
        DateTime fechaHora,
        decimal cobradoEfectivo,
        decimal cobradoYape,
        decimal cobradoPlin,
        int cantidadPasajeros,
        decimal comisionPorPasajero,
        decimal entregadoEfectivo,
        decimal entregadoYape,
        decimal entregadoPlin,
        int usuarioId)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(unidadSalidaId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(conductorId);

        ValidarNoNegativo(cobradoEfectivo, nameof(cobradoEfectivo));
        ValidarNoNegativo(cobradoYape, nameof(cobradoYape));
        ValidarNoNegativo(cobradoPlin, nameof(cobradoPlin));
        ValidarNoNegativo(comisionPorPasajero, nameof(comisionPorPasajero));
        ValidarNoNegativo(entregadoEfectivo, nameof(entregadoEfectivo));
        ValidarNoNegativo(entregadoYape, nameof(entregadoYape));
        ValidarNoNegativo(entregadoPlin, nameof(entregadoPlin));

        if (cantidadPasajeros < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(cantidadPasajeros));
        }

        UnidadSalidaId = unidadSalidaId;
        ConductorId = conductorId;
        FechaHora = fechaHora;
        CobradoEfectivo = cobradoEfectivo;
        CobradoYape = cobradoYape;
        CobradoPlin = cobradoPlin;
        CantidadPasajeros = cantidadPasajeros;
        ComisionPorPasajero = comisionPorPasajero;
        EntregadoEfectivo = entregadoEfectivo;
        EntregadoYape = entregadoYape;
        EntregadoPlin = entregadoPlin;
        UsuarioId = usuarioId;
    }

    internal Liquidacion(LiquidacionGuardada guardado)
    {
        ArgumentNullException.ThrowIfNull(guardado);

        Id = guardado.Id;
        UnidadSalidaId = guardado.UnidadSalidaId;
        ConductorId = guardado.ConductorId;
        FechaHora = guardado.FechaHora;
        CobradoEfectivo = guardado.CobradoEfectivo;
        CobradoYape = guardado.CobradoYape;
        CobradoPlin = guardado.CobradoPlin;
        CantidadPasajeros = guardado.CantidadPasajeros;
        ComisionPorPasajero = guardado.ComisionPorPasajero;
        EntregadoEfectivo = guardado.EntregadoEfectivo;
        EntregadoYape = guardado.EntregadoYape;
        EntregadoPlin = guardado.EntregadoPlin;
        UsuarioId = guardado.UsuarioId;
    }

    public long Id { get; private set; }

    public long UnidadSalidaId { get; private set; }

    public int ConductorId { get; private set; }

    public DateTime FechaHora { get; private set; }

    public decimal CobradoEfectivo { get; private set; }

    public decimal CobradoYape { get; private set; }

    public decimal CobradoPlin { get; private set; }

    public int CantidadPasajeros { get; private set; }

    public decimal ComisionPorPasajero { get; private set; }

    public decimal EntregadoEfectivo { get; private set; }

    public decimal EntregadoYape { get; private set; }

    public decimal EntregadoPlin { get; private set; }

    public int UsuarioId { get; private set; }

    public decimal TotalCobrado => CobradoEfectivo + CobradoYape + CobradoPlin;

    public decimal Comision => CantidadPasajeros * ComisionPorPasajero;

    public decimal TotalEntregado => EntregadoEfectivo + EntregadoYape + EntregadoPlin;

    /// <summary>Lo que la agencia cobró menos la comisión; negativo si el conductor debe a la agencia.</summary>
    public decimal Diferencia => TotalCobrado - Comision;

    public void AsignarId(long id)
    {
        if (Id != 0)
        {
            throw new InvalidOperationException("La liquidación ya tiene identificador.");
        }

        Id = id;
    }

    public static Liquidacion Reconstruir(LiquidacionGuardada guardado) => new(guardado);

    private static void ValidarNoNegativo(decimal valor, string campo)
    {
        if (valor < 0 || decimal.Round(valor, 2) != valor)
        {
            throw new ArgumentException("El monto debe ser mayor o igual que cero, con dos decimales.", campo);
        }
    }
}
