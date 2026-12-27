using System.Net;
using System.Text;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Aplicacion.Services;
using Kataleya.Cliente;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;
using Kataleya.Dominio.ValueObjects;

namespace Kataleya.Pruebas;

public sealed class CambiosV3Pruebas
{
    [Fact]
    public async Task Registrar_impresion_anota_solo_la_primera_fecha_y_registra_bitacora()
    {
        var escenario = new EscenarioDeConfiguracion();
        var unidad = await PrepararUnidadAsync(escenario);
        var venta = await escenario.Ventas.RegistrarVentaAsync(
            new SolicitudDePasaje(
                unidad.Id,
                1,
                "Ana Quispe",
                TipoDocumento.DNI,
                "70001122",
                null,
                "Huancayo",
                "Ica",
                false,
                null,
                null,
                [new PagoSolicitado(MedioPago.Efectivo, 120)],
                null));

        Assert.NotNull(venta.Boleto);
        Assert.Null(venta.Boleto.FechaHoraImpresion);

        var primeraFecha = escenario.Reloj.Ahora;
        await escenario.Boletos.RegistrarImpresionAsync(venta.Boleto.Numero.Serie, venta.Boleto.Numero.Correlativo);

        var boletoTrasPrimera = await escenario.BoletosRepositorio.BuscarPorPasajeAsync(venta.Id);
        Assert.NotNull(boletoTrasPrimera);
        Assert.Equal(primeraFecha, boletoTrasPrimera.FechaHoraImpresion);
        var cantidadBitacoraTrasPrimera = escenario.Bitacora.Registros.Count;

        escenario.Reloj.Ahora = escenario.Reloj.Ahora.AddMinutes(30);
        await escenario.Boletos.RegistrarImpresionAsync(venta.Boleto.Numero.Serie, venta.Boleto.Numero.Correlativo);

        var boletoTrasSegunda = await escenario.BoletosRepositorio.BuscarPorPasajeAsync(venta.Id);
        Assert.Equal(primeraFecha, boletoTrasSegunda!.FechaHoraImpresion);
        Assert.Equal(cantidadBitacoraTrasPrimera, escenario.Bitacora.Registros.Count);
    }

    [Fact]
    public async Task Reporte_anual_sube_pdf_protegido_y_depura_pasajes_e_historia()
    {
        var escenario = new EscenarioDeConfiguracion();
        escenario.Reloj.Ahora = new DateTime(2024, 6, 15, 8, 0, 0, DateTimeKind.Utc);
        var unidad = await PrepararUnidadAsync(escenario, new DateTime(2024, 6, 15, 14, 0, 0, DateTimeKind.Utc));
        var pasaje = await escenario.Ventas.RegistrarVentaAsync(
            new SolicitudDePasaje(
                unidad.Id,
                1,
                "Carlos Perez",
                TipoDocumento.DNI,
                "71112233",
                null,
                "Huancayo",
                "Ica",
                false,
                null,
                null,
                [new PagoSolicitado(MedioPago.Efectivo, 120)],
                null));

        escenario.Reloj.Ahora = new DateTime(2026, 10, 30, 9, 0, 0, DateTimeKind.Utc);
        var almacen = new AlmacenReporteFalso();
        var servicio = new ServicioReporteAnual(
            escenario.PasajesRepositorio,
            escenario.Bitacora,
            almacen,
            escenario.BitacoraServicio,
            new UnidadDeTrabajoFalsa(),
            escenario.Reloj);

        var resultado = await servicio.GenerarAsync(2024, "ClaveSecreta123");

        Assert.Equal(2024, resultado.Anio);
        Assert.Equal(1, resultado.CantidadPasajes);
        Assert.Equal(1, resultado.CantidadDepurados);
        Assert.Equal("Reporte anual de pasajes 2024.pdf", resultado.NombreArchivo);
        Assert.Single(almacen.ReportesSubidos);

        var pdfTexto = Encoding.ASCII.GetString(almacen.ReportesSubidos[0].Contenido);
        Assert.StartsWith("%PDF-", pdfTexto);
        Assert.Contains("/Encrypt", pdfTexto);

        Assert.Empty(escenario.PasajesRepositorio.Pasajes);
        Assert.DoesNotContain(escenario.Bitacora.Registros, r => r.PasajeId == pasaje.Id);
        Assert.Contains(escenario.Bitacora.Registros, r => r.Operacion == "Generar reporte anual y depurar");
    }

    [Fact]
    public async Task Reporte_anual_queda_pendiente_desde_enero_del_anio_subsiguiente_hasta_generarse()
    {
        // RF-32: se conservan el año en curso y el anterior; el antepasado queda pendiente.
        var escenario = new EscenarioDeConfiguracion();
        escenario.Reloj.Ahora = new DateTime(2024, 6, 15, 8, 0, 0, DateTimeKind.Utc);
        var unidad = await PrepararUnidadAsync(escenario, new DateTime(2024, 6, 15, 14, 0, 0, DateTimeKind.Utc));
        await escenario.Ventas.RegistrarVentaAsync(
            new SolicitudDePasaje(
                unidad.Id,
                1,
                "Carlos Perez",
                TipoDocumento.DNI,
                "71112233",
                null,
                "Huancayo",
                "Ica",
                false,
                null,
                null,
                [new PagoSolicitado(MedioPago.Efectivo, 120)],
                null));

        var servicio = new ServicioReporteAnual(
            escenario.PasajesRepositorio,
            escenario.Bitacora,
            new AlmacenReporteFalso(),
            escenario.BitacoraServicio,
            new UnidadDeTrabajoFalsa(),
            escenario.Reloj);

        // 31/12/2025 en Lima: 2024 es el año anterior y todavía se conserva.
        escenario.Reloj.Ahora = new DateTime(2026, 1, 1, 4, 59, 0, DateTimeKind.Utc);
        Assert.Null((await servicio.ObtenerPendienteAsync()).Anio);

        // 01/01/2026 en Lima: 2024 pasa a ser el antepasado.
        escenario.Reloj.Ahora = new DateTime(2026, 1, 1, 5, 0, 0, DateTimeKind.Utc);
        Assert.Equal(2024, (await servicio.ObtenerPendienteAsync()).Anio);

        // Sigue pendiente después de enero, hasta que se genera.
        escenario.Reloj.Ahora = new DateTime(2026, 3, 10, 12, 0, 0, DateTimeKind.Utc);
        Assert.Equal(2024, (await servicio.ObtenerPendienteAsync()).Anio);

        await servicio.GenerarAsync(2024, "ClaveSecreta123");
        Assert.Null((await servicio.ObtenerPendienteAsync()).Anio);
    }

    [Fact]
    public async Task Reporte_anual_no_elimina_nada_si_falla_la_subida_a_drive()
    {
        var escenario = new EscenarioDeConfiguracion();
        escenario.Reloj.Ahora = new DateTime(2024, 6, 15, 8, 0, 0, DateTimeKind.Utc);
        var unidad = await PrepararUnidadAsync(escenario, new DateTime(2024, 6, 15, 14, 0, 0, DateTimeKind.Utc));
        await escenario.Ventas.RegistrarVentaAsync(
            new SolicitudDePasaje(
                unidad.Id,
                1,
                "Carlos Perez",
                TipoDocumento.DNI,
                "71112233",
                null,
                "Huancayo",
                "Ica",
                false,
                null,
                null,
                [new PagoSolicitado(MedioPago.Efectivo, 120)],
                null));

        escenario.Reloj.Ahora = new DateTime(2026, 10, 30, 9, 0, 0, DateTimeKind.Utc);
        var almacen = new AlmacenReporteFalso { Fallar = true };
        var servicio = new ServicioReporteAnual(
            escenario.PasajesRepositorio,
            escenario.Bitacora,
            almacen,
            escenario.BitacoraServicio,
            new UnidadDeTrabajoFalsa(),
            escenario.Reloj);

        var error = await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => servicio.GenerarAsync(2024, "ClaveSecreta123"));

        Assert.Equal("RES-02", error.Codigo);
        Assert.Single(escenario.PasajesRepositorio.Pasajes);
    }

    [Fact]
    public async Task Cliente_registra_impresion_genera_reporte_y_lee_asiento_ocupado()
    {
        var manejador = new ManejadorV3Falso()
            .Encolar(HttpStatusCode.NoContent, string.Empty)
            .Encolar(
                HttpStatusCode.OK,
                """{"anio":2024,"cantidadPasajes":5,"cantidadDepurados":5,"nombreArchivo":"kataleya-reporte-2024.pdf"}""")
            .Encolar(
                HttpStatusCode.Conflict,
                """
                {
                  "title": "El asiento ya está ocupado.",
                  "code": "VAL-02",
                  "errors": { "numeroAsiento": ["El asiento ya está ocupado."] },
                  "asientoOcupado": {
                    "numeroAsiento": 4,
                    "codigoPasaje": "P-0042",
                    "fechaHoraRegistro": "2026-09-24T10:40:00"
                  }
                }
                """);

        var cliente = new ClienteApi(
            new HttpClient(manejador) { BaseAddress = new Uri("https://kataleya.test/") },
            new RegistroTecnicoFalso());

        var resImpresion = await cliente.RegistrarImpresionAsync("001", 12);
        Assert.True(resImpresion.Exito);

        var resReporte = await cliente.GenerarReporteAnualAsync(2024, "secreto");
        Assert.True(resReporte.Exito);
        Assert.Equal("kataleya-reporte-2024.pdf", resReporte.Datos!.NombreArchivo);

        var resDiferido = await cliente.RegistrarDiferidoAsync(
            new SolicitudDePasaje(
                1,
                4,
                "Luis",
                TipoDocumento.DNI,
                "70000001",
                null,
                "Huancayo",
                "Ica",
                false,
                null,
                null,
                [new PagoSolicitado(MedioPago.Efectivo, 120)],
                new NumeroDeBoleto("001", 15),
                new DateTime(2026, 9, 24, 10, 15, 0, DateTimeKind.Utc)));

        Assert.False(resDiferido.Exito);
        Assert.Equal("VAL-02", resDiferido.CodigoDeError);
        Assert.NotNull(resDiferido.AsientoOcupado);
        Assert.Equal(4, resDiferido.AsientoOcupado.NumeroAsiento);
        Assert.Equal("P-0042", resDiferido.AsientoOcupado.CodigoPasaje);
    }

    private static async Task<UnidadDeSalida> PrepararUnidadAsync(
        EscenarioDeConfiguracion escenario,
        DateTime? salidaUtc = null)
    {
        await escenario.Tarifas.FijarTarifaRegularAsync(Sentido.HuancayoIca, 120);
        var fechaSalida = salidaUtc ?? escenario.Reloj.Ahora.AddHours(6);
        return escenario.SembrarUnidad(Sentido.HuancayoIca, fechaSalida);
    }

    private sealed class AlmacenReporteFalso : IAlmacenDeCopias
    {
        public List<ArchivoProtegido> ReportesSubidos { get; } = [];
        public bool Fallar { get; set; }
        public bool EstaConfigurado => true;

        public Task SubirAsync(CopiaCifrada copia) => Task.CompletedTask;

        public Task<string> SubirReporteAnualAsync(ArchivoProtegido pdf)
        {
            if (Fallar)
            {
                throw new HttpRequestException("Drive no disponible.");
            }

            ReportesSubidos.Add(pdf);
            return Task.FromResult(pdf.NombreArchivo);
        }

        public Task BorrarLasViejasAsync(int conservar) => Task.CompletedTask;
    }

    private sealed class RegistroTecnicoFalso : IRegistroTecnico
    {
        public Task RegistrarAsync(ErrorTecnico error) => Task.CompletedTask;
    }

    private sealed class ManejadorV3Falso : HttpMessageHandler
    {
        private readonly Queue<(HttpStatusCode Estado, string Cuerpo)> _respuestas = new();

        public ManejadorV3Falso Encolar(HttpStatusCode estado, string cuerpo)
        {
            _respuestas.Enqueue((estado, cuerpo));
            return this;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var (estado, cuerpo) = _respuestas.Dequeue();
            return Task.FromResult(new HttpResponseMessage(estado)
            {
                Content = new StringContent(cuerpo, Encoding.UTF8, "application/json")
            });
        }
    }
}
