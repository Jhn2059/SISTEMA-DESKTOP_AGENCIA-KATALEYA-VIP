using System.Net;
using System.Security.Cryptography;
using System.Text;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Aplicacion.Services;
using Kataleya.Contratos;
using Kataleya.Contratos.Seguridad;
using Kataleya.Contratos.Session;
using Kataleya.Contratos.Versiones;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;
using Kataleya.Dominio.ValueObjects;

namespace Kataleya.Pruebas;

public sealed class CambiosV4Pruebas
{
    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    public void Bloquea_la_cuenta_al_quinto_intento_por_5_minutos(int intentos, bool bloqueada)
    {
        var escenario = new Escenario();
        var usuario = escenario.AgregarUsuario("ventas01", "Clave1234");
        var ahora = new DateTime(2026, 12, 13, 10, 0, 0, DateTimeKind.Utc);

        for (var i = 0; i < intentos; i++)
        {
            usuario.RegistrarIntentoFallido(ahora);
        }

        Assert.Equal(bloqueada, usuario.EstaBloqueada(ahora));
        if (bloqueada)
        {
            Assert.True(usuario.EstaBloqueada(ahora.AddMinutes(4).AddSeconds(59)));
            Assert.False(usuario.EstaBloqueada(ahora.AddMinutes(5)));
        }
    }

    [Fact]
    public async Task Sesion_registra_acceso_fallido_y_bloqueo_en_bitacora_sin_ip()
    {
        var escenario = new Escenario();
        escenario.AgregarUsuario("ventas01", "Clave1234");

        await escenario.Sesion.IniciarSesionAsync("noexiste", "Clave1234", "203.0.113.10");
        for (var i = 0; i < 5; i++)
        {
            await escenario.Sesion.IniciarSesionAsync("ventas01", "incorrecta", "203.0.113.25");
        }

        Assert.Equal(6, escenario.AccesosFallidos.Registros.Count);
        Assert.Null(escenario.AccesosFallidos.Registros[0].UsuarioId);
        Assert.Equal("203.0.113.10", escenario.AccesosFallidos.Registros[0].DireccionIp);

        var bloqueoBitacora = Assert.Single(
            escenario.Bitacora.Registros,
            r => r.Operacion.Contains("se bloqueó por 5 intentos", StringComparison.Ordinal));
        Assert.Equal("ventas01", bloqueoBitacora.Usuario.NombreUsuario);
        Assert.DoesNotContain("203.0.113", bloqueoBitacora.Operacion, StringComparison.Ordinal);
    }

    [Fact]
    public void Contrasena_antigua_de_100k_se_actualiza_a_600k_al_verificar()
    {
        var escenario = new Escenario();
        var usuario = escenario.AgregarUsuario("legado", "Clave1234");
        var sal = RandomNumberGenerator.GetBytes(16);
        var resumen100k = Rfc2898DeriveBytes.Pbkdf2(
            "Clave1234",
            sal,
            100_000,
            HashAlgorithmName.SHA256,
            32);

        var legado = Usuario.Reconstruir(new UsuarioGuardado(
            usuario.Id,
            usuario.NombrePersona,
            usuario.NombreUsuario,
            Convert.ToBase64String(resumen100k),
            Convert.ToBase64String(sal),
            false,
            new RolGuardado(usuario.Rol.Id, usuario.Rol.Nombre),
            new SedeGuardada(usuario.Sede.Id, usuario.Sede.Nombre),
            EstadoCuenta.Activa,
            0,
            null));

        Assert.True(legado.VerificarContrasena("Clave1234"));
        Assert.NotEqual(Convert.ToBase64String(resumen100k), legado.ResumenContrasena);
        Assert.True(legado.VerificarContrasena("Clave1234"));
    }

    [Fact]
    public void AccesoFallido_valida_ip_y_reconstruye()
    {
        Assert.Throws<ArgumentException>(() => new AccesoFallido(null, "no-es-ip"));

        var acceso = new AccesoFallido(null, " 203.0.113.5 ", frenadoPorLimite: true);
        Assert.Equal("203.0.113.5", acceso.DireccionIp);
        Assert.True(acceso.FrenadoPorLimite);

        var reconstruido = AccesoFallido.Reconstruir(
            9,
            new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc),
            null,
            null,
            "203.0.113.5",
            false);
        Assert.Equal(9, reconstruido.Id);
    }

    [Fact]
    public async Task Diferido_sellado_se_abre_con_llave_privada_y_marca_escrito_sin_conexion()
    {
        var escenario = new EscenarioDeConfiguracion();
        await escenario.Tarifas.FijarTarifaRegularAsync(Sentido.HuancayoIca, 120);
        var unidad = escenario.SembrarUnidad(
            Sentido.HuancayoIca,
            escenario.Reloj.Ahora.AddDays(1));

        var solicitud = new SolicitudDePasaje(
            unidad.Id,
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
            new NumeroDeBoleto("001", 250),
            escenario.Reloj.Ahora.AddHours(-2));

        using var publica = RSA.Create();
        publica.ImportSubjectPublicKeyInfo(escenario.LlaveSello.ExportSubjectPublicKeyInfo(), out _);
        var contenido = SelloDeDiferidos.Sellar(solicitud, publica);

        var sellado = new DiferidoSellado(
            "001-000250",
            escenario.Reloj.Ahora.AddHours(-1),
            contenido,
            Guid.NewGuid());

        var pasaje = await escenario.Ventas.RegistrarDiferidoSelladoAsync(sellado);

        Assert.True(pasaje.EsDiferido);
        Assert.True(pasaje.EscritoSinConexion);
        Assert.Equal(3, pasaje.NumeroAsiento);
    }

    [Fact]
    public async Task Diferido_sellado_con_asiento_ocupado_adjunta_solicitud_escrita()
    {
        var escenario = new EscenarioDeConfiguracion();
        await escenario.Tarifas.FijarTarifaRegularAsync(Sentido.HuancayoIca, 120);
        var unidad = escenario.SembrarUnidad(
            Sentido.HuancayoIca,
            escenario.Reloj.Ahora.AddDays(1));
        await escenario.Ventas.RegistrarVentaAsync(new SolicitudDePasaje(
            unidad.Id,
            3,
            "Ocupante",
            TipoDocumento.DNI,
            "70000001",
            null,
            "Huancayo",
            "Ica",
            false,
            null,
            null,
            [new PagoSolicitado(MedioPago.Efectivo, 120)]));

        var solicitud = new SolicitudDePasaje(
            unidad.Id,
            3,
            "Diferido",
            TipoDocumento.DNI,
            "70000002",
            null,
            "Huancayo",
            "Ica",
            false,
            null,
            null,
            [new PagoSolicitado(MedioPago.Efectivo, 120)],
            new NumeroDeBoleto("001", 251),
            escenario.Reloj.Ahora.AddHours(-1));

        using var publica = RSA.Create();
        publica.ImportSubjectPublicKeyInfo(escenario.LlaveSello.ExportSubjectPublicKeyInfo(), out _);
        var contenido = SelloDeDiferidos.Sellar(solicitud, publica);

        var ex = await Assert.ThrowsAsync<AsientoOcupadoException>(
            () => escenario.Ventas.RegistrarDiferidoSelladoAsync(
                new DiferidoSellado("001-000251", escenario.Reloj.Ahora, contenido, Guid.NewGuid())));

        Assert.Equal("VAL-02", ex.Codigo);
        var escrita = Assert.IsType<SolicitudDePasaje>(ex.Data["solicitudEscrita"]);
        Assert.Equal("Diferido", escrita.NombrePasajero);
    }

    [Fact]
    public async Task Diferido_rechaza_salida_fuera_de_los_7_dias_desde_emision()
    {
        var escenario = new EscenarioDeConfiguracion();
        var emision = escenario.Reloj.Ahora.AddDays(-2);
        var unidad = escenario.SembrarUnidad(
            Sentido.HuancayoIca,
            emision.AddDays(7).AddHours(1));

        var ex = await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => escenario.Ventas.RegistrarDiferidoAsync(new SolicitudDePasaje(
                unidad.Id,
                2,
                "Pasajero",
                TipoDocumento.DNI,
                "71112233",
                null,
                "Huancayo",
                "Ica",
                false,
                null,
                null,
                [new PagoSolicitado(MedioPago.Efectivo, 120)],
                new NumeroDeBoleto("001", 300),
                emision)));

        Assert.Equal("fechaSalida", ex.Campo);
        Assert.Contains("7 días después", ex.Message);
    }

    [Fact]
    public async Task Modificar_pasaje_exige_asiento_si_cambia_salida_y_grupo_rechaza_otro_precio()
    {
        var escenario = new EscenarioDeConfiguracion();
        await escenario.Tarifas.FijarTarifaRegularAsync(Sentido.HuancayoIca, 120);
        var origen = escenario.SembrarUnidad(
            Sentido.HuancayoIca,
            escenario.Reloj.Ahora.AddDays(1));
        var destino = escenario.SembrarUnidad(
            Sentido.HuancayoIca,
            escenario.Reloj.Ahora.AddDays(2));

        var pasaje = await escenario.Ventas.RegistrarReservaAsync(new SolicitudDePasaje(
            origen.Id,
            1,
            "Juan Perez",
            TipoDocumento.DNI,
            "71234567",
            "987654321",
            "Huancayo",
            "Ica",
            false,
            null,
            null,
            null));

        var exPasaje = await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => escenario.Gestion.ModificarAsync(
                pasaje.Id,
                new SolicitudDeModificacionDePasaje(UnidadDeSalidaId: destino.Id)));
        Assert.Equal("numeroAsiento", exPasaje.Campo);

        var exFecha = await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => escenario.Gestion.ModificarAsync(
                pasaje.Id,
                new SolicitudDeModificacionDePasaje(FechaHoraSalida: destino.FechaHoraSalida)));
        Assert.Equal("numeroAsiento", exFecha.Campo);

        var grupo = await escenario.Ventas.RegistrarGrupoAsync(new SolicitudDeGrupo(
            "Huancayo",
            "Ica",
            "Terminal",
            escenario.Reloj.Ahora.AddDays(3),
            300,
            "987654321",
            [1],
            [
                new IntegranteDeGrupo("Lider", TipoDocumento.DNI, "70000010", true),
                new IntegranteDeGrupo("Acompanante", TipoDocumento.DNI, "70000011", false)
            ],
            null));

        await Assert.ThrowsAsync<ReglaDeNegocioException>(
            () => escenario.Gestion.ModificarGrupoAsync(
                grupo.Id,
                new SolicitudDeGrupo(
                    "Huancayo",
                    "Ica",
                    "Terminal",
                    escenario.Reloj.Ahora.AddDays(3),
                    500,
                    "987654321",
                    [1],
                    [
                        new IntegranteDeGrupo("Lider", TipoDocumento.DNI, "70000010", true),
                        new IntegranteDeGrupo("Acompanante", TipoDocumento.DNI, "70000011", false)
                    ],
                    null)));
    }

    [Fact]
    public async Task ServicioVersiones_devuelve_ultima_version_y_descarga_bytes()
    {
        var fuente = new FuenteInstaladoresFalsa();
        var servicio = new ServicioVersiones(fuente);

        var ultima = await servicio.ObtenerUltimaAsync(Plataforma.Windows);
        using var instalador = await servicio.DescargarInstaladorAsync(Plataforma.Android);
        using var bytes = new MemoryStream();
        await instalador.CopyToAsync(bytes);

        Assert.NotNull(ultima);
        Assert.Equal("1.4.0", ultima!.Numero);
        Assert.Equal(Plataforma.Windows, ultima.Plataforma);
        Assert.Equal("sha256:abc", ultima.HuellaSha256);
        Assert.Equal([1, 2, 3], bytes.ToArray());
    }

    [Fact]
    public async Task ServicioSeguridad_detecta_posible_ataque_y_arma_resumen()
    {
        var escenario = new Escenario();
        var ahora = escenario.Reloj.Ahora;

        for (var i = 0; i < 21; i++)
        {
            await escenario.AccesosFallidos.AgregarAsync(new AccesoFallido(null, "198.51.100.77"));
        }

        await escenario.AccesosFallidos.AgregarAsync(
            new AccesoFallido(null, "198.51.100.88", frenadoPorLimite: true));

        var copiaServicio = new ServicioCopiaDeDatos(
            new CopiaFalsa(),
            new AlmacenCopiaFalso(),
            new RepositorioCopiasFalso(),
            escenario.Reloj);

        var seguridad = new ServicioSeguridad(
            escenario.AccesosFallidos,
            escenario.Bitacora,
            copiaServicio,
            escenario.Reloj);

        var resumen = await seguridad.ObtenerResumenAsync(PeriodoDeSeguridad.Ultimos7Dias);

        Assert.Equal(22, resumen.TotalAccesosFallidos);
        Assert.Equal(1, resumen.IntentosFrenadosPorLimite);
        Assert.True(resumen.PosibleAtaque);
        Assert.Contains("198.51.100.77", resumen.MotivoDelAviso);
        Assert.Equal("Cuenta que no existe", Assert.Single(resumen.PorCuenta).Cuenta);
    }

    private sealed class FuenteInstaladoresFalsa : IFuenteDeInstaladores
    {
        public Task<InstaladorDisponible?> ObtenerUltimaAsync(
            string plataforma,
            CancellationToken cancelacion = default) =>
            Task.FromResult<InstaladorDisponible?>(
                new InstaladorDisponible("1.4.0", plataforma, "sha256:abc"));

        public Task<Stream> DescargarInstaladorAsync(
            string plataforma,
            CancellationToken cancelacion = default) =>
            Task.FromResult<Stream>(new MemoryStream([1, 2, 3]));
    }

    private sealed class CopiaFalsa : ICopiaDeLaBase
    {
        public Task<CopiaCifrada> ExportarAsync(DateTime fechaHora) =>
            Task.FromResult(new CopiaCifrada { NombreArchivo = "c.cifrada", Contenido = [1] });
    }

    private sealed class AlmacenCopiaFalso : IAlmacenDeCopias
    {
        public bool EstaConfigurado => true;
        public Task SubirAsync(CopiaCifrada copia) => Task.CompletedTask;
        public Task BorrarLasViejasAsync(int conservar) => Task.CompletedTask;
        public Task<string> SubirReporteAnualAsync(ArchivoProtegido archivo) => Task.FromResult(archivo.NombreArchivo);
    }

    private sealed class RepositorioCopiasFalso : IRepositorioCopias
    {
        public Task<CopiaDeRespaldo?> BuscarUltimaAsync() => Task.FromResult<CopiaDeRespaldo?>(null);
        public Task<int> ContarFallosSeguidosAsync() => Task.FromResult(0);
        public Task AgregarAsync(CopiaDeRespaldo registro) => Task.CompletedTask;
    }
}
