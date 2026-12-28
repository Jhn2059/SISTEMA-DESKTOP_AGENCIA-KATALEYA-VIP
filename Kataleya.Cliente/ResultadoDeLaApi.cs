using Kataleya.Contratos;
using Kataleya.Dominio.DataObjects;

namespace Kataleya.Cliente;

public class ResultadoDeLaApi
{
    public string? CodigoDeError { get; init; }

    /// <summary>El motivo del rechazo cuando no es de un campo (por ejemplo, si no se pudo guardar la foto).</summary>
    public string? Titulo { get; init; }

    public List<ErrorDeCampo> Errores { get; init; } = [];

    public AsientoOcupado? AsientoOcupado { get; init; }

    public bool SesionExpirada { get; init; }

    public bool SinPermiso { get; init; }

    public bool SolicitudExitosa { get; init; }

    /// <summary>
    /// RNF-16: sin conexión, los datos vienen de la copia local de solo lectura de los pasajes
    /// del día, guardada en memoria a esta hora.
    /// </summary>
    public DateTime? DesdeCopiaLocal { get; init; }

    /// <summary>
    /// Punto 47: si los datos vienen de la copia local porque no hubo conexión, el código del
    /// corte (CON-01 o CON-02); la consulta se da por buena, pero se sabe que fue sin conexión.
    /// </summary>
    public string? CodigoDeErrorDeConexion { get; init; }

    /// <summary>
    /// Punto 38: lo escrito en un registro diferido sellado que la Web API no pudo registrar
    /// (número repetido, asiento ocupado…), para corregirlo en «Por resolver».
    /// </summary>
    public SolicitudDePasaje? SolicitudEscrita { get; init; }

    public bool Exito =>
        SolicitudExitosa &&
        !SesionExpirada &&
        !SinPermiso &&
        string.IsNullOrWhiteSpace(CodigoDeError) &&
        Errores.Count == 0;
}

public sealed class ResultadoDeLaApi<T> : ResultadoDeLaApi
{
    public T? Datos { get; init; }
}
