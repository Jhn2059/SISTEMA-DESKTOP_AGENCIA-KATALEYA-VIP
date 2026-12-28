using CommunityToolkit.Mvvm.ComponentModel;
using Kataleya.Cliente;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;
using Kataleya.Escritorio.Features.Comun;
using Kataleya.Escritorio.Servicios;
using Kataleya.Movil.Servicios;

namespace Kataleya.Movil.Features.Conductor;

/// <summary>IU-P18: el inicio del conductor, que cambia según su momento (CD-9, CDU-26, CDU-28 a CDU-30).</summary>
public sealed partial class InicioDelConductorViewModel : ModuloViewModel
{
    private readonly ICamara _camara;
    private readonly IUbicacion _ubicacion;
    private readonly IColaDeReportes _cola;

    [ObservableProperty]
    private DatosDelInicioDelConductor? datos;

    [ObservableProperty]
    private bool sinSenal;

    private DateTime? _leidos;

    public InicioDelConductorViewModel(
        ClienteApi cliente,
        INavegacion navegacion,
        IDialogos dialogos,
        ICamara camara,
        IUbicacion ubicacion,
        IColaDeReportes cola)
        : base(cliente, navegacion, dialogos)
    {
        _camara = camara;
        _ubicacion = ubicacion;
        _cola = cola;
        cola.Cambio += (_, _) => AlCambiarLaCola?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? AlCambiarLaCola;

    public string Usuario => Cliente.CuentaActual?.NombreUsuario ?? string.Empty;

    public string Sede => Datos?.Sede ?? Cliente.CuentaActual?.Sede ?? string.Empty;

    public string TextoDeLectura => _leidos is { } hora ? $"Datos leídos a las {Formato.Hora(hora)}." : "Todavía no se pudieron leer sus datos.";

    public ReporteDelConductor? PorEnviar(TipoDeReporte tipo) =>
        _cola.Pendientes.Select(guardado => guardado.Reporte).LastOrDefault(reporte => reporte.Tipo == tipo);

    /// <summary>El momento que ve el conductor: lo leído más lo que marcó y todavía no se envió.</summary>
    public MomentoDelConductor Momento
    {
        get
        {
            var momento = Datos?.Momento ?? MomentoDelConductor.SinTurno;
            if (momento == MomentoDelConductor.ConSalida && PorEnviar(TipoDeReporte.Salida) is not null)
            {
                momento = MomentoDelConductor.DeViaje;
            }

            return momento == MomentoDelConductor.DeViaje && PorEnviar(TipoDeReporte.Llegada) is not null
                ? MomentoDelConductor.Llego
                : momento;
        }
    }

    public bool PuedeMarcarTurno => Momento == MomentoDelConductor.SinTurno && PorEnviar(TipoDeReporte.Turno) is null;

    public bool PuedeMarcarSalida =>
        Momento == MomentoDelConductor.ConSalida && Datos?.Salida?.Estado == EstadoUnidadDeSalida.Autorizada && !ConAveria;

    public bool PuedeMarcarLlegada => Momento == MomentoDelConductor.DeViaje && !ConAveria;

    public bool PuedeRegistrarAveria => Momento == MomentoDelConductor.DeViaje && !ConAveria && PorEnviar(TipoDeReporte.Salida) is null;

    public bool ConAveria => Datos?.Detalle?.AveriaPorResolver == true;

    protected override async Task LeerAsync()
    {
        if (await _cola.EnviarAsync() is { } rechazo)
        {
            MensajeDeExito = string.Empty;
            await Dialogos.ConfirmarAsync("No se registró", rechazo, "Entendido", "Cerrar");
        }

        var resultado = await Cliente.ObtenerInicioDelConductorAsync();
        if (resultado.Exito && resultado.Datos is not null)
        {
            _leidos = HoraDeLima.Ahora;
            SinSenal = false;
            Datos = resultado.Datos;
            return;
        }

        SinSenal = resultado.CodigoDeError is "CON-01" or "CON-02";
        if (!SinSenal)
        {
            await MostrarErrorAsync(resultado, "No se pudieron leer sus datos.");
        }
    }

    public Task MarcarTurnoAsync() => MarcarAsync(TipoDeReporte.Turno, "Turno enviado.");

    public Task MarcarSalidaAsync() => MarcarAsync(TipoDeReporte.Salida, "Salida enviada. Buen viaje.");

    public Task MarcarLlegadaAsync() => MarcarAsync(TipoDeReporte.Llegada, "Llegada enviada.");

    private async Task MarcarAsync(TipoDeReporte tipo, string exito)
    {
        MensajeDeError = string.Empty;
        MensajeDeExito = string.Empty;
        var foto = await _camara.TomarFotoAsync();
        if (foto.Bytes is null)
        {
            MensajeDeError = foto.Problema;
            return;
        }

        // La hora es la de la foto, no la del envío (CD-4).
        var marcada = HoraDeLima.Ahora;
        UbicacionLeida lugar = new(null, null);
        if (tipo == TipoDeReporte.Turno)
        {
            lugar = await _ubicacion.LeerAsync();
            if (lugar.Latitud is null)
            {
                MensajeDeError = lugar.Problema;
                return;
            }
        }

        _cola.Guardar(new ReporteDelConductor(
            tipo,
            foto.Bytes,
            lugar.Latitud,
            lugar.Longitud,
            marcada,
            tipo == TipoDeReporte.Turno ? null : Datos?.Salida?.UnidadId,
            "jpg"));
        await CargarCommand.ExecuteAsync(null);
        if (PorEnviar(tipo) is null && MensajeDeError.Length == 0 && Momento != MomentoDelConductor.SinTurno)
        {
            MensajeDeExito = exito;
        }
    }

    public Task VerFotoDelTurnoAsync() =>
        Datos?.Turno is { } turno
            ? Dialogos.MostrarFotosAsync(
                "Su turno de hoy",
                [new FotoParaVer($"{Sede} · {Formato.Hora(turno.FechaHoraLlegada)}", _cola.FotoDelTurno(turno.Fecha))])
            : Task.CompletedTask;

    public bool HayFotoDelTurno => Datos?.Turno is { } turno && _cola.FotoDelTurno(turno.Fecha) is not null;

    public async Task RegistrarAveriaAsync()
    {
        if (Datos?.Salida is not { } salida)
        {
            return;
        }

        var descripcion = new Campo("Qué pasó") { Ancho = true, LongitudMaxima = 200 };
        var guardado = await Dialogos.PedirDatosAsync(
            "Registrar avería",
            "Registrar avería",
            [descripcion],
            () => GuardarFormularioAsync(
                async () => await Cliente.RegistrarAveriaAsync(new(salida.UnidadId, descripcion.Texto.Trim())),
                "No se pudo registrar la avería."),
            "La agencia indica después qué pasa con los pasajeros.");
        await TerminarAsync(guardado, "Avería registrada: la agencia le indicará qué pasa con los pasajeros.");
    }
}