using System.Text.Json;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Aplicacion.Time;
using Kataleya.Contratos;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

public sealed class ServicioReporteAnual
{
    private const string OperacionReporte = "Generar reporte anual y depurar";

    private readonly IRepositorioPasajes _pasajes;
    private readonly IRepositorioBitacora _registros;
    private readonly IAlmacenDeCopias _almacen;
    private readonly ServicioBitacora _bitacora;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IReloj _reloj;
    private readonly ContextoDeOperacion? _contexto;
    private readonly DatosDeEmpresa? _empresa;

    public ServicioReporteAnual(
        IRepositorioPasajes pasajes,
        IRepositorioBitacora registros,
        IAlmacenDeCopias almacen,
        ServicioBitacora bitacora,
        IUnidadDeTrabajo unidadDeTrabajo,
        IReloj reloj,
        ContextoDeOperacion? contexto = null,
        DatosDeEmpresa? empresa = null)
    {
        _pasajes = pasajes ?? throw new ArgumentNullException(nameof(pasajes));
        _registros = registros ?? throw new ArgumentNullException(nameof(registros));
        _almacen = almacen ?? throw new ArgumentNullException(nameof(almacen));
        _bitacora = bitacora ?? throw new ArgumentNullException(nameof(bitacora));
        _unidadDeTrabajo = unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _contexto = contexto;
        _empresa = empresa;
    }

    /// <summary>
    /// RF-32: el reporte queda pendiente mientras haya pasajes con salida anterior al año pasado.
    /// Devuelve el año más antiguo que falta, que es el que se genera primero.
    /// </summary>
    public async Task<DatosDeReportePendiente> ObtenerPendienteAsync()
    {
        var anioAnterior = ZonaHorariaLima.FechaLocal(_reloj.Ahora).Year - 1;
        var hastaUtc = ZonaHorariaLima.ALocalAUtc(
            new DateTime(anioAnterior, 1, 1, 0, 0, 0, DateTimeKind.Unspecified));
        var primeraSalida = await _pasajes.ObtenerPrimeraSalidaAntesDeAsync(hastaUtc);

        return new DatosDeReportePendiente(
            primeraSalida is null ? null : ZonaHorariaLima.FechaLocal(primeraSalida.Value).Year);
    }

    public async Task<DatosDelReporteAnual> GenerarAsync(int anio, string contrasenaPdf)
    {
        var anioMaximo = ZonaHorariaLima.FechaLocal(_reloj.Ahora).Year - 2;
        if (anio < 2000 || anio > anioMaximo)
        {
            throw new ReglaDeNegocioException(
                $"Solo se puede generar el reporte anual del año {anioMaximo} o anteriores.",
                "anio");
        }

        if (string.IsNullOrWhiteSpace(contrasenaPdf))
        {
            throw new ReglaDeNegocioException(
                "Escriba una contraseña para proteger el PDF del reporte anual.",
                "contrasenaPdf");
        }

        if (!_almacen.EstaConfigurado)
        {
            throw new ReglaDeNegocioException(
                "No se pudo subir el reporte anual a Google Drive: el almacenamiento no está configurado. No se eliminó ningún pasaje.",
                "reporteAnual",
                "RES-02");
        }

        var desdeUtc = ZonaHorariaLima.ALocalAUtc(new DateTime(anio, 1, 1, 0, 0, 0, DateTimeKind.Unspecified));
        var hastaUtc = ZonaHorariaLima.ALocalAUtc(new DateTime(anio + 1, 1, 1, 0, 0, 0, DateTimeKind.Unspecified));

        var pasajes = await _pasajes.ListarDelAnioAsync(desdeUtc, hastaUtc);
        var ids = pasajes.Select(p => p.Id).ToArray();
        var historia = await _registros.ListarHistoriaDeAsync(ids);

        var fechaGeneracion = ZonaHorariaLima.AHoraLocal(_reloj.Ahora);
        var nombreUsuario = _contexto?.Usuario?.NombreUsuario ?? "admin";
        var pdf = GeneradorPdfReporteAnual.Generar(
            anio,
            pasajes,
            historia,
            contrasenaPdf.Trim(),
            fechaGeneracion,
            nombreUsuario,
            _empresa);

        string archivo;
        try
        {
            archivo = await _almacen.SubirReporteAnualAsync(pdf);
        }
        catch (Exception ex)
        {
            throw new ReglaDeNegocioException(
                $"No se pudo subir el reporte anual a Google Drive ({ex.Message}). No se eliminó ningún pasaje.",
                "reporteAnual",
                "RES-02");
        }

        var eliminados = 0;
        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            eliminados = await _pasajes.EliminarDelAnioAsync(desdeUtc, hastaUtc);
            await _registros.EliminarHistoriaDeAsync(ids);
            await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
                OperacionReporte,
                null,
                null,
                null,
                JsonSerializer.Serialize(new
                {
                    Anio = anio,
                    Archivo = archivo,
                    CantidadPasajes = pasajes.Count,
                    CantidadDepurados = eliminados
                })));
        });

        return new DatosDelReporteAnual(anio, pasajes.Count, eliminados, archivo);
    }
}
