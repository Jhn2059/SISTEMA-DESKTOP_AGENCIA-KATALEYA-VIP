using System.Net;
using System.Security.Cryptography;
using System.Text;
using Kataleya.Cliente;
using Kataleya.Contratos.Versiones;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Pruebas;

/// <summary>CDU-24: cuándo se ofrece una versión y qué instalador se acepta.</summary>
public sealed class ActualizacionPruebas
{
    private static readonly byte[] Instalador = Encoding.ASCII.GetBytes("instalador de prueba");

    [Theory]
    [InlineData("1.3.0", "1.2.0", true)]
    [InlineData("1.10.0", "1.9.9", true)]
    [InlineData("1.2.0", "1.2.0", false)]
    [InlineData("1.2", "1.2.0", false)]
    [InlineData("1.1.6", "1.2.0", false)]
    [InlineData("beta", "1.2.0", false)]
    [InlineData(null, "1.2.0", false)]
    public void Solo_se_ofrece_una_version_mas_nueva(string? disponible, string instalada, bool esperado) =>
        Assert.Equal(esperado, ClienteApi.EsMasNueva(disponible, instalada));

    [Fact]
    public async Task El_instalador_con_su_huella_se_acepta()
    {
        var registro = new Registro();
        var ruta = await Cliente(registro).DescargarInstaladorAsync(
            Version("91.0.1", "sha256:" + Convert.ToHexString(SHA256.HashData(Instalador)).ToLowerInvariant()));

        Assert.NotNull(ruta);
        Assert.Equal(Instalador, await File.ReadAllBytesAsync(ruta));
        Assert.Empty(registro.Errores);
        File.Delete(ruta);
    }

    [Theory]
    [InlineData("sha256:abc")]
    [InlineData("")]
    public async Task Con_otra_huella_o_sin_ella_no_se_instala_se_borra_y_se_anota(string huella)
    {
        var registro = new Registro();

        Assert.Null(await Cliente(registro).DescargarInstaladorAsync(Version("91.0.2", huella)));
        Assert.False(File.Exists(Path.Combine(Path.GetTempPath(), "kataleya-91.0.2.exe")));
        Assert.Equal("ACT-01", Assert.Single(registro.Errores).Codigo);
    }

    [Fact]
    public async Task Si_el_servidor_falla_no_hay_aviso_ni_instalador()
    {
        var cliente = Cliente(new Registro(), HttpStatusCode.InternalServerError);

        Assert.Null(await cliente.ObtenerUltimaVersionAsync(Plataforma.Windows));
        Assert.Null(await cliente.DescargarInstaladorAsync(Version("91.0.3", "sha256:abc")));
    }

    private static VersionDisponible Version(string numero, string huella) => new(numero, Plataforma.Windows, huella);

    private static ClienteApi Cliente(Registro registro, HttpStatusCode estado = HttpStatusCode.OK) =>
        new(new HttpClient(new Manejador(estado)) { BaseAddress = new Uri("http://localhost/") }, registro, 0);

    private sealed class Manejador(HttpStatusCode estado) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage solicitud, CancellationToken cancelacion) =>
            Task.FromResult(new HttpResponseMessage(estado) { Content = new ByteArrayContent(Instalador) });
    }

    private sealed class Registro : IRegistroTecnico
    {
        public List<ErrorTecnico> Errores { get; } = [];

        public Task RegistrarAsync(ErrorTecnico error)
        {
            Errores.Add(error);
            return Task.CompletedTask;
        }
    }
}
