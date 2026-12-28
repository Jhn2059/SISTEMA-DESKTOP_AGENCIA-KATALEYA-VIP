using Kataleya.Aplicacion.Excepciones;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;

namespace Kataleya.Pruebas;

public sealed class ServicioGruposPruebas
{
    private static readonly DateTime FechaDelGrupo =
        new(2026, 11, 2, 13, 0, 0, DateTimeKind.Unspecified);

    [Fact]
    public async Task Grupo_pagado_emite_un_solo_boleto_del_responsable()
    {
        var escenario = new EscenarioDeConfiguracion();

        var grupo = await escenario.Ventas.RegistrarGrupoAsync(
            Solicitud(monto: 300, medio: MedioPago.Efectivo));

        Assert.True(grupo.Id > 0);
        Assert.Equal("G0001", grupo.Codigo);
        Assert.Equal(2, grupo.Pasajes.Count);
        Assert.All(grupo.Pasajes, pasaje =>
        {
            Assert.Null(pasaje.UnidadDeSalidaId);
            Assert.Null(pasaje.NumeroAsiento);
            Assert.Equal(grupo.Id, pasaje.GrupoId);
            Assert.Equal("G0001", pasaje.CodigoDeGrupo);
            Assert.Equal(300, pasaje.Importe);
            Assert.Equal(300, pasaje.Pagado);
            Assert.Equal(0, pasaje.Saldo);
            Assert.Equal(EstadoPasaje.Pagado, pasaje.Estado);
        });
        var responsable = Assert.Single(grupo.Pasajes, pasaje => pasaje.EsResponsable);
        Assert.NotNull(responsable.Boleto);
        Assert.All(
            grupo.Pasajes.Where(pasaje => !pasaje.EsResponsable),
            pasaje => Assert.Null(pasaje.Boleto));
        Assert.Equal(300, grupo.Pagado);
        Assert.Equal(0, grupo.Saldo);
        Assert.Equal(EstadoPasaje.Pagado, grupo.Estado);
        Assert.Single(grupo.Unidades);
        Assert.Null(grupo.Unidades[0].Sentido);
        Assert.Single(escenario.BoletosRepositorio.Boletos);
        var pago = Assert.Single(escenario.PagosRepositorio.Pagos);
        Assert.Null(pago.PasajeId);
        Assert.Equal(grupo.Id, pago.GrupoId);
        Assert.Equal(TipoDeMovimiento.Pago, pago.Tipo);
        Assert.Equal("Registrar grupo", escenario.Bitacora.Registros[^1].Operacion);
        Assert.Null(escenario.Bitacora.Registros[^1].PasajeId);
    }

    [Fact]
    public async Task Grupo_pagado_con_efectivo_y_yape_registra_un_pago_por_medio()
    {
        var escenario = new EscenarioDeConfiguracion();

        var grupo = await escenario.Ventas.RegistrarGrupoAsync(
            Solicitud(pagos:
            [
                new PagoSolicitado(MedioPago.Efectivo, 200),
                new PagoSolicitado(MedioPago.Yape, 100)
            ]));

        Assert.Equal(2, escenario.PagosRepositorio.Pagos.Count);
        Assert.All(
            escenario.PagosRepositorio.Pagos,
            pago => Assert.Equal(TipoDeMovimiento.Pago, pago.Tipo));
        Assert.Equal(300, grupo.Pagado);
        Assert.Equal(EstadoPasaje.Pagado, grupo.Estado);
        Assert.Single(escenario.BoletosRepositorio.Boletos);
    }

    [Fact]
    public async Task Grupo_sin_pago_queda_reservado_sin_boletos()
    {
        var escenario = new EscenarioDeConfiguracion();

        var grupo = await escenario.Ventas.RegistrarGrupoAsync(Solicitud());

        Assert.Equal(EstadoPasaje.Reservado, grupo.Estado);
        Assert.All(grupo.Pasajes, pasaje =>
        {
            Assert.Equal(EstadoPasaje.Reservado, pasaje.Estado);
            Assert.Null(pasaje.Boleto);
        });
        Assert.Empty(escenario.PagosRepositorio.Pagos);
        Assert.Empty(escenario.BoletosRepositorio.Boletos);
    }

    [Fact]
    public async Task Un_grupo_reservado_se_cobra_despues_completo_y_una_sola_vez()
    {
        var escenario = new EscenarioDeConfiguracion();
        var reservado = await escenario.Ventas.RegistrarGrupoAsync(Solicitud());

        var parcial = await Assert.ThrowsAsync<ReglaDeNegocioException>(() =>
            escenario.Ventas.CobrarGrupoAsync(reservado.Id, [new PagoSolicitado(MedioPago.Yape, 100)]));
        Assert.Equal("PAG-02", parcial.Codigo);
        var demas = await Assert.ThrowsAsync<ReglaDeNegocioException>(() =>
            escenario.Ventas.CobrarGrupoAsync(reservado.Id, [new PagoSolicitado(MedioPago.Yape, 301)]));
        Assert.Equal("PAG-01", demas.Codigo);
        await Assert.ThrowsAsync<ReglaDeNegocioException>(() => escenario.Ventas.CobrarGrupoAsync(reservado.Id, []));
        Assert.Empty(escenario.PagosRepositorio.Pagos);

        var pagado = await escenario.Ventas.CobrarGrupoAsync(
            reservado.Id,
            [new PagoSolicitado(MedioPago.Efectivo, 100), new PagoSolicitado(MedioPago.Plin, 200)]);

        Assert.NotNull(pagado);
        Assert.Equal(0, pagado.Saldo);
        Assert.All(pagado.Pasajes, pasaje => Assert.Equal(EstadoPasaje.Pagado, pasaje.Estado));
        Assert.Single(escenario.BoletosRepositorio.Boletos);
        Assert.All(escenario.PagosRepositorio.Pagos, pago => Assert.Equal(reservado.Id, pago.GrupoId));
        Assert.Equal("Cobrar saldo del grupo", escenario.Bitacora.Registros[^1].Operacion);
        await Assert.ThrowsAsync<ReglaDeNegocioException>(() =>
            escenario.Ventas.CobrarGrupoAsync(reservado.Id, [new PagoSolicitado(MedioPago.Yape, 300)]));
        Assert.Null(await escenario.Ventas.CobrarGrupoAsync(999, [new PagoSolicitado(MedioPago.Yape, 300)]));
    }

    [Fact]
    public async Task Grupo_exige_al_menos_dos_integrantes()
    {
        var escenario = new EscenarioDeConfiguracion();

        var excepcion = await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => escenario.Ventas.RegistrarGrupoAsync(
                Solicitud(integrantes: [Integrante(1, responsable: true)])));

        Assert.Equal("integrantes", excepcion.Campo);
        Assert.Contains("al menos dos integrantes", excepcion.Message);
        Assert.Empty(escenario.GruposRepositorio.Grupos);
    }

    [Fact]
    public async Task Grupo_exige_un_unico_responsable()
    {
        var escenario = new EscenarioDeConfiguracion();

        var excepcion = await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => escenario.Ventas.RegistrarGrupoAsync(Solicitud(
                integrantes:
                [
                    Integrante(1, responsable: true),
                    Integrante(2, responsable: true)
                ])));

        Assert.Equal("responsable", excepcion.Campo);
        Assert.Empty(escenario.GruposRepositorio.Grupos);
    }

    [Fact]
    public async Task Grupo_rechaza_pago_parcial()
    {
        var escenario = new EscenarioDeConfiguracion();

        var excepcion = await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => escenario.Ventas.RegistrarGrupoAsync(
                Solicitud(monto: 100, medio: MedioPago.Yape)));

        Assert.Equal("pagos", excepcion.Campo);
        Assert.Contains("Falta S/ 200.00", excepcion.Message);
        Assert.Empty(escenario.GruposRepositorio.Grupos);
        Assert.Empty(escenario.PagosRepositorio.Pagos);
    }

    [Fact]
    public async Task Grupo_rechaza_capacidad_insuficiente()
    {
        var escenario = new EscenarioDeConfiguracion();

        var excepcion = await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => escenario.Ventas.RegistrarGrupoAsync(Solicitud(
                tipos: [1],
                integrantes:
                [
                    Integrante(1, responsable: true),
                    Integrante(2),
                    Integrante(3),
                    Integrante(4),
                    Integrante(5)
                ])));

        Assert.Equal("tiposDeVehiculo", excepcion.Campo);
        Assert.Contains("5 integrantes y 4 asientos", excepcion.Message);
        Assert.Empty(escenario.GruposRepositorio.Grupos);
    }

    [Fact]
    public async Task Grupo_rechaza_fecha_fuera_de_siete_dias()
    {
        var escenario = new EscenarioDeConfiguracion();

        var excepcion = await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => escenario.Ventas.RegistrarGrupoAsync(Solicitud(
                fecha: new DateTime(2026, 11, 10, 13, 0, 0, DateTimeKind.Unspecified))));

        Assert.Equal("fechaHoraSalida", excepcion.Campo);
        Assert.Empty(escenario.GruposRepositorio.Grupos);
    }

    [Fact]
    public async Task Grupo_rechaza_documento_invalido_del_integrante()
    {
        var escenario = new EscenarioDeConfiguracion();

        var excepcion = await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => escenario.Ventas.RegistrarGrupoAsync(Solicitud(
                integrantes:
                [
                    Integrante(1, responsable: true, documento: "1234-5678"),
                    Integrante(2)
                ])));

        Assert.Equal("integrantes[0].numeroDocumento", excepcion.Campo);
        Assert.Empty(escenario.GruposRepositorio.Grupos);
    }

    [Fact]
    public async Task Grupo_rechaza_precio_no_positivo()
    {
        var escenario = new EscenarioDeConfiguracion();

        var excepcion = await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => escenario.Ventas.RegistrarGrupoAsync(Solicitud(precio: 0)));

        Assert.Equal("precioAcordado", excepcion.Campo);
        Assert.Empty(escenario.GruposRepositorio.Grupos);
    }

    [Fact]
    public async Task Grupo_idempotente_no_duplica_datos()
    {
        var escenario = new EscenarioDeConfiguracion();
        escenario.Contexto.ClaveDeOperacion = Guid.NewGuid();
        var solicitud = Solicitud(monto: 300, medio: MedioPago.Efectivo);

        var primera = await escenario.Ventas.RegistrarGrupoAsync(solicitud);
        var segunda = await escenario.Ventas.RegistrarGrupoAsync(solicitud);

        Assert.Equal(primera.Id, segunda.Id);
        Assert.Equal(primera.Codigo, segunda.Codigo);
        Assert.Single(escenario.GruposRepositorio.Grupos);
        Assert.Equal(2, escenario.PasajesRepositorio.Pasajes.Count);
        Assert.Single(escenario.PagosRepositorio.Pagos);
        Assert.Single(escenario.BoletosRepositorio.Boletos);
        Assert.Equal(300, segunda.Pagado);
    }

    [Fact]
    public async Task Un_pasaje_de_grupo_no_admite_cobros_sueltos()
    {
        var escenario = new EscenarioDeConfiguracion();
        var grupo = await escenario.Ventas.RegistrarGrupoAsync(Solicitud());

        var excepcion = await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => escenario.Cobros.RegistrarCobroDelSaldoAsync(
                grupo.Pasajes[0].Id,
                [new PagoSolicitado(MedioPago.Efectivo, 100)]));

        Assert.Equal("pasajeId", excepcion.Campo);
    }

    [Fact]
    public async Task Grupo_sin_tipos_usa_auto_de_4()
    {
        var escenario = new EscenarioDeConfiguracion();

        var grupo = await escenario.Ventas.RegistrarGrupoAsync(Solicitud(tipos: []));

        var unidad = Assert.Single(grupo.Unidades);
        Assert.Equal(1, unidad.Numero);
        Assert.Equal((short)1, unidad.TipoVehiculoId);
    }

    [Fact]
    public async Task Grupo_permite_destino_libre_y_telefono_opcional()
    {
        var escenario = new EscenarioDeConfiguracion();

        var grupo = await escenario.Ventas.RegistrarGrupoAsync(Solicitud(
            destino: "Arequipa",
            telefono: null));

        Assert.Equal("Arequipa", grupo.Destino);
        Assert.Null(grupo.TelefonoContacto);
    }

    [Fact]
    public async Task Modificar_grupo_conserva_precio_y_agrega_unidad()
    {
        var escenario = new EscenarioDeConfiguracion();
        var grupo = await escenario.Ventas.RegistrarGrupoAsync(Solicitud(
            tipos: [1],
            integrantes:
            [
                Integrante(1, responsable: true),
                Integrante(2)
            ]));

        var modificado = await escenario.Gestion.ModificarGrupoAsync(
            grupo.Id,
            Solicitud(
                precio: 300,
                tipos: [1, 1],
                integrantes:
                [
                    Integrante(1, responsable: true),
                    Integrante(2),
                    Integrante(3)
                ]));

        Assert.Equal(300, modificado.PrecioAcordado);
        Assert.Equal(2, modificado.Unidades.Count);
        Assert.Equal(3, modificado.Pasajes.Count);
        Assert.Equal(2, escenario.UnidadesSalidaRepositorio.Unidades.Count);
        Assert.Equal("Modificar grupo", escenario.Bitacora.Registros[^1].Operacion);
    }

    [Fact]
    public async Task Modificar_grupo_rechaza_dejar_menos_asientos_que_integrantes()
    {
        var escenario = new EscenarioDeConfiguracion();
        var grupo = await escenario.Ventas.RegistrarGrupoAsync(Solicitud(
            tipos: [2],
            integrantes:
            [
                Integrante(1, responsable: true),
                Integrante(2)
            ]));

        var excepcion = await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => escenario.Gestion.ModificarGrupoAsync(
                grupo.Id,
                Solicitud(
                    tipos: [1],
                    integrantes:
                    [
                        Integrante(1, responsable: true),
                        Integrante(2),
                        Integrante(3),
                        Integrante(4),
                        Integrante(5)
                    ])));

        Assert.Equal("tiposDeVehiculo", excepcion.Campo);
        Assert.Equal("VAL-04", excepcion.Codigo);
    }

    [Fact]
    public async Task No_se_presento_se_marca_por_integrante_del_grupo()
    {
        var escenario = new EscenarioDeConfiguracion();
        var grupo = await escenario.Ventas.RegistrarGrupoAsync(Solicitud());
        var responsable = grupo.Pasajes.First(pasaje => pasaje.EsResponsable);
        var acompanante = grupo.Pasajes.First(pasaje => !pasaje.EsResponsable);
        escenario.Reloj.Ahora = new DateTime(2026, 11, 2, 19, 0, 0, DateTimeKind.Utc);

        var actualizado = await escenario.Gestion.MarcarNoSePresentoAsync(acompanante.Id);

        Assert.Equal(EstadoPasaje.NoSePresento, actualizado.Estado);
        Assert.Equal(
            EstadoPasaje.Reservado,
            escenario.PasajesRepositorio.Pasajes
                .Single(pasaje => pasaje.Id == responsable.Id)
                .Estado);
        Assert.Equal(
            EstadoPasaje.NoSePresento,
            escenario.PasajesRepositorio.Pasajes
                .Single(pasaje => pasaje.Id == acompanante.Id)
                .Estado);
        var registro = escenario.Bitacora.Registros[^1];
        Assert.Equal("Marcar no se presentó", registro.Operacion);
        Assert.Equal(acompanante.Id, registro.PasajeId);
    }

    [Fact]
    public async Task Modificar_grupo_rechaza_quitar_integrantes()
    {
        var escenario = new EscenarioDeConfiguracion();
        var grupo = await escenario.Ventas.RegistrarGrupoAsync(Solicitud());

        var excepcion = await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => escenario.Gestion.ModificarGrupoAsync(
                grupo.Id,
                Solicitud(integrantes: [Integrante(1, responsable: true)])));

        Assert.Equal("integrantes", excepcion.Campo);
    }

    private static readonly SolicitudDeCancelacionDeGrupo ConMotivo = new("El grupo ya no viaja.");

    [Fact]
    public async Task Cancelar_grupo_con_aviso_devuelve_todo_y_libera_sus_unidades()
    {
        var escenario = new EscenarioDeConfiguracion();
        var grupo = await escenario.Ventas.RegistrarGrupoAsync(Solicitud(monto: 300));
        escenario.Reloj.Ahora = FechaUtc(grupo).AddHours(-3);

        var cancelado = await escenario.Gestion.CancelarGrupoAsync(grupo.Id, ConMotivo);

        Assert.True(cancelado.EstaCancelado);
        Assert.Equal(EstadoPasaje.Anulado, cancelado.Estado);
        Assert.Equal(0, cancelado.Pagado);
        Assert.Equal(0, cancelado.Saldo);
        Assert.All(cancelado.Pasajes, pasaje => Assert.Equal("El grupo ya no viaja.", pasaje.MotivoDeAnulacion));
        Assert.Empty(escenario.UnidadesSalidaRepositorio.Unidades);
        Assert.Equal("Cancelar grupo", escenario.Bitacora.Registros[^1].Operacion);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(120.5)]
    [InlineData(300)]
    public async Task Cancelar_grupo_a_destiempo_devuelve_lo_que_indica_la_agencia(decimal monto)
    {
        var escenario = new EscenarioDeConfiguracion();
        var grupo = await escenario.Ventas.RegistrarGrupoAsync(Solicitud(monto: 300));
        escenario.Reloj.Ahora = FechaUtc(grupo).AddHours(-2);

        var cancelado = await escenario.Gestion.CancelarGrupoAsync(
            grupo.Id, ConMotivo with { MontoADevolver = monto });

        Assert.Equal(300 - monto, cancelado.Pagado);
        Assert.Equal(0, cancelado.Saldo);
        Assert.Equal(monto > 0 ? 1 : 0, cancelado.Pagos.Count(pago => pago.EsDevolucion));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(-1.0)]
    [InlineData(300.01)]
    [InlineData(10.005)]
    public async Task Cancelar_grupo_a_destiempo_exige_un_monto_valido(double? monto)
    {
        var escenario = new EscenarioDeConfiguracion();
        var grupo = await escenario.Ventas.RegistrarGrupoAsync(Solicitud(monto: 300));
        escenario.Reloj.Ahora = FechaUtc(grupo).AddHours(-2);

        var excepcion = await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => escenario.Gestion.CancelarGrupoAsync(
                grupo.Id, ConMotivo with { MontoADevolver = (decimal?)monto }));

        Assert.Equal("montoADevolver", excepcion.Campo);
        Assert.All(escenario.PasajesRepositorio.Pasajes, pasaje => Assert.Equal(EstadoPasaje.Pagado, pasaje.Estado));
    }

    [Fact]
    public async Task Cancelar_grupo_con_aviso_no_retiene_dinero()
    {
        var escenario = new EscenarioDeConfiguracion();
        var grupo = await escenario.Ventas.RegistrarGrupoAsync(Solicitud(monto: 300));

        var excepcion = await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => escenario.Gestion.CancelarGrupoAsync(
                grupo.Id, ConMotivo with { MontoADevolver = 100 }));

        Assert.Equal("montoADevolver", excepcion.Campo);
    }

    [Fact]
    public async Task Cancelar_grupo_reservado_sin_pagos_no_registra_devolucion()
    {
        var escenario = new EscenarioDeConfiguracion();
        var grupo = await escenario.Ventas.RegistrarGrupoAsync(Solicitud());
        escenario.Reloj.Ahora = FechaUtc(grupo).AddHours(-1);

        var cancelado = await escenario.Gestion.CancelarGrupoAsync(grupo.Id, ConMotivo);

        Assert.True(cancelado.EstaCancelado);
        Assert.Empty(escenario.PagosRepositorio.Pagos);
    }

    [Fact]
    public async Task Cancelar_grupo_exige_motivo_y_se_hace_una_sola_vez_antes_de_la_salida()
    {
        var escenario = new EscenarioDeConfiguracion();
        var grupo = await escenario.Ventas.RegistrarGrupoAsync(Solicitud());

        Task<ReglaDeNegocioException> Rechaza(SolicitudDeCancelacionDeGrupo solicitud) =>
            Assert.ThrowsAsync<ReglaDeNegocioException>(
                () => escenario.Gestion.CancelarGrupoAsync(grupo.Id, solicitud));

        Assert.Equal("motivo", (await Rechaza(new("  "))).Campo);

        var antes = escenario.Reloj.Ahora;
        escenario.Reloj.Ahora = FechaUtc(grupo);
        Assert.Equal("fechaHoraSalida", (await Rechaza(ConMotivo)).Campo);

        escenario.Reloj.Ahora = antes;
        await escenario.Gestion.CancelarGrupoAsync(grupo.Id, ConMotivo);
        Assert.Equal("estado", (await Rechaza(ConMotivo)).Campo);

        var alModificar = await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => escenario.Gestion.ModificarGrupoAsync(grupo.Id, Solicitud()));
        Assert.Equal("estado", alModificar.Campo);
    }

    private static DateTime FechaUtc(Kataleya.Dominio.Entities.Grupo grupo) => grupo.FechaHoraSalida;

    private static SolicitudDeGrupo Solicitud(
        DateTime? fecha = null,
        decimal precio = 300,
        IReadOnlyList<short>? tipos = null,
        IReadOnlyList<IntegranteDeGrupo>? integrantes = null,
        decimal? monto = null,
        MedioPago? medio = null,
        IReadOnlyList<PagoSolicitado>? pagos = null,
        string destino = "Lima",
        string? telefono = "987654321") =>
        new(
            "Huancayo",
            destino,
            "Terminal principal",
            fecha ?? FechaDelGrupo,
            precio,
            telefono,
            tipos ?? [2],
            integrantes ??
            [
                Integrante(1, responsable: true),
                Integrante(2)
            ],
            pagos ??
            (monto is null
                ? null
                : [new PagoSolicitado(medio ?? MedioPago.Efectivo, monto.Value)]));

    private static IntegranteDeGrupo Integrante(
        int numero,
        bool responsable = false,
        string? documento = null) =>
        new(
            $"Integrante {numero}",
            TipoDocumento.DNI,
            documento ?? $"1234567{numero}",
            responsable);
}
