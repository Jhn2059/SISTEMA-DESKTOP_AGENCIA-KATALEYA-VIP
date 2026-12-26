using System.Globalization;
using Kataleya.Cliente;
using Kataleya.Contratos;
using Kataleya.Dominio.Enums;
using Microsoft.Maui.Networking;

namespace Kataleya.Escritorio.Servicios;

/// <summary>Resultado de un envío de la cola: cuántos se registraron y cuántos quedaron por resolver.</summary>
public sealed record ResumenDeEnvio(int Enviados, int PorResolver)
{
    /// <summary>«Conexión restablecida: se enviaron 3 registros diferidos; 1 por resolver.» (IU-P07).</summary>
    public string Texto =>
        $"Conexión restablecida: se {(Enviados == 1 ? "envió" : "enviaron")} {Enviados} " +
        $"{(Enviados == 1 ? "registro diferido" : "registros diferidos")}" +
        (PorResolver > 0 ? $"; {PorResolver} por resolver." : ".");
}

/// <summary>
/// Punto 47 (CDU-08 A5): envía, uno por uno, los registros diferidos escritos sin conexión, al
/// volver el internet o cuando inicia sesión un Administrador. Lo que se registró sale de la cola;
/// lo que la Web API rechaza pasa a «Por resolver» con su motivo. También deja preparada, al
/// iniciar sesión, la copia local que necesita «Registro diferido» para escribir sin conexión.
/// </summary>
public sealed class EnvioDeDiferidos
{
    private const string NombreDeHorarios = "horarios_salida";

    private readonly ClienteApi _cliente;
    private readonly IColaDeDiferidos _cola;
    private readonly SemaphoreSlim _enviando = new(1, 1);
    private bool _iniciado;

    public EnvioDeDiferidos(ClienteApi cliente, IColaDeDiferidos cola)
    {
        _cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
        _cola = cola ?? throw new ArgumentNullException(nameof(cola));
    }

    /// <summary>Se avisa al terminar un envío en el que se registró o se rechazó algo.</summary>
    public event EventHandler<ResumenDeEnvio>? EnvioTerminado;

    // Si el envío terminó con «Registro diferido» cerrado (p. ej., al iniciar sesión), el aviso
    // queda guardado para mostrarlo una vez cuando se abra esa pantalla.
    private ResumenDeEnvio? _avisoPendiente;

    public ResumenDeEnvio? TomarAvisoPendiente() => Interlocked.Exchange(ref _avisoPendiente, null);

    public void Iniciar()
    {
        if (_iniciado)
        {
            return;
        }

        _iniciado = true;
        _cliente.SesionIniciada += (_, _) => _ = AlIniciarSesionAsync();
        Connectivity.Current.ConnectivityChanged += (_, argumentos) =>
        {
            if (argumentos.NetworkAccess == NetworkAccess.Internet)
            {
                _ = EnviarAsync();
            }
        };
    }

    private async Task AlIniciarSesionAsync()
    {
        if (!_cliente.EsAdministrador)
        {
            return;
        }

        await EnviarAsync();
        await PrepararCopiaLocalAsync();
    }

    /// <summary>
    /// Envía lo que está «Por enviar». Si sigue sin conexión (CON-01 o CON-02), se detiene y lo
    /// demás queda en la cola para el siguiente intento.
    /// </summary>
    public async Task<ResumenDeEnvio> EnviarAsync()
    {
        if (!_cliente.SesionActiva || !_cliente.EsAdministrador || !await _enviando.WaitAsync(0))
        {
            return new ResumenDeEnvio(0, 0);
        }

        var enviados = 0;
        var porResolver = 0;

        try
        {
            foreach (var sellado in await _cola.ListarPorEnviarAsync())
            {
                var resultado = await _cliente.EnviarDiferidoSelladoAsync(sellado);

                if (resultado.CodigoDeError is "CON-01" or "CON-02" || resultado.SesionExpirada)
                {
                    break;
                }

                if (resultado.Exito)
                {
                    await _cola.QuitarAsync(sellado);
                    enviados++;
                }
                else
                {
                    await _cola.PasarAPorResolverAsync(sellado, Motivo(resultado));
                    porResolver++;
                }
            }
        }
        finally
        {
            _enviando.Release();
        }

        var resumen = new ResumenDeEnvio(enviados, porResolver);
        if (enviados + porResolver > 0)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (EnvioTerminado is null)
                {
                    _avisoPendiente = resumen;
                    return;
                }

                _avisoPendiente = null;
                EnvioTerminado.Invoke(this, resumen);
            });
        }

        return resumen;
    }

    /// <summary>
    /// Vuelve a enviar un registro de «Por resolver». Si la Web API lo vuelve a rechazar, devuelve
    /// lo escrito (punto 38) para que el Administrador lo corrija en el formulario.
    /// </summary>
    public async Task<ResultadoDeLaApi<DatosDePasaje>> ReenviarAsync(DiferidoSellado sellado)
    {
        var resultado = await _cliente.EnviarDiferidoSelladoAsync(sellado);

        if (resultado.Exito)
        {
            await _cola.QuitarAsync(sellado);
        }
        else if (resultado.CodigoDeError is not ("CON-01" or "CON-02") && !resultado.SesionExpirada)
        {
            await _cola.PasarAPorResolverAsync(sellado, Motivo(resultado));
        }

        return resultado;
    }

    /// <summary>El motivo que se muestra en «Por resolver», con las palabras de la Web API.</summary>
    public static string Motivo(ResultadoDeLaApi resultado)
    {
        if (resultado.AsientoOcupado is not null)
        {
            return "el asiento ya está ocupado por otro pasaje";
        }

        var mensaje = resultado.Errores.FirstOrDefault()?.Mensaje;
        if (!string.IsNullOrWhiteSpace(mensaje))
        {
            return char.ToLower(mensaje[0], CultureInfo.GetCultureInfo("es-PE")) + mensaje[1..].TrimEnd('.');
        }

        return resultado.SinPermiso
            ? "la cuenta no tiene permiso para registrarlo"
            : $"la Web API no lo aceptó{(string.IsNullOrWhiteSpace(resultado.CodigoDeError) ? string.Empty : $" ({resultado.CodigoDeError})")}";
    }

    // Con internet, deja en la copia local los catálogos, y las tarifas y las unidades de las
    // salidas de hoy y de mañana, para que «Registro diferido» funcione si luego se corta la conexión.
    private async Task PrepararCopiaLocalAsync()
    {
        try
        {
            await _cliente.ObtenerTiposDeVehiculoAsync();
            await _cliente.ObtenerDestinosAsync();
            var parametros = await _cliente.ObtenerParametrosAsync();

            var horarios = (parametros.Datos?
                    .FirstOrDefault(p => p.Nombre == NombreDeHorarios)?.Valor ?? "06:00,10:00,13:00,15:00,20:00")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(texto => TimeOnly.TryParseExact(texto, ["H:mm", "HH:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var hora)
                    ? hora
                    : (TimeOnly?)null)
                .OfType<TimeOnly>()
                .Distinct()
                .ToList();

            foreach (var dia in new[] { DateTime.Today, DateTime.Today.AddDays(1) })
            {
                foreach (var sentido in new[] { Sentido.HuancayoIca, Sentido.IcaHuancayo })
                {
                    var tarifa = await _cliente.ObtenerTarifaVigenteAsync(DateOnly.FromDateTime(dia), sentido);
                    if (tarifa.CodigoDeError is "CON-01" or "CON-02")
                    {
                        return;
                    }

                    foreach (var hora in horarios)
                    {
                        await _cliente.ObtenerAsientosAsync(sentido, dia.Add(hora.ToTimeSpan()));
                    }
                }
            }
        }
        catch (Exception)
        {
            // Preparar la copia nunca debe molestar al Administrador: si falla, se intenta
            // en el siguiente inicio de sesión y, mientras tanto, cada consulta deja su copia.
        }
    }
}
