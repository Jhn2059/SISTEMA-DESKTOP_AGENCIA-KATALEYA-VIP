using System.Globalization;
using Kataleya.Contratos;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;

namespace Kataleya.Cliente;

/// <summary>Rutas de la ampliación v5 (puntos 60 a 77): salidas, conductores y dinero.</summary>
public sealed partial class ClienteApi
{
    // ----- Venta: horarios del día y nombre a partir del DNI (puntos 76 y 77) -----

    public Task<ResultadoDeLaApi<List<HorarioDelDia>>> ObtenerHorariosDelDiaAsync(Sentido sentido, DateOnly fecha) =>
        LeerAsync<List<HorarioDelDia>>($"salidas/{sentido}/{Dia(fecha)}/horarios", "Consultar horarios del día");

    public Task<ResultadoDeLaApi<NombrePorDni>> ObtenerNombrePorDniAsync(string dni) =>
        LeerAsync<NombrePorDni>($"dni/{Uri.EscapeDataString(dni)}", "Consultar nombre por DNI");

    // ----- Turnos (punto 61) -----

    public Task<ResultadoDeLaApi<List<TurnoListado>>> ObtenerTurnosAsync(DateOnly? fecha = null) =>
        LeerAsync<List<TurnoListado>>(
            fecha is DateOnly dia ? $"turnos?fecha={Dia(dia)}" : "turnos",
            "Consultar turnos");

    public Task<ResultadoDeLaApi<FotoDelTurno>> ObtenerFotoDelTurnoAsync(long idTurno) =>
        LeerAsync<FotoDelTurno>($"turnos/{idTurno}/foto", "Consultar foto del turno");

    public Task<ResultadoDeLaApi<TurnoListado>> MarcarAusenteAsync(long idTurno) =>
        GuardarAsync<TurnoListado>(HttpMethod.Post, $"turnos/{idTurno}/ausencia", null, "Marcar ausente");

    // ----- Salidas del día (puntos 62 y 63) -----

    public Task<ResultadoDeLaApi<List<SalidaDelDia>>> ObtenerSalidasDelDiaAsync(DateOnly? fecha = null) =>
        LeerAsync<List<SalidaDelDia>>(
            fecha is DateOnly dia ? $"salidas-del-dia?fecha={Dia(dia)}" : "salidas-del-dia",
            "Consultar salidas del día");

    public Task<ResultadoDeLaApi<SalidaDelDia>> AsignarConductorAsync(long idUnidad, AsignacionDeConductor asignacion) =>
        GuardarAsync<SalidaDelDia>(HttpMethod.Put, $"unidades/{idUnidad}/conductor", asignacion, "Asignar conductor");

    public Task<ResultadoDeLaApi<RevisionDeAutorizacion>> RevisarAutorizacionAsync(long idUnidad) =>
        LeerAsync<RevisionDeAutorizacion>(
            $"unidades/{idUnidad}/revision-de-autorizacion",
            "Revisar autorización");

    public Task<ResultadoDeLaApi<SalidaDelDia>> AutorizarSalidaAsync(long idUnidad) =>
        GuardarAsync<SalidaDelDia>(HttpMethod.Post, $"unidades/{idUnidad}/autorizacion", null, "Autorizar salida");

    public Task<ResultadoDeLaApi<FotosDeLaUnidad>> ObtenerFotosDeLaUnidadAsync(long idUnidad) =>
        LeerAsync<FotosDeLaUnidad>($"unidades/{idUnidad}/fotos", "Consultar fotos de la unidad");

    // ----- Averías (punto 64) -----

    public Task<ResultadoDeLaApi<AveriaRegistrada>> RegistrarAveriaAsync(SolicitudDeAveria solicitud) =>
        GuardarAsync<AveriaRegistrada>(HttpMethod.Post, "averias", solicitud, "Registrar avería");

    public Task<ResultadoDeLaApi<AveriaRegistrada>> ResolverAveriaConApoyoAsync(long idAveria, AsignacionDeApoyo apoyo) =>
        GuardarAsync<AveriaRegistrada>(HttpMethod.Post, $"averias/{idAveria}/apoyo", apoyo, "Resolver avería con apoyo");

    public Task<ResultadoDeLaApi<AveriaRegistrada>> ResolverAveriaConCarrosAjenosAsync(long idAveria) =>
        GuardarAsync<AveriaRegistrada>(
            HttpMethod.Post,
            $"averias/{idAveria}/carros-ajenos",
            null,
            "Resolver avería con carros ajenos");

    // ----- Liquidación (punto 65) -----

    public Task<ResultadoDeLaApi<List<UnidadPorLiquidar>>> ObtenerPorLiquidarAsync() =>
        LeerAsync<List<UnidadPorLiquidar>>("liquidaciones/pendientes", "Consultar unidades por liquidar");

    public Task<ResultadoDeLaApi<PreparacionDeLiquidacion>> PrepararLiquidacionAsync(long idUnidad) =>
        LeerAsync<PreparacionDeLiquidacion>($"unidades/{idUnidad}/liquidacion", "Preparar liquidación");

    public Task<ResultadoDeLaApi<LiquidacionDelConductor>> LiquidarAsync(
        long idUnidad,
        IReadOnlyList<PagoSolicitado> pagos) =>
        GuardarAsync<LiquidacionDelConductor>(
            HttpMethod.Post,
            $"unidades/{idUnidad}/liquidacion",
            new SolicitudDeLiquidacion(pagos),
            "Guardar liquidación");

    // ----- Ingresos, egresos y dinero del mes (punto 66) -----

    public Task<ResultadoDeLaApi<MovimientoDelDinero>> RegistrarMovimientoAsync(SolicitudDeMovimiento solicitud) =>
        GuardarAsync<MovimientoDelDinero>(HttpMethod.Post, "movimientos", solicitud, "Registrar movimiento");

    public Task<ResultadoDeLaApi<List<MovimientoDelDinero>>> ObtenerMovimientosAsync(
        DateOnly mes,
        AmbitoDelMovimiento ambito,
        int pagina = 1) =>
        LeerAsync<List<MovimientoDelDinero>>(
            $"movimientos?mes={Mes(mes)}&ambito={ambito}&pagina={pagina}",
            "Consultar movimientos");

    public Task<ResultadoDeLaApi<DineroDelMes>> ObtenerDineroDelMesAsync(DateOnly mes) =>
        LeerAsync<DineroDelMes>($"dinero-del-mes/{Mes(mes)}", "Consultar dinero del mes");

    // ----- Cochera y sanciones (punto 67) -----

    public Task<ResultadoDeLaApi<EstadoDeLaCocheraDelMes>> ObtenerCocheraAsync(DateOnly mes) =>
        LeerAsync<EstadoDeLaCocheraDelMes>($"cochera/{Mes(mes)}", "Consultar cochera");

    public Task<ResultadoDeLaApi<PagoDeCocheraDelMes>> RegistrarPagoDeCocheraAsync(SolicitudDePagoDeCochera solicitud) =>
        GuardarAsync<PagoDeCocheraDelMes>(HttpMethod.Post, "cochera/pagos", solicitud, "Registrar pago de cochera");

    public Task<ResultadoDeLaApi<PropuestaDeSancion>> ObtenerSancionPropuestaAsync(int idConductor) =>
        LeerAsync<PropuestaDeSancion>($"conductores/{idConductor}/sancion-propuesta", "Proponer sanción");

    public Task<ResultadoDeLaApi<SancionDelConductor>> RegistrarSancionAsync(SolicitudDeSancion solicitud) =>
        GuardarAsync<SancionDelConductor>(HttpMethod.Post, "sanciones", solicitud, "Registrar sanción");

    public Task<ResultadoDeLaApi<List<SancionDelConductor>>> ObtenerSancionesAsync(int idConductor, int pagina = 1) =>
        LeerAsync<List<SancionDelConductor>>(
            $"conductores/{idConductor}/sanciones?pagina={pagina}",
            "Consultar sanciones");

    // ----- Conductores y vehículos (punto 68) -----

    public Task<ResultadoDeLaApi<List<ConductorDelPadron>>> ObtenerConductoresAsync() =>
        LeerAsync<List<ConductorDelPadron>>("conductores", "Consultar conductores");

    public Task<ResultadoDeLaApi<ConductorDelPadron>> GuardarConductorAsync(int? id, SolicitudDeConductor solicitud) =>
        id is int idConductor
            ? GuardarAsync<ConductorDelPadron>(HttpMethod.Put, $"conductores/{idConductor}", solicitud, "Editar conductor")
            : GuardarAsync<ConductorDelPadron>(HttpMethod.Post, "conductores", solicitud, "Registrar conductor");

    public Task<ResultadoDeLaApi<ConductorDelPadron>> RetirarConductorAsync(int id) =>
        GuardarAsync<ConductorDelPadron>(HttpMethod.Post, $"conductores/{id}/retiro", null, "Retirar conductor");

    public Task<ResultadoDeLaApi<ConductorDelPadron>> ReincorporarConductorAsync(
        int id,
        IReadOnlyList<PagoSolicitado> pagos) =>
        GuardarAsync<ConductorDelPadron>(
            HttpMethod.Post,
            $"conductores/{id}/reingreso",
            pagos,
            "Reincorporar conductor");

    public Task<ResultadoDeLaApi<List<VehiculoDelPadron>>> ObtenerVehiculosAsync() =>
        LeerAsync<List<VehiculoDelPadron>>("vehiculos", "Consultar vehículos");

    public Task<ResultadoDeLaApi<VehiculoDelPadron>> GuardarVehiculoAsync(int? id, SolicitudDeVehiculo solicitud) =>
        id is int idVehiculo
            ? GuardarAsync<VehiculoDelPadron>(HttpMethod.Put, $"vehiculos/{idVehiculo}", solicitud, "Editar vehículo")
            : GuardarAsync<VehiculoDelPadron>(HttpMethod.Post, "vehiculos", solicitud, "Registrar vehículo");

    public Task<ResultadoDeLaApi<VehiculoDelPadron>> DarDeBajaVehiculoAsync(int id) =>
        GuardarAsync<VehiculoDelPadron>(HttpMethod.Post, $"vehiculos/{id}/baja", null, "Dar de baja vehículo");

    // ----- Configuración: destinos (punto 73) -----

    public Task<ResultadoDeLaApi<DatosDeDestino>> AgregarDestinoAsync(SolicitudDeDestino solicitud) =>
        GuardarAsync<DatosDeDestino>(HttpMethod.Post, "destinos", solicitud, "Agregar destino");

    public Task<ResultadoDeLaApi> QuitarDestinoAsync(short id) =>
        EnviarSinDatosAsync(HttpMethod.Delete, $"destinos/{id}", null, "Quitar destino", idempotente: true);

    private Task<ResultadoDeLaApi<T>> LeerAsync<T>(string ruta, string operacion) =>
        EnviarAsync<T>(HttpMethod.Get, ruta, null, operacion);

    private Task<ResultadoDeLaApi<T>> GuardarAsync<T>(
        HttpMethod metodo,
        string ruta,
        object? contenido,
        string operacion) =>
        EnviarAsync<T>(metodo, ruta, contenido, operacion, idempotente: true);

    private static string Dia(DateOnly fecha) => fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Mes(DateOnly fecha) => fecha.ToString("yyyy-MM", CultureInfo.InvariantCulture);
}
