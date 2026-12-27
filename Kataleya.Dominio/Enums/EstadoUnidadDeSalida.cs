namespace Kataleya.Dominio.Enums;

public enum EstadoUnidadDeSalida
{
    Abierta,
    ConConductor,
    Autorizada,
    EnViaje,
    Llego,
    Perdida
}

public static class EstadosDeUnidadDeSalida
{
    /// <summary>
    /// Lee el estado guardado en la base; admite los nombres anteriores a la ampliación v5
    /// (Programada, Completada y Cancelada) por si la migración aún no se ejecutó.
    /// </summary>
    public static EstadoUnidadDeSalida Interpretar(string? valor) => valor switch
    {
        null or "" => EstadoUnidadDeSalida.Abierta,
        nameof(EstadoUnidadDeSalida.Abierta) or "Programada" => EstadoUnidadDeSalida.Abierta,
        nameof(EstadoUnidadDeSalida.ConConductor) => EstadoUnidadDeSalida.ConConductor,
        nameof(EstadoUnidadDeSalida.Autorizada) => EstadoUnidadDeSalida.Autorizada,
        nameof(EstadoUnidadDeSalida.EnViaje) => EstadoUnidadDeSalida.EnViaje,
        nameof(EstadoUnidadDeSalida.Llego) or "Completada" => EstadoUnidadDeSalida.Llego,
        nameof(EstadoUnidadDeSalida.Perdida) or "Cancelada" => EstadoUnidadDeSalida.Perdida,
        _ => Enum.Parse<EstadoUnidadDeSalida>(valor)
    };
}
