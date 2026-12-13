namespace Kataleya.Contratos.Bitacora;

/// <summary>
/// Cuerpo de POST /cortes-de-conexion (IC-02, IS-02): al volver la conexión, la laptop informa
/// cuánto duró el corte para dejarlo en la bitácora. Las horas van en UTC (ISO 8601).
/// </summary>
public sealed class SolicitudDeCorteDeConexion
{
    public DateTime Desde { get; set; }

    public DateTime Hasta { get; set; }

    /// <summary>«SinInternet» o «ServidorNoResponde» (IC-04).</summary>
    public string? Tipo { get; set; }
}
