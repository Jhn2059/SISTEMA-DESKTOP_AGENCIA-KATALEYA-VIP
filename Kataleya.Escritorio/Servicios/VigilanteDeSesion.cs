using Kataleya.Cliente;
using Kataleya.Escritorio.Components.Common;

namespace Kataleya.Escritorio.Servicios;

/// <summary>
/// CDU-15, A11 y A12: cierra la sesión a las 8 horas sin uso, con un aviso 30 minutos antes, y también
/// cuando cumple 24 horas. La laptop y el celular le avisan de cada clic, toque o tecla.
/// </summary>
public sealed class VigilanteDeSesion
{
    private static readonly TimeSpan CadaCuanto = TimeSpan.FromSeconds(20);

    private readonly ClienteApi _cliente;
    private readonly INavegacion _navegacion;
    private readonly TiempoSinUso _tiempo;
    private IDispatcherTimer? _reloj;
    private bool _cerrando;

    public VigilanteDeSesion(ClienteApi cliente, INavegacion navegacion)
    {
        _cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
        _navegacion = navegacion ?? throw new ArgumentNullException(nameof(navegacion));
        _tiempo = CrearTiempo();
        Actual = this;
    }

    public static VigilanteDeSesion? Actual { get; private set; }

    public void Iniciar(IDispatcher despachador)
    {
        if (_reloj is not null)
        {
            return;
        }

        _cliente.SesionIniciada += (_, _) => _tiempo.Reiniciar(DateTime.UtcNow);
        _reloj = despachador.CreateTimer();
        _reloj.Interval = CadaCuanto;
        _reloj.Tick += async (_, _) => await RevisarAsync();
        _reloj.Start();
    }

    public void AnotarUso() => _tiempo.AnotarUso(DateTime.UtcNow);

    /// <summary>También se llama cuando el celular vuelve a primer plano: su reloj se detiene en segundo plano.</summary>
    public async Task RevisarAsync()
    {
        if (_cliente.CuentaActual is null || _cerrando)
        {
            return;
        }

        if (!_cliente.SesionActiva)
        {
            await CerrarAsync(null);
            return;
        }

        switch (_tiempo.Revisar(DateTime.UtcNow))
        {
            case AccionPorFaltaDeUso.Avisar:
                if (await Dialogo.AvisarFaltaDeUsoAsync())
                {
                    _tiempo.Reiniciar(DateTime.UtcNow);
                }

                break;
            case AccionPorFaltaDeUso.Cerrar:
                await CerrarAsync("[SES-05] Su sesión se cerró por falta de uso.");
                break;
        }
    }

    private async Task CerrarAsync(string? aviso)
    {
        _cerrando = true;
        try
        {
            _cliente.CerrarSesion();
            _cliente.AvisoDeCierre = aviso ?? _cliente.AvisoDeCierre;
            while (Shell.Current.Navigation.ModalStack.Count > 0)
            {
                await Shell.Current.Navigation.PopModalAsync(false);
            }

            await _navegacion.IrAlInicioDeSesionAsync();
        }
        finally
        {
            _cerrando = false;
        }
    }

    private static TiempoSinUso CrearTiempo()
    {
#if DEBUG
        // Solo para probar en local: segundos sin uso hasta el cierre; el aviso sale a la mitad.
        if (int.TryParse(Environment.GetEnvironmentVariable("KATALEYA_SEGUNDOS_SIN_USO"), out var segundos))
        {
            return new TiempoSinUso(TimeSpan.FromSeconds(segundos), TimeSpan.FromSeconds(segundos / 2d));
        }
#endif
        return new TiempoSinUso();
    }
}
