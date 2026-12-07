using Kataleya.Dominio.DataObjects;

namespace Kataleya.Dominio.Entities;

public sealed class RegistroDeBitacora
{
    public RegistroDeBitacora(
        MovimientoDeBitacora movimiento,
        Usuario usuario,
        Guid? claveDeOperacion)
    {
        ArgumentNullException.ThrowIfNull(movimiento);
        ArgumentNullException.ThrowIfNull(usuario);
        ArgumentException.ThrowIfNullOrWhiteSpace(movimiento.Operacion);

        Operacion = movimiento.Operacion;
        Usuario = usuario;
        ValorAnterior = movimiento.ValorAnterior;
        ValorNuevo = movimiento.ValorNuevo;
        ClaveDeOperacion = claveDeOperacion;
        PasajeId = movimiento.IdPasaje;
        CuentaAfectadaId = movimiento.IdCuentaAfectada;
    }

    private RegistroDeBitacora()
    {
    }

    public static RegistroDeBitacora Reconstruir(RegistroDeBitacoraGuardado guardado)
    {
        ArgumentNullException.ThrowIfNull(guardado);

        return new RegistroDeBitacora
        {
            Id = guardado.Id,
            FechaHora = guardado.FechaHora,
            Operacion = guardado.Operacion,
            Usuario = guardado.Usuario,
            ValorAnterior = guardado.ValorAnterior,
            ValorNuevo = guardado.ValorNuevo,
            ClaveDeOperacion = guardado.ClaveDeOperacion,
            PasajeId = guardado.PasajeId,
            CuentaAfectadaId = guardado.CuentaAfectadaId,
            CuentaAfectada = guardado.CuentaAfectada
        };
    }

    public long Id { get; private set; }

    public DateTime FechaHora { get; private set; }

    public string Operacion { get; private set; } = string.Empty;

    public Usuario Usuario { get; private set; } = null!;

    public string? ValorAnterior { get; private set; }

    public string? ValorNuevo { get; private set; }

    public Guid? ClaveDeOperacion { get; private set; }

    public long? PasajeId { get; private set; }

    public int? CuentaAfectadaId { get; private set; }

    public string? CuentaAfectada { get; private set; }
}
