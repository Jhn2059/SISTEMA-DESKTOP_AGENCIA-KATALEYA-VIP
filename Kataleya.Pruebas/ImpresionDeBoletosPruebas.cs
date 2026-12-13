using System.Text.Json;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Escritorio.Servicios.Impresion;

namespace Kataleya.Pruebas;

/// <summary>Impresión del boleto en la laptop (puntos 15, 29 y 30; CDU-05).</summary>
public sealed class ImpresionDeBoletosPruebas
{
    [Fact]
    public async Task Reimprimir_anota_la_bitacora_sin_cambiar_la_primera_impresion()
    {
        var (escenario, boleto) = await VenderAsync();
        await escenario.Boletos.RegistrarImpresionAsync(boleto.Numero.Serie, boleto.Numero.Correlativo);
        var primera = (await escenario.BoletosRepositorio.BuscarPorPasajeAsync(boleto.PasajeId))!.FechaHoraImpresion;

        escenario.Reloj.Ahora = escenario.Reloj.Ahora.AddHours(1);
        await escenario.Boletos.RegistrarReimpresionAsync(boleto.Numero.Serie, boleto.Numero.Correlativo);
        await escenario.Boletos.RegistrarReimpresionAsync(boleto.Numero.Serie, boleto.Numero.Correlativo, conIntegrantes: true);

        var tras = await escenario.BoletosRepositorio.BuscarPorPasajeAsync(boleto.PasajeId);
        Assert.Equal(primera, tras!.FechaHoraImpresion);

        var reimpresiones = escenario.Bitacora.Registros
            .Where(registro => registro.Operacion == "ReimpresionDeBoleto")
            .ToList();
        Assert.Equal(2, reimpresiones.Count);
        Assert.All(reimpresiones, registro => Assert.Equal(boleto.PasajeId, registro.PasajeId));
        // valor_nuevo es jsonb en la base: el dato tiene que ser JSON válido.
        Assert.Equal(
            JsonSerializer.Serialize(new { Numero = boleto.Numero.Texto, ConIntegrantes = false }),
            reimpresiones[0].ValorNuevo);
        Assert.Equal(
            JsonSerializer.Serialize(new { Numero = boleto.Numero.Texto, ConIntegrantes = true }),
            reimpresiones[1].ValorNuevo);
    }

    [Fact]
    public async Task Falla_de_impresion_deja_el_boleto_por_imprimir_y_anota_el_motivo()
    {
        var (escenario, boleto) = await VenderAsync();

        await escenario.Boletos.RegistrarFallaAsync(boleto.Numero.Serie, boleto.Numero.Correlativo, "  La impresora no tiene papel.  ");
        await escenario.Boletos.RegistrarFallaAsync(boleto.Numero.Serie, boleto.Numero.Correlativo, null);
        await escenario.Boletos.RegistrarFallaAsync(boleto.Numero.Serie, boleto.Numero.Correlativo, new string('x', 500));

        var tras = await escenario.BoletosRepositorio.BuscarPorPasajeAsync(boleto.PasajeId);
        Assert.Null(tras!.FechaHoraImpresion);

        var fallas = escenario.Bitacora.Registros
            .Where(registro => registro.Operacion == "FallaDeImpresion")
            .Select(registro => registro.ValorNuevo)
            .ToList();
        Assert.Equal(3, fallas.Count);
        Assert.Equal(Falla(boleto, "La impresora no tiene papel."), fallas[0]);
        Assert.Equal(Falla(boleto, "La impresora no respondió."), fallas[1]);
        Assert.Equal(Falla(boleto, new string('x', 200)), fallas[2]);
    }

    private static string Falla(BoletoDeViaje boleto, string motivo) =>
        JsonSerializer.Serialize(new { Numero = boleto.Numero.Texto, Motivo = motivo });

    [Fact]
    public async Task Corte_de_conexion_queda_en_la_bitacora_con_las_horas_de_Lima()
    {
        var (escenario, _) = await VenderAsync();
        var desde = new DateTime(2026, 12, 10, 15, 0, 0, DateTimeKind.Utc);
        var hasta = desde.AddMinutes(12).AddSeconds(5);

        await escenario.BitacoraServicio.RegistrarCorteDeConexionAsync(desde, hasta, "SinInternet", hasta.AddMinutes(1));

        var corte = Assert.Single(escenario.Bitacora.Registros, registro => registro.Operacion == "CorteDeConexion");
        Assert.Null(corte.PasajeId);
        Assert.Equal(
            JsonSerializer.Serialize(new
            {
                Desde = "10/12/2026 10:00:00",
                Hasta = "10/12/2026 10:12:05",
                Duracion = "00:12:05",
                Tipo = "Sin internet"
            }),
            corte.ValorNuevo);

        await Assert.ThrowsAsync<ReglaDeNegocioException>(() =>
            escenario.BitacoraServicio.RegistrarCorteDeConexionAsync(hasta, desde, null, hasta));
    }

    [Fact]
    public async Task Reimprimir_un_boleto_que_no_existe_es_un_error_de_negocio()
    {
        var escenario = new EscenarioDeConfiguracion();

        await Assert.ThrowsAsync<ReglaDeNegocioException>(() =>
            escenario.Boletos.RegistrarReimpresionAsync("B001", 999));
        await Assert.ThrowsAsync<ReglaDeNegocioException>(() =>
            escenario.Boletos.RegistrarFallaAsync("B001", 999, null));
        Assert.Empty(escenario.Bitacora.Registros);
    }

    [Theory]
    [InlineData(120, "CIENTO VEINTE Y 00/100 SOLES")]
    [InlineData(100, "CIEN Y 00/100 SOLES")]
    [InlineData(1, "UNO Y 00/100 SOLES")]
    [InlineData(0, "CERO Y 00/100 SOLES")]
    [InlineData(21.5, "VEINTIUNO Y 50/100 SOLES")]
    [InlineData(35, "TREINTA Y CINCO Y 00/100 SOLES")]
    [InlineData(500, "QUINIENTOS Y 00/100 SOLES")]
    [InlineData(1000, "MIL Y 00/100 SOLES")]
    [InlineData(1950.75, "MIL NOVECIENTOS CINCUENTA Y 75/100 SOLES")]
    [InlineData(2021, "DOS MIL VEINTIUNO Y 00/100 SOLES")]
    [InlineData(1000000, "UN MILLÓN Y 00/100 SOLES")]
    public void Importe_en_letras(double importe, string esperado)
    {
        Assert.Equal(esperado, NumeroEnLetras.Soles((decimal)importe));
    }

    private static async Task<(EscenarioDeConfiguracion Escenario, BoletoDeViaje Boleto)> VenderAsync()
    {
        var escenario = new EscenarioDeConfiguracion();
        await escenario.Tarifas.FijarTarifaRegularAsync(Sentido.HuancayoIca, 120);
        var unidad = escenario.SembrarUnidad(Sentido.HuancayoIca, escenario.Reloj.Ahora.AddHours(6));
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

        var boleto = await escenario.BoletosRepositorio.BuscarPorPasajeAsync(venta.Id);
        Assert.NotNull(boleto);
        return (escenario, boleto);
    }
}
