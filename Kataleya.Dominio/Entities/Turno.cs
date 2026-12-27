using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;

namespace Kataleya.Dominio.Entities;

public sealed class Turno
{
    public Turno(
        int conductorId,
        short sedeId,
        DateOnly fecha,
        DateTime fechaHoraLlegada,
        short lugar,
        bool fueraDeHora,
        string? rutaFoto,
        decimal? latitud,
        decimal? longitud)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(conductorId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sedeId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(lugar);

        ConductorId = conductorId;
        SedeId = sedeId;
        Fecha = fecha;
        FechaHoraLlegada = fechaHoraLlegada;
        Lugar = lugar;
        FueraDeHora = fueraDeHora;
        Estado = EstadoTurno.EnCola;
        RutaFoto = rutaFoto;
        Latitud = latitud;
        Longitud = longitud;
    }

    internal Turno(TurnoGuardado guardado)
    {
        ArgumentNullException.ThrowIfNull(guardado);

        Id = guardado.Id;
        ConductorId = guardado.ConductorId;
        SedeId = guardado.SedeId;
        Fecha = guardado.Fecha;
        FechaHoraLlegada = guardado.FechaHoraLlegada;
        Lugar = guardado.Lugar;
        FueraDeHora = guardado.FueraDeHora;
        Estado = guardado.Estado;
        RutaFoto = guardado.RutaFoto;
        Latitud = guardado.Latitud;
        Longitud = guardado.Longitud;
    }

    public long Id { get; private set; }

    public int ConductorId { get; private set; }

    public short SedeId { get; private set; }

    public DateOnly Fecha { get; private set; }

    public DateTime? FechaHoraLlegada { get; private set; }

    public short? Lugar { get; private set; }

    public bool FueraDeHora { get; private set; }

    public EstadoTurno Estado { get; private set; }

    public string? RutaFoto { get; private set; }

    public decimal? Latitud { get; private set; }

    public decimal? Longitud { get; private set; }

    public bool SigueEnLaCola => Estado == EstadoTurno.EnCola;

    public void AsignarId(long id)
    {
        if (Id != 0)
        {
            throw new InvalidOperationException("El turno ya tiene identificador.");
        }

        Id = id;
    }

    public void Asignar()
    {
        if (Estado != EstadoTurno.EnCola)
        {
            throw new InvalidOperationException("El turno no está en la cola.");
        }

        Estado = EstadoTurno.Asignado;
    }

    public void VolverALaCola()
    {
        if (Estado != EstadoTurno.Asignado)
        {
            throw new InvalidOperationException("El turno no está asignado.");
        }

        Estado = EstadoTurno.EnCola;
    }

    public void MarcarAusente()
    {
        if (Estado != EstadoTurno.EnCola)
        {
            throw new InvalidOperationException("Solo se marca ausente un turno en la cola.");
        }

        Estado = EstadoTurno.Ausente;
    }

    public void Terminar() => Estado = EstadoTurno.Terminado;

    public void QuitarFoto() => RutaFoto = null;

    public static Turno Reconstruir(TurnoGuardado guardado) => new(guardado);
}
