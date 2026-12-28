using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kataleya.Cliente;
using Kataleya.Contratos.Session;
using Kataleya.Escritorio.Servicios;

namespace Kataleya.Escritorio.Features.Autenticacion.InicioDeSesion;

public partial class InicioDeSesionViewModel : ObservableObject
{
    private readonly ClienteApi _cliente;
    private readonly INavegacion _navegacion;
    private readonly TemaServicio _tema;
    private readonly ActualizacionDelSistema _actualizacion;

    [ObservableProperty]
    private string nombreUsuario = string.Empty;

    [ObservableProperty]
    private string contrasena = string.Empty;

    [ObservableProperty]
    private string errorNombreUsuario = string.Empty;

    [ObservableProperty]
    private string errorContrasena = string.Empty;

    [ObservableProperty]
    private string mensajeDeError = string.Empty;

    [ObservableProperty]
    private string mensajeInformativo = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeIngresar))]
    private bool estaCargando;

    public InicioDeSesionViewModel(
        ClienteApi cliente,
        INavegacion navegacion,
        TemaServicio tema,
        ActualizacionDelSistema actualizacion)
    {
        _cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
        _navegacion = navegacion ?? throw new ArgumentNullException(nameof(navegacion));
        _tema = tema ?? throw new ArgumentNullException(nameof(tema));
        _actualizacion = actualizacion ?? throw new ArgumentNullException(nameof(actualizacion));
    }

    public bool PuedeIngresar => !EstaCargando;

    [RelayCommand]
    private void Limpiar()
    {
        NombreUsuario = string.Empty;
        Contrasena = string.Empty;
        ErrorNombreUsuario = string.Empty;
        ErrorContrasena = string.Empty;
        MensajeDeError = string.Empty;
        MensajeInformativo = _cliente.AvisoDeCierre ?? string.Empty;
        _cliente.AvisoDeCierre = null;
        EstaCargando = false;
    }

    [RelayCommand]
    private async Task IngresarAsync()
    {
        ErrorNombreUsuario = string.Empty;
        ErrorContrasena = string.Empty;
        MensajeDeError = string.Empty;
        MensajeInformativo = string.Empty;

        if (string.IsNullOrWhiteSpace(NombreUsuario))
        {
            ErrorNombreUsuario = "Escriba su usuario.";
        }

        if (string.IsNullOrEmpty(Contrasena))
        {
            ErrorContrasena = "Escriba su contraseña.";
        }

        if (!string.IsNullOrWhiteSpace(ErrorNombreUsuario) ||
            !string.IsNullOrWhiteSpace(ErrorContrasena))
        {
            return;
        }

        EstaCargando = true;

        try
        {
            var resultado = await _cliente.IniciarSesionAsync(
                NombreUsuario.Trim(),
                Contrasena);

            if (resultado.Cuenta is not null)
            {
                // El conductor entra solo desde el celular (CD-3).
                if (_cliente.EsConductor && !_navegacion.AdmiteConductor)
                {
                    _cliente.CerrarSesion();
                    MensajeDeError = "[SES-08] La cuenta de conductor se usa solo en la aplicación del celular.";
                    return;
                }

                // Y el Soporte, solo desde la laptop (CDU-15 A13).
                if (_cliente.EsSoporte && !_navegacion.AdmiteSoporte)
                {
                    _cliente.CerrarSesion();
                    MensajeDeError = "[SES-07] La cuenta de soporte se usa solo en la laptop.";
                    return;
                }

                _tema.Aplicar(resultado.Cuenta.Tema);

                // CDU-24: si acepta la versión nueva en la laptop, el programa se cierra para instalarla.
                if (await _actualizacion.OfrecerAsync())
                {
                    return;
                }

                if (_cliente.EsAdministrador)
                {
                    await _navegacion.IrAlPanelAsync();
                }
                else if (_cliente.EsSoporte)
                {
                    await _navegacion.IrAOpcionAsync("seguridad");
                }
                else if (_cliente.EsConductor)
                {
                    await _navegacion.IrAOpcionAsync("inicio-conductor");
                }
                else
                {
                    await _navegacion.IrARegistroDePasajeAsync();
                }

                return;
            }

            MensajeDeError = MensajeDe(resultado);
        }
        finally
        {
            EstaCargando = false;
        }
    }

    private static string MensajeDe(ResultadoDeInicioDeSesion resultado) =>
        resultado.Rechazo switch
        {
            MotivoDeRechazo.DatosIncorrectos =>
                "[SES-01] Usuario o contraseña incorrectos. Revise los datos y vuelva a intentarlo; después de 5 intentos fallidos, la cuenta se bloquea 5 minutos.",
            MotivoDeRechazo.CuentaBloqueada =>
                $"[SES-02] La cuenta está bloqueada hasta las {HoraDe(resultado.FinBloqueo)} por 5 intentos fallidos. Espere a esa hora o pida a un Administrador que la desbloquee.",
            MotivoDeRechazo.CuentaDesactivada =>
                "[SES-03] Esta cuenta está desactivada. Si debe usar el sistema, pida a un Administrador que la reactive.",
            MotivoDeRechazo.DemasiadosIntentos =>
                "[SES-04] Hay demasiados intentos de ingreso desde este equipo. Espere un minuto y vuelva a intentarlo.",
            MotivoDeRechazo.SinInternet =>
                "[CON-01] No hay conexión a internet, así que no se pudieron comprobar sus datos. Revise el wifi de la agencia; mientras tanto, emita con talonario y regístrelo después en «Registro diferido».",
            MotivoDeRechazo.ServidorNoResponde =>
                "[CON-02] El servidor no responde, así que no se pudieron comprobar sus datos. Espere unos minutos y vuelva a intentarlo; si no vuelve, emita con talonario y avise al equipo de soporte.",
            _ => "[SES-01] No se pudo iniciar sesión. Vuelva a intentarlo."
        };

    private static string HoraDe(DateTime? fecha) =>
        fecha?.ToString("HH:mm") ?? "la hora indicada";
}
