using System.Security.Cryptography;
using Kataleya.Aplicacion.Services;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.ValueObjects;
using Kataleya.Escritorio.Servicios;
using Xunit;

namespace Kataleya.Pruebas;

/// <summary>Punto 47: la cola de diferidos de la laptop y su compatibilidad con la Web API.</summary>
public sealed class ColaDeDiferidosPruebas : IDisposable
{
    private readonly string _carpeta = Path.Combine(Path.GetTempPath(), "kataleya-cola-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_carpeta))
        {
            Directory.Delete(_carpeta, recursive: true);
        }
    }

    private static SolicitudDePasaje Solicitud(int correlativo = 120) => new(
        15,
        3,
        "Maria Lopez",
        TipoDocumento.DNI,
        "71234567",
        "999888777",
        "Huancayo",
        "Ica",
        false,
        null,
        null,
        [new PagoSolicitado(MedioPago.Efectivo, 120)],
        new NumeroDeBoleto("001", correlativo),
        new DateTime(2026, 12, 15, 10, 30, 0));

    [Fact]
    public void La_llave_publica_del_programa_es_RSA_de_2048_bits()
    {
        using var rsa = RSA.Create();
        rsa.ImportFromPem(ColaDeDiferidos.LlavePublicaPem);

        Assert.Equal(2048, rsa.KeySize);
    }

    [Fact]
    public async Task Lo_sellado_en_la_laptop_lo_abre_la_Web_API_con_su_llave_privada()
    {
        using var par = RSA.Create(2048);
        var cola = new ColaDeDiferidos(_carpeta, par.ExportSubjectPublicKeyInfoPem(), () => new DateTime(2026, 12, 15, 10, 42, 0));

        var sellado = await cola.GuardarAsync(Solicitud());
        var abierta = await new SelloDeDiferidos(par.ExportPkcs8PrivateKeyPem()).AbrirAsync(sellado.Contenido);

        Assert.Equal("001-000120", sellado.NumeroTalonario);
        Assert.Equal(new DateTime(2026, 12, 15, 10, 42, 0), sellado.FechaHoraEscritura);
        Assert.Equal("Maria Lopez", abierta.NombrePasajero);
        Assert.Equal(3, abierta.NumeroAsiento);
        Assert.Equal(new NumeroDeBoleto("001", 120), abierta.Talonario);
        Assert.True(abierta.EscritoSinConexion);
    }

    [Fact]
    public async Task Lo_corregido_de_por_resolver_conserva_la_hora_en_que_se_escribio()
    {
        using var par = RSA.Create(2048);
        var escrito = new DateTime(2026, 12, 15, 10, 42, 0);
        var cola = new ColaDeDiferidos(_carpeta, par.ExportSubjectPublicKeyInfoPem(), () => new DateTime(2026, 12, 15, 18, 5, 0));

        var original = await cola.GuardarAsync(Solicitud());
        var corregido = cola.Preparar(Solicitud() with { NumeroAsiento = 1 }, escrito);
        var abierta = await new SelloDeDiferidos(par.ExportPkcs8PrivateKeyPem()).AbrirAsync(corregido.Contenido);

        Assert.Equal(escrito, corregido.FechaHoraEscritura);
        Assert.Equal(original.NumeroTalonario, corregido.NumeroTalonario);
        Assert.NotEqual(original.ClaveDeOperacion, corregido.ClaveDeOperacion);
        Assert.Equal(1, abierta.NumeroAsiento);
        Assert.True(abierta.EscritoSinConexion);
        Assert.Single(await cola.ListarPorEnviarAsync());
    }

    [Fact]
    public async Task Con_la_llave_publica_del_programa_otra_llave_privada_no_lo_abre()
    {
        using var otra = RSA.Create(2048);
        var cola = new ColaDeDiferidos(_carpeta, ColaDeDiferidos.LlavePublicaPem, () => DateTime.Now);

        var sellado = await cola.GuardarAsync(Solicitud());

        await Assert.ThrowsAnyAsync<Exception>(() =>
            new SelloDeDiferidos(otra.ExportPkcs8PrivateKeyPem()).AbrirAsync(sellado.Contenido));
        Assert.DoesNotContain("Maria", System.Text.Encoding.UTF8.GetString(
            await File.ReadAllBytesAsync(Directory.GetFiles(Path.Combine(_carpeta, "por-enviar"))[0])));
    }

    [Fact]
    public async Task La_cola_pasa_por_enviar_por_resolver_y_quitar_y_se_conserva_en_disco()
    {
        var cola = new ColaDeDiferidos(_carpeta, ColaDeDiferidos.LlavePublicaPem, () => DateTime.Now);
        var primero = await cola.GuardarAsync(Solicitud(120));
        var segundo = await cola.GuardarAsync(Solicitud(121));

        // Otra instancia, como al volver a abrir el programa.
        var reabierta = new ColaDeDiferidos(_carpeta, ColaDeDiferidos.LlavePublicaPem, () => DateTime.Now);
        Assert.Equal(2, (await reabierta.ListarPorEnviarAsync()).Count);

        await reabierta.PasarAPorResolverAsync(segundo, "VAL-02");
        await reabierta.QuitarAsync(primero);

        Assert.Empty(await reabierta.ListarPorEnviarAsync());
        var porResolver = Assert.Single(await reabierta.ListarPorResolverAsync());
        Assert.Equal("001-000121", porResolver.NumeroTalonario);
        Assert.Equal("VAL-02", porResolver.Motivo);
        Assert.Equal(segundo.Contenido, porResolver.Contenido);

        await reabierta.QuitarAsync(porResolver);
        Assert.Empty(await reabierta.ListarPorResolverAsync());
    }
}
