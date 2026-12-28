using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;

namespace Kataleya.Cliente;

/// <summary>Rutas de la aplicación del conductor (puntos 69 y 84) y del celular de la empresa (punto 71).</summary>
public sealed partial class ClienteApi
{
    public bool EsConductor =>
        string.Equals(CuentaActual?.Rol, "Conductor", StringComparison.OrdinalIgnoreCase);

    public Task<ResultadoDeLaApi<DatosDelInicioDelConductor>> ObtenerInicioDelConductorAsync() =>
        LeerAsync<DatosDelInicioDelConductor>("conductor/inicio", "Consultar inicio del conductor");

    public Task<ResultadoDeLaApi<List<SalidaDelConductor>>> ObtenerSalidasDelConductorAsync(DateOnly mes) =>
        LeerAsync<List<SalidaDelConductor>>($"conductor/salidas?mes={Mes(mes)}", "Consultar mis salidas");

    /// <summary>
    /// Envía el turno, la salida o la llegada. La clave de operación es la del reporte: si se guardó
    /// sin señal, vuelve a ir con la misma y no se registra dos veces (CD-4).
    /// </summary>
    public async Task<ResultadoDeLaApi> RegistrarReporteAsync(ReporteDelConductor reporte, Guid claveDeOperacion)
    {
        ArgumentNullException.ThrowIfNull(reporte);

        return reporte.Tipo == TipoDeReporte.Turno
            ? await EnviarAsync<TurnoDelConductor>(
                HttpMethod.Post, "turnos", reporte, "Marcar turno", claveDeOperacion: claveDeOperacion)
            : await EnviarAsync<SalidaDelConductor>(
                HttpMethod.Post,
                $"unidades/{reporte.UnidadSalidaId}/reportes",
                reporte,
                reporte.Tipo == TipoDeReporte.Salida ? "Marcar salida" : "Marcar llegada",
                claveDeOperacion: claveDeOperacion);
    }

    /// <summary>Registra la clave del celular de la empresa para los avisos de Firebase.</summary>
    public Task<ResultadoDeLaApi> RegistrarDispositivoAsync(string token) =>
        EnviarSinDatosAsync(
            HttpMethod.Post,
            "dispositivos",
            new SolicitudDeDispositivo(token),
            "Registrar el celular para los avisos");
}