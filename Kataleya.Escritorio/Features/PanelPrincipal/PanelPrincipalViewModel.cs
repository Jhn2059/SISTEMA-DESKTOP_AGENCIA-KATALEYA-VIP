using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kataleya.Cliente;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.ValueObjects;
using Kataleya.Escritorio.Servicios;
using Kataleya.Escritorio.Servicios.Impresion;

namespace Kataleya.Escritorio.Features.PanelPrincipal;

public partial class PanelPrincipalViewModel : ObservableObject
{
    private const string NombreDeHorarios = "horarios_salida";
    private static readonly string HorariosPredeterminados = "06:00,10:00,13:00,15:00,20:00";

    private readonly ClienteApi _cliente;
    private readonly INavegacion _navegacion;
    private readonly TemaServicio _tema;
    // Nulo en el celular, que no imprime (IH-07).
    private readonly IImpresionDeBoletos? _impresionDelEquipo;

    // La impresión del equipo, solo si está lista para usarse: en la laptop siempre; en el
    // celular, cuando se eligió una impresora Bluetooth (si no, se comporta como antes, sin imprimir).
    private IImpresionDeBoletos? Impresion => _impresionDelEquipo is { EstaDisponible: true } ? _impresionDelEquipo : null;
    private readonly SemaphoreSlim _turnoDeCarga = new(1, 1);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeActualizar))]
    private bool estaCargando;

    // Solo para «deslizar para actualizar» del celular. No se liga a EstaCargando: el RefreshView
    // ejecuta su comando cada vez que IsRefreshing pasa a true, y como cada carga pone
    // EstaCargando en true, el panel se volvía a consultar sin parar.
    [ObservableProperty]
    private bool estaRefrescando;

    [ObservableProperty]
    private string mensajeDeError = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TieneAvisoDeCopia))]
    private string avisoDeCopia = string.Empty;

    // IMP-03 (IU-P02, IH-01): aviso ámbar si no se encuentra la impresora de etiquetas.
    // Es solo informativo: los pasajes se registran igual (IH-04).
    [ObservableProperty]
    private bool tieneAvisoDeImpresora;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TieneAvisoDeReporte))]
    private string avisoDeReporte = string.Empty;

    [ObservableProperty]
    private string mensajeDeExito = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReservasRegistradasTexto))]
    private int reservasRegistradas;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VentasTexto))]
    private int ventas;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CobradoEfectivoTexto))]
    private decimal cobradoEfectivo;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CobradoYapeTexto))]
    private decimal cobradoYape;

    // Plin, como Yape (llamada del 25/12/2026, l. 5).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CobradoPlinTexto))]
    private decimal cobradoPlin;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AdelantosPorCobrarTexto))]
    private decimal adelantosPorCobrar;

    public PanelPrincipalViewModel(
        ClienteApi cliente,
        INavegacion navegacion,
        TemaServicio tema,
        IImpresionDeBoletos? impresion = null)
    {
        _cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
        _navegacion = navegacion ?? throw new ArgumentNullException(nameof(navegacion));
        _tema = tema ?? throw new ArgumentNullException(nameof(tema));
        _impresionDelEquipo = impresion;
    }

    public ObservableCollection<FilaDeHorario> Horarios { get; } = [];

    public string Nombre => _cliente.CuentaActual?.NombrePersona ?? string.Empty;

    public string Rol => _cliente.CuentaActual?.Rol ?? string.Empty;

    public string Sede => _cliente.CuentaActual?.Sede ?? string.Empty;

    public bool EsAdministrador => _cliente.EsAdministrador;

    public bool PuedeActualizar => !EstaCargando;

    public bool TieneAvisoDeCopia => !string.IsNullOrWhiteSpace(AvisoDeCopia);

    public bool TieneAvisoDeReporte => !string.IsNullOrWhiteSpace(AvisoDeReporte);

    /// <summary>
    /// RF-32: año del reporte anual pendiente, el antepasado (o uno más antiguo que no se generó).
    /// Lo decide el servidor según los pasajes que aún guarda.
    /// </summary>
    public int AnioDelReporte { get; private set; } = DateTime.Today.Year - 2;

    public string ReservasRegistradasTexto =>
        ReservasRegistradas.ToString("N0", CultureInfo.GetCultureInfo("es-PE"));

    public string VentasTexto =>
        Ventas.ToString("N0", CultureInfo.GetCultureInfo("es-PE"));

    public string CobradoEfectivoTexto => FormatearSoles(CobradoEfectivo);

    public string CobradoYapeTexto => FormatearSoles(CobradoYape);

    public string CobradoPlinTexto => FormatearSoles(CobradoPlin);

    public string AdelantosPorCobrarTexto => FormatearSoles(AdelantosPorCobrar);

    [RelayCommand]
    private async Task RefrescarAsync()
    {
        try
        {
            await ActualizarAsync();
        }
        finally
        {
            EstaRefrescando = false;
        }
    }

    [RelayCommand]
    private async Task ActualizarAsync()
    {
        await _turnoDeCarga.WaitAsync();

        EstaCargando = true;
        MensajeDeError = string.Empty;

        try
        {
            OnPropertyChanged(nameof(Nombre));
            OnPropertyChanged(nameof(Rol));
            OnPropertyChanged(nameof(Sede));
            OnPropertyChanged(nameof(EsAdministrador));

            var hoy = DateOnly.FromDateTime(DateTime.Now);
            var cuadreTask = _cliente.ObtenerCuadreAsync(hoy, hoy);
            var pasajesTask = _cliente.ConsultarPasajesAsync(
                new FiltroDePasajes(hoy, null, null, null, null));
            var parametrosTask = _cliente.ObtenerParametrosAsync();

            await Task.WhenAll(cuadreTask, pasajesTask, parametrosTask);

            var cuadre = await cuadreTask;
            if (!cuadre.Exito || cuadre.Datos is null)
            {
                await ManejarErrorAsync(cuadre);
                return;
            }

            var pasajes = await pasajesTask;
            if (!pasajes.Exito || pasajes.Datos is null)
            {
                await ManejarErrorAsync(pasajes);
                return;
            }

            // Los parámetros solo dan los horarios de salida: si no llegan, el resumen se muestra
            // igual con los horarios predeterminados (no se bloquea todo el panel por ellos).
            var parametros = await parametrosTask;
            if (parametros.SesionExpirada)
            {
                await ManejarErrorAsync(parametros);
                return;
            }

            var vigentes = pasajes.Datos
                .Where(pasaje => pasaje.Estado != nameof(EstadoPasaje.Anulado) &&
                                 pasaje.Estado != nameof(EstadoPasaje.NoSePresento))
                .ToList();

            ReservasRegistradas = vigentes.Count(pasaje =>
                pasaje.Estado is nameof(EstadoPasaje.Reservado) or nameof(EstadoPasaje.ReservadoConAdelanto));
            Ventas = vigentes.Count(pasaje => pasaje.Estado == nameof(EstadoPasaje.Pagado));

            CobradoEfectivo = cuadre.Datos.Totales.CobradoEfectivo;
            CobradoYape = cuadre.Datos.Totales.CobradoYape;
            CobradoPlin = cuadre.Datos.Totales.CobradoPlin;
            AdelantosPorCobrar = cuadre.Datos.Totales.ImporteAdelantosPendientes;

            var valorHorarios = parametros.Datos?
                .FirstOrDefault(parametro => parametro.Nombre == NombreDeHorarios)
                ?.Valor;

            var asientosPorUnidad = await LeerAsientosPorUnidadAsync(vigentes);
            ActualizarHorarios(
                string.IsNullOrWhiteSpace(valorHorarios)
                    ? HorariosPredeterminados
                    : valorHorarios,
                vigentes,
                asientosPorUnidad);

            await ActualizarAvisoDeCopiaAsync();
            await ActualizarAvisoDeReporteAsync();
            ActualizarAvisoDeImpresora();
        }
        finally
        {
            EstaCargando = false;
            _turnoDeCarga.Release();
        }
    }

    // Los asientos de cada unidad con pasajeros: una salida puede tener varias, de distinto tamaño.
    private async Task<Dictionary<long, int>> LeerAsientosPorUnidadAsync(
        IReadOnlyList<Kataleya.Contratos.DatosDePasaje> pasajes)
    {
        var salidas = pasajes
            .Where(pasaje => pasaje.GrupoId is null && pasaje.UnidadDeSalidaId is not null)
            .Select(pasaje => DatosDelViaje.TryDeterminarSentido(pasaje.Origen, pasaje.Destino, out var sentido)
                ? (Sentido: sentido, pasaje.FechaHoraSalida)
                : ((Sentido Sentido, DateTime FechaHoraSalida)?)null)
            .OfType<(Sentido Sentido, DateTime FechaHoraSalida)>()
            .Distinct();

        var respuestas = await Task.WhenAll(salidas.Select(salida =>
            _cliente.ObtenerAsientosAsync(salida.Sentido, salida.FechaHoraSalida)));

        return respuestas
            .SelectMany(respuesta => respuesta.Datos ?? [])
            .Where(unidad => unidad.Id > 0)
            .DistinctBy(unidad => unidad.Id)
            .ToDictionary(unidad => unidad.Id, unidad => unidad.CantidadAsientos);
    }

    private void ActualizarHorarios(
        string valor,
        IReadOnlyList<Kataleya.Contratos.DatosDePasaje> pasajes,
        IReadOnlyDictionary<long, int> asientosPorUnidad)
    {
        var horas = valor
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(texto => TimeOnly.TryParseExact(
                texto,
                ["H:mm", "HH:mm"],
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var hora)
                ? hora
                : (TimeOnly?)null)
            .Where(hora => hora is not null)
            .Select(hora => hora!.Value)
            .Distinct()
            .OrderBy(hora => hora)
            .ToList();

        Horarios.Clear();

        var indice = 0;
        foreach (var hora in horas)
        {
            var delHorario = pasajes
                .Where(pasaje => TimeOnly.FromDateTime(pasaje.FechaHoraSalida) == hora)
                .ToList();

            var grupos = delHorario
                .Where(pasaje => pasaje.GrupoId is not null)
                .ToList();
            var asientos = delHorario
                .Where(pasaje => pasaje.GrupoId is null && pasaje.NumeroAsiento is not null)
                .ToList();
            // Sin conexión no se conoce el vehículo: se cuenta desde un auto de 4.
            var capacidad = Math.Max(4, asientos
                .GroupBy(pasaje => pasaje.UnidadDeSalidaId ?? 0)
                .Sum(unidad => asientosPorUnidad.TryGetValue(unidad.Key, out var cantidad)
                    ? cantidad
                    : Math.Max(4, unidad.Max(pasaje => pasaje.NumeroAsiento!.Value))));
            if (grupos.Count > 0)
            {
                capacidad = Math.Max(capacidad, 6);
            }

            var ocupados = grupos.Count > 0 ? grupos.Count : asientos.Count;
            var ocupacionTexto = grupos.Count > 0
                ? $"Grupo {grupos[0].CodigoDeGrupo ?? "—"} · {grupos.Count} pasajeros · unidad propia"
                : $"{asientos.Count} de {capacidad} asientos";

            Horarios.Add(new FilaDeHorario
            {
                Hora = hora.ToString("HH:mm", CultureInfo.InvariantCulture),
                Periodo = PeriodoDe(hora),
                OcupacionTexto = ocupacionTexto,
                Ocupacion = Math.Min(1.0, ocupados / (double)capacidad),
                EsGrupo = grupos.Count > 0,
                Pasajes = delHorario.Count,
                Pagados = delHorario.Count(pasaje => pasaje.Estado == nameof(EstadoPasaje.Pagado)),
                Reservados = delHorario.Count(pasaje => pasaje.Estado == nameof(EstadoPasaje.Reservado)),
                ConAdelanto = delHorario.Count(pasaje =>
                    pasaje.Estado == nameof(EstadoPasaje.ReservadoConAdelanto)),
                EsAlterna = indice % 2 == 1
            });

            indice++;
        }
    }

    private void ActualizarAvisoDeImpresora()
    {
        if (Impresion is null)
        {
            // El celular no imprime: no sale IMP-03 (punto 27).
            TieneAvisoDeImpresora = false;
            return;
        }

        var elegida = ConfiguracionDeImpresora.Leer().NombreImpresora;
        TieneAvisoDeImpresora =
            string.IsNullOrWhiteSpace(elegida) ||
            !Impresion.ListarImpresoras().Contains(elegida, StringComparer.OrdinalIgnoreCase);
    }

    private async Task ActualizarAvisoDeCopiaAsync()
    {
        AvisoDeCopia = string.Empty;

        if (!_cliente.EsAdministrador)
        {
            return;
        }

        var estado = await _cliente.ObtenerEstadoDeCopiaAsync();

        if (estado.Exito &&
            estado.Datos is not null &&
            estado.Datos.FallosSeguidos >= 2)
        {
            AvisoDeCopia =
                "[RES-01] La copia semanal de los datos no se pudo guardar. Avise al equipo de soporte.";
        }
    }

    // RF-32 / CDU-12: el Administrador ve el reporte anual pendiente hasta que se genere.
    // El servidor lo sabe por los pasajes que guarda, así que el aviso es el mismo en cualquier equipo.
    private async Task ActualizarAvisoDeReporteAsync()
    {
        AvisoDeReporte = string.Empty;

        if (!_cliente.EsAdministrador)
        {
            return;
        }

        var pendiente = await _cliente.ObtenerReportePendienteAsync();

        if (pendiente.Exito && pendiente.Datos?.Anio is int anio)
        {
            AnioDelReporte = anio;
            AvisoDeReporte = $"Hay un reporte anual pendiente: el de {anio}.";
        }
    }

    public async Task GenerarReporteAnualAsync(string contrasenaPdf)
    {
        if (EstaCargando)
        {
            return;
        }

        MensajeDeError = string.Empty;
        MensajeDeExito = string.Empty;
        EstaCargando = true;

        try
        {
            var resultado = await _cliente.GenerarReporteAnualAsync(AnioDelReporte, contrasenaPdf);

            if (resultado.SesionExpirada)
            {
                await ManejarErrorAsync(resultado);
                return;
            }

            if (!resultado.Exito || resultado.Datos is null)
            {
                var motivo = resultado.Errores.FirstOrDefault()?.Mensaje;
                MensajeDeError = resultado.CodigoDeError switch
                {
                    "CON-01" => MensajesComunes.SinInternet,
                    "CON-02" => MensajesComunes.ServidorNoResponde,
                    _ => $"[RES-02] El reporte de {AnioDelReporte} no se generó completo, así que no se eliminó ningún pasaje." +
                         (string.IsNullOrWhiteSpace(motivo) ? string.Empty : $" Motivo: {motivo}") +
                         " Vuelva a intentarlo."
                };
                return;
            }

            await ActualizarAvisoDeReporteAsync();
            MensajeDeExito =
                $"Reporte de {resultado.Datos.Anio} guardado en Google Drive; se depuraron " +
                $"{resultado.Datos.CantidadDepurados.ToString("N0", CultureInfo.GetCultureInfo("es-PE"))} pasajes.";
        }
        finally
        {
            EstaCargando = false;
        }
    }

    private async Task ManejarErrorAsync(ResultadoDeLaApi resultado)
    {
        if (resultado.SesionExpirada)
        {
            _cliente.CerrarSesion();
            _tema.Aplicar(null);
            await _navegacion.IrAlInicioDeSesionAsync();
            return;
        }

        MensajeDeError = resultado.SinPermiso
            ? "No tiene permiso para consultar el resumen."
            : resultado.CodigoDeError switch
            {
                "CON-01" => MensajesComunes.SinInternet,
                "CON-02" => MensajesComunes.ServidorNoResponde,
                _ => "No se pudo cargar el resumen. Vuelva a intentarlo."
            };
    }

    private static string PeriodoDe(TimeOnly hora) =>
        hora.Hour < 6 ? "Madrugada" :
        hora.Hour < 9 ? "Temprano" :
        hora.Hour < 12 ? "Mañana" :
        hora.Hour < 15 ? "Mediodía" :
        hora.Hour < 18 ? "Tarde" : "Noche";

    private static string FormatearSoles(decimal importe) =>
        $"S/ {importe.ToString("N2", CultureInfo.GetCultureInfo("es-PE"))}";

    [RelayCommand]
    private Task AbrirGestionDeUsuariosAsync() =>
        _navegacion.IrAGestionDeUsuariosAsync();

    [RelayCommand]
    private Task RegistrarPasajeAsync() =>
        _navegacion.IrARegistroDePasajeAsync();

    [RelayCommand]
    private Task AbrirListaDePasajesAsync() =>
        _navegacion.IrAListaDePasajesAsync();

    [RelayCommand]
    private async Task CerrarSesionAsync()
    {
        _cliente.CerrarSesion();
        _tema.Aplicar(null);
        await _navegacion.IrAlInicioDeSesionAsync();
    }
}
