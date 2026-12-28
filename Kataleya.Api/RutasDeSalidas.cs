using System.Globalization;
using Kataleya.Api.Session;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Aplicacion.Services;
using Kataleya.Aplicacion.Time;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Api;

/// <summary>
/// Punto 60 (SDD 0107, Tabla 63): las rutas de las salidas, los conductores y el dinero, cada una
/// con los roles que la pueden usar; a los demás, 403.
/// </summary>
public static class RutasDeSalidas
{
    public static void MapearRutasDeSalidas(this WebApplication app)
    {
        var administrador = app.MapGroup("").AddEndpointFilter<FiltroDeAdministrador>();
        var conductor = app.MapGroup("").AddEndpointFilter<FiltroDeConductor>();
        var ambos = app.MapGroup("").AddEndpointFilter<FiltroDeAdministradorOConductor>();
        var ventas = app.MapGroup("").AddEndpointFilter<FiltroDeVentas>();

        MapearVentas(ventas);
        MapearTurnosYSalidas(administrador, conductor);
        MapearAverias(administrador, ambos);
        MapearDinero(administrador);
        MapearPadron(administrador);
    }

    private static void MapearVentas(RouteGroupBuilder ventas)
    {
        ventas.MapGet("/salidas/{sentido}/{fecha}/horarios", async (
            Sentido sentido,
            DateOnly fecha,
            ServicioAsientos servicio) =>
            Results.Ok(await servicio.ObtenerHorariosDelDiaAsync(sentido, fecha)));

        ventas.MapGet("/dni/{numero}", async (string numero, ServicioDeDni servicio) =>
            Results.Ok(await servicio.ObtenerNombreAsync(numero)));
    }

    private static void MapearTurnosYSalidas(RouteGroupBuilder administrador, RouteGroupBuilder conductor)
    {
        conductor.MapPost("/turnos", async (ReporteDelConductor reporte, ServicioTurnos servicio) =>
            Results.Ok(await servicio.MarcarTurnoAsync(reporte)));

        administrador.MapGet("/turnos", async (short? sedeId, DateOnly? fecha, ServicioTurnos servicio) =>
            Results.Ok(await servicio.ListarDelDiaAsync(fecha, sedeId)));

        administrador.MapGet("/turnos/{id:long}/foto", async (long id, ServicioTurnos servicio) =>
            Results.Ok(await servicio.ObtenerFotoAsync(id)));

        administrador.MapPost("/turnos/{id:long}/ausencia", async (long id, ServicioTurnos servicio) =>
            Results.Ok(await servicio.MarcarAusenteAsync(id)));

        administrador.MapGet("/salidas-del-dia", async (DateOnly? fecha, ServicioSalidas servicio) =>
            Results.Ok(await servicio.ListarDelDiaAsync(fecha)));

        administrador.MapPut("/unidades/{id:long}/conductor", async (
            long id,
            AsignacionDeConductor asignacion,
            ServicioSalidas servicio) =>
            Results.Ok(await servicio.AsignarConductorAsync(id, asignacion)));

        administrador.MapGet("/unidades/{id:long}/revision-de-autorizacion", async (
            long id,
            ServicioSalidas servicio) =>
            Results.Ok(await servicio.RevisarAutorizacionAsync(id)));

        administrador.MapPost("/unidades/{id:long}/autorizacion", async (long id, ServicioSalidas servicio) =>
            Results.Ok(await servicio.AutorizarAsync(id)));

        conductor.MapPost("/unidades/{id:long}/reportes", async (
            long id,
            ReporteDelConductor reporte,
            ServicioSalidas servicio) =>
            Results.Ok(await servicio.RegistrarReporteAsync(id, reporte)));

        administrador.MapGet("/unidades/{id:long}/fotos", async (long id, ServicioSalidas servicio) =>
            Results.Ok(await servicio.ObtenerFotosAsync(id)));

        conductor.MapGet("/conductor/inicio", async (ServicioDelConductor servicio) =>
            Results.Ok(await servicio.ObtenerInicioAsync()));

        conductor.MapGet("/conductor/salidas", async (
            string? mes,
            ServicioDelConductor servicio,
            IReloj reloj) =>
            Results.Ok(await servicio.ListarSalidasDelMesAsync(LeerMes(mes, reloj))));
    }

    private static void MapearAverias(RouteGroupBuilder administrador, RouteGroupBuilder ambos)
    {
        ambos.MapPost("/averias", async (SolicitudDeAveria solicitud, ServicioAverias servicio) =>
            Results.Ok(await servicio.RegistrarAveriaAsync(solicitud)));

        administrador.MapPost("/averias/{id:long}/apoyo", async (
            long id,
            AsignacionDeApoyo apoyo,
            ServicioAverias servicio) =>
            Results.Ok(await servicio.ResolverConApoyoAsync(id, apoyo)));

        administrador.MapPost("/averias/{id:long}/carros-ajenos", async (long id, ServicioAverias servicio) =>
            Results.Ok(await servicio.ResolverConCarrosAjenosAsync(id)));
    }

    private static void MapearDinero(RouteGroupBuilder administrador)
    {
        administrador.MapGet("/liquidaciones/pendientes", async (ServicioLiquidaciones servicio) =>
            Results.Ok(await servicio.ListarPorLiquidarAsync()));

        administrador.MapGet("/unidades/{id:long}/liquidacion", async (
            long id,
            ServicioLiquidaciones servicio) =>
            Results.Ok(await servicio.PrepararAsync(id)));

        administrador.MapPost("/unidades/{id:long}/liquidacion", async (
            long id,
            SolicitudDeLiquidacion solicitud,
            ServicioLiquidaciones servicio) =>
            Results.Ok(await servicio.LiquidarAsync(id, solicitud.Pagos)));

        administrador.MapPost("/movimientos", async (
            SolicitudDeMovimiento solicitud,
            ServicioMovimientos servicio) =>
            Results.Ok(await servicio.RegistrarAsync(solicitud)));

        // El periodo se pide con «desde» y «hasta», o con «mes» (aaaa-MM); sin nada, el mes actual.
        administrador.MapGet("/movimientos", async (
            DateOnly? desde,
            DateOnly? hasta,
            string? mes,
            AmbitoDelMovimiento? ambito,
            TipoDeMovimientoDeDinero? tipo,
            int? pagina,
            ServicioMovimientos servicio,
            IReloj reloj) =>
        {
            var inicio = LeerMes(mes, reloj);
            return Results.Ok(await servicio.ConsultarAsync(new FiltroDeMovimientos(
                desde ?? inicio,
                hasta ?? inicio.AddMonths(1).AddDays(-1),
                ambito,
                tipo,
                pagina ?? 1)));
        });

        administrador.MapGet("/dinero-del-mes/{mes}", async (
            string mes,
            ServicioMovimientos servicio,
            IReloj reloj) =>
            Results.Ok(await servicio.ObtenerDineroDelMesAsync(LeerMes(mes, reloj))));

        administrador.MapGet("/cochera/{mes}", async (string mes, ServicioCochera servicio, IReloj reloj) =>
            Results.Ok(await servicio.ObtenerEstadoDelMesAsync(LeerMes(mes, reloj))));

        administrador.MapPost("/cochera/pagos", async (
            SolicitudDePagoDeCochera solicitud,
            ServicioCochera servicio) =>
            Results.Ok(await servicio.RegistrarPagoAsync(solicitud)));

        administrador.MapGet("/conductores/{id:int}/sancion-propuesta", async (
            int id,
            ServicioSanciones servicio) =>
            Results.Ok(await servicio.ProponerSancionAsync(id)));

        administrador.MapPost("/sanciones", async (SolicitudDeSancion solicitud, ServicioSanciones servicio) =>
            Results.Ok(await servicio.RegistrarSancionAsync(solicitud)));

        administrador.MapGet("/conductores/{id:int}/sanciones", async (
            int id,
            int? pagina,
            ServicioSanciones servicio) =>
            Results.Ok(await servicio.ListarDelConductorAsync(id, pagina ?? 1)));
    }

    private static void MapearPadron(RouteGroupBuilder administrador)
    {
        administrador.MapPost("/destinos", async (SolicitudDeDestino solicitud, ServicioParametros servicio) =>
            Results.Ok(await servicio.AgregarDestinoAsync(solicitud)));

        administrador.MapDelete("/destinos/{id}", async (short id, ServicioParametros servicio) =>
        {
            await servicio.QuitarDestinoAsync(id);
            return Results.NoContent();
        });

        administrador.MapGet("/conductores", async (ServicioConductores servicio) =>
            Results.Ok(await servicio.ListarAsync()));

        administrador.MapPost("/conductores", async (
            SolicitudDeConductor solicitud,
            ServicioConductores servicio) =>
            Results.Ok(await servicio.RegistrarAsync(solicitud)));

        administrador.MapPut("/conductores/{id:int}", async (
            int id,
            SolicitudDeConductor solicitud,
            ServicioConductores servicio) =>
            Results.Ok(await servicio.EditarAsync(id, solicitud)));

        administrador.MapPost("/conductores/{id:int}/retiro", async (int id, ServicioConductores servicio) =>
            Results.Ok(await servicio.RetirarAsync(id)));

        administrador.MapPost("/conductores/{id:int}/reingreso", async (
            int id,
            List<PagoSolicitado> pagos,
            ServicioConductores servicio) =>
            Results.Ok(await servicio.ReincorporarAsync(id, pagos)));

        administrador.MapGet("/vehiculos", async (ServicioVehiculos servicio) =>
            Results.Ok(await servicio.ListarAsync()));

        administrador.MapPost("/vehiculos", async (SolicitudDeVehiculo solicitud, ServicioVehiculos servicio) =>
            Results.Ok(await servicio.RegistrarAsync(solicitud)));

        administrador.MapPut("/vehiculos/{id:int}", async (
            int id,
            SolicitudDeVehiculo solicitud,
            ServicioVehiculos servicio) =>
            Results.Ok(await servicio.EditarAsync(id, solicitud)));

        administrador.MapPost("/vehiculos/{id:int}/baja", async (int id, ServicioVehiculos servicio) =>
            Results.Ok(await servicio.DarDeBajaAsync(id)));

        administrador.MapPost("/dispositivos", async (
            SolicitudDeDispositivo solicitud,
            ServicioAvisos servicio) =>
        {
            await servicio.RegistrarDispositivoAsync(solicitud);
            return Results.NoContent();
        });
    }

    /// <summary>Lee «aaaa-MM» o «aaaa-MM-dd»; sin valor, el mes actual de Lima.</summary>
    private static DateOnly LeerMes(string? texto, IReloj reloj)
    {
        DateOnly fecha;
        if (string.IsNullOrWhiteSpace(texto))
        {
            fecha = ZonaHorariaLima.FechaLocal(reloj.Ahora);
        }
        else if (!DateOnly.TryParseExact(
                     texto.Trim(),
                     ["yyyy-MM", "yyyy-MM-dd"],
                     CultureInfo.InvariantCulture,
                     DateTimeStyles.None,
                     out fecha))
        {
            throw new ReglaDeNegocioException("Escriba el mes en formato aaaa-MM.", "mes");
        }

        return new DateOnly(fecha.Year, fecha.Month, 1);
    }
}
