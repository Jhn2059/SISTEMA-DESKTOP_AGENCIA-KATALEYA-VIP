using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;

namespace Kataleya.Dominio.Entities;

public sealed class MovimientoDeDinero
{
    public const int LongitudMaximaConcepto = 120;
    public const decimal ImporteMaximo = 99999999.99m;

    public MovimientoDeDinero(
        AmbitoDelMovimiento ambito,
        TipoDeMovimientoDeDinero tipo,
        string concepto,
        decimal importe,
        DateOnly fecha,
        MedioPago medio,
        OrigenDelMovimiento origen,
        int? conductorId,
        int? vehiculoId,
        int usuarioId)
    {
        var texto = concepto?.Trim() ?? string.Empty;

        if (texto.Length == 0)
        {
            throw new ArgumentException("Escriba el concepto del movimiento.", nameof(concepto));
        }

        if (texto.Length > LongitudMaximaConcepto)
        {
            throw new ArgumentException(
                $"El concepto no puede superar los {LongitudMaximaConcepto} caracteres.",
                nameof(concepto));
        }

        if (importe <= 0 || importe > ImporteMaximo || decimal.Round(importe, 2) != importe)
        {
            throw new ArgumentException("El importe debe ser mayor que cero, con dos decimales.", nameof(importe));
        }

        if (medio is not (MedioPago.Efectivo or MedioPago.Yape or MedioPago.Plin or MedioPago.Tarjeta))
        {
            throw new ArgumentException("Elija un medio de pago válido.", nameof(medio));
        }

        if (ambito == AmbitoDelMovimiento.Conductor && conductorId is null)
        {
            throw new ArgumentException("El movimiento de un conductor necesita el conductor.", nameof(conductorId));
        }

        if (ambito == AmbitoDelMovimiento.VehiculoDeLaEmpresa && vehiculoId is null)
        {
            throw new ArgumentException(
                "El movimiento de un vehículo de la empresa necesita el vehículo.",
                nameof(vehiculoId));
        }

        Ambito = ambito;
        Tipo = tipo;
        Concepto = texto;
        Importe = importe;
        Fecha = fecha;
        Medio = medio;
        Origen = origen;
        ConductorId = conductorId;
        VehiculoId = vehiculoId;
        UsuarioId = usuarioId;
    }

    internal MovimientoDeDinero(MovimientoDeDineroGuardado guardado)
    {
        ArgumentNullException.ThrowIfNull(guardado);

        Id = guardado.Id;
        Ambito = guardado.Ambito;
        Tipo = guardado.Tipo;
        Concepto = guardado.Concepto;
        Importe = guardado.Importe;
        Fecha = guardado.Fecha;
        Medio = guardado.Medio;
        Origen = guardado.Origen;
        ConductorId = guardado.ConductorId;
        VehiculoId = guardado.VehiculoId;
        UsuarioId = guardado.UsuarioId;
    }

    public long Id { get; private set; }

    public AmbitoDelMovimiento Ambito { get; private set; }

    public TipoDeMovimientoDeDinero Tipo { get; private set; }

    public string Concepto { get; private set; }

    public decimal Importe { get; private set; }

    public DateOnly Fecha { get; private set; }

    public MedioPago Medio { get; private set; }

    public OrigenDelMovimiento Origen { get; private set; }

    public int? ConductorId { get; private set; }

    public int? VehiculoId { get; private set; }

    public int UsuarioId { get; private set; }

    public bool EsAutomatico => Origen == OrigenDelMovimiento.Automatico;

    public void AsignarId(long id)
    {
        if (Id != 0)
        {
            throw new InvalidOperationException("El movimiento ya tiene identificador.");
        }

        Id = id;
    }

    public static MovimientoDeDinero Reconstruir(MovimientoDeDineroGuardado guardado) => new(guardado);
}
