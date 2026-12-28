using System.Net;
using System.Text;
using Kataleya.Aplicacion;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Aplicacion.Services;
using Kataleya.Datos;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Pruebas;

/// <summary>Ampliación del alcance v5, puntos 58 a 77 (backend).</summary>
public sealed class AmpliacionV5Pruebas
{
    private static readonly DateTime Salida = new(2026, 10, 30, 15, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task La_cola_propone_un_conductor_distinto_por_unidad_con_su_vehiculo()
    {
        var e = new EscenarioDeSalidas();
        e.Unidad(1);
        e.Unidad(2);
        e.EnCola(e.Juan, 1);
        e.EnCola(e.Rosa, 2);

        var salidas = await e.Salidas.ListarDelDiaAsync();

        Assert.Equal([e.Juan.Id, e.Rosa.Id], salidas.Select(s => s.PropuestaConductorId!.Value));
        Assert.Equal("Juan — ABC-123 · auto de 4 · propio", salidas[0].Propuesta);
    }

    [Fact]
    public async Task Asignar_saca_el_turno_de_la_cola_y_reasignar_lo_devuelve()
    {
        var e = new EscenarioDeSalidas();
        var unidad = e.Unidad(1);
        var turnoDeJuan = e.EnCola(e.Juan, 1);
        var turnoDeRosa = e.EnCola(e.Rosa, 2);

        await e.Salidas.AsignarConductorAsync(unidad.Id, new(e.Juan.Id, null));
        Assert.Equal(EstadoTurno.Asignado, turnoDeJuan.Estado);

        var salida = await e.Salidas.AsignarConductorAsync(unidad.Id, new(e.Rosa.Id, null));

        Assert.Equal(EstadoUnidadDeSalida.ConConductor, salida.Estado);
        Assert.Equal(EstadoTurno.EnCola, turnoDeJuan.Estado);
        Assert.Equal(EstadoTurno.Asignado, turnoDeRosa.Estado);
    }

    [Fact]
    public async Task Rechaza_un_vehiculo_con_menos_asientos_que_pasajeros()
    {
        var e = new EscenarioDeSalidas();
        var unidad = e.Unidad(1, tipo: 2);
        for (var asiento = 1; asiento <= 6; asiento++)
        {
            await e.VenderAsync(unidad, asiento);
        }

        var error = await Assert.ThrowsAsync<ReglaDeNegocioException>(() =>
            e.Salidas.AsignarConductorAsync(unidad.Id, new(e.Juan.Id, null)));

        Assert.Equal("Faltan 2 asientos en el vehículo.", error.Message);
    }

    [Fact]
    public async Task Rechaza_el_vehiculo_propio_de_otro_conductor()
    {
        var e = new EscenarioDeSalidas();
        var unidad = e.Unidad(1);

        await Assert.ThrowsAsync<ReglaDeNegocioException>(() =>
            e.Salidas.AsignarConductorAsync(unidad.Id, new(e.Juan.Id, e.Rosa.VehiculoId)));
    }

    [Fact]
    public async Task La_revision_advierte_el_minimo_y_no_impide_autorizar()
    {
        var e = new EscenarioDeSalidas();
        var unidad = e.Unidad(1);
        await e.VenderAsync(unidad, 1);
        await e.Salidas.AsignarConductorAsync(unidad.Id, new(e.Juan.Id, null));

        var revision = await e.Salidas.RevisarAutorizacionAsync(unidad.Id);
        var autorizada = await e.Salidas.AutorizarAsync(unidad.Id);

        Assert.StartsWith("Sale 1 pasajero; el mínimo es", Assert.Single(revision.Advertencias));
        Assert.Equal(EstadoUnidadDeSalida.Autorizada, autorizada.Estado);
    }

    [Fact]
    public async Task Una_unidad_autorizada_no_vende_y_deja_de_contar_asientos()
    {
        var e = new EscenarioDeSalidas();
        var unidad = await e.AutorizadaAsync(pasajeros: 2);

        await Assert.ThrowsAsync<ReglaDeNegocioException>(() => e.VenderAsync(unidad, 3));
    }

    [Fact]
    public async Task Una_unidad_con_conductor_sigue_vendiendo_aunque_se_atrase()
    {
        var e = new EscenarioDeSalidas();
        var unidad = e.Unidad(1);
        await e.Salidas.AsignarConductorAsync(unidad.Id, new(e.Juan.Id, null));
        e.Base.Reloj.Ahora = Salida.AddMinutes(20);

        var pasaje = await e.VenderAsync(unidad, 1);

        Assert.Equal(EstadoPasaje.Pagado, pasaje.Estado);
    }

    [Fact]
    public async Task Solo_el_conductor_de_la_unidad_reporta_y_el_aviso_queda_guardado()
    {
        var e = new EscenarioDeSalidas();
        var unidad = await e.AutorizadaAsync(pasajeros: 3);

        e.EntrarComo(e.Rosa);
        await Assert.ThrowsAsync<SinPermisoException>(() =>
            e.Salidas.RegistrarReporteAsync(unidad.Id, e.Reporte(TipoDeReporte.Salida)));

        e.EntrarComo(e.Juan);
        e.Base.EnviadorDeAvisos.Fallar = true;
        var salida = await e.Salidas.RegistrarReporteAsync(unidad.Id, e.Reporte(TipoDeReporte.Salida));

        Assert.Equal(EstadoUnidadDeSalida.EnViaje, salida.Estado);
        Assert.Equal(3, (await e.Base.UnidadesSalidaRepositorio.BuscarAsync(unidad.Id))!.PasajerosAlSalir);
        Assert.Equal(
            "Salió la Unidad 1 de las 10:00 (Huancayo → Ica): Juan — ABC-123, 3 pasajeros.",
            Assert.Single(e.Base.AvisosRepositorio.Avisos).Texto);
    }

    [Fact]
    public async Task El_reporte_exige_foto_autorizacion_y_no_se_repite()
    {
        var e = new EscenarioDeSalidas();
        var unidad = e.Unidad(1);
        await e.Salidas.AsignarConductorAsync(unidad.Id, new(e.Juan.Id, null));
        e.EntrarComo(e.Juan);

        var sinAutorizar = await Assert.ThrowsAsync<ReglaDeNegocioException>(() =>
            e.Salidas.RegistrarReporteAsync(unidad.Id, e.Reporte(TipoDeReporte.Salida)));
        Assert.Equal("La salida no está autorizada.", sinAutorizar.Message);

        e.EntrarComoAdministradora();
        await e.Salidas.AutorizarAsync(unidad.Id);
        e.EntrarComo(e.Juan);
        await Assert.ThrowsAsync<ReglaDeNegocioException>(() =>
            e.Salidas.RegistrarReporteAsync(unidad.Id, e.Reporte(TipoDeReporte.Salida) with { Foto = null }));
        await e.Salidas.RegistrarReporteAsync(unidad.Id, e.Reporte(TipoDeReporte.Salida));

        var repetida = await Assert.ThrowsAsync<ReglaDeNegocioException>(() =>
            e.Salidas.RegistrarReporteAsync(unidad.Id, e.Reporte(TipoDeReporte.Salida)));
        Assert.Equal("La salida ya se registró.", repetida.Message);
    }

    [Fact]
    public async Task Liquida_lo_cobrado_menos_la_comision_y_registra_el_ingreso()
    {
        var e = new EscenarioDeSalidas();
        var unidad = await e.EnViajeAsync(pasajeros: 3);

        var cuenta = await e.Liquidaciones.PrepararAsync(unidad.Id);
        Assert.Equal(cuenta.CobradoEfectivo - cuenta.Comision, cuenta.Diferencia);
        Assert.Equal(3 * cuenta.ComisionPorPasajero, cuenta.Comision);

        var error = await Assert.ThrowsAsync<ReglaDeNegocioException>(() =>
            e.Liquidaciones.LiquidarAsync(
                unidad.Id,
                [new PagoSolicitado(MedioPago.Efectivo, cuenta.Diferencia - 10)]));
        Assert.Equal("La entrega no suma la diferencia. Faltan S/ 10.00.", error.Message);

        await e.Liquidaciones.LiquidarAsync(
            unidad.Id,
            [new PagoSolicitado(MedioPago.Efectivo, cuenta.Diferencia)]);

        var ingreso = Assert.Single(e.Base.MovimientosRepositorio.Movimientos);
        Assert.Equal(cuenta.Comision, ingreso.Importe);
        Assert.Equal(OrigenDelMovimiento.Automatico, ingreso.Origen);
        await Assert.ThrowsAsync<ReglaDeNegocioException>(() =>
            e.Liquidaciones.LiquidarAsync(unidad.Id, []));
    }

    [Fact]
    public async Task No_liquida_una_unidad_que_no_salio()
    {
        var e = new EscenarioDeSalidas();
        var unidad = await e.AutorizadaAsync(pasajeros: 1);

        await Assert.ThrowsAsync<ReglaDeNegocioException>(() =>
            e.Liquidaciones.PrepararAsync(unidad.Id));
    }

    [Fact]
    public async Task Con_apoyo_la_unidad_y_su_liquidacion_pasan_al_apoyo()
    {
        var e = new EscenarioDeSalidas();
        var unidad = await e.EnViajeAsync(pasajeros: 2);
        var averia = await e.Averias.RegistrarAveriaAsync(new(unidad.Id, "Motor"));
        Assert.Equal(e.Juan.Id, averia.ConductorAveriadoId);

        await e.Averias.ResolverConApoyoAsync(averia.Id, new(e.Apoyo.Id, e.DeLaEmpresa.Id));

        Assert.Equal(e.Apoyo.Id, (await e.Liquidaciones.PrepararAsync(unidad.Id)).ConductorId);
        await Assert.ThrowsAsync<ReglaDeNegocioException>(() =>
            e.Averias.ResolverConCarrosAjenosAsync(averia.Id));
    }

    [Fact]
    public async Task Con_carros_ajenos_la_unidad_queda_perdida()
    {
        var e = new EscenarioDeSalidas();
        var unidad = await e.EnViajeAsync(pasajeros: 2);
        var averia = await e.Averias.RegistrarAveriaAsync(new(unidad.Id, "Motor"));

        await e.Averias.ResolverConCarrosAjenosAsync(averia.Id);

        Assert.Equal(
            EstadoUnidadDeSalida.Perdida,
            (await e.Base.UnidadesSalidaRepositorio.BuscarAsync(unidad.Id))!.Estado);
    }

    [Fact]
    public async Task Un_conductor_no_registra_la_averia_de_otro()
    {
        var e = new EscenarioDeSalidas();
        var unidad = await e.EnViajeAsync(pasajeros: 1);
        e.EntrarComo(e.Rosa);

        await Assert.ThrowsAsync<SinPermisoException>(() =>
            e.Averias.RegistrarAveriaAsync(new(unidad.Id, "Motor")));
    }

    [Fact]
    public async Task El_inicio_del_conductor_sigue_su_dia()
    {
        var e = new EscenarioDeSalidas();
        e.EntrarComo(e.Juan);
        var sinTurno = await e.DelConductor.ObtenerInicioAsync();
        Assert.Equal(MomentoDelConductor.SinTurno, sinTurno.Momento);
        Assert.StartsWith("ABC-123", sinTurno.Detalle!.Vehiculo);
        Assert.Equal(e.Juan.LicenciaVencimiento, sinTurno.Detalle.LicenciaVencimiento);
        Assert.False(sinTurno.Detalle.AveriaPorResolver);

        e.EnCola(e.Rosa, 1);
        e.EnCola(e.Juan, 2);
        e.Unidad(1);
        var enCola = await e.DelConductor.ObtenerInicioAsync();
        Assert.Equal(MomentoDelConductor.EnCola, enCola.Momento);
        Assert.Equal((short)2, enCola.LugarEnCola);
        Assert.Null(enCola.FechaHoraEstimadaDeSalida);
        Assert.Null(enCola.Detalle!.NumeroEstimado);

        e.EntrarComoAdministradora();
        var unidad = e.Unidad(2);
        await e.Salidas.AsignarConductorAsync(unidad.Id, new(e.Juan.Id, null));
        e.EntrarComo(e.Juan);
        Assert.Equal(MomentoDelConductor.ConSalida, (await e.DelConductor.ObtenerInicioAsync()).Momento);
    }

    [Fact]
    public async Task La_cochera_se_paga_una_vez_por_mes()
    {
        var e = new EscenarioDeSalidas();
        var pago = new SolicitudDePagoDeCochera(
            e.Juan.VehiculoId!.Value, new DateOnly(2026, 10, 15), 200, MedioPago.Yape);

        await e.Cochera.RegistrarPagoAsync(pago);
        await Assert.ThrowsAsync<ReglaDeNegocioException>(() => e.Cochera.RegistrarPagoAsync(pago));

        var estado = await e.Cochera.ObtenerEstadoDelMesAsync(new DateOnly(2026, 10, 1));
        Assert.Equal(200, estado.TotalCobrado);
        Assert.Equal(
            SituacionDeLaCochera.NoPaga,
            estado.Vehiculos.Single(v => v.VehiculoId == e.DeLaEmpresa.Id).Situacion);
        Assert.Equal(
            SituacionDeLaCochera.Pendiente,
            estado.Vehiculos.Single(v => v.VehiculoId == e.Rosa.VehiculoId).Situacion);
    }

    [Fact]
    public async Task La_suspension_impide_asignar_y_se_levanta_al_vencer()
    {
        var e = new EscenarioDeSalidas();
        var unidad = e.Unidad(1);
        await e.Sanciones.RegistrarSancionAsync(
            new(e.Juan.Id, TipoDeSancion.Suspension, "Tres ausencias", null, null));
        Assert.Equal(new DateOnly(2026, 11, 9), e.Juan.FinSuspension);

        await Assert.ThrowsAsync<ReglaDeNegocioException>(() =>
            e.Salidas.AsignarConductorAsync(unidad.Id, new(e.Juan.Id, null)));

        e.Base.Reloj.Ahora = Salida.AddDays(12);
        var otra = e.Unidad(1, Salida.AddDays(12).AddHours(2));
        await e.Salidas.AsignarConductorAsync(otra.Id, new(e.Juan.Id, null));
        Assert.Equal(EstadoConductor.Activo, e.Juan.Estado);
    }

    [Fact]
    public async Task La_multa_pagada_entra_como_ingreso()
    {
        var e = new EscenarioDeSalidas();

        var sancion = await e.Sanciones.RegistrarSancionAsync(new(
            e.Juan.Id, TipoDeSancion.Multa, "Segunda ausencia", 50, null, null,
            [new PagoSolicitado(MedioPago.Plin, 50)]));

        Assert.True(sancion.MultaPagada);
        Assert.Equal("Multa de Juan", Assert.Single(e.Base.MovimientosRepositorio.Movimientos).Concepto);
    }

    [Fact]
    public async Task El_reingreso_exige_el_pago_completo()
    {
        var e = new EscenarioDeSalidas();
        await e.Conductores.RetirarAsync(e.Juan.Id);
        Assert.Equal(EstadoConductor.Retirado, e.Juan.Estado);
        var importe = await e.Base.Parametros.ObtenerReingresoAsync();

        await Assert.ThrowsAsync<ReglaDeNegocioException>(() =>
            e.Conductores.ReincorporarAsync(e.Juan.Id, [new PagoSolicitado(MedioPago.Efectivo, importe - 1)]));
        await e.Conductores.ReincorporarAsync(e.Juan.Id, [new PagoSolicitado(MedioPago.Efectivo, importe)]);

        Assert.Equal(EstadoConductor.Activo, e.Juan.Estado);
        Assert.Equal(importe, Assert.Single(e.Base.MovimientosRepositorio.Movimientos).Importe);
    }

    [Fact]
    public async Task No_se_retira_a_un_conductor_con_salida_pendiente()
    {
        var e = new EscenarioDeSalidas();
        await e.AutorizadaAsync(pasajeros: 1);

        await Assert.ThrowsAsync<ReglaDeNegocioException>(() => e.Conductores.RetirarAsync(e.Juan.Id));
    }

    [Theory]
    [InlineData(0, MedioPago.Efectivo, 0)]
    [InlineData(10, MedioPago.Tarjeta, 0)]
    [InlineData(10, MedioPago.Efectivo, 1)]
    public async Task Rechaza_movimientos_sin_importe_con_tarjeta_o_futuros(
        int importe, MedioPago medio, int dias)
    {
        var e = new EscenarioDeSalidas();

        await Assert.ThrowsAsync<ReglaDeNegocioException>(() => e.Movimientos.RegistrarAsync(new(
            AmbitoDelMovimiento.Oficina,
            TipoDeMovimientoDeDinero.Egreso,
            "Luz",
            importe,
            new DateOnly(2026, 10, 30).AddDays(dias),
            medio)));
    }

    [Fact]
    public void Lo_cobrado_a_un_grupo_se_reparte_sin_perder_centimos()
    {
        PasajerosDeLaUnidad Parte(decimal desde, decimal hasta) =>
            new(Sentido.HuancayoIca, "Huancayo", "Ica", null, [], desde, hasta);

        Assert.Equal(
            100,
            Parte(0, 3m / 7).Repartir(100) + Parte(3m / 7, 6m / 7).Repartir(100) + Parte(6m / 7, 1).Repartir(100));
    }

    [Fact]
    public async Task El_dni_se_busca_primero_en_los_pasajes_y_no_detiene_la_venta()
    {
        var e = new EscenarioDeSalidas();
        await e.VenderAsync(e.Unidad(1), 1);
        var consulta = new ConsultaDeDniFalso { Error = "sin conexión" };
        var servicio = new ServicioDeDni(e.Base.PasajesRepositorio, consulta);

        Assert.Equal("Pasajero 1", (await servicio.ObtenerNombreAsync("70000001")).Nombre);
        Assert.Empty(consulta.Consultas);
        Assert.Null((await servicio.ObtenerNombreAsync("11111111")).Nombre);
        await Assert.ThrowsAsync<ReglaDeNegocioException>(() => servicio.ObtenerNombreAsync("123"));
    }

    [Theory]
    [InlineData("""{"success":true,"data":{"nombres":"ANA","apellido_paterno":"ROJAS","apellido_materno":"DIAZ"}}""", "ANA ROJAS DIAZ")]
    [InlineData("""{"nombre_completo":"ROJAS DIAZ, ANA"}""", "ROJAS DIAZ, ANA")]
    [InlineData("""{"data":null}""", null)]
    public async Task Si_una_api_de_dni_falla_sigue_con_la_otra(string respuesta, string? esperado)
    {
        var consulta = new ConsultaDeDniPorApis(
            new HttpClient(new RespuestasFijas(respuesta)),
            new OpcionesDeConsultaDeDni
            {
                Apis =
                [
                    new ApiDeDni { Url = "https://uno.test/dni", Metodo = "POST", Token = "x" },
                    new ApiDeDni { Url = "https://sin-token.test/{dni}" },
                    new ApiDeDni { Url = "https://dos.test/{dni}", Token = "y" }
                ]
            });

        Assert.Equal(esperado, await consulta.ObtenerNombreAsync("70000001"));
    }

    private sealed class RespuestasFijas(string respuesta) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage solicitud,
            CancellationToken cancelacion) =>
            solicitud.RequestUri!.Host switch
            {
                "uno.test" => throw new HttpRequestException("caída"),
                "dos.test" => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(respuesta, Encoding.UTF8, "application/json")
                }),
                _ => throw new InvalidOperationException("No debía consultarse.")
            };
    }

    /// <summary>El escenario común, con las sedes, tres conductores y los servicios de v5.</summary>
    private sealed class EscenarioDeSalidas
    {
        private static readonly SedeGuardada Huancayo = new(10, "Huancayo");

        public EscenarioDeSalidas()
        {
            Base.CatalogosRepositorio.Sedes.Add(new Sede(10, "Huancayo"));
            Base.CatalogosRepositorio.Sedes.Add(new Sede(11, "Ica"));

            var vehiculos = Base.VehiculosRepositorio;
            var conductores = Base.ConductoresRepositorio;
            Juan = conductores.Sembrar(
                "Juan", vehiculoId: vehiculos.Sembrar("ABC-123", 1, TitularDelVehiculo.Propio).Id, documento: "40000001");
            Rosa = conductores.Sembrar(
                "Rosa", vehiculoId: vehiculos.Sembrar("DEF-456", 1, TitularDelVehiculo.Propio).Id, documento: "40000002");
            Apoyo = conductores.Sembrar("Apoyo", TipoDeConductor.Apoyo, documento: "40000003");
            DeLaEmpresa = vehiculos.Sembrar("EMP-111", 1, TitularDelVehiculo.DeLaEmpresa);
            foreach (var conductor in conductores.Conductores)
            {
                conductor.VincularCuenta(100 + conductor.Id);
            }

            var liquidaciones = Base.LiquidacionesRepositorio;
            liquidaciones.Unidades = Base.UnidadesSalidaRepositorio;
            liquidaciones.Pasajes = Base.PasajesRepositorio;
            liquidaciones.Pagos = Base.PagosRepositorio;
            liquidaciones.Conductores = conductores;
            liquidaciones.Vehiculos = vehiculos;

            var transaccion = new UnidadDeTrabajoFalsa();
            var bitacora = Base.BitacoraServicio;
            var lector = new LectorDePasajeros(
                Base.PasajesRepositorio, Base.PagosRepositorio, Base.GruposRepositorio,
                Base.UnidadesSalidaRepositorio, Base.ParametrosRepositorio);
            var avisos = new ServicioAvisos(
                Base.AvisosRepositorio, Base.DispositivosRepositorio, Base.EnviadorDeAvisos,
                Base.Reloj, Base.Contexto);
            Base.DispositivosRepositorio.RegistrarAsync(1, "celular", Base.Reloj.Ahora);
            var usuarios = new RepositorioUsuariosFalso();

            Movimientos = new ServicioMovimientos(
                Base.MovimientosRepositorio, conductores, vehiculos, Base.Parametros,
                bitacora, transaccion, Base.Reloj, Base.Contexto);
            Salidas = new ServicioSalidas(
                Base.UnidadesSalidaRepositorio, conductores, vehiculos, Base.AveriasRepositorio,
                Base.ParametrosRepositorio, usuarios, Base.Parametros, lector, Base.Cola, Base.Fotos,
                avisos, bitacora, transaccion, Base.Reloj, Base.Contexto);
            Averias = new ServicioAverias(
                Base.AveriasRepositorio, Base.UnidadesSalidaRepositorio, conductores, vehiculos,
                liquidaciones, Base.ParametrosRepositorio, lector, Base.Cola, bitacora, transaccion,
                Base.Reloj, Base.Contexto);
            Liquidaciones = new ServicioLiquidaciones(
                liquidaciones, Base.UnidadesSalidaRepositorio, conductores, vehiculos, Base.Parametros,
                lector, Movimientos, bitacora, transaccion, Base.Reloj, Base.Contexto);
            Cochera = new ServicioCochera(
                Base.CocheraRepositorio, vehiculos, conductores, Base.Parametros, Movimientos,
                bitacora, transaccion, Base.Reloj, Base.Contexto);
            Sanciones = new ServicioSanciones(
                Base.SancionesRepositorio, Base.TurnosRepositorio, conductores, Base.Parametros,
                Movimientos, bitacora, transaccion, Base.Reloj, Base.Contexto);
            Conductores = new ServicioConductores(
                conductores, vehiculos, usuarios, Base.UnidadesSalidaRepositorio, Base.Parametros,
                Movimientos, bitacora, transaccion, Base.Reloj, Base.Contexto);
            DelConductor = new ServicioDelConductor(
                conductores, vehiculos, Base.TurnosRepositorio, Base.UnidadesSalidaRepositorio,
                liquidaciones, Base.AveriasRepositorio, Base.Parametros, lector, Base.Reloj, Base.Contexto);
        }

        public EscenarioDeConfiguracion Base { get; } = new();
        public Conductor Juan { get; }
        public Conductor Rosa { get; }
        public Conductor Apoyo { get; }
        public Vehiculo DeLaEmpresa { get; }
        public ServicioSalidas Salidas { get; }
        public ServicioAverias Averias { get; }
        public ServicioLiquidaciones Liquidaciones { get; }
        public ServicioMovimientos Movimientos { get; }
        public ServicioCochera Cochera { get; }
        public ServicioSanciones Sanciones { get; }
        public ServicioConductores Conductores { get; }
        public ServicioDelConductor DelConductor { get; }

        public UnidadDeSalida Unidad(int numero, DateTime? salida = null, short tipo = 1) =>
            Base.SembrarUnidad(Sentido.HuancayoIca, salida ?? Salida, numero, tipo);

        public Turno EnCola(Conductor conductor, short lugar)
        {
            var turno = new Turno(
                conductor.Id, Huancayo.Id, new DateOnly(2026, 10, 30), Base.Reloj.Ahora,
                lugar, false, "turnos/foto.jpg", null, null);
            turno.AsignarId(Base.TurnosRepositorio.RegistrarAsync(turno).Result);
            return turno;
        }

        public async Task<Pasaje> VenderAsync(UnidadDeSalida unidad, int asiento)
        {
            await Base.Tarifas.FijarTarifaRegularAsync(Sentido.HuancayoIca, 80);
            return await Base.Ventas.RegistrarVentaAsync(new SolicitudDePasaje(
                unidad.Id, asiento, $"Pasajero {asiento}", TipoDocumento.DNI, $"7000000{asiento}",
                "999888777", "Huancayo", "Ica", false, null, null,
                [new PagoSolicitado(MedioPago.Efectivo, 80)], ImporteAcordado: 80));
        }

        public async Task<UnidadDeSalida> AutorizadaAsync(int pasajeros)
        {
            var unidad = Unidad(1);
            for (var asiento = 1; asiento <= pasajeros; asiento++)
            {
                await VenderAsync(unidad, asiento);
            }

            await Salidas.AsignarConductorAsync(unidad.Id, new(Juan.Id, null));
            await Salidas.AutorizarAsync(unidad.Id);
            return unidad;
        }

        public async Task<UnidadDeSalida> EnViajeAsync(int pasajeros)
        {
            var unidad = await AutorizadaAsync(pasajeros);
            EntrarComo(Juan);
            await Salidas.RegistrarReporteAsync(unidad.Id, Reporte(TipoDeReporte.Salida));
            EntrarComoAdministradora();
            return unidad;
        }

        public ReporteDelConductor Reporte(TipoDeReporte tipo) =>
            new(tipo, [1, 2, 3], null, null, Base.Reloj.Ahora);

        public void EntrarComoAdministradora() => Base.CambiarActor(Base.Administradora);

        public void EntrarComo(Conductor conductor) =>
            Base.CambiarActor(Usuario.Reconstruir(new UsuarioGuardado(
                conductor.UsuarioId!.Value, conductor.NombreCompleto, "conductor", string.Empty,
                string.Empty, false, new RolGuardado(4, "Conductor"), Huancayo,
                EstadoCuenta.Activa, 0, null)));
    }
}
