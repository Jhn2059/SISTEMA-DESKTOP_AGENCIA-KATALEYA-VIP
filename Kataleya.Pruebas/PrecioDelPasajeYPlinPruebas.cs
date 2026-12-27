using Kataleya.Aplicacion.Excepciones;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.ValueObjects;

namespace Kataleya.Pruebas;

// Corrección de la llamada del 25/12/2026: «Precio del pasaje» que se puede cambiar al registrar,
// «Paga ahora» (adelanto o pago completo), «Saldo» calculado con ese precio y Plin como medio.
public sealed class PrecioDelPasajePruebas
{
    [Fact]
    public async Task Reserva_con_precio_140_y_adelanto_70_por_Plin_deja_saldo_70()
    {
        var escenario = new EscenarioDeConfiguracion();
        var unidad = await PrepararUnidadAsync(escenario);

        var pasaje = await escenario.Ventas.RegistrarReservaAsync(
            Solicitud(unidad.Id, precio: 140, pagos: [new PagoSolicitado(MedioPago.Plin, 70)]));

        Assert.Equal(EstadoPasaje.ReservadoConAdelanto, pasaje.Estado);
        Assert.Equal(140, pasaje.Importe);
        Assert.Equal(70, pasaje.Pagado);
        Assert.Equal(70, pasaje.Saldo);
        Assert.Equal(120, pasaje.TarifaOriginal);
        Assert.True(pasaje.PrecioCambiado);
        Assert.Null(pasaje.Boleto);
        var pago = Assert.Single(escenario.PagosRepositorio.Pagos);
        Assert.Equal(MedioPago.Plin, pago.MedioDePago);
        Assert.Equal(70, pago.Monto);
    }

    [Fact]
    public async Task Precio_cambiado_queda_en_la_bitacora_con_la_tarifa_original()
    {
        var escenario = new EscenarioDeConfiguracion();
        var unidad = await PrepararUnidadAsync(escenario);

        await escenario.Ventas.RegistrarReservaAsync(
            Solicitud(unidad.Id, precio: 140, pagos: [new PagoSolicitado(MedioPago.Plin, 70)]));

        var registro = escenario.Bitacora.Registros[^1];
        Assert.Equal("Registrar reserva", registro.Operacion);
        Assert.NotNull(registro.ValorNuevo);
        Assert.Contains("\"precioCambiado\":true", registro.ValorNuevo);
        Assert.Contains("\"tarifaOriginal\":120", registro.ValorNuevo);
        Assert.Contains("Precio cambiado (tarifa S/ 120.00)", registro.ValorNuevo);
        Assert.Contains("\"plin\":70", registro.ValorNuevo);
    }

    [Fact]
    public async Task Venta_con_precio_150_pagado_completo_queda_pagada_con_boleto()
    {
        var escenario = new EscenarioDeConfiguracion();
        var unidad = await PrepararUnidadAsync(escenario);

        var pasaje = await escenario.Ventas.RegistrarVentaAsync(
            Solicitud(unidad.Id, precio: 150, pagos: [new PagoSolicitado(MedioPago.Efectivo, 150)]));

        Assert.Equal(EstadoPasaje.Pagado, pasaje.Estado);
        Assert.Equal(150, pasaje.Importe);
        Assert.Equal(150, pasaje.Pagado);
        Assert.Equal(0, pasaje.Saldo);
        Assert.NotNull(pasaje.Boleto);
    }

    [Fact]
    public async Task Sin_precio_escrito_se_usa_la_tarifa_vigente()
    {
        var escenario = new EscenarioDeConfiguracion();
        var unidad = await PrepararUnidadAsync(escenario);

        var pasaje = await escenario.Ventas.RegistrarReservaAsync(
            Solicitud(unidad.Id, pagos: [new PagoSolicitado(MedioPago.Yape, 50)]));

        Assert.Equal(120, pasaje.Importe);
        Assert.Equal(70, pasaje.Saldo);
        Assert.Null(pasaje.TarifaOriginal);
        Assert.False(pasaje.PrecioCambiado);
        Assert.Contains("\"precioCambiado\":false", escenario.Bitacora.Registros[^1].ValorNuevo);
    }

    [Fact]
    public async Task Precio_igual_a_la_tarifa_no_se_marca_como_cambiado()
    {
        var escenario = new EscenarioDeConfiguracion();
        var unidad = await PrepararUnidadAsync(escenario);

        var pasaje = await escenario.Ventas.RegistrarReservaAsync(
            Solicitud(unidad.Id, precio: 120.00m));

        Assert.Equal(120, pasaje.Importe);
        Assert.Null(pasaje.TarifaOriginal);
        Assert.False(pasaje.PrecioCambiado);
    }

    [Fact]
    public async Task Reserva_sin_adelanto_con_precio_cambiado_deja_todo_el_saldo()
    {
        var escenario = new EscenarioDeConfiguracion();
        var unidad = await PrepararUnidadAsync(escenario);

        var pasaje = await escenario.Ventas.RegistrarReservaAsync(
            Solicitud(unidad.Id, precio: 130));

        Assert.Equal(EstadoPasaje.Reservado, pasaje.Estado);
        Assert.Equal(130, pasaje.Importe);
        Assert.Equal(0, pasaje.Pagado);
        Assert.Equal(130, pasaje.Saldo);
        Assert.Empty(escenario.PagosRepositorio.Pagos);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("10.555")]
    [InlineData("1000000")]
    public async Task Precio_no_valido_no_se_guarda(string texto)
    {
        var escenario = new EscenarioDeConfiguracion();
        var unidad = await PrepararUnidadAsync(escenario);
        var precio = decimal.Parse(texto, System.Globalization.CultureInfo.InvariantCulture);

        var excepcion = await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => escenario.Ventas.RegistrarReservaAsync(Solicitud(unidad.Id, precio: precio)));

        Assert.Equal("importe", excepcion.Campo);
        Assert.Equal(Pasaje.MensajePrecioNoValido, excepcion.Message);
        Assert.Empty(escenario.PasajesRepositorio.Pasajes);
    }

    [Fact]
    public async Task Paga_ahora_mayor_que_el_precio_no_se_guarda()
    {
        var escenario = new EscenarioDeConfiguracion();
        var unidad = await PrepararUnidadAsync(escenario);

        var excepcion = await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => escenario.Ventas.RegistrarReservaAsync(
                Solicitud(unidad.Id, precio: 140, pagos: [new PagoSolicitado(MedioPago.Plin, 150)])));

        Assert.Equal("PAG-01", excepcion.Codigo);
        Assert.Equal("pagos", excepcion.Campo);
        Assert.Equal(
            "Paga ahora (S/ 150.00) es mayor que el precio del pasaje (S/ 140.00). Corrija el monto.",
            excepcion.Message);
        Assert.Empty(escenario.PasajesRepositorio.Pasajes);
        Assert.Empty(escenario.PagosRepositorio.Pagos);
    }

    [Fact]
    public async Task Reserva_con_paga_ahora_igual_al_precio_pide_registrarla_como_venta()
    {
        var escenario = new EscenarioDeConfiguracion();
        var unidad = await PrepararUnidadAsync(escenario);

        var excepcion = await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => escenario.Ventas.RegistrarReservaAsync(
                Solicitud(unidad.Id, precio: 140, pagos: [new PagoSolicitado(MedioPago.Efectivo, 140)])));

        Assert.Equal("pagos", excepcion.Campo);
        Assert.Contains("Regístrelo como venta", excepcion.Message);
        Assert.Empty(escenario.PasajesRepositorio.Pasajes);
    }

    [Fact]
    public async Task Venta_con_paga_ahora_menor_que_el_precio_cambiado_indica_lo_que_falta()
    {
        var escenario = new EscenarioDeConfiguracion();
        var unidad = await PrepararUnidadAsync(escenario);

        var excepcion = await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => escenario.Ventas.RegistrarVentaAsync(
                Solicitud(unidad.Id, precio: 140, pagos: [new PagoSolicitado(MedioPago.Efectivo, 120)])));

        Assert.Equal("PAG-02", excepcion.Codigo);
        Assert.Contains("Falta S/ 20.00 para completar el precio del pasaje.", excepcion.Message);
        Assert.Empty(escenario.PasajesRepositorio.Pasajes);
    }

    [Fact]
    public async Task Diferido_con_precio_cambiado_exige_pagos_por_ese_precio()
    {
        var escenario = new EscenarioDeConfiguracion();
        var unidad = await PrepararUnidadAsync(escenario);

        var pasaje = await escenario.Ventas.RegistrarDiferidoAsync(
            SolicitudDiferida(unidad.Id, precio: 140, pagos: [new PagoSolicitado(MedioPago.Plin, 140)]));

        Assert.Equal(EstadoPasaje.Pagado, pasaje.Estado);
        Assert.Equal(140, pasaje.Importe);
        Assert.Equal(0, pasaje.Saldo);
        Assert.Equal(120, pasaje.TarifaOriginal);

        var otro = new EscenarioDeConfiguracion();
        var unidadDelOtro = await PrepararUnidadAsync(otro);
        var excepcion = await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => otro.Ventas.RegistrarDiferidoAsync(
                SolicitudDiferida(unidadDelOtro.Id, precio: 140, pagos: [new PagoSolicitado(MedioPago.Efectivo, 120)])));
        Assert.Equal("pagos", excepcion.Campo);
        Assert.Contains("Deben sumar S/ 140.00 y suman S/ 120.00.", excepcion.Message);
    }

    [Fact]
    public async Task Modificar_un_pasaje_conserva_su_precio_y_la_tarifa_original()
    {
        var escenario = new EscenarioDeConfiguracion();
        var unidad = await PrepararUnidadAsync(escenario);
        var reserva = await escenario.Ventas.RegistrarReservaAsync(
            Solicitud(unidad.Id, precio: 140, pagos: [new PagoSolicitado(MedioPago.Plin, 70)]));

        var resultado = await escenario.Gestion.ModificarAsync(
            reserva.Id,
            new SolicitudDeModificacionDePasaje(NombrePasajero: "Pasajero editado"));

        Assert.Equal(140, resultado.Pasaje.Importe);
        Assert.Equal(70, resultado.Pasaje.Saldo);
        Assert.Equal(120, resultado.Pasaje.TarifaOriginal);
        Assert.True(resultado.Pasaje.PrecioCambiado);
    }

    internal static async Task<UnidadDeSalida> PrepararUnidadAsync(EscenarioDeConfiguracion escenario)
    {
        await escenario.Tarifas.FijarTarifaRegularAsync(Sentido.HuancayoIca, 120);

        return escenario.SembrarUnidad(
            Sentido.HuancayoIca,
            new DateTime(2026, 10, 30, 13, 0, 0, DateTimeKind.Utc));
    }

    internal static SolicitudDePasaje Solicitud(
        long unidadDeSalidaId,
        decimal? precio = null,
        IReadOnlyList<PagoSolicitado>? pagos = null,
        int asiento = 1) =>
        new(
            unidadDeSalidaId,
            asiento,
            "Pasajero de prueba",
            TipoDocumento.DNI,
            "12345678",
            null,
            "Huancayo",
            "Ica",
            false,
            null,
            null,
            pagos,
            ImporteAcordado: precio);

    private static SolicitudDePasaje SolicitudDiferida(
        long unidadDeSalidaId,
        decimal? precio,
        IReadOnlyList<PagoSolicitado> pagos) =>
        new(
            unidadDeSalidaId,
            1,
            "Pasajero de prueba",
            TipoDocumento.DNI,
            "12345678",
            null,
            "Huancayo",
            "Ica",
            false,
            null,
            null,
            pagos,
            new NumeroDeBoleto("001", 152),
            new DateTime(2026, 10, 30, 8, 0, 0, DateTimeKind.Utc),
            ImporteAcordado: precio);
}

public sealed class PagosConPlinPruebas
{
    private static readonly DateOnly Desde = new(2026, 10, 1);
    private static readonly DateOnly Hasta = new(2026, 10, 31);

    [Fact]
    public async Task Cobro_del_saldo_por_Plin_completa_el_precio_cambiado_y_emite_boleto()
    {
        var escenario = new EscenarioDeConfiguracion();
        var unidad = await PrecioDelPasajePruebas.PrepararUnidadAsync(escenario);
        var reserva = await escenario.Ventas.RegistrarReservaAsync(
            PrecioDelPasajePruebas.Solicitud(
                unidad.Id,
                precio: 140,
                pagos: [new PagoSolicitado(MedioPago.Plin, 70)]));

        var pasaje = await escenario.Cobros.RegistrarCobroDelSaldoAsync(
            reserva.Id,
            [new PagoSolicitado(MedioPago.Plin, 70)]);

        Assert.Equal(EstadoPasaje.Pagado, pasaje.Estado);
        Assert.Equal(140, pasaje.Pagado);
        Assert.Equal(0, pasaje.Saldo);
        Assert.NotNull(pasaje.Boleto);
        Assert.Contains("\"plin\":70", escenario.Bitacora.Registros[^1].ValorNuevo);
    }

    [Fact]
    public async Task Cobro_mayor_que_el_saldo_del_precio_cambiado_no_se_guarda()
    {
        var escenario = new EscenarioDeConfiguracion();
        var unidad = await PrecioDelPasajePruebas.PrepararUnidadAsync(escenario);
        var reserva = await escenario.Ventas.RegistrarReservaAsync(
            PrecioDelPasajePruebas.Solicitud(
                unidad.Id,
                precio: 140,
                pagos: [new PagoSolicitado(MedioPago.Plin, 70)]));

        var excepcion = await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => escenario.Cobros.RegistrarCobroDelSaldoAsync(
                reserva.Id,
                [new PagoSolicitado(MedioPago.Efectivo, 80)]));

        Assert.Equal("PAG-01", excepcion.Codigo);
        Assert.Contains("(S/ 70.00)", excepcion.Message);
        Assert.Single(escenario.PagosRepositorio.Pagos);
    }

    [Fact]
    public async Task Venta_con_Efectivo_y_Plin_queda_pagada()
    {
        var escenario = new EscenarioDeConfiguracion();
        var unidad = await PrecioDelPasajePruebas.PrepararUnidadAsync(escenario);

        var pasaje = await escenario.Ventas.RegistrarVentaAsync(
            PrecioDelPasajePruebas.Solicitud(
                unidad.Id,
                precio: 140,
                pagos:
                [
                    new PagoSolicitado(MedioPago.Efectivo, 40),
                    new PagoSolicitado(MedioPago.Plin, 100)
                ]));

        Assert.Equal(EstadoPasaje.Pagado, pasaje.Estado);
        Assert.Equal(0, pasaje.Saldo);
        Assert.Equal(2, escenario.PagosRepositorio.Pagos.Count);
    }

    [Fact]
    public async Task Tres_medios_en_un_solo_pago_no_se_admiten()
    {
        var escenario = new EscenarioDeConfiguracion();
        var unidad = await PrecioDelPasajePruebas.PrepararUnidadAsync(escenario);

        var excepcion = await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => escenario.Ventas.RegistrarVentaAsync(
                PrecioDelPasajePruebas.Solicitud(
                    unidad.Id,
                    pagos:
                    [
                        new PagoSolicitado(MedioPago.Efectivo, 40),
                        new PagoSolicitado(MedioPago.Yape, 40),
                        new PagoSolicitado(MedioPago.Plin, 40)
                    ])));

        Assert.Equal("pagos", excepcion.Campo);
        Assert.Equal("Use uno o dos medios de pago: Efectivo, Yape o Plin.", excepcion.Message);
        Assert.Empty(escenario.PasajesRepositorio.Pasajes);
    }

    [Fact]
    public async Task Tarjeta_sigue_sin_admitirse()
    {
        var escenario = new EscenarioDeConfiguracion();
        var unidad = await PrecioDelPasajePruebas.PrepararUnidadAsync(escenario);

        var excepcion = await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => escenario.Ventas.RegistrarReservaAsync(
                PrecioDelPasajePruebas.Solicitud(
                    unidad.Id,
                    pagos: [new PagoSolicitado(MedioPago.Tarjeta, 50)])));

        Assert.Equal("Elija Efectivo, Yape o Plin.", excepcion.Message);
    }

    [Fact]
    public async Task Anular_un_pasaje_pagado_por_Plin_devuelve_por_Yape()
    {
        var escenario = new EscenarioDeConfiguracion();
        var unidad = await PrecioDelPasajePruebas.PrepararUnidadAsync(escenario);
        var reserva = await escenario.Ventas.RegistrarReservaAsync(
            PrecioDelPasajePruebas.Solicitud(
                unidad.Id,
                precio: 140,
                pagos: [new PagoSolicitado(MedioPago.Plin, 70)]));

        var pasaje = await escenario.Gestion.AnularAsync(
            reserva.Id,
            new SolicitudDeAnulacionDePasaje("El pasajero canceló su viaje."));

        var devolucion = Assert.Single(
            pasaje.Pagos,
            pago => pago.Tipo == TipoDeMovimiento.Devolucion);
        Assert.Equal(70, devolucion.Monto);
        Assert.Equal(MedioPago.Yape, devolucion.MedioDePago);
    }

    [Fact]
    public async Task Grupo_pagado_por_Plin_queda_pagado()
    {
        var escenario = new EscenarioDeConfiguracion();

        var grupo = await escenario.Ventas.RegistrarGrupoAsync(new SolicitudDeGrupo(
            "Huancayo",
            "Ica",
            "Terminal principal",
            new DateTime(2026, 11, 2, 13, 0, 0, DateTimeKind.Unspecified),
            300,
            null,
            [2],
            [
                new IntegranteDeGrupo("Integrante 1", TipoDocumento.DNI, "12345671", true),
                new IntegranteDeGrupo("Integrante 2", TipoDocumento.DNI, "12345672", false)
            ],
            [
                new PagoSolicitado(MedioPago.Efectivo, 100),
                new PagoSolicitado(MedioPago.Plin, 200)
            ]));

        Assert.Equal(300, grupo.Pagado);
        Assert.Equal(0, grupo.Saldo);
        Assert.Contains("\"plin\":200", escenario.Bitacora.Registros[^1].ValorNuevo);
    }

    [Fact]
    public async Task Cuadre_suma_Plin_aparte_y_en_el_total()
    {
        var escenario = new EscenarioDeConfiguracion();
        escenario.PagosRepositorio.MovimientosDeCuadre.Add(Movimiento(1, 100, MedioPago.Efectivo));
        escenario.PagosRepositorio.MovimientosDeCuadre.Add(Movimiento(2, 30, MedioPago.Yape));
        escenario.PagosRepositorio.MovimientosDeCuadre.Add(Movimiento(3, 70, MedioPago.Plin));

        var cuadre = await escenario.Cuadre.ObtenerAsync(new ConsultaDeCuadre(Desde, Hasta));

        Assert.Equal(100, cuadre.Totales.CobradoEfectivo);
        Assert.Equal(30, cuadre.Totales.CobradoYape);
        Assert.Equal(70, cuadre.Totales.CobradoPlin);
        Assert.Equal(200, cuadre.Totales.TotalNeto);
        var emisor = Assert.Single(cuadre.Emisores);
        Assert.Equal(70, emisor.Totales.CobradoPlin);
        Assert.Equal(200, emisor.Totales.TotalNeto);
    }

    [Fact]
    public void Precio_valido_admite_hasta_dos_decimales()
    {
        Assert.True(Pasaje.EsPrecioValido(140m));
        Assert.True(Pasaje.EsPrecioValido(0.01m));
        Assert.True(Pasaje.EsPrecioValido(999999.99m));
        Assert.False(Pasaje.EsPrecioValido(0m));
        Assert.False(Pasaje.EsPrecioValido(-1m));
        Assert.False(Pasaje.EsPrecioValido(10.555m));
        Assert.False(Pasaje.EsPrecioValido(1000000m));
    }

    private static MovimientoDeCuadre Movimiento(long pagoId, decimal monto, MedioPago medio) =>
        new(
            pagoId,
            pagoId,
            null,
            new DateTime(2026, 10, 15, 15, 0, 0, DateTimeKind.Utc),
            monto,
            medio,
            TipoDeMovimiento.Pago,
            1,
            "Administradora",
            1,
            "Administradora",
            "Pasajero",
            "12345678",
            1,
            "Huancayo",
            "Ica",
            new DateTime(2026, 10, 20, 13, 0, 0, DateTimeKind.Utc),
            120,
            EstadoPasaje.Pagado,
            null,
            null,
            null);
}
