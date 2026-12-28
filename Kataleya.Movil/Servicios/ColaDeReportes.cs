using System.Text.Json;
using Kataleya.Cliente;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;

namespace Kataleya.Movil.Servicios;

/// <summary>Un reporte del conductor guardado en el celular, con la clave con la que se envía.</summary>
public sealed record ReporteGuardado(Guid Clave, int CuentaId, ReporteDelConductor Reporte);

/// <summary>
/// Lo que el conductor marcó (CD-4): primero se guarda en el celular, con su foto, su hora y su clave,
/// y después se envía. Sin señal queda «Por enviar» y sale, en orden, cuando vuelve. La clave es siempre
/// la misma: si la respuesta se perdió, el servidor no lo registra dos veces.
/// </summary>
public interface IColaDeReportes
{
    event EventHandler? Cambio;

    /// <summary>Los que faltan enviar de la cuenta que inició sesión, del más antiguo al más nuevo.</summary>
    IReadOnlyList<ReporteGuardado> Pendientes { get; }

    void Guardar(ReporteDelConductor reporte);

    /// <summary>Envía lo pendiente. Devuelve lo que la agencia no aceptó, para mostrarlo.</summary>
    Task<string?> EnviarAsync();

    /// <summary>La foto del último turno de la cuenta, que se guarda en este celular.</summary>
    string? FotoDelTurno(DateOnly fecha);
}

public sealed class ColaDeReportes : IColaDeReportes, IDisposable
{
    private static readonly JsonSerializerOptions Formato = new(JsonSerializerDefaults.Web);

    private readonly ClienteApi _cliente;
    private readonly string _carpeta;
    private readonly SemaphoreSlim _enviando = new(1, 1);
    private string? _rechazo;

    public ColaDeReportes(ClienteApi cliente)
    {
        _cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
        _carpeta = Path.Combine(FileSystem.AppDataDirectory, "reportes");
        Directory.CreateDirectory(_carpeta);
        Connectivity.ConnectivityChanged += AlCambiarLaSenal;
        _cliente.SesionIniciada += AlIniciarSesion;
    }

    public event EventHandler? Cambio;

    private int CuentaId => _cliente.CuentaActual?.Id ?? 0;

    public IReadOnlyList<ReporteGuardado> Pendientes =>
        Directory.EnumerateFiles(_carpeta, "*.json")
            .Select(Leer)
            .OfType<ReporteGuardado>()
            .Where(guardado => guardado.CuentaId == CuentaId)
            .OrderBy(guardado => guardado.Reporte.FechaHoraMarcada)
            .ToList();

    public void Guardar(ReporteDelConductor reporte)
    {
        ArgumentNullException.ThrowIfNull(reporte);

        var guardado = new ReporteGuardado(Guid.NewGuid(), CuentaId, reporte);
        var archivo = Archivo(guardado.Clave);
        // Se escribe aparte y se renombra: si el celular se apaga a la mitad, no queda uno incompleto.
        File.WriteAllText(archivo + ".tmp", JsonSerializer.Serialize(guardado, Formato));
        File.Move(archivo + ".tmp", archivo, overwrite: true);

        if (reporte is { Tipo: TipoDeReporte.Turno, Foto: { } foto })
        {
            foreach (var vieja in Directory.EnumerateFiles(_carpeta, $"turno-{CuentaId}-*.jpg"))
            {
                File.Delete(vieja);
            }

            File.WriteAllBytes(ArchivoDelTurno(DateOnly.FromDateTime(reporte.FechaHoraMarcada)), foto);
        }

        Cambio?.Invoke(this, EventArgs.Empty);
    }

    public string? FotoDelTurno(DateOnly fecha) =>
        File.Exists(ArchivoDelTurno(fecha)) ? ArchivoDelTurno(fecha) : null;

    public async Task<string?> EnviarAsync()
    {
        await _enviando.WaitAsync();
        var hubo = false;
        try
        {
            foreach (var guardado in Pendientes)
            {
                if (!_cliente.SesionActiva)
                {
                    break;
                }

                var resultado = await _cliente.RegistrarReporteAsync(guardado.Reporte, guardado.Clave);
                if (!resultado.Exito && !FueRechazado(resultado))
                {
                    // Sin señal, sin servidor o sin almacén de fotos: se intenta después, en el mismo orden.
                    break;
                }

                File.Delete(Archivo(guardado.Clave));
                hubo = true;
                if (!resultado.Exito)
                {
                    _rechazo = $"{Nombre(guardado.Reporte)} no se registró: " +
                               (resultado.SinPermiso
                                   ? "la agencia cambió su salida. Comuníquese con la agencia."
                                   : resultado.Errores.FirstOrDefault()?.Mensaje ?? resultado.Titulo);
                }
            }
        }
        finally
        {
            _enviando.Release();
        }

        if (hubo)
        {
            Cambio?.Invoke(this, EventArgs.Empty);
        }

        return Interlocked.Exchange(ref _rechazo, null);
    }

    private static bool FueRechazado(ResultadoDeLaApi resultado) =>
        !resultado.SesionExpirada && (resultado.SinPermiso || resultado.Errores.Count > 0);

    private static string Nombre(ReporteDelConductor reporte) =>
        reporte.Tipo switch
        {
            TipoDeReporte.Turno => "Su turno",
            TipoDeReporte.Salida => "Su salida",
            _ => "Su llegada"
        } + $" de las {reporte.FechaHoraMarcada:HH:mm}";

    private string Archivo(Guid clave) => Path.Combine(_carpeta, $"{clave:N}.json");

    private string ArchivoDelTurno(DateOnly fecha) => Path.Combine(_carpeta, $"turno-{CuentaId}-{fecha:yyyyMMdd}.jpg");

    private static ReporteGuardado? Leer(string archivo)
    {
        try
        {
            return JsonSerializer.Deserialize<ReporteGuardado>(File.ReadAllText(archivo), Formato);
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            return null;
        }
    }

    private void AlCambiarLaSenal(object? remitente, ConnectivityChangedEventArgs argumentos)
    {
        if (argumentos.NetworkAccess == NetworkAccess.Internet)
        {
            EnviarEnSegundoPlano();
        }
    }

    private void AlIniciarSesion(object? remitente, EventArgs argumentos) => EnviarEnSegundoPlano();

    private void EnviarEnSegundoPlano() => MainThread.BeginInvokeOnMainThread(async () =>
    {
        if (!_cliente.EsConductor || Pendientes.Count == 0)
        {
            return;
        }

        // Lo rechazado queda guardado para que lo muestre la pantalla al volver a leer.
        _rechazo = await EnviarAsync() ?? _rechazo;
        Cambio?.Invoke(this, EventArgs.Empty);
    });

    public void Dispose()
    {
        Connectivity.ConnectivityChanged -= AlCambiarLaSenal;
        _cliente.SesionIniciada -= AlIniciarSesion;
        _enviando.Dispose();
    }
}