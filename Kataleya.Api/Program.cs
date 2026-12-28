using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Kataleya.Api;
using Kataleya.Api.Copia;
using Kataleya.Api.Session;
using Kataleya.Aplicacion;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Aplicacion.Services;
using Kataleya.Aplicacion.Time;
using Kataleya.Contratos;
using Kataleya.Contratos.Bitacora;
using Kataleya.Contratos.Configuracion;
using Kataleya.Contratos.Cuadre;
using Kataleya.Contratos.Cuentas;
using Kataleya.Contratos.Seguridad;
using Kataleya.Contratos.Session;
using Kataleya.Contratos.Versiones;
using Kataleya.Datos;
using Kataleya.Datos.Repositories;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

var cadenaDeConexion = builder.Configuration.GetConnectionString("Kataleya");
if (string.IsNullOrWhiteSpace(cadenaDeConexion))
{
    throw new InvalidOperationException("Falta la cadena de conexión 'Kataleya'.");
}

var opcionesDeSesion = builder.Configuration
    .GetSection(OpcionesDeSesion.Seccion)
    .Get<OpcionesDeSesion>() ?? new OpcionesDeSesion();

if (string.IsNullOrWhiteSpace(opcionesDeSesion.ClaveSecreta) || opcionesDeSesion.ClaveSecreta.Length < 32)
{
    throw new InvalidOperationException(
        "Configure 'Sesion:ClaveSecreta' con al menos 32 caracteres.");
}

var opcionesDeCopia = builder.Configuration
    .GetSection(OpcionesDeCopia.Seccion)
    .Get<OpcionesDeCopia>() ?? new OpcionesDeCopia();

var opcionesDeGoogleDrive = builder.Configuration
    .GetSection(OpcionesDeGoogleDrive.Seccion)
    .Get<OpcionesDeGoogleDrive>() ?? new OpcionesDeGoogleDrive();

builder.Services.ConfigureHttpJsonOptions(opciones =>
    opciones.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.Configure<ForwardedHeadersOptions>(opciones =>
{
    opciones.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    opciones.KnownIPNetworks.Clear();
    opciones.KnownProxies.Clear();
});

builder.Services.AddRateLimiter(opciones =>
{
    opciones.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    opciones.AddPolicy("inicio-de-sesion", http =>
        RateLimitPartition.GetFixedWindowLimiter(
            ObtenerIp(http),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1)
            }));
    opciones.OnRejected = async (contexto, cancelacion) =>
    {
        var ip = ObtenerIp(contexto.HttpContext);
        try
        {
            using var alcance = contexto.HttpContext.RequestServices.CreateScope();
            var accesos = alcance.ServiceProvider.GetRequiredService<IRepositorioAccesosFallidos>();
            var reloj = alcance.ServiceProvider.GetRequiredService<IReloj>();
            var reciente = await accesos.ExisteFrenadoRecienteAsync(
                ip,
                reloj.Ahora.AddMinutes(-1),
                cancelacion);

            if (!reciente)
            {
                await accesos.AgregarAsync(
                    new AccesoFallido(null, ip, frenadoPorLimite: true),
                    cancelacion);
            }
        }
        catch
        {
            // No bloquear la respuesta 429 si falla el registro auxiliar.
        }

        await Results.Problem(
                statusCode: StatusCodes.Status429TooManyRequests,
                title: "Hay demasiados intentos de ingreso desde este equipo. Espere un minuto y vuelva a intentarlo.")
            .ExecuteAsync(contexto.HttpContext);
    };
});

builder.Services.AddProblemDetails();
builder.Services.AddSingleton<IReloj, RelojDelSistema>();
builder.Services.AddSingleton(new FuenteDeDatos(cadenaDeConexion));
builder.Services.AddScoped<ContextoDeBaseDeDatos>();
builder.Services.AddScoped<ContextoDeOperacion>();
builder.Services.AddScoped<IRepositorioUsuarios, RepositorioUsuarios>();
builder.Services.AddScoped<IRepositorioAccesosFallidos, RepositorioAccesosFallidos>();
builder.Services.AddScoped<IRepositorioCatalogos, RepositorioCatalogos>();
builder.Services.AddScoped<IRepositorioPreferencias, RepositorioPreferencias>();
builder.Services.AddScoped<IRepositorioBitacora, RepositorioBitacora>();
builder.Services.AddScoped<IRepositorioTarifas, RepositorioTarifas>();
builder.Services.AddScoped<IRepositorioParametros, RepositorioParametros>();
builder.Services.AddScoped<IRepositorioPasajes, RepositorioPasajes>();
builder.Services.AddScoped<IRepositorioUnidadesSalida, RepositorioUnidadesSalida>();
builder.Services.AddScoped<IRepositorioGrupos, RepositorioGrupos>();
builder.Services.AddScoped<IRepositorioPagos, RepositorioPagos>();
builder.Services.AddScoped<IRepositorioBoletos, RepositorioBoletos>();
builder.Services.AddScoped<IRepositorioCopias, RepositorioCopias>();
builder.Services.AddScoped<IRepositorioConductores, RepositorioConductores>();
builder.Services.AddScoped<IRepositorioVehiculos, RepositorioVehiculos>();
builder.Services.AddScoped<IRepositorioTurnos, RepositorioTurnos>();
builder.Services.AddScoped<IRepositorioAverias, RepositorioAverias>();
builder.Services.AddScoped<IRepositorioLiquidaciones, RepositorioLiquidaciones>();
builder.Services.AddScoped<IRepositorioMovimientos, RepositorioMovimientos>();
builder.Services.AddScoped<IRepositorioCochera, RepositorioCochera>();
builder.Services.AddScoped<IRepositorioSanciones, RepositorioSanciones>();
builder.Services.AddScoped<IRepositorioAvisos, RepositorioAvisos>();
builder.Services.AddScoped<IRepositorioDispositivos, RepositorioDispositivos>();
builder.Services.AddScoped<ICopiaDeLaBase>(servicios => new CopiaDeLaBase(
    servicios.GetRequiredService<FuenteDeDatos>(),
    builder.Configuration["Copias:Clave"] ?? string.Empty,
    opcionesDeCopia.ClaveDeCifrado));
builder.Services.AddSingleton<ISelloDeDiferidos>(
    new SelloDeDiferidos(builder.Configuration["Sello:ClavePrivada"]));
builder.Services.AddHttpClient<IAlmacenDeCopias, AlmacenEnGoogleDrive>((http, _) =>
    new AlmacenEnGoogleDrive(http, opcionesDeGoogleDrive));
builder.Services.AddHttpClient<IFuenteDeInstaladores, InstaladoresEnGitHub>((http, _) =>
    new InstaladoresEnGitHub(
        http,
        builder.Configuration["Versiones:Repositorio"] ?? string.Empty,
        builder.Configuration["Versiones:Token"] ?? string.Empty,
        // Solo para pruebas locales; sin ella se usa GitHub.
        builder.Configuration["Versiones:Direccion"]));
var opcionesDeFotos = builder.Configuration
    .GetSection(OpcionesDeSupabaseStorage.Seccion)
    .Get<OpcionesDeSupabaseStorage>() ?? new OpcionesDeSupabaseStorage();
builder.Services.AddHttpClient<IAlmacenDeFotos, FotosEnSupabaseStorage>((http, _) =>
{
    http.Timeout = TimeSpan.FromSeconds(30);
    return new FotosEnSupabaseStorage(http, opcionesDeFotos);
});

var opcionesDeFirebase = builder.Configuration
    .GetSection(OpcionesDeFirebase.Seccion)
    .Get<OpcionesDeFirebase>() ?? new OpcionesDeFirebase();
builder.Services.AddHttpClient("avisos", http => http.Timeout = TimeSpan.FromSeconds(10));
builder.Services.AddSingleton<IEnviadorDeAvisos>(servicios => new AvisosPorFirebase(
    () => servicios.GetRequiredService<IHttpClientFactory>().CreateClient("avisos"),
    opcionesDeFirebase));

var opcionesDeDni = builder.Configuration
    .GetSection(OpcionesDeConsultaDeDni.Seccion)
    .Get<OpcionesDeConsultaDeDni>() ?? new OpcionesDeConsultaDeDni();
builder.Services.AddHttpClient<IConsultaDeDni, ConsultaDeDniPorApis>((http, _) =>
{
    http.Timeout = TimeSpan.FromSeconds(5);
    return new ConsultaDeDniPorApis(http, opcionesDeDni);
});
builder.Services.AddSingleton(new DatosDeEmpresa(
    builder.Configuration["Empresa:RazonSocial"] ?? "Agencia Kataleya VIP",
    builder.Configuration["Empresa:Ruc"] ?? string.Empty));
builder.Services.AddSingleton(
    builder.Configuration.GetSection(OpcionesDeSeguridad.Seccion).Get<OpcionesDeSeguridad>()
    ?? new OpcionesDeSeguridad());
builder.Services.AddScoped<IUnidadDeTrabajo, UnidadDeTrabajo>();
builder.Services.AddScoped<ServicioBitacora>();
builder.Services.AddScoped<ServicioSesion>();
builder.Services.AddScoped<ServicioCuentas>();
builder.Services.AddScoped<ServicioCatalogos>();
builder.Services.AddScoped<ServicioTarifas>();
builder.Services.AddScoped<ServicioParametros>();
builder.Services.AddScoped<HidratadorDePasajes>();
builder.Services.AddScoped<ServicioConsultas>();
builder.Services.AddScoped<ServicioAsientos>();
builder.Services.AddScoped<ServicioBoletos>();
builder.Services.AddScoped<ServicioReservasYVentas>();
builder.Services.AddScoped<ServicioCobros>();
builder.Services.AddScoped<ServicioGestionDePasajes>();
builder.Services.AddScoped<ServicioCuadre>();
builder.Services.AddScoped<ServicioCopiaDeDatos>();
builder.Services.AddScoped<ServicioReporteAnual>();
builder.Services.AddScoped<ServicioVersiones>();
builder.Services.AddScoped<ServicioSeguridad>();
builder.Services.AddScoped<ColaDeTurnos>();
builder.Services.AddScoped<LectorDePasajeros>();
builder.Services.AddScoped<ServicioTurnos>();
builder.Services.AddScoped<ServicioSalidas>();
builder.Services.AddScoped<ServicioAverias>();
builder.Services.AddScoped<ServicioLiquidaciones>();
builder.Services.AddScoped<ServicioMovimientos>();
builder.Services.AddScoped<ServicioCochera>();
builder.Services.AddScoped<ServicioSanciones>();
builder.Services.AddScoped<ServicioConductores>();
builder.Services.AddScoped<ServicioVehiculos>();
builder.Services.AddScoped<ServicioDelConductor>();
builder.Services.AddScoped<ServicioAvisos>();
builder.Services.AddScoped<ServicioTareasDiarias>();
builder.Services.AddScoped<ServicioDeDni>();
builder.Services.AddSingleton<EjecutorDeCopias>();
builder.Services.AddHostedService(servicios => servicios.GetRequiredService<EjecutorDeCopias>());
builder.Services.AddOptions<OpcionesDeSesion>()
    .Bind(builder.Configuration.GetSection(OpcionesDeSesion.Seccion));
builder.Services.AddSingleton<ServicioDeLlaves>();

var app = builder.Build();

app.UseExceptionHandler(manejador =>
{
    manejador.Run(async contexto =>
    {
        var excepcion = contexto.Features.Get<IExceptionHandlerFeature>()?.Error;
        var estado = StatusCodes.Status500InternalServerError;
        var titulo = "Ocurrió un error inesperado y no se guardó nada.";
        var errores = default(Dictionary<string, string[]>);
        var codigo = default(string);

        var extensiones = new Dictionary<string, object?>();

        if (excepcion is AsientoOcupadoException ocupado)
        {
            estado = StatusCodes.Status409Conflict;
            titulo = ocupado.Message;
            codigo = ocupado.Codigo;
            errores = new Dictionary<string, string[]>
            {
                [ocupado.Campo!] = [ocupado.Message]
            };
            extensiones["asientoOcupado"] = ocupado.Detalle;
        }
        else if (excepcion is ServicioExternoNoDisponibleException externo)
        {
            estado = StatusCodes.Status503ServiceUnavailable;
            titulo = externo.Message;
        }
        else if (excepcion is ReglaDeNegocioException regla)
        {
            estado = regla is SinPermisoException
                ? StatusCodes.Status403Forbidden
                : StatusCodes.Status400BadRequest;
            titulo = regla.Message;
            codigo = regla.Codigo;

            if (!string.IsNullOrWhiteSpace(regla.Campo))
            {
                errores = new Dictionary<string, string[]>
                {
                    [regla.Campo] = [regla.Message]
                };
            }
        }
        else if (excepcion is BadHttpRequestException solicitud)
        {
            estado = solicitud.StatusCode;
            titulo = "La solicitud no es válida.";
        }
        else if (excepcion is PostgresException postgres &&
                 postgres.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            estado = StatusCodes.Status409Conflict;
            (codigo, titulo) = postgres.ConstraintName switch
            {
                "ux_pasaje_asiento_vigente" or "ux_pasaje_asiento" => (
                    "VAL-02",
                    "El asiento ya está ocupado. Elija otro: el dibujo ya está actualizado."),
                "ux_unidad_salida_numero" => (
                    "VAL-06",
                    "La unidad de esta salida ya se abrió en el otro equipo. Elija el asiento otra vez: el dibujo ya está actualizado."),
                "un_fijo_por_vehiculo" => (
                    "RN-10",
                    "Ese vehículo ya tiene un conductor fijo."),
                _ => (
                    null,
                    "La operación ya fue registrada. Actualice los datos e intente de nuevo.")
            };
        }

        contexto.Response.StatusCode = estado;

        if (excepcion?.Data["solicitudEscrita"] is SolicitudDePasaje escrita)
        {
            extensiones["solicitudEscrita"] = escrita;
        }

        if (codigo is not null)
        {
            extensiones["code"] = codigo;
        }

        if (errores is not null)
        {
            extensiones["errors"] = errores;
        }

        await Results.Problem(statusCode: estado, title: titulo, extensions: extensiones)
            .ExecuteAsync(contexto);
    });
});

app.UseForwardedHeaders();
app.UseRateLimiter();
app.UseMiddleware<MiddlewareDeSesion>();

app.MapGet("/", () => Results.Ok());

app.MapPost("/sesiones", async (
    HttpContext contexto,
    SolicitudDeInicioDeSesion solicitud,
    ServicioSesion servicio,
    ServicioDeLlaves llaves) =>
{
    contexto.Response.Headers.CacheControl = "no-store";

    var errores = new Dictionary<string, string[]>();

    if (string.IsNullOrWhiteSpace(solicitud.NombreUsuario))
    {
        errores["nombreUsuario"] = ["Escriba su nombre de usuario."];
    }

    if (string.IsNullOrEmpty(solicitud.Contrasena))
    {
        errores["contrasena"] = ["Escriba su contraseña."];
    }

    if (errores.Count > 0)
    {
        return Results.ValidationProblem(errores);
    }

    var resultado = await servicio.IniciarSesionAsync(
        solicitud.NombreUsuario.Trim(),
        solicitud.Contrasena,
        ObtenerIp(contexto));

    if (resultado.Cuenta is not null)
    {
        var (llave, vence) = llaves.Crear(resultado.Cuenta);
        resultado.Llave = llave;
        resultado.VencimientoDeLlave = vence;
    }

    return Results.Ok(resultado);
}).RequireRateLimiting("inicio-de-sesion");

var cuentas = app.MapGroup("/cuentas")
    .AddEndpointFilter<FiltroDeAdministrador>();

cuentas.MapGet("", async (ServicioCuentas servicio) =>
{
    var lista = await servicio.ListarAsync();
    return Results.Ok(lista.Select(MapearCuenta).ToList());
});

cuentas.MapPost("", async (SolicitudDeCuenta solicitud, ServicioCuentas servicio) =>
{
    var errores = ValidarCuenta(solicitud);
    if (errores.Count > 0)
    {
        return Results.ValidationProblem(errores);
    }

    var usuario = await servicio.CrearCuentaAsync(solicitud);
    return Results.Ok(MapearCuenta(usuario));
});

cuentas.MapPut("/{id:int}", async (
    int id,
    CambiosDeCuenta cambios,
    ServicioCuentas servicio) =>
{
    var errores = ValidarCambiosDeCuenta(cambios);
    if (errores.Count > 0)
    {
        return Results.ValidationProblem(errores);
    }

    var usuario = await servicio.ObtenerAsync(id);
    if (usuario is null)
    {
        return NoEncontrada();
    }

    var actualizado = await servicio.EditarCuentaAsync(usuario, cambios);
    return Results.Ok(MapearCuenta(actualizado));
});

cuentas.MapPost("/{id:int}/desactivacion", async (int id, ServicioCuentas servicio) =>
{
    var usuario = await servicio.ObtenerAsync(id);
    if (usuario is null)
    {
        return NoEncontrada();
    }

    await servicio.DesactivarAsync(usuario);
    return Results.NoContent();
});

cuentas.MapPost("/{id:int}/reactivacion", async (int id, ServicioCuentas servicio) =>
{
    var usuario = await servicio.ObtenerAsync(id);
    if (usuario is null)
    {
        return NoEncontrada();
    }

    await servicio.ReactivarAsync(usuario);
    return Results.NoContent();
});

cuentas.MapPost("/{id:int}/desbloqueo", async (int id, ServicioCuentas servicio) =>
{
    var usuario = await servicio.ObtenerAsync(id);
    if (usuario is null)
    {
        return NoEncontrada();
    }

    await servicio.DesbloquearAsync(usuario);
    return Results.NoContent();
});

cuentas.MapPut("/{id:int}/contrasena", async (
    int id,
    SolicitudDeRestablecimientoDeContrasena solicitud,
    ServicioCuentas servicio) =>
{
    if (string.IsNullOrWhiteSpace(solicitud.ContrasenaNueva) ||
        solicitud.ContrasenaNueva.Length < Usuario.LongitudMinimaDeContrasena)
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["contrasenaNueva"] =
                [$"La contraseña debe tener al menos {Usuario.LongitudMinimaDeContrasena} caracteres."]
        });
    }

    var usuario = await servicio.ObtenerAsync(id);
    if (usuario is null)
    {
        return NoEncontrada();
    }

    await servicio.RestablecerContrasenaAsync(usuario, solicitud.ContrasenaNueva);
    return Results.NoContent();
});

// El tema lo elige cada cuenta para sí misma, también el Encargado de ventas (CDU-20).
app.MapPut("/cuentas/{id:int}/tema", async (
    int id,
    SolicitudDeTema solicitud,
    ContextoDeOperacion contexto,
    ServicioCuentas servicio) =>
{
    if (id != contexto.Usuario.Id)
    {
        return Results.Problem(
            statusCode: StatusCodes.Status403Forbidden,
            title: "No tiene permiso para usar esta función.");
    }

    await servicio.ElegirTemaAsync(solicitud.Tema);
    return Results.NoContent();
});

var roles = app.MapGroup("/roles")
    .AddEndpointFilter<FiltroDeAdministrador>();

roles.MapGet("", async (ServicioCatalogos catalogos) =>
{
    var lista = await catalogos.ListarRolesAsync();
    return Results.Ok(lista.Select(MapearRol).ToList());
});

var sedes = app.MapGroup("/sedes")
    .AddEndpointFilter<FiltroDeAdministrador>();

sedes.MapGet("", async (ServicioCatalogos catalogos) =>
{
    var lista = await catalogos.ListarSedesAsync();
    return Results.Ok(lista.Select(MapearSede).ToList());
});

app.MapGet("/tarifas/vigente", async (
    DateOnly fecha,
    Sentido sentido,
    ServicioTarifas servicio) =>
{
    var tarifa = await servicio.ObtenerTarifaVigenteAsync(fecha, sentido);
    return Results.Ok(MapearTarifa(tarifa));
}).AddEndpointFilter<FiltroDeVentas>();

app.MapGet("/tipos-de-vehiculo", async (ServicioParametros servicio) =>
{
    var tipos = await servicio.ObtenerTiposDeVehiculoAsync();
    return Results.Ok(tipos.Select(MapearTipoDeVehiculo).ToList());
}).AddEndpointFilter<FiltroDeVentas>().AddEndpointFilter<FiltroDeCatalogo>();

app.MapGet("/destinos", async (ServicioParametros servicio) =>
{
    var destinos = await servicio.ObtenerDestinosAsync();
    return Results.Ok(destinos
        .Select(destino => new DatosDeDestino
        {
            Id = destino.Id,
            Nombre = destino.Nombre,
            Orden = destino.Orden
        })
        .ToList());
}).AddEndpointFilter<FiltroDeVentas>().AddEndpointFilter<FiltroDeCatalogo>();

var tarifas = app.MapGroup("/tarifas")
    .AddEndpointFilter<FiltroDeAdministrador>();

tarifas.MapGet("", async (ServicioTarifas servicio) =>
{
    var lista = await servicio.ListarTarifasAsync();
    return Results.Ok(lista.Select(MapearTarifa).ToList());
});

tarifas.MapPut("/regular/{sentido}", async (
    Sentido sentido,
    SolicitudDeTarifaRegular solicitud,
    ServicioTarifas servicio) =>
{
    await servicio.FijarTarifaRegularAsync(sentido, solicitud.Importe);
    return Results.NoContent();
});

tarifas.MapPost("", async (SolicitudDeTarifa solicitud, ServicioTarifas servicio) =>
{
    var tarifa = await servicio.GuardarTarifaAsync(solicitud);
    return Results.Ok(MapearTarifa(tarifa));
});

tarifas.MapPut("/{id:int}", async (
    int id,
    SolicitudDeTarifa solicitud,
    ServicioTarifas servicio) =>
{
    var tarifa = await servicio.ActualizarTarifaAsync(id, solicitud);
    return Results.Ok(MapearTarifa(tarifa));
});

tarifas.MapDelete("/{id:int}", async (int id, ServicioTarifas servicio) =>
{
    await servicio.QuitarTarifaAsync(id);
    return Results.NoContent();
});

// Leer los parámetros (horarios de salida, plazo, aviso previo) lo necesitan también las cuentas
// que venden: con ellos se arman los horarios del registro y de «Modificar». Cambiarlos sigue
// siendo solo del Administrador (RNF-21).
app.MapGet("/parametros", async (ServicioParametros servicio) =>
{
    var lista = await servicio.ListarParametrosAsync();
    return Results.Ok(lista.Select(MapearParametro).ToList());
})
    .AddEndpointFilter<FiltroDeVentas>()
    .AddEndpointFilter<FiltroDeCatalogo>();

var parametros = app.MapGroup("/parametros")
    .AddEndpointFilter<FiltroDeAdministrador>();

parametros.MapPut("/{nombre}", async (
    string nombre,
    SolicitudDeParametro solicitud,
    ServicioParametros servicio) =>
{
    await servicio.GuardarParametroAsync(nombre, solicitud.Valor);
    return Results.NoContent();
});

parametros.MapPost("/horarios", async (
    SolicitudDeHorario solicitud,
    ServicioParametros servicio) =>
{
    if (!IntentarLeerHora(solicitud.Hora, out var hora))
    {
        return HoraInvalida();
    }

    await servicio.AgregarHorarioAsync(hora);
    return Results.NoContent();
});

parametros.MapDelete("/horarios/{hora}", async (
    string hora,
    ServicioParametros servicio) =>
{
    if (!IntentarLeerHora(hora, out var valor))
    {
        return HoraInvalida();
    }

    await servicio.QuitarHorarioAsync(valor);
    return Results.NoContent();
});

var soloAdministrador = app.MapGroup("/pasajes")
    .AddEndpointFilter<FiltroDeAdministrador>();

soloAdministrador.MapGet("/cantidad", async (string hora, ServicioConsultas servicio) =>
{
    if (!IntentarLeerHora(hora, out var valor))
    {
        return HoraInvalida();
    }

    var cantidad = await servicio.ContarPasajesDelHorarioAsync(valor);
    return Results.Ok(cantidad);
});

soloAdministrador.MapPut("/{id:long}", async (
    long id,
    CambiosDelPasaje cambios,
    ServicioGestionDePasajes servicio) =>
{
    var padres = string.Join(
        " / ",
        new[] { cambios.NombrePadre?.Trim(), cambios.NombreMadre?.Trim() }
            .Where(s => !string.IsNullOrWhiteSpace(s)));
    var solicitud = new SolicitudDeModificacionDePasaje(
        cambios.IdUnidadDeSalida,
        cambios.NumeroAsiento,
        cambios.NombrePasajero,
        cambios.TipoDocumento,
        cambios.NumeroDocumento,
        cambios.Telefono,
        cambios.EsMenorSinPadres,
        string.IsNullOrWhiteSpace(padres) ? null : padres,
        cambios.MotivoViajeMenor,
        cambios.PagosAdicionales,
        cambios.FechaHoraSalida);
    var resultado = await servicio.ModificarAsync(id, solicitud);
    var datos = MapearPasaje(resultado.Pasaje);
    datos.RequiereReimpresion = resultado.RequiereReimpresion;
    return Results.Ok(datos);
});

soloAdministrador.MapPost("/{id:long}/anulacion", async (
    long id,
    SolicitudDeAnulacionDePasaje solicitud,
    ServicioGestionDePasajes servicio) =>
{
    var pasaje = await servicio.AnularAsync(id, solicitud);
    return Results.Ok(MapearPasaje(pasaje));
});

soloAdministrador.MapPost("/{id:long}/no-se-presento", async (
    long id,
    ServicioGestionDePasajes servicio) =>
{
    var pasaje = await servicio.MarcarNoSePresentoAsync(id);
    return Results.Ok(MapearPasaje(pasaje));
});

var pasajesDiferidos = app.MapGroup("/pasajes-diferidos")
    .AddEndpointFilter<FiltroDeAdministrador>();

pasajesDiferidos.MapPost("", async (
    SolicitudDePasaje solicitud,
    ServicioReservasYVentas servicio,
    IRepositorioPasajes pasajes) =>
{
    try
    {
        var pasaje = await servicio.RegistrarDiferidoAsync(solicitud);
        return Results.Ok(MapearPasaje(pasaje));
    }
    catch (PostgresException postgres) when (
        postgres.SqlState == PostgresErrorCodes.UniqueViolation &&
        postgres.ConstraintName is "ux_pasaje_asiento_vigente" or "ux_pasaje_asiento" &&
        solicitud.UnidadDeSalidaId is long unidadId)
    {
        var ocupante = await pasajes.BuscarPorAsientoAsync(unidadId, solicitud.NumeroAsiento);
        if (ocupante is not null)
        {
            throw new AsientoOcupadoException(
                "El asiento ya está ocupado por otro pasaje de esa salida. Elija otro asiento; el número del talonario se conserva.",
                new AsientoOcupado(
                    solicitud.NumeroAsiento,
                    $"P-{ocupante.Id:D4}",
                    ZonaHorariaLima.AHoraLocal(ocupante.FechaVenta)));
        }

        throw;
    }
});

var ventas = app.MapGroup("")
    .AddEndpointFilter<FiltroDeVentas>();

ventas.MapGet("/salidas/{sentido}/{fechaHora}/unidades", async (
    Sentido sentido,
    string fechaHora,
    ServicioAsientos servicio) =>
{
    if (!IntentarLeerFechaHora(fechaHora, out var valor))
    {
        return FechaHoraInvalida();
    }

    var unidades = await servicio.ObtenerAsientosAsync(sentido, valor);
    return Results.Ok(unidades.Select(MapearUnidad));
});

ventas.MapPost("/salidas/{sentido}/{fechaHora}/unidades", async (
    Sentido sentido,
    string fechaHora,
    SolicitudDeUnidadDeSalida solicitud,
    ServicioAsientos servicio) =>
{
    if (!IntentarLeerFechaHora(fechaHora, out var valor))
    {
        return FechaHoraInvalida();
    }

    var unidad = await servicio.AbrirUnidadAsync(sentido, valor, solicitud);
    return Results.Ok(MapearUnidad(unidad));
});

// Quitar una unidad individual que se abrió de más (sin pasajes y antes de su salida).
ventas.MapDelete("/unidades/{id:long}", async (long id, ServicioAsientos servicio) =>
{
    await servicio.EliminarUnidadAsync(id);
    return Results.NoContent();
});

ventas.MapPost("/reservas", async (SolicitudDePasaje solicitud, ServicioReservasYVentas servicio) =>
{
    var pasaje = await servicio.RegistrarReservaAsync(solicitud);
    return Results.Ok(MapearPasaje(pasaje));
});

ventas.MapPost("/ventas", async (SolicitudDePasaje solicitud, ServicioReservasYVentas servicio) =>
{
    var pasaje = await servicio.RegistrarVentaAsync(solicitud);
    return Results.Ok(MapearPasaje(pasaje));
});

ventas.MapPost("/grupos", async (
    SolicitudDeGrupo solicitud,
    ServicioReservasYVentas servicio,
    IRepositorioParametros parametros) =>
{
    var grupo = await servicio.RegistrarGrupoAsync(solicitud);
    var tipos = await parametros.ListarTiposDeVehiculoAsync();
    return Results.Ok(MapearGrupo(grupo, tipos));
});

var grupos = app.MapGroup("/grupos")
    .AddEndpointFilter<FiltroDeAdministrador>();

// Consultar un grupo es de los dos roles (el Encargado de ventas consulta pasajes y emite
// boletos, RF-23); modificarlo sigue siendo solo del Administrador.
ventas.MapPost("/grupos/{id:long}/cobros", async (
    long id,
    List<PagoSolicitado> pagos,
    ServicioReservasYVentas servicio,
    ServicioParametros parametros) =>
{
    var grupo = await servicio.CobrarGrupoAsync(id, pagos);
    return grupo is null
        ? NoEncontradoGrupo()
        : Results.Ok(MapearGrupo(grupo, await parametros.ObtenerTiposDeVehiculoAsync()));
});

ventas.MapGet("/grupos/{id:long}", async (
    long id,
    ServicioGestionDePasajes servicio,
    ServicioParametros parametros) =>
{
    var grupo = await servicio.ObtenerGrupoAsync(id);

    if (grupo is null)
    {
        return NoEncontradoGrupo();
    }

    var tipos = await parametros.ObtenerTiposDeVehiculoAsync();
    return Results.Ok(MapearGrupo(grupo, tipos));
});

grupos.MapPut("/{id:long}", async (
    long id,
    SolicitudDeGrupo solicitud,
    ServicioGestionDePasajes servicio,
    ServicioParametros parametros) =>
{
    var grupo = await servicio.ModificarGrupoAsync(id, solicitud);
    var tipos = await parametros.ObtenerTiposDeVehiculoAsync();
    return Results.Ok(MapearGrupo(grupo, tipos));
});

grupos.MapPost("/{id:long}/cancelacion", async (
    long id,
    SolicitudDeCancelacionDeGrupo solicitud,
    ServicioGestionDePasajes servicio,
    ServicioParametros parametros) =>
{
    var grupo = await servicio.CancelarGrupoAsync(id, solicitud);
    return Results.Ok(MapearGrupo(grupo, await parametros.ObtenerTiposDeVehiculoAsync()));
});

ventas.MapGet("/pasajes", async (
    string? fecha,
    string? hora,
    Sentido? sentido,
    EstadoPasaje? estado,
    string? documento,
    int? pagina,
    ServicioConsultas servicio,
    IReloj reloj) =>
{
    var fechaFiltro = ZonaHorariaLima.FechaLocal(reloj.Ahora);

    if (!string.IsNullOrWhiteSpace(fecha) && !DateOnly.TryParse(fecha, out fechaFiltro))
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["fecha"] = ["Escriba la fecha en formato aaaa-MM-dd."]
        });
    }

    TimeOnly? horaFiltro = null;
    if (!string.IsNullOrWhiteSpace(hora))
    {
        if (!IntentarLeerHora(hora, out var valor))
        {
            return HoraInvalida();
        }

        horaFiltro = valor;
    }

    var pasajes = await servicio.ConsultarAsync(new FiltroDePasajes(
        fechaFiltro,
        horaFiltro,
        sentido,
        estado,
        documento,
        Pagina: pagina ?? 0));

    return Results.Ok(pasajes.Select(MapearPasaje).ToList());
});

ventas.MapGet("/pasajes/{id:long}", async (long id, ServicioConsultas servicio) =>
{
    var pasaje = await servicio.ObtenerDetalleAsync(id);
    if (pasaje is null)
    {
        return NoEncontradaPasaje();
    }

    return Results.Ok(MapearPasaje(pasaje));
});

ventas.MapPost("/pasajes/{id:long}/cobros", async (
    long id,
    List<PagoSolicitado> pagos,
    ServicioCobros servicio) =>
{
    var pasaje = await servicio.RegistrarCobroDelSaldoAsync(id, pagos);
    return Results.Ok(MapearPasaje(pasaje));
});

ventas.MapPost("/boletos/{serie}-{numero:int}/impresiones", async (
    string serie,
    int numero,
    ServicioBoletos servicio) =>
{
    await servicio.RegistrarImpresionAsync(serie, numero);
    return Results.NoContent();
});

ventas.MapPost("/boletos/{serie}-{numero:int}/reimpresiones", async (
    string serie,
    int numero,
    bool? conIntegrantes,
    ServicioBoletos servicio) =>
{
    await servicio.RegistrarReimpresionAsync(serie, numero, conIntegrantes ?? false);
    return Results.NoContent();
});

ventas.MapPost("/boletos/{serie}-{numero:int}/fallas", async (
    string serie,
    int numero,
    SolicitudDeFallaDeImpresion? solicitud,
    ServicioBoletos servicio) =>
{
    await servicio.RegistrarFallaAsync(serie, numero, solicitud?.Motivo);
    return Results.NoContent();
});

app.MapearRutasDeSalidas();

var cuadre = app.MapGroup("/cuadre")
    .AddEndpointFilter<FiltroDeCuadre>();

cuadre.MapGet("", async (
    string? desde,
    string? hasta,
    ServicioCuadre servicio) =>
{
    var errores = new Dictionary<string, string[]>();

    if (string.IsNullOrWhiteSpace(desde))
    {
        errores["desde"] = ["Elija la fecha 'Desde'."];
    }

    if (string.IsNullOrWhiteSpace(hasta))
    {
        errores["hasta"] = ["Elija la fecha 'Hasta'."];
    }

    if (errores.Count > 0)
    {
        return Results.ValidationProblem(errores);
    }

    if (!DateOnly.TryParseExact(
            desde!.Trim(),
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var fechaDesde))
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["desde"] = ["Escriba la fecha 'Desde' en formato aaaa-MM-dd."]
        });
    }

    if (!DateOnly.TryParseExact(
            hasta!.Trim(),
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var fechaHasta))
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["hasta"] = ["Escriba la fecha 'Hasta' en formato aaaa-MM-dd."]
        });
    }

    var resultado = await servicio.ObtenerAsync(new ConsultaDeCuadre(fechaDesde, fechaHasta));
    return Results.Ok(MapearCuadre(resultado));
});

// IC-02, IS-02: la laptop informa el corte al volver la conexión; lo anota cualquier rol.
ventas.MapPost("/cortes-de-conexion", async (
    SolicitudDeCorteDeConexion solicitud,
    ServicioBitacora servicio,
    IReloj reloj) =>
{
    await servicio.RegistrarCorteDeConexionAsync(
        solicitud.Desde,
        solicitud.Hasta,
        solicitud.Tipo,
        reloj.Ahora);
    return Results.NoContent();
});

var bitacora = app.MapGroup("/bitacora")
    .AddEndpointFilter<FiltroDeBitacora>();

bitacora.MapGet("", async (
    string? desde,
    string? hasta,
    int? pagina,
    int? usuario,
    long? pasaje,
    ServicioBitacora servicio) =>
{
    var errores = new Dictionary<string, string[]>();

    if (string.IsNullOrWhiteSpace(desde))
    {
        errores["desde"] = ["Elija la fecha 'Desde'."];
    }

    if (string.IsNullOrWhiteSpace(hasta))
    {
        errores["hasta"] = ["Elija la fecha 'Hasta'."];
    }

    if (errores.Count > 0)
    {
        return Results.ValidationProblem(errores);
    }

    if (!DateOnly.TryParseExact(
            desde!.Trim(),
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var fechaDesde))
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["desde"] = ["Escriba la fecha 'Desde' en formato aaaa-MM-dd."]
        });
    }

    if (!DateOnly.TryParseExact(
            hasta!.Trim(),
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var fechaHasta))
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["hasta"] = ["Escriba la fecha 'Hasta' en formato aaaa-MM-dd."]
        });
    }

    var resultado = await servicio.ConsultarAsync(
        new ConsultaDeBitacora(fechaDesde, fechaHasta, pagina ?? 0, usuario, pasaje));
    return Results.Ok(resultado.Select(MapearRegistroDeBitacora).ToList());
});

// La llama el programador de tareas de Supabase con su clave, sin sesión (CDU-22).
app.MapPost("/copia-de-datos/semanal", (HttpContext contexto, EjecutorDeCopias ejecutor) =>
{
    if (!TieneLaClaveDelProgramador(contexto, opcionesDeCopia))
    {
        return ClaveDelProgramadorInvalida();
    }

    ejecutor.Pedir();
    return Results.Accepted();
});

// Punto 70: la llama cada día el programador de tareas de Supabase con la misma clave, sin sesión.
app.MapPost("/tareas/diarias", async (HttpContext contexto, ServicioTareasDiarias servicio) =>
{
    if (!TieneLaClaveDelProgramador(contexto, opcionesDeCopia))
    {
        return ClaveDelProgramadorInvalida();
    }

    await servicio.HacerTareasDiariasAsync();
    return Results.NoContent();
});

app.MapGet("/copia-de-datos/estado", async (ServicioCopiaDeDatos servicio) =>
    Results.Ok(await servicio.ObtenerEstadoAsync()))
    .AddEndpointFilter<FiltroDeAdministrador>();

app.MapGet("/reportes-anuales/pendiente", async (ServicioReporteAnual servicio) =>
    Results.Ok(await servicio.ObtenerPendienteAsync()))
    .AddEndpointFilter<FiltroDeAdministrador>();

pasajesDiferidos.MapPost("/sellados", async (
    DiferidoSellado sellado,
    ContextoDeOperacion operacion,
    ServicioReservasYVentas servicio) =>
{
    if (operacion.ClaveDeOperacion is null && sellado.ClaveDeOperacion != Guid.Empty)
    {
        operacion.ClaveDeOperacion = sellado.ClaveDeOperacion;
    }

    var pasaje = await servicio.RegistrarDiferidoSelladoAsync(sellado);
    return Results.Ok(MapearPasaje(pasaje));
});

app.MapGet("/versiones/{plataforma}/ultima", async (
    string plataforma,
    ServicioVersiones servicio) =>
{
    if (!Enum.TryParse<Plataforma>(plataforma, ignoreCase: true, out var valor))
    {
        return Results.BadRequest();
    }

    var ultima = await servicio.ObtenerUltimaAsync(valor);
    return ultima is null ? Results.NotFound() : Results.Ok(ultima);
});

app.MapGet("/versiones/{plataforma}/instalador", async (
    string plataforma,
    ServicioVersiones servicio) =>
{
    if (!Enum.TryParse<Plataforma>(plataforma, ignoreCase: true, out var valor))
    {
        return Results.BadRequest();
    }

    var instalador = await servicio.DescargarInstaladorAsync(valor);
    var nombre = valor == Plataforma.Android
        ? "kataleya.apk"
        : "kataleya-instalador.exe";
    return Results.File(instalador, "application/octet-stream", nombre);
});

app.MapGet("/seguridad", async (
    PeriodoDeSeguridad? periodo,
    ServicioSeguridad servicio) =>
    Results.Ok(await servicio.ObtenerResumenAsync(periodo ?? PeriodoDeSeguridad.Ultimos7Dias)))
    .AddEndpointFilter<FiltroDeSoporte>();

app.MapPost("/reportes-anuales/{anio:int}", async (
    int anio,
    SolicitudDeReporteAnual solicitud,
    ServicioReporteAnual servicio) =>
    Results.Ok(await servicio.GenerarAsync(anio, solicitud.ContrasenaPdf)))
    .AddEndpointFilter<FiltroDeAdministrador>();

app.Run();

static bool TieneLaClaveDelProgramador(HttpContext contexto, OpcionesDeCopia opciones) =>
    !string.IsNullOrEmpty(opciones.ClaveDelProgramador) &&
    CryptographicOperations.FixedTimeEquals(
        Encoding.UTF8.GetBytes(contexto.Request.Headers["X-Clave-Programador"].ToString()),
        Encoding.UTF8.GetBytes(opciones.ClaveDelProgramador));

static IResult ClaveDelProgramadorInvalida() =>
    Results.Problem(
        statusCode: StatusCodes.Status401Unauthorized,
        title: "La clave del programador de tareas no es válida.");

static string ObtenerIp(HttpContext http) =>
    http.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";

static DatosDeUnidad MapearUnidad(UnidadDeSalidaDisponible unidad)
{
    var ocupados = unidad.AsientosOcupados.ToHashSet();

    return new DatosDeUnidad
    {
        Id = unidad.Id,
        Numero = unidad.Numero,
        Sentido = unidad.Sentido,
        TipoVehiculoId = unidad.TipoVehiculoId,
        TipoVehiculoNombre = unidad.TipoVehiculoNombre,
        CantidadAsientos = unidad.CantidadAsientos,
        FechaHoraSalida = unidad.FechaHoraSalida,
        Estado = unidad.Estado.ToString(),
        AbiertaPor = unidad.AbiertaPor,
        Asientos = Enumerable.Range(1, unidad.CantidadAsientos)
            .Select(numero => new DatosDeAsiento
            {
                Numero = numero,
                Ocupado = ocupados.Contains(numero)
            })
            .ToList()
    };
}

static DatosDePasaje MapearPasaje(Pasaje pasaje) => new()
{
    Id = pasaje.Id,
    UnidadDeSalidaId = pasaje.UnidadDeSalidaId,
    GrupoId = pasaje.GrupoId,
    CodigoDeGrupo = pasaje.CodigoDeGrupo,
    NumeroAsiento = pasaje.NumeroAsiento,
    NombrePasajero = pasaje.NombrePasajero,
    TipoDocumento = pasaje.TipoDocumento,
    NumeroDocumento = pasaje.NumeroDocumento,
    Celular = pasaje.Celular,
    Origen = pasaje.Origen,
    Destino = pasaje.Destino,
    FechaHoraSalida = pasaje.FechaHoraSalida,
    FechaVenta = pasaje.FechaVenta,
    Importe = pasaje.Importe,
    TarifaOriginal = pasaje.TarifaOriginal,
    PrecioCambiado = pasaje.PrecioCambiado,
    Adelanto = pasaje.Estado == EstadoPasaje.ReservadoConAdelanto
        ? pasaje.Pagado
        : 0,
    Pagado = pasaje.Pagado,
    Saldo = pasaje.Saldo,
    Estado = pasaje.Estado.ToString(),
    TipoRegistro = pasaje.TipoRegistro.ToString(),
    EsDiferido = pasaje.EsDiferido,
    EscritoSinConexion = pasaje.EscritoSinConexion,
    EsResponsable = pasaje.EsResponsable,
    Emisor = pasaje.Emisor,
    EsMenor = pasaje.EsMenor,
    NombrePadreMadre = pasaje.NombrePadreMadre,
    MotivoMenor = pasaje.MotivoMenor,
    MotivoAnulacion = pasaje.MotivoDeAnulacion,
    FechaAnulacion = pasaje.FechaDeAnulacion,
    Boleto = pasaje.Boleto is null ? null : MapearBoleto(pasaje.Boleto, pasaje.CodigoDeGrupo),
    Pagos = pasaje.Pagos
        .Select(pago => new DatosDePago
        {
            Monto = pago.Monto,
            MedioDePago = pago.MedioDePago,
            Tipo = pago.Tipo.ToString(),
            FechaPago = pago.FechaPago,
            Cobrador = pago.Cobrador
        })
        .ToList()
};

static DatosDeRegistroDeBitacora MapearRegistroDeBitacora(
    RegistroDeBitacora registro) => new()
{
    Id = registro.Id,
    FechaHora = registro.FechaHora,
    UsuarioId = registro.Usuario.Id,
    Usuario = registro.Usuario.NombrePersona,
    Operacion = registro.Operacion,
    PasajeId = registro.PasajeId,
    CuentaAfectada = registro.CuentaAfectada,
    ValorAnterior = registro.ValorAnterior,
    ValorNuevo = registro.ValorNuevo,
    ClaveDeOperacion = registro.ClaveDeOperacion
};

static DatosDeCuadre MapearCuadre(Cuadre cuadre) => new()
{
    Desde = cuadre.Desde,
    Hasta = cuadre.Hasta,
    Totales = MapearTotalesDeCuadre(cuadre.Totales),
    Emisores = cuadre.Emisores
        .Select(emisor => new DatosDeCuadrePorEmisor
        {
            EmisorId = emisor.EmisorId,
            Emisor = emisor.Emisor,
            Totales = MapearTotalesDeCuadre(emisor.Totales),
            Movimientos = emisor.Movimientos
                .Select(MapearMovimientoDeCuadre)
                .ToList(),
            PasajesAnulados = emisor.PasajesAnulados
                .Select(MapearPasajeAnuladoDeCuadre)
                .ToList(),
            AdelantosPendientes = emisor.AdelantosPendientes
                .Select(MapearAdelantoPendienteDeCuadre)
                .ToList()
        })
        .ToList()
};

static DatosDeTotalesDeCuadre MapearTotalesDeCuadre(TotalesDeCuadre totales) => new()
{
    CobradoEfectivo = totales.CobradoEfectivo,
    CobradoYape = totales.CobradoYape,
    CobradoPlin = totales.CobradoPlin,
    Devoluciones = totales.Devoluciones,
    TotalNeto = totales.TotalNeto,
    AdelantosRetenidos = totales.AdelantosRetenidos,
    CantidadPasajesAnulados = totales.CantidadPasajesAnulados,
    ImportePasajesAnulados = totales.ImportePasajesAnulados,
    CantidadAdelantosPendientes = totales.CantidadAdelantosPendientes,
    ImporteAdelantosPendientes = totales.ImporteAdelantosPendientes
};

static DatosDeMovimientoDeCuadre MapearMovimientoDeCuadre(
    MovimientoDeCuadre movimiento) => new()
{
    PagoId = movimiento.PagoId,
    PasajeId = movimiento.PasajeId,
    GrupoId = movimiento.GrupoId,
    CodigoDeGrupo = movimiento.CodigoDeGrupo,
    FechaPago = movimiento.FechaPago,
    Monto = movimiento.Monto,
    MedioDePago = movimiento.MedioDePago,
    Tipo = movimiento.Tipo.ToString(),
    Cobrador = movimiento.Cobrador,
    Emisor = movimiento.Emisor,
    NombrePasajero = movimiento.NombrePasajero,
    NumeroDocumento = movimiento.NumeroDocumento,
    NumeroAsiento = movimiento.NumeroAsiento,
    Origen = movimiento.Origen,
    Destino = movimiento.Destino,
    FechaHoraSalida = movimiento.FechaHoraSalida,
    Importe = movimiento.Importe,
    Estado = movimiento.Estado.ToString(),
    MotivoAnulacion = movimiento.MotivoDeAnulacion,
    FechaAnulacion = movimiento.FechaDeAnulacion
};

static DatosDePasajeAnuladoCuadre MapearPasajeAnuladoDeCuadre(
    PasajeDeCuadre pasaje) => new()
{
    PasajeId = pasaje.Id,
    GrupoId = pasaje.GrupoId,
    CodigoDeGrupo = pasaje.CodigoDeGrupo,
    NumeroAsiento = pasaje.NumeroAsiento,
    NombrePasajero = pasaje.NombrePasajero,
    NumeroDocumento = pasaje.NumeroDocumento,
    Origen = pasaje.Origen,
    Destino = pasaje.Destino,
    FechaHoraSalida = pasaje.FechaHoraSalida,
    Importe = pasaje.Importe,
    Pagado = pasaje.Pagado,
    AdelantoRetenido = Math.Max(0, pasaje.Pagado),
    FechaAnulacion = pasaje.FechaDeAnulacion,
    MotivoAnulacion = pasaje.MotivoDeAnulacion
};

static DatosDeAdelantoPendienteCuadre MapearAdelantoPendienteDeCuadre(
    PasajeDeCuadre pasaje) => new()
{
    PasajeId = pasaje.Id,
    GrupoId = pasaje.GrupoId,
    CodigoDeGrupo = pasaje.CodigoDeGrupo,
    NumeroAsiento = pasaje.NumeroAsiento,
    NombrePasajero = pasaje.NombrePasajero,
    NumeroDocumento = pasaje.NumeroDocumento,
    Origen = pasaje.Origen,
    Destino = pasaje.Destino,
    FechaHoraSalida = pasaje.FechaHoraSalida,
    Importe = pasaje.Importe,
    Pagado = pasaje.Pagado,
    Saldo = pasaje.Saldo,
    Estado = pasaje.Estado.ToString()
};

static DatosDeBoleto MapearBoleto(
    BoletoDeViaje boleto,
    string? codigoDeGrupo) => new()
{
    Serie = boleto.Numero.Serie,
    Correlativo = boleto.Numero.Correlativo,
    Numero = boleto.Numero.Texto,
    FechaEmision = boleto.FechaEmision,
    EmitidoPor = boleto.EmitidoPor,
    Grupo = codigoDeGrupo,
    FechaHoraImpresion = boleto.FechaHoraImpresion
};

static DatosDeGrupo MapearGrupo(
    Grupo grupo,
    IReadOnlyList<TipoDeVehiculo> tipos) => new()
{
    Id = grupo.Id,
    Codigo = grupo.Codigo,
    Origen = grupo.Origen,
    Destino = grupo.Destino,
    LugarDeRecojo = grupo.LugarDeRecojo,
    FechaHoraSalida = grupo.FechaHoraSalida,
    PrecioAcordado = grupo.PrecioAcordado,
    Pagado = grupo.Pagado,
    Saldo = grupo.Saldo,
    Estado = grupo.Estado.ToString(),
    Capacidad = grupo.Unidades.Sum(unidad =>
        tipos.FirstOrDefault(tipo => tipo.Id == unidad.TipoVehiculoId)?.CantidadDeAsientos ?? 0),
    TelefonoContacto = grupo.TelefonoContacto,
    Responsable = grupo.Responsable,
    Boleto = grupo.Pasajes
        .FirstOrDefault(pasaje => pasaje.EsResponsable)?.Boleto is BoletoDeViaje boleto
            ? MapearBoleto(boleto, grupo.Codigo)
            : null,
    Unidades = grupo.Unidades
        .Select(unidad =>
        {
            var tipo = tipos.FirstOrDefault(item => item.Id == unidad.TipoVehiculoId);
            return new DatosDeUnidadDelGrupo
            {
                Id = unidad.Id,
                Numero = unidad.Numero,
                TipoVehiculoId = unidad.TipoVehiculoId,
                TipoVehiculoNombre = tipo?.Nombre ?? string.Empty,
                CantidadAsientos = tipo?.CantidadDeAsientos ?? 0,
                FechaHoraSalida = unidad.FechaHoraSalida,
                Estado = unidad.Estado.ToString(),
                AbiertaPor = unidad.AbiertaPor
            };
        })
        .ToList(),
    Pasajes = grupo.Pasajes.Select(MapearPasaje).ToList(),
    Pagos = grupo.Pagos
        .Select(pago => new DatosDePago
        {
            Monto = pago.Monto,
            MedioDePago = pago.MedioDePago,
            Tipo = pago.Tipo.ToString(),
            FechaPago = pago.FechaPago,
            Cobrador = pago.Cobrador
        })
        .ToList()
};

static IResult NoEncontradaPasaje() =>
    Results.Problem(
        statusCode: StatusCodes.Status404NotFound,
        title: "No se encontró el pasaje.");

static IResult NoEncontradoGrupo() =>
    Results.Problem(
        statusCode: StatusCodes.Status404NotFound,
        title: "No se encontró el grupo.");

static Dictionary<string, string[]> ValidarCuenta(SolicitudDeCuenta solicitud)
{
    var errores = new Dictionary<string, string[]>();

    if (string.IsNullOrWhiteSpace(solicitud.NombrePersona))
    {
        errores["nombre"] = ["Escriba el nombre."];
    }
    else if (solicitud.NombrePersona.Trim().Length > Usuario.LongitudMaximaDelNombre)
    {
        errores["nombre"] =
            [$"El nombre no puede superar los {Usuario.LongitudMaximaDelNombre} caracteres."];
    }

    if (string.IsNullOrWhiteSpace(solicitud.NombreUsuario))
    {
        errores["nombreUsuario"] = ["Escriba el nombre de usuario."];
    }
    else if (solicitud.NombreUsuario.Trim().Length > Usuario.LongitudMaximaDelNombreUsuario)
    {
        errores["nombreUsuario"] =
            [$"El nombre de usuario no puede superar los {Usuario.LongitudMaximaDelNombreUsuario} caracteres."];
    }

    if (string.IsNullOrWhiteSpace(solicitud.ContrasenaInicial) ||
        solicitud.ContrasenaInicial.Length < Usuario.LongitudMinimaDeContrasena)
    {
        errores["contrasenaInicial"] =
            [$"La contraseña debe tener al menos {Usuario.LongitudMinimaDeContrasena} caracteres."];
    }

    if (solicitud.IdRol <= 0)
    {
        errores["idRol"] = ["Elija un rol."];
    }

    if (solicitud.IdSede <= 0)
    {
        errores["idSede"] = ["Elija una sede."];
    }

    return errores;
}

static Dictionary<string, string[]> ValidarCambiosDeCuenta(CambiosDeCuenta cambios)
{
    var errores = new Dictionary<string, string[]>();

    if (string.IsNullOrWhiteSpace(cambios.NombrePersona))
    {
        errores["nombre"] = ["Escriba el nombre."];
    }
    else if (cambios.NombrePersona.Trim().Length > Usuario.LongitudMaximaDelNombre)
    {
        errores["nombre"] =
            [$"El nombre no puede superar los {Usuario.LongitudMaximaDelNombre} caracteres."];
    }

    if (cambios.IdRol <= 0)
    {
        errores["idRol"] = ["Elija un rol."];
    }

    return errores;
}

static IResult NoEncontrada() =>
    Results.Problem(
        statusCode: StatusCodes.Status404NotFound,
        title: "No se encontró la cuenta.");

static DatosDeCuenta MapearCuenta(Usuario usuario) =>
    new()
    {
        Id = usuario.Id,
        NombrePersona = usuario.NombrePersona,
        NombreUsuario = usuario.NombreUsuario,
        Rol = usuario.Rol.Nombre,
        Sede = usuario.Sede.Nombre,
        Estado = usuario.Estado,
        FinBloqueo = usuario.FinBloqueo,
        PuedeDesactivarse = usuario.PuedeDesactivarse()
    };

static DatosDeRol MapearRol(Rol rol) =>
    new()
    {
        Id = rol.Id,
        Nombre = rol.Nombre
    };

static DatosDeSede MapearSede(Sede sede) =>
    new()
    {
        Id = sede.Id,
        Nombre = sede.Nombre
    };

static DatosDeTarifa MapearTarifa(Tarifa tarifa) => tarifa switch
{
    TarifaRegular regular => new DatosDeTarifa
    {
        Id = regular.Id,
        Nombre = null,
        Importe = regular.Importe,
        Vigencia = null,
        FijadaPor = regular.FijadaPor,
        Sentido = regular.Sentido.ToString()
    },
    TarifaProgramada programada => new DatosDeTarifa
    {
        Id = programada.Id,
        Nombre = programada.Nombre,
        Importe = programada.Importe,
        Vigencia = programada.Vigencia,
        FijadaPor = programada.FijadaPor,
        Sentido = programada.Sentido?.ToString()
    },
    _ => throw new ArgumentOutOfRangeException(nameof(tarifa), "El tipo de tarifa no es válido.")
};

static DatosDeParametro MapearParametro(ParametroDelNegocio parametro) =>
    new()
    {
        Nombre = parametro.Nombre,
        Valor = parametro.Valor
    };

static DatosDeTipoDeVehiculo MapearTipoDeVehiculo(TipoDeVehiculo tipo) =>
    new()
    {
        Id = tipo.Id,
        Nombre = tipo.Nombre,
        CantidadDeAsientos = tipo.CantidadDeAsientos,
        Distribucion = tipo.Distribucion
    };

static bool IntentarLeerHora(string? texto, out TimeOnly hora) =>
    TimeOnly.TryParseExact(
        texto?.Trim(),
        ["H:mm", "HH:mm"],
        CultureInfo.InvariantCulture,
        DateTimeStyles.None,
        out hora);

static IResult HoraInvalida() =>
    Results.ValidationProblem(new Dictionary<string, string[]>
    {
        ["hora"] = ["Escriba la hora en formato de 24 horas, por ejemplo 07:30."]
    });

static bool IntentarLeerFechaHora(string? texto, out DateTime valor) =>
    DateTime.TryParseExact(
        texto?.Trim(),
        ["yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ss"],
        CultureInfo.InvariantCulture,
        DateTimeStyles.None,
        out valor);

static IResult FechaHoraInvalida() =>
    Results.ValidationProblem(new Dictionary<string, string[]>
    {
        ["fechaHora"] =
            ["Escriba la fecha y hora en formato aaaa-MM-ddTHH:mm, por ejemplo 2026-11-20T06:00."]
    });
