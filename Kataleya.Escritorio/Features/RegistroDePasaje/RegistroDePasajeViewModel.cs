using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kataleya.Cliente;
using Kataleya.Contratos;
using Kataleya.Contratos.Configuracion;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.ValueObjects;
using Kataleya.Escritorio.Servicios;
using Kataleya.Escritorio.Servicios.Impresion;

namespace Kataleya.Escritorio.Features.RegistroDePasaje;

public partial class RegistroDePasajeViewModel : ObservableObject
{
    private const string NombreDeHorarios = "horarios_salida";
    private static readonly string HorariosPredeterminados = "06:00,10:00,13:00,15:00,20:00";
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-PE");

    private readonly ClienteApi _cliente;
    private readonly INavegacion _navegacion;
    private readonly TemaServicio _tema;
    // Nulo en el celular, que no imprime (IH-07).
    private readonly IImpresionDeBoletos? _impresionDelEquipo;

    // La impresión del equipo, solo si está lista para usarse: en la laptop siempre; en el
    // celular, cuando se eligió una impresora Bluetooth (si no, se comporta como antes, sin imprimir).
    private IImpresionDeBoletos? Impresion => _impresionDelEquipo is { EstaDisponible: true } ? _impresionDelEquipo : null;
    private readonly IDialogos? _dialogos;
    private readonly SemaphoreSlim _turnoDeCarga = new(1, 1);
    private bool _catalogosCargados;
    // Cada consulta de unidades lleva un número: si el usuario cambia la fecha o la hora antes de
    // que llegue la respuesta, la respuesta vieja se descarta y no pisa la lista de la salida nueva.
    private int _consultaDeUnidades;
    // Al abrir una unidad, la lista nueva queda en ella (antes se quedaba en la anterior).
    private long? _unidadPorElegir;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeRegistrar))]
    [NotifyPropertyChangedFor(nameof(PuedeAbrirUnidad))]
    [NotifyPropertyChangedFor(nameof(PuedeRegistrarDiferido))]
    private bool estaCargando;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EsPaso1))]
    [NotifyPropertyChangedFor(nameof(EsPaso2))]
    [NotifyPropertyChangedFor(nameof(MostrarBotonesDeRegistro))]
    private int pasoActual = 1;

    [ObservableProperty]
    private string mensajeDeError = string.Empty;

    [ObservableProperty]
    private string mensajeDeExito = string.Empty;

    [ObservableProperty]
    private string errorNombre = string.Empty;

    [ObservableProperty]
    private string errorDocumento = string.Empty;

    [ObservableProperty]
    private string errorCelular = string.Empty;

    [ObservableProperty]
    private string errorAsiento = string.Empty;

    [ObservableProperty]
    private string errorTalonario = string.Empty;

    [ObservableProperty]
    private string errorPago = string.Empty;

    private OpcionDeSentido sentidoSeleccionado = null!;

    // El selector de origen pone el valor en null mientras se arma; se conserva el anterior
    // para que la pantalla no quede sin sentido de viaje (y no falle al cargar los catálogos).
    public OpcionDeSentido SentidoSeleccionado
    {
        get => sentidoSeleccionado;
        set
        {
            if (value is null)
            {
                OnPropertyChanged();
                return;
            }

            SetProperty(ref sentidoSeleccionado, value);
        }
    }

    [ObservableProperty]
    private DateTime fechaSalida = DateTime.Today;

    [ObservableProperty]
    private OpcionDeHora? horaSeleccionada;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeAbrirUnidad))]
    private DatosDeTipoDeVehiculo? tipoVehiculoSeleccionado;

    [ObservableProperty]
    private UnidadEnMapa? unidadSeleccionada;

    // El vehículo con que se abrirá la próxima unidad («Abrir otra unidad»).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeAbrirUnidad))]
    [NotifyPropertyChangedFor(nameof(TextoNuevaUnidad))]
    private DatosDeTipoDeVehiculo? tipoDeNuevaUnidad;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoVerUnidades))]
    private bool mostrarUnidades;

    [ObservableProperty]
    private DatosDeDestino? origenSeleccionado;

    [ObservableProperty]
    private DatosDeDestino? destinoSeleccionado;

    [ObservableProperty]
    private OpcionDeTipoDocumento tipoDocumentoSeleccionado = null!;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoBotonRegistrar))]
    [NotifyPropertyChangedFor(nameof(TextoSaldo))]
    private OpcionDeTipoDeRegistro tipoRegistroSeleccionado = null!;

    [ObservableProperty]
    private string nombrePasajero = string.Empty;

    [ObservableProperty]
    private string numeroDocumento = string.Empty;

    [ObservableProperty]
    private string celular = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarCamposDeMenor))]
    private bool esMenor;

    [ObservableProperty]
    private string nombrePadreMadre = string.Empty;

    [ObservableProperty]
    private string motivoMenor = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoImporte))]
    [NotifyPropertyChangedFor(nameof(TextoSaldo))]
    private decimal importe;

    // «Precio del pasaje» (llamada del 25/12/2026): empieza con la tarifa vigente y se puede
    // cambiar para cada pasajero, en cualquier rol. El saldo se calcula con este precio.
    [ObservableProperty]
    private string montoTotal = string.Empty;

    private decimal _tarifaVigente;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoPago))]
    [NotifyPropertyChangedFor(nameof(TextoSaldo))]
    private string primerMonto = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoPago))]
    [NotifyPropertyChangedFor(nameof(TextoSaldo))]
    private string segundoMonto = string.Empty;

    [ObservableProperty]
    private int? asientoSeleccionado;

    [ObservableProperty]
    private string numeroTalonario = string.Empty;

    [ObservableProperty]
    private DateTime fechaEmision = DateTime.Today;

    [ObservableProperty]
    private TimeSpan horaEmision = DateTime.Now.TimeOfDay;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoResumenCobro))]
    private OpcionDeMedioPago medioDePagoSeleccionado = null!;

    public RegistroDePasajeViewModel(
        ClienteApi cliente,
        INavegacion navegacion,
        TemaServicio tema,
        IImpresionDeBoletos? impresion = null,
        IColaDeDiferidos? cola = null,
        IDialogos? dialogos = null)
    {
        _dialogos = dialogos;
        _cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
        _navegacion = navegacion ?? throw new ArgumentNullException(nameof(navegacion));
        _tema = tema ?? throw new ArgumentNullException(nameof(tema));
        _impresionDelEquipo = impresion;
        _cola = cola;

        Sentidos =
        [
            new OpcionDeSentido(Sentido.HuancayoIca, "Huancayo → Ica"),
            new OpcionDeSentido(Sentido.IcaHuancayo, "Ica → Huancayo")
        ];

        TiposDeDocumento =
        [
            new OpcionDeTipoDocumento(TipoDocumento.DNI, "DNI"),
            new OpcionDeTipoDocumento(TipoDocumento.Pasaporte, "Pasaporte"),
            new OpcionDeTipoDocumento(TipoDocumento.CarneExtranjeria, "Carné de extranjería")
        ];

        TiposDeRegistro =
        [
            new OpcionDeTipoDeRegistro(true, "Venta"),
            new OpcionDeTipoDeRegistro(false, "Reserva")
        ];

        MediosDePago =
        [
            new OpcionDeMedioPago(MedioPago.Efectivo, "Efectivo"),
            new OpcionDeMedioPago(MedioPago.Yape, "Yape"),
            new OpcionDeMedioPago(MedioPago.Plin, "Plin")
        ];

        SentidoSeleccionado = Sentidos[0];
        TipoDocumentoSeleccionado = TiposDeDocumento[0];
        TipoRegistroSeleccionado = TiposDeRegistro[0];
        MedioDePagoSeleccionado = MediosDePago[0];
    }

    public ObservableCollection<OpcionDeSentido> Sentidos { get; }

    public ObservableCollection<OpcionDeHora> Horas { get; } = [];

    public ObservableCollection<DatosDeTipoDeVehiculo> TiposDeVehiculo { get; } = [];

    public ObservableCollection<UnidadEnMapa> Unidades { get; } = [];

    public ObservableCollection<DatosDeDestino> Destinos { get; } = [];

    public ObservableCollection<int> AsientosLibres { get; } = [];

    public ObservableCollection<OpcionDeMedioPago> MediosDePago { get; }

    public ObservableCollection<OpcionDeTipoDocumento> TiposDeDocumento { get; }

    public ObservableCollection<OpcionDeTipoDeRegistro> TiposDeRegistro { get; }

    public ObservableCollection<FilaDeAsientos> FilasDeAsientos { get; } = [];

    public string Nombre => _cliente.CuentaActual?.NombrePersona ?? string.Empty;

    public string Rol => _cliente.CuentaActual?.Rol ?? string.Empty;

    public string Sede => _cliente.CuentaActual?.Sede ?? string.Empty;

    public bool EsAdministrador => _cliente.EsAdministrador;

    public bool PuedeRegistrar => !EstaCargando;

    public bool EsPaso1 => PasoActual == 1;

    public bool EsPaso2 => PasoActual == 2;

    public bool PuedeAbrirUnidad => !EstaCargando && TipoDeNuevaUnidad is not null;

    public string TextoNuevaUnidad => TipoDeNuevaUnidad is null
        ? "Elija el vehículo de la nueva unidad."
        : $"Se abrirá la Unidad {SiguienteNumeroDeUnidad()} con {TipoDeNuevaUnidad.Nombre} " +
          $"({TipoDeNuevaUnidad.CantidadDeAsientos} asientos).";

    // Las unidades ya abiertas en la salida (sin la «Unidad 1» que se muestra cuando aún no hay ninguna).
    public IReadOnlyList<UnidadEnMapa> UnidadesAbiertas => Unidades.Where(unidad => unidad.Id > 0).ToList();

    public bool SinUnidadesAbiertas => !Unidades.Any(unidad => unidad.Id > 0);

    public string TextoVerUnidades => MostrarUnidades
        ? "Ocultar unidades"
        : $"Ver unidades disponibles ({Unidades.Count(unidad => unidad.Id > 0)})";

    public bool MostrarCamposDeMenor => EsMenor;

    public bool EsVenta => TipoRegistroSeleccionado.EsVenta;

    public string TextoBotonRegistrar => EsVenta ? "Registrar venta" : "Registrar reserva";

    // Celular: «e imprimir boleto» solo si tiene una impresora Bluetooth elegida.
    public string TextoBotonVenta => Impresion is null ? "Registrar venta" : "Registrar venta e imprimir boleto";

    public string TextoImporte => FormatearSoles(Importe);

    public string TextoPago => FormatearSoles(MontoPagado);

    public string TextoSaldo =>
        EsVenta
            ? FormatearSoles(Math.Max(0, Importe - MontoPagado))
            : $"Adelanto: {FormatearSoles(MontoPagado)}";

    public string AsientoTexto =>
        AsientoSeleccionado is int numero
            ? $"Asiento {numero}"
            : "Elija un asiento en el mapa";

    public string TextoNumeroTalonario =>
        string.IsNullOrWhiteSpace(NumeroTalonario) ? "Sin número" : NumeroTalonario.Trim();

    // Como en el diseño de IU-P07: «N.º 000123 · 24/09/2026 07:40»; sin número, «Faltan datos».
    public string TextoResumenEmision =>
        string.IsNullOrWhiteSpace(NumeroTalonario)
            ? "Faltan datos"
            : $"N.º {TextoNumeroTalonario} · {FechaEmision:dd/MM/yyyy} {HoraEmision:hh\\:mm}";

    public string TextoResumenPasajero =>
        !PasajeroCompleto
            ? "Faltan datos"
            : $"{NombrePasajero.Trim()} · {TipoDocumentoSeleccionado.Nombre} {NumeroDocumento.Trim()}";

    public string TextoResumenViaje =>
        AsientoSeleccionado is int numero
            ? $"{OrigenSeleccionado?.Nombre} → {DestinoSeleccionado?.Nombre} · Asiento {numero}"
            : "Falta elegir el asiento";

    // Textos del resumen tal como los muestra el diseño (IU-P03, pasos 1 y 2).
    public bool ViajeElegido => HoraSeleccionada is not null && OrigenSeleccionado is not null && DestinoSeleccionado is not null;

    public string TextoResumenSalida =>
        ViajeElegido
            ? $"{OrigenSeleccionado!.Nombre} → {DestinoSeleccionado!.Nombre} · {FechaSalida:dd/MM/yyyy} · {HoraSeleccionada!.Texto}"
            : "Falta el horario";

    public string TextoResumenAsiento =>
        _pasajeAModificar is { } pasaje
            ? TextoResumenDelAsientoAModificar(pasaje)
            : AsientoSeleccionado is int numero && UnidadSeleccionada is not null
            ? $"N.º {numero} · Unidad {UnidadSeleccionada.Datos.Numero}"
            : "Se elige en el paso 2";

    public string TextoAsientoElegido =>
        AsientoSeleccionado is int numero
            ? $"Asiento elegido: N.º {numero}"
            : "Elija un asiento libre en el dibujo.";

    public string TextoTarifaVigente =>
        _tarifaVigente > 0
            ? $"{(string.IsNullOrWhiteSpace(NombreDeTarifa) ? "Regular" : NombreDeTarifa)} · {FormatearSoles(_tarifaVigente)}"
            : "Falta el viaje";

    public string TextoSaldoDelCobro =>
        Importe > 0 ? FormatearSoles(Math.Max(0, Importe - MontoPagado)) : "—";

    // «Precio», «Paga ahora» y «Saldo» del cobro (llamada del 25/12/2026, l. 5 y 9).
    public string TextoPrecioDelCobro => Importe > 0 ? FormatearSoles(Importe) : "—";

    public bool PrecioCambiado => _tarifaVigente > 0 && Importe > 0 && Importe != _tarifaVigente;

    // Debajo del cobro: la tarifa vigente o, si el precio se cambió, «Precio cambiado (tarifa S/ 120.00)».
    public string TextoNotaDeTarifa =>
        _tarifaVigente <= 0
            ? "Tarifa vigente: falta el viaje"
            : PrecioCambiado
                ? $"Precio cambiado (tarifa {FormatearSoles(_tarifaVigente)})"
                : $"Tarifa vigente: {TextoTarifaVigente}";

    public bool CobroCompleto => Importe > 0 && MontoPagado == Importe;

    // El dibujo de la carrocería del diseño corresponde al auto de 4 asientos.
    public bool MostrarCarroceriaDeAuto =>
        UnidadSeleccionada is not null &&
        UnidadSeleccionada.Datos.CantidadAsientos == 4 &&
        FilasDeAsientos.Count == 2;

    public bool MostrarMapaGenerico => !MostrarCarroceriaDeAuto;

    [ObservableProperty]
    private string nombreDeTarifa = string.Empty;

    public string TextoResumenCobro => FormatearSoles(Importe);

    public bool TalonarioCompleto => TryParseTalonario(out _);

    public bool PasajeroCompleto =>
        !string.IsNullOrWhiteSpace(NombrePasajero) &&
        DocumentoValido;

    private bool DocumentoValido
    {
        get
        {
            var numero = NumeroDocumento.Trim();

            if (TipoDocumentoSeleccionado?.Valor == TipoDocumento.DNI)
            {
                return numero.Length == 8 && numero.All(char.IsDigit);
            }

            return numero.Length is > 0 and <= 12 && numero.All(char.IsLetterOrDigit);
        }
    }

    public bool ViajeCompleto => AsientoSeleccionado is not null;

    public bool PuedeRegistrarDiferido => !EstaCargando;

    [RelayCommand]
    private void IrAlPaso2()
    {
        MensajeDeError = string.Empty;
        ErrorNombre = string.Empty;
        ErrorDocumento = string.Empty;
        ErrorCelular = string.Empty;

        // Como en el diseño (IU-P03 campos), los errores se muestran bajo cada campo.
        ValidarCamposDelPasajero();

        if (!string.IsNullOrWhiteSpace(ErrorNombre) ||
            !string.IsNullOrWhiteSpace(ErrorDocumento) ||
            !string.IsNullOrWhiteSpace(ErrorCelular))
        {
            return;
        }

        if (EsMenor && string.IsNullOrWhiteSpace(NombrePadreMadre))
        {
            MensajeDeError = "Escriba el nombre del padre o la madre.";
            return;
        }

        if (EsMenor && string.IsNullOrWhiteSpace(MotivoMenor))
        {
            MensajeDeError = "Describa el motivo del viaje.";
            return;
        }

        if (OrigenSeleccionado is null || DestinoSeleccionado is null ||
            string.Equals(OrigenSeleccionado.Nombre, DestinoSeleccionado.Nombre, StringComparison.OrdinalIgnoreCase))
        {
            MensajeDeError = "Elija un origen y un destino válidos.";
            return;
        }

        if (HoraSeleccionada is null)
        {
            MensajeDeError = "Elija el horario de salida.";
            return;
        }

        PasoActual = 2;
    }

    [RelayCommand]
    private void IrAlPaso1() => PasoActual = 1;

    [RelayCommand]
    private Task Cancelar() => _pasajeAModificar is { } pasaje
        ? DescartarModificacionAsync(pasaje)
        : _navegacion.IrAlPanelAsync();

    [RelayCommand]
    private async Task GuardarReservaAsync()
    {
        TipoRegistroSeleccionado = TiposDeRegistro.First(tipo => !tipo.EsVenta);
        await RegistrarAsync();
    }

    [RelayCommand]
    private async Task RegistrarVentaAsync()
    {
        TipoRegistroSeleccionado = TiposDeRegistro.First(tipo => tipo.EsVenta);
        await RegistrarAsync();
    }

    private decimal MontoPagado =>
        LeerMonto(PrimerMonto) + LeerMonto(SegundoMonto);

    [RelayCommand]
    private async Task CargarAsync()
    {
        await _turnoDeCarga.WaitAsync();

        EstaCargando = true;

        try
        {
            OnPropertyChanged(nameof(TextoBotonVenta)); // la impresora del celular pudo cambiar
            OnPropertyChanged(nameof(Nombre));
            OnPropertyChanged(nameof(Rol));
            OnPropertyChanged(nameof(Sede));
            OnPropertyChanged(nameof(EsAdministrador));

            if (!_catalogosCargados)
            {
                if (!await CargarCatalogosAsync())
                {
                    return;
                }

                PonerDatosDelPasajeAModificar();
                _catalogosCargados = true;
            }

            await CargarHorariosDelDiaAsync();
            await CargarSalidaAsync();
        }
        finally
        {
            EstaCargando = false;
            _turnoDeCarga.Release();
            MostrarAvisoPendiente();
        }
    }

    private async Task<bool> CargarCatalogosAsync()
    {
        MensajeDeError = string.Empty;
        MensajeDeExito = string.Empty;

        var tiposTask = _cliente.ObtenerTiposDeVehiculoAsync();
        var destinosTask = _cliente.ObtenerDestinosAsync();
        var parametrosTask = _cliente.ObtenerParametrosAsync();

        await Task.WhenAll(tiposTask, destinosTask, parametrosTask);

        var tipos = await tiposTask;
        if (!tipos.Exito || tipos.Datos is null)
        {
            await ManejarErrorAsync(tipos, "No se pudieron cargar los tipos de vehículo.");
            return false;
        }

        var destinos = await destinosTask;
        if (!destinos.Exito || destinos.Datos is null)
        {
            await ManejarErrorAsync(destinos, "No se pudieron cargar los destinos.");
            return false;
        }

        TiposDeVehiculo.Clear();
        foreach (var tipo in tipos.Datos)
        {
            TiposDeVehiculo.Add(tipo);
        }

        Destinos.Clear();
        foreach (var destino in destinos.Datos.OrderBy(destino => destino.Orden))
        {
            Destinos.Add(destino);
        }

        ProponerOrigen();
        TipoVehiculoSeleccionado = TiposDeVehiculo.FirstOrDefault();

        // Por defecto, la nueva unidad es del vehículo de 4 asientos (como la Web API);
        // si ya se había elegido otro, se conserva.
        var tipoElegido = TipoDeNuevaUnidad?.Id;
        TipoDeNuevaUnidad =
            TiposDeVehiculo.FirstOrDefault(tipo => tipo.Id == tipoElegido) ??
            TiposDeVehiculo.FirstOrDefault(tipo => tipo.CantidadDeAsientos == 4) ??
            TiposDeVehiculo.FirstOrDefault();

        var parametros = await parametrosTask;
        CargarHorarios(parametros);

        ActualizarOrigenYDestino();
        return true;
    }

    private void CargarHorarios(ResultadoDeLaApi<List<DatosDeParametro>> parametros)
    {
        var valor = HorariosPredeterminados;

        if (parametros.Exito && parametros.Datos is not null)
        {
            var configurado = parametros.Datos
                .FirstOrDefault(parametro => parametro.Nombre == NombreDeHorarios)
                ?.Valor;

            if (!string.IsNullOrWhiteSpace(configurado))
            {
                valor = configurado;
            }
        }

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

        if (horas.Count == 0)
        {
            horas =
            [
                new TimeOnly(6, 0),
                new TimeOnly(10, 0),
                new TimeOnly(13, 0),
                new TimeOnly(15, 0),
                new TimeOnly(20, 0)
            ];
        }

        var anterior = HoraSeleccionada?.Hora;
        Horas.Clear();
        foreach (var hora in horas)
        {
            Horas.Add(new OpcionDeHora(hora));
        }

        HoraSeleccionada = Horas.FirstOrDefault(opcion => opcion.Hora == anterior) ??
            Horas.FirstOrDefault(opcion => EsFechaHoraFutura(opcion.Hora)) ??
            Horas.FirstOrDefault();
    }

    private bool EsFechaHoraFutura(TimeOnly hora) =>
        FechaSalida.Date.Add(hora.ToTimeSpan()) > DateTime.Now;

    private void ActualizarOrigenYDestino()
    {
        if (Destinos.Count == 0)
        {
            return;
        }

        var origen = SentidoSeleccionado.Valor == Sentido.HuancayoIca
            ? "Huancayo"
            : "Ica";
        var destino = SentidoSeleccionado.Valor == Sentido.HuancayoIca
            ? "Ica"
            : "Huancayo";

        OrigenSeleccionado = BuscarDestino(origen) ?? OrigenSeleccionado;
        DestinoSeleccionado = BuscarDestino(destino) ?? DestinoSeleccionado;
    }

    private DatosDeDestino? BuscarDestino(string nombre) =>
        Destinos.FirstOrDefault(destino =>
            string.Equals(destino.Nombre, nombre, StringComparison.OrdinalIgnoreCase));

    public async Task CambiarSentidoAsync()
    {
        ActualizarOrigenYDestino();
        await CambiarFechaAsync();
    }

    /// <summary>Otra fecha: cambian sus horarios, los asientos libres y la salida.</summary>
    public async Task CambiarFechaAsync()
    {
        if (!_catalogosCargados)
        {
            return;
        }

        await CargarHorariosDelDiaAsync();
        await CargarSalidaAsync();
    }

    public async Task CambiarSalidaAsync() => await CargarSalidaAsync();

    public async Task CambiarUnidadAsync()
    {
        await Task.CompletedTask;
    }

    partial void OnUnidadSeleccionadaChanged(UnidadEnMapa? oldValue, UnidadEnMapa? newValue)
    {
        // Los selectores de Windows ponen el valor en null al repintar su lista; si la unidad
        // sigue en la lista, se vuelve a elegir para que el campo no quede vacío.
        if (newValue is null && oldValue is not null && Unidades.Contains(oldValue))
        {
            UnidadSeleccionada = oldValue;
            return;
        }

        ActualizarMapa();
        OnPropertyChanged(nameof(PuedeRegistrar));
    }

    partial void OnTipoDeNuevaUnidadChanged(DatosDeTipoDeVehiculo? oldValue, DatosDeTipoDeVehiculo? newValue)
    {
        if (newValue is null && oldValue is not null && TiposDeVehiculo.Contains(oldValue))
        {
            TipoDeNuevaUnidad = oldValue;
        }
    }

    private int SiguienteNumeroDeUnidad() => _ultimaUnidad + 1;

    [RelayCommand]
    private void AlternarUnidades() => MostrarUnidades = !MostrarUnidades;

    [RelayCommand]
    private async Task ActualizarUnidadesAsync()
    {
        if (EstaCargando)
        {
            return;
        }

        EstaCargando = true;
        MensajeDeExito = string.Empty;
        try
        {
            await CargarSalidaAsync();
        }
        finally
        {
            EstaCargando = false;
        }
    }

    [RelayCommand]
    private async Task EliminarUnidadAsync(UnidadEnMapa? unidad)
    {
        if (unidad is null || EstaCargando)
        {
            return;
        }

        if (!unidad.SePuedeEliminar)
        {
            MensajeDeError = $"No se puede eliminar la {unidad.Titulo}: tiene pasajeros.";
            return;
        }

        if (_dialogos is not null && !await _dialogos.ConfirmarAsync(
                $"¿Eliminar la {unidad.Titulo}?",
                $"{unidad.Vehiculo} de las {HoraSeleccionada?.Texto} sin pasajeros. Se quitará de esta salida.",
                "Sí, eliminar",
                "No, volver"))
        {
            return;
        }

        EstaCargando = true;
        MensajeDeError = string.Empty;
        MensajeDeExito = string.Empty;
        try
        {
            var resultado = await _cliente.EliminarUnidadAsync(unidad.Id);
            if (!resultado.Exito)
            {
                await ManejarErrorAsync(resultado, $"No se pudo eliminar la {unidad.Titulo}.");
                await CargarSalidaAsync(conservarMensaje: true);
                return;
            }

            await CargarSalidaAsync();
            if (string.IsNullOrWhiteSpace(MensajeDeError))
            {
                MensajeDeExito = $"Se eliminó la {unidad.Titulo}.";
            }
        }
        finally
        {
            EstaCargando = false;
        }
    }

    /// <summary>Registro diferido: muestra «Seleccione» en el campo de asiento mientras no se elige.</summary>
    public bool SinAsientoElegido => AsientoSeleccionado is null;

    partial void OnAsientoSeleccionadoChanged(int? value)
    {
        ErrorAsiento = string.Empty;
        OnPropertyChanged(nameof(SinAsientoElegido));
        OnPropertyChanged(nameof(TextoResumenAsiento));
        OnPropertyChanged(nameof(TextoAsientoElegido));
        OnPropertyChanged(nameof(AsientoTexto));
        OnPropertyChanged(nameof(ViajeCompleto));
        OnPropertyChanged(nameof(TextoResumenViaje));
    }

    partial void OnNumeroTalonarioChanged(string value)
    {
        ErrorTalonario = string.Empty;
        OnPropertyChanged(nameof(TextoNumeroTalonario));
        OnPropertyChanged(nameof(TextoResumenEmision));
        OnPropertyChanged(nameof(TalonarioCompleto));
    }

    partial void OnFechaEmisionChanged(DateTime value) =>
        OnPropertyChanged(nameof(TextoResumenEmision));

    partial void OnHoraEmisionChanged(TimeSpan value) =>
        OnPropertyChanged(nameof(TextoResumenEmision));

    partial void OnNombrePasajeroChanged(string value)
    {
        ErrorNombre = string.Empty;
        OnPropertyChanged(nameof(TextoResumenPasajero));
        OnPropertyChanged(nameof(PasajeroCompleto));
    }

    partial void OnNumeroDocumentoChanged(string value)
    {
        ErrorDocumento = string.Empty;
        BuscarNombre();
        OnPropertyChanged(nameof(TextoResumenPasajero));
        OnPropertyChanged(nameof(PasajeroCompleto));
    }

    partial void OnMontoTotalChanged(string value)
    {
        ErrorPrecio = string.Empty;
        Importe = EsMontoValido(value ?? string.Empty) ? LeerMonto(value ?? string.Empty) : 0m;
    }

    // Se repone la tarifa cuando cambia o el campo está vacío; lo escrito a mano se conserva.
    private void AplicarTarifa(decimal tarifa)
    {
        var cambio = tarifa != _tarifaVigente;
        _tarifaVigente = tarifa;

        if (cambio || string.IsNullOrWhiteSpace(MontoTotal))
        {
            MontoTotal = tarifa > 0 ? tarifa.ToString("0.00", CultureInfo.InvariantCulture) : string.Empty;
        }

        OnPropertyChanged(nameof(TextoTarifaVigente));
        NotificarCobro();
    }

    partial void OnImporteChanged(decimal value)
    {
        OnPropertyChanged(nameof(TextoResumenCobro));
        NotificarCobro();
    }

    partial void OnPrimerMontoChanged(string value) => NotificarCobro();

    partial void OnSegundoMontoChanged(string value) => NotificarCobro();

    partial void OnNombreDeTarifaChanged(string value) => NotificarCobro();

    partial void OnHoraSeleccionadaChanged(OpcionDeHora? value) => NotificarSalida();

    partial void OnFechaSalidaChanged(DateTime value) => NotificarSalida();

    partial void OnOrigenSeleccionadoChanged(DatosDeDestino? oldValue, DatosDeDestino? newValue)
    {
        if (newValue is null && oldValue is not null && Destinos.Contains(oldValue))
        {
            OrigenSeleccionado = oldValue;
            return;
        }

        NotificarSalida();
    }

    partial void OnDestinoSeleccionadoChanged(DatosDeDestino? oldValue, DatosDeDestino? newValue)
    {
        if (newValue is null && oldValue is not null && Destinos.Contains(oldValue))
        {
            DestinoSeleccionado = oldValue;
            return;
        }

        NotificarSalida();
    }

    // Los selectores de Windows ponen el valor en null mientras cargan su lista;
    // se restaura la opción anterior para que el campo no quede vacío.
    partial void OnTipoDocumentoSeleccionadoChanged(OpcionDeTipoDocumento? oldValue, OpcionDeTipoDocumento newValue)
    {
        if (newValue is null && oldValue is not null)
        {
            TipoDocumentoSeleccionado = oldValue;
            return;
        }

        BuscarNombre();
        OnPropertyChanged(nameof(PasajeroCompleto));
        OnPropertyChanged(nameof(TextoResumenPasajero));
    }

    partial void OnMedioDePagoSeleccionadoChanged(OpcionDeMedioPago? oldValue, OpcionDeMedioPago newValue)
    {
        if (newValue is null && oldValue is not null)
        {
            MedioDePagoSeleccionado = oldValue;
        }
    }

    partial void OnTipoRegistroSeleccionadoChanged(OpcionDeTipoDeRegistro? oldValue, OpcionDeTipoDeRegistro newValue)
    {
        if (newValue is null && oldValue is not null)
        {
            TipoRegistroSeleccionado = oldValue;
        }
    }

    private void NotificarSalida()
    {
        OnPropertyChanged(nameof(ViajeElegido));
        OnPropertyChanged(nameof(TextoResumenSalida));
        NotificarModificacion();
    }

    private void NotificarCobro()
    {
        OnPropertyChanged(nameof(TextoTarifaVigente));
        OnPropertyChanged(nameof(TextoSaldoDelCobro));
        OnPropertyChanged(nameof(TextoPrecioDelCobro));
        OnPropertyChanged(nameof(PrecioCambiado));
        OnPropertyChanged(nameof(TextoNotaDeTarifa));
        OnPropertyChanged(nameof(CobroCompleto));
        OnPropertyChanged(nameof(HaySaldo));
        NotificarModificacion();
    }

    private async Task CargarSalidaAsync(bool conservarMensaje = false)
    {
        if (SentidoSeleccionado is null || HoraSeleccionada is null)
        {
            // Sin horario que elegir (ya salieron todos), no quedan a la vista las unidades de otro.
            Interlocked.Increment(ref _consultaDeUnidades);
            Unidades.Clear();
            UnidadSeleccionada = null;
            return;
        }

        var consulta = Interlocked.Increment(ref _consultaDeUnidades);

        if (!conservarMensaje)
        {
            MensajeDeError = string.Empty;
        }

        ErrorAsiento = string.Empty;

        var fechaHora = ObtenerFechaHoraSalida();
        var fecha = DateOnly.FromDateTime(FechaSalida);

        var tarifaTask = _cliente.ObtenerTarifaVigenteAsync(fecha, SentidoSeleccionado.Valor);
        var unidadesTask = _cliente.ObtenerAsientosAsync(SentidoSeleccionado.Valor, fechaHora);

        await Task.WhenAll(tarifaTask, unidadesTask);

        if (consulta != _consultaDeUnidades)
        {
            return; // llegó tarde: ya se pidió la lista de otra salida
        }

        var unidades = await unidadesTask;
        if (!unidades.Exito || unidades.Datos is null)
        {
            await ManejarErrorAsync(unidades, "No se pudieron consultar los asientos de la salida.");
            return;
        }

        var tarifa = await tarifaTask;
        if (tarifa.SesionExpirada)
        {
            await ManejarErrorAsync(tarifa, "No hay una tarifa vigente para ese sentido y fecha.");
            return;
        }

        AplicarTarifa(tarifa.Exito && tarifa.Datos is not null
            ? tarifa.Datos.Importe
            : 0m);
        NombreDeTarifa = tarifa.Exito && tarifa.Datos is not null
            ? tarifa.Datos.Nombre ?? string.Empty
            : string.Empty;

        var esLaSalidaDelPasaje = PrepararAsientosDeLaModificacion(fechaHora, unidades.Datos);
        var idAnterior = _unidadPorElegir ?? UnidadSeleccionada?.Id ?? -1;
        _unidadPorElegir = null;
        Unidades.Clear();
        _ultimaUnidad = unidades.Datos.Where(unidad => unidad.Id > 0).Select(unidad => unidad.Numero).DefaultIfEmpty(0).Max();
        foreach (var unidad in unidades.Datos.Where(SigueVendiendo).OrderBy(unidad => unidad.Numero))
        {
            Unidades.Add(new UnidadEnMapa(unidad));
        }

        OnPropertyChanged(nameof(TextoVerUnidades));
        OnPropertyChanged(nameof(TextoNuevaUnidad));
        OnPropertyChanged(nameof(UnidadesAbiertas));
        OnPropertyChanged(nameof(SinUnidadesAbiertas));

        if (Unidades.Count == 0)
        {
            MensajeDeError = _ultimaUnidad > 0
                ? "Las unidades de esta salida ya están autorizadas o ya salieron. Abra otra unidad para seguir vendiendo."
                : "No hay unidades disponibles para esa salida.";
            UnidadSeleccionada = null;
            return;
        }

        UnidadSeleccionada =
            Unidades.FirstOrDefault(unidad => unidad.Id == idAnterior) ??
            Unidades.FirstOrDefault();

        var tipo = UnidadSeleccionada is null
            ? null
            : TiposDeVehiculo.FirstOrDefault(tipo =>
                tipo.Id == UnidadSeleccionada.TipoVehiculoId);

        if (tipo is not null)
        {
            TipoVehiculoSeleccionado = tipo;
        }

        if (esLaSalidaDelPasaje)
        {
            ElegirElAsientoDelPasaje();
        }

        // Al modificar, el precio no cambia: no hace falta la tarifa.
        if (_tarifaVigente <= 0 && !EsModificacion)
        {
            MensajeDeError = MensajeSinTarifa();
        }
    }

    /// <summary>La pantalla lo escucha para mostrar los errores con código en un diálogo.</summary>
    public event EventHandler<SolicitudDeDialogo>? DialogoSolicitado;

    // Pide un diálogo de error; si ninguna pantalla lo atiende, deja el texto donde se mostraba antes.
    private void AvisarFallaDeImpresion(ResultadoDeImpresion impresion)
    {
        var (codigo, mensaje) = impresion.Estado switch
        {
            EstadoImpresora.SinPapel => ("IMP-02",
                "La venta quedó registrada, pero la impresora no tiene papel. Cambie el rollo e imprima el boleto desde el detalle del pasaje."),
            EstadoImpresora.NoConfigurada => ("IMP-03", impresion.Mensaje),
            _ => ("IMP-01",
                "La venta quedó registrada, pero la impresora no responde. Revise que esté encendida y conectada, e imprima el boleto desde el detalle del pasaje.")
        };

        PedirDialogo(codigo, "No se imprimió el boleto", mensaje);
    }

    private bool PedirDialogo(string codigo, string titulo, string mensaje, bool conReintento = false)
    {
        if (DialogoSolicitado is null)
        {
            return false;
        }

        DialogoSolicitado.Invoke(this, new SolicitudDeDialogo(codigo, titulo, SinCodigo(mensaje), conReintento));
        return true;
    }

    // Quita el prefijo «[XXX-00] » porque el código ya va en el título del diálogo.
    private static string SinCodigo(string mensaje) =>
        mensaje.StartsWith('[') && mensaje.IndexOf(']') is > 0 and < 12 and var fin
            ? mensaje[(fin + 1)..].TrimStart()
            : mensaje;

    public Task ReintentarRegistroAsync() => _pasajeAModificar is { } pasaje
        ? EnviarModificacionAsync(pasaje)
        : RegistrarAsync();

    [RelayCommand]
    private void CerrarAvisoDeExito() => MensajeDeExito = string.Empty;

    private string MensajeSinTarifa() =>
        $"[VAL-01] No hay tarifa vigente para el {FechaSalida:dd/MM/yyyy}. " +
        "Un Administrador debe fijarla en Configuración, en «Tarifas y parámetros».";

    private DateTime ObtenerFechaHoraSalida() =>
        FechaSalida.Date.Add(HoraSeleccionada!.Hora.ToTimeSpan());

    private void ActualizarMapa()
    {
        var asientoAnterior = AsientoSeleccionado;
        FilasDeAsientos.Clear();
        AsientosLibres.Clear();
        AsientoSeleccionado = null;

        if (UnidadSeleccionada is null)
        {
            OnPropertyChanged(nameof(TextoResumenViaje));
            return;
        }

        var unidad = UnidadSeleccionada.Datos;
        var tipo = TiposDeVehiculo.FirstOrDefault(tipo =>
            tipo.Id == unidad.TipoVehiculoId);

        var filas = ConstruirMapa(tipo?.Distribucion, unidad);

        foreach (var fila in filas)
        {
            foreach (var celda in fila.Celdas)
            {
                if (celda.Numero is int numero)
                {
                    if (!celda.EstaOcupado)
                    {
                        AsientosLibres.Add(numero);
                    }

                    if (numero == asientoAnterior &&
                        !celda.EstaOcupado)
                    {
                        celda.EstaSeleccionado = true;
                        AsientoSeleccionado = numero;
                    }
                }
            }

            FilasDeAsientos.Add(fila);
        }

        OnPropertyChanged(nameof(TextoResumenViaje));
        OnPropertyChanged(nameof(TextoResumenAsiento));
        OnPropertyChanged(nameof(MostrarCarroceriaDeAuto));
        OnPropertyChanged(nameof(MostrarMapaGenerico));
    }

    // También lo usa «Cambiar asiento» del detalle del pasaje (IU-P05), con el mismo dibujo.
    internal static IReadOnlyList<FilaDeAsientos> ConstruirMapa(
        string? distribucion,
        DatosDeUnidad unidad)
    {
        var ocupados = unidad.Asientos.ToDictionary(
            asiento => asiento.Numero,
            asiento => asiento.Ocupado);

        if (!string.IsNullOrWhiteSpace(distribucion))
        {
            try
            {
                using var documento = JsonDocument.Parse(distribucion);

                if (documento.RootElement.TryGetProperty("filas", out var filasJson) &&
                    filasJson.ValueKind == JsonValueKind.Array)
                {
                    var filas = new List<FilaDeAsientos>();

                    foreach (var filaJson in filasJson.EnumerateArray())
                    {
                        var celdas = new List<CeldaDeAsiento>();

                        foreach (var celdaJson in filaJson.EnumerateArray())
                        {
                            if (celdaJson.ValueKind == JsonValueKind.Null)
                            {
                                celdas.Add(new CeldaDeAsiento { EsPasillo = true });
                                continue;
                            }

                            if (celdaJson.ValueKind == JsonValueKind.String &&
                                string.Equals(
                                    celdaJson.GetString(),
                                    "C",
                                    StringComparison.OrdinalIgnoreCase))
                            {
                                celdas.Add(new CeldaDeAsiento { EsConductor = true });
                                continue;
                            }

                            if (celdaJson.ValueKind == JsonValueKind.Number &&
                                celdaJson.TryGetInt32(out var numero))
                            {
                                celdas.Add(new CeldaDeAsiento
                                {
                                    Numero = numero,
                                    EstaOcupado = ocupados.GetValueOrDefault(numero)
                                });
                            }
                        }

                        if (celdas.Count > 0)
                        {
                            filas.Add(new FilaDeAsientos(celdas));
                        }
                    }

                    if (filas.Count > 0)
                    {
                        return filas;
                    }
                }
            }
            catch (JsonException)
            {
            }
        }

        return ConstruirMapaSimple(unidad, ocupados);
    }

    private static IReadOnlyList<FilaDeAsientos> ConstruirMapaSimple(
        DatosDeUnidad unidad,
        IReadOnlyDictionary<int, bool> ocupados)
    {
        var filas = new List<FilaDeAsientos>
        {
            new(
            [
                new CeldaDeAsiento { EsConductor = true },
                new CeldaDeAsiento { EsPasillo = true }
            ])
        };

        var numero = 1;
        while (numero <= unidad.CantidadAsientos)
        {
            var celdas = new List<CeldaDeAsiento>();

            for (var posicion = 0; posicion < 2 && numero <= unidad.CantidadAsientos; posicion++)
            {
                celdas.Add(new CeldaDeAsiento
                {
                    Numero = numero,
                    EstaOcupado = ocupados.GetValueOrDefault(numero)
                });

                numero++;
            }

            if (numero <= unidad.CantidadAsientos)
            {
                celdas.Add(new CeldaDeAsiento { EsPasillo = true });

                for (var posicion = 0; posicion < 2 && numero <= unidad.CantidadAsientos; posicion++)
                {
                    celdas.Add(new CeldaDeAsiento
                    {
                        Numero = numero,
                        EstaOcupado = ocupados.GetValueOrDefault(numero)
                    });

                    numero++;
                }
            }

            filas.Add(new FilaDeAsientos(celdas));
        }

        return filas;
    }

    public void SeleccionarAsiento(CeldaDeAsiento celda)
    {
        if (!celda.EsAsiento || celda.EstaOcupado)
        {
            return;
        }

        foreach (var fila in FilasDeAsientos)
        {
            foreach (var candidata in fila.Celdas)
            {
                candidata.EstaSeleccionado = ReferenceEquals(candidata, celda);
            }
        }

        AsientoSeleccionado = celda.Numero;
        ErrorAsiento = string.Empty;
    }

    [RelayCommand]
    private Task IrAlRegistroDeGrupoAsync() =>
        _navegacion.IrARegistroDeGrupoAsync();

    [RelayCommand]
    private async Task AbrirUnidadAsync()
    {
        if (TipoDeNuevaUnidad is null || HoraSeleccionada is null)
        {
            MensajeDeError = "Elija el tipo de vehículo para abrir una unidad.";
            return;
        }

        if (EstaCargando)
        {
            return;
        }

        EstaCargando = true;
        MensajeDeError = string.Empty;
        MensajeDeExito = string.Empty;

        try
        {
            var resultado = await _cliente.AbrirUnidadAsync(
                SentidoSeleccionado.Valor,
                ObtenerFechaHoraSalida(),
                TipoDeNuevaUnidad.Id);

            if (!resultado.Exito || resultado.Datos is null)
            {
                await ManejarErrorAsync(resultado, "No se pudo abrir la unidad de salida.");
                return;
            }

            _unidadPorElegir = resultado.Datos.Id;
            await CargarSalidaAsync();

            if (string.IsNullOrWhiteSpace(MensajeDeError))
            {
                MensajeDeExito =
                    $"Unidad {resultado.Datos.Numero} ({resultado.Datos.TipoVehiculoNombre}) abierta para las {HoraSeleccionada.Texto}.";
            }
        }
        finally
        {
            EstaCargando = false;
        }
    }

    [RelayCommand]
    private async Task RegistrarAsync()
    {
        if (EstaCargando)
        {
            return;
        }

        MensajeDeError = string.Empty;
        MensajeDeExito = string.Empty;
        ErrorNombre = string.Empty;
        ErrorDocumento = string.Empty;
        ErrorCelular = string.Empty;
        ErrorAsiento = string.Empty;
        ErrorPago = string.Empty;
        ErrorPrecio = string.Empty;
        if (!await ValidarAsync())
        {
            return;
        }

        var pagos = ConstruirPagos();
        if (pagos is null)
        {
            return;
        }

        EstaCargando = true;

        try
        {
            var solicitud = new SolicitudDePasaje(
                UnidadSeleccionada!.Id > 0 ? UnidadSeleccionada.Id : null,
                AsientoSeleccionado!.Value,
                NombrePasajero.Trim(),
                TipoDocumentoSeleccionado.Valor,
                NumeroDocumento.Trim(),
                string.IsNullOrWhiteSpace(Celular) ? null : Celular.Trim(),
                OrigenSeleccionado!.Nombre,
                DestinoSeleccionado!.Nombre,
                EsMenor,
                EsMenor ? NombrePadreMadre.Trim() : null,
                EsMenor ? MotivoMenor.Trim() : null,
                pagos,
                null,
                null,
                ObtenerFechaHoraSalida(),
                ImporteAcordado: Importe);

            var resultado = EsVenta
                ? await _cliente.RegistrarVentaAsync(solicitud)
                : await _cliente.RegistrarReservaAsync(solicitud);

            if (!resultado.Exito || resultado.Datos is null)
            {
                await ManejarErrorDeRegistroAsync(resultado);
                return;
            }

            var numeroDeBoleto = resultado.Datos.Boleto?.Numero;

            // La venta emite el boleto y lo imprime en la impresora de etiquetas (CDU-05).
            ResultadoDeImpresion? impresion = null;
            if (!string.IsNullOrWhiteSpace(numeroDeBoleto) && Impresion is not null)
            {
                impresion = await Impresion.ImprimirBoletoAsync(resultado.Datos);
            }

            LimpiarPasajero();
            await CargarHorariosDelDiaAsync();
            await CargarSalidaAsync();

            // El formulario queda listo para el siguiente pasajero.
            PasoActual = 1;

            if (string.IsNullOrWhiteSpace(numeroDeBoleto))
            {
                MensajeDeExito = "Reserva registrada.";
            }
            else if (impresion is null)
            {
                // Celular (punto 27): el boleto queda «por imprimir» para la laptop.
                MensajeDeExito = "Venta registrada. El boleto se imprime desde la laptop de la agencia.";
            }
            else if (impresion.Impreso)
            {
                MensajeDeExito = $"Venta registrada. Boleto N.º {numeroDeBoleto} enviado a la impresora.";
            }
            else
            {
                // IMP-01 / IMP-02: la venta quedó guardada; el boleto queda «por imprimir».
                MensajeDeExito = $"Venta registrada. Boleto N.º {numeroDeBoleto}: imprímalo desde el detalle del pasaje.";
                AvisarFallaDeImpresion(impresion);
            }
        }
        finally
        {
            EstaCargando = false;
        }
    }

    [RelayCommand]
    private async Task RegistrarDiferidoAsync()
    {
        if (EstaCargando)
        {
            return;
        }

        MensajeDeError = string.Empty;
        MensajeDeExito = string.Empty;
        ErrorNombre = string.Empty;
        ErrorDocumento = string.Empty;
        ErrorCelular = string.Empty;
        ErrorAsiento = string.Empty;
        ErrorPago = string.Empty;
        ErrorPrecio = string.Empty;
        ErrorTalonario = string.Empty;
        if (!ValidarDiferido() || !TryParseTalonario(out var talonario))
        {
            return;
        }

        EstaCargando = true;

        try
        {
            var emision = FechaEmision.Date.Add(HoraEmision);
            var pagos = new List<PagoSolicitado>
            {
                new(MedioDePagoSeleccionado.Valor, Importe)
            };

            var solicitud = new SolicitudDePasaje(
                UnidadSeleccionada!.Id > 0 ? UnidadSeleccionada.Id : null,
                AsientoSeleccionado!.Value,
                NombrePasajero.Trim(),
                TipoDocumentoSeleccionado.Valor,
                NumeroDocumento.Trim(),
                string.IsNullOrWhiteSpace(Celular) ? null : Celular.Trim(),
                OrigenSeleccionado!.Nombre,
                DestinoSeleccionado!.Nombre,
                EsMenor,
                EsMenor ? NombrePadreMadre.Trim() : null,
                EsMenor ? MotivoMenor.Trim() : null,
                pagos,
                talonario,
                emision,
                ObtenerFechaHoraSalida(),
                ImporteAcordado: Importe);

            var resultado = await RegistrarOEnviarCorregidoAsync(solicitud);

            if (await GuardarSinConexionAsync(solicitud, resultado.CodigoDeError))
            {
                return;
            }

            if (!resultado.Exito || resultado.Datos is null)
            {
                await ManejarErrorDeRegistroAsync(resultado);
                return;
            }

            await QuitarDiferidoResueltoAsync();

            var numeroDeBoleto = resultado.Datos.Boleto?.Numero;

            LimpiarPasajero();
            NumeroTalonario = string.Empty;
            FechaEmision = DateTime.Today;
            HoraEmision = DateTime.Now.TimeOfDay;
            await CargarSalidaAsync();

            MensajeDeExito = "Pasaje diferido registrado. No se imprime boleto: el pasajero tiene el del talonario.";
        }
        finally
        {
            EstaCargando = false;
        }
    }

    [RelayCommand]
    private Task CancelarDiferidoAsync() => _navegacion.IrAlPanelAsync();

    // Se revisa todo a la vez: cada error queda junto a su campo y arriba va el resumen.
    private bool ValidarDiferido()
    {
        if (!TryParseTalonario(out _))
        {
            ErrorTalonario = string.IsNullOrWhiteSpace(NumeroTalonario)
                ? "Escriba el número de boleto del talonario."
                : "Escriba un número de boleto del talonario válido.";
        }

        ValidarCamposDelPasajero();
        if (AsientoSeleccionado is null)
        {
            ErrorAsiento = "Elija un asiento.";
        }

        var generales = new[]
        {
            SentidoSeleccionado is null || HoraSeleccionada is null ? "Elija la fecha y el horario de salida." : string.Empty,
            UnidadSeleccionada is null ? "Elija la unidad de salida." : string.Empty,
            EsMenor && string.IsNullOrWhiteSpace(NombrePadreMadre) ? "Escriba el nombre del padre o madre del menor." : string.Empty,
            _tarifaVigente <= 0 ? MensajeSinTarifa() : Importe <= 0 ? SinPrecio : string.Empty
        }.Where(texto => texto.Length > 0).ToList();
        var deCampos = new[] { ErrorTalonario, ErrorNombre, ErrorDocumento, ErrorCelular, ErrorAsiento }
            .Where(texto => texto.Length > 0)
            .ToList();
        if (generales.Count + deCampos.Count == 0)
        {
            return true;
        }

        MensajeDeError = generales.Count > 0 ? generales[0]
            : deCampos.Count == 1 ? deCampos[0]
            : "Revise los campos marcados.";
        return false;
    }

    private bool TryParseTalonario(out NumeroDeBoleto talonario)
    {
        talonario = null!;

        var partes = NumeroTalonario
            .Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (partes.Length == 0)
        {
            return false;
        }

        var serie = partes.Length >= 2
            ? partes[0]
            : NumeroDeBoleto.SeriePredeterminada;

        if (!int.TryParse(partes[^1], out var correlativo) || correlativo <= 0)
        {
            return false;
        }

        try
        {
            talonario = new NumeroDeBoleto(serie, correlativo);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    // Reglas de los campos del pasajero; se usan al pasar al paso 2 y al registrar.
    private void ValidarCamposDelPasajero()
    {
        if (string.IsNullOrWhiteSpace(NombrePasajero))
        {
            ErrorNombre = "Escriba el nombre del pasajero.";
        }

        if (TipoDocumentoSeleccionado.Valor == TipoDocumento.DNI)
        {
            if (NumeroDocumento.Trim().Length != 8 ||
                !NumeroDocumento.Trim().All(char.IsDigit))
            {
                ErrorDocumento = string.IsNullOrWhiteSpace(NumeroDocumento)
                    ? "Escriba el número de documento."
                    : "El DNI debe tener 8 dígitos.";
            }
        }
        else if (string.IsNullOrWhiteSpace(NumeroDocumento))
        {
            ErrorDocumento = "Escriba el número de documento.";
        }
        else if (NumeroDocumento.Trim().Length > 12 ||
                 !NumeroDocumento.Trim().All(char.IsLetterOrDigit))
        {
            ErrorDocumento = "El pasaporte o el carné de extranjería tiene hasta 12 caracteres.";
        }

        if (!string.IsNullOrWhiteSpace(Celular) &&
            (Celular.Trim().Length != 9 ||
             !Celular.Trim().All(char.IsDigit) ||
             !Celular.Trim().StartsWith("9", StringComparison.Ordinal)))
        {
            ErrorCelular = "El celular debe tener 9 dígitos y empezar con 9.";
        }
    }

    private async Task<bool> ValidarAsync()
    {
        if (SentidoSeleccionado is null || HoraSeleccionada is null)
        {
            MensajeDeError = "Elija el sentido y la hora de salida.";
            return false;
        }

        if (UnidadSeleccionada is null)
        {
            MensajeDeError = "Elija la unidad de salida.";
            return false;
        }

        if (AsientoSeleccionado is null)
        {
            ErrorAsiento = "Elija un asiento.";
            MensajeDeError = ErrorAsiento;
            return false;
        }

        ValidarCamposDelPasajero();

        if (EsMenor && string.IsNullOrWhiteSpace(NombrePadreMadre))
        {
            MensajeDeError = "Escriba el nombre del padre o la madre.";
        }

        if (EsMenor && string.IsNullOrWhiteSpace(MotivoMenor))
        {
            MensajeDeError = "Describa el motivo del viaje.";
        }

        if (OrigenSeleccionado is null || DestinoSeleccionado is null)
        {
            MensajeDeError = "Elija el origen y el destino.";
        }
        else if (string.Equals(
                     OrigenSeleccionado.Nombre,
                     DestinoSeleccionado.Nombre,
                     StringComparison.OrdinalIgnoreCase))
        {
            MensajeDeError = "El origen y el destino no pueden ser el mismo lugar.";
        }

        if (!string.IsNullOrWhiteSpace(ErrorNombre) ||
            !string.IsNullOrWhiteSpace(ErrorDocumento) ||
            !string.IsNullOrWhiteSpace(ErrorCelular) ||
            !string.IsNullOrWhiteSpace(MensajeDeError))
        {
            return false;
        }

        if (_tarifaVigente > 0 && Importe <= 0)
        {
            ErrorPrecio = SinPrecio;
            return false;
        }

        if (_tarifaVigente <= 0)
        {
            if (!PedirDialogo("VAL-01", "No se guardó el pasaje", MensajeSinTarifa()))
            {
                ErrorPago = MensajeSinTarifa();
            }

            return false;
        }

        var pagos = ConstruirPagos();
        if (pagos is null)
        {
            return false;
        }

        // «Paga ahora» contra el precio del pasaje: mayor, no se guarda (venta o reserva);
        // en una venta debe ser igual; en una reserva, menor (adelanto) o vacío (sin adelanto).
        if (MontoPagado > Importe || (EsVenta && MontoPagado < Importe))
        {
            var mensajeDePago = MontoPagado > Importe
                ? $"[PAG-01] Lo que paga ahora ({FormatearSoles(MontoPagado)}) es mayor que el precio ({FormatearSoles(Importe)}). Corríjalo."
                : $"[PAG-02] Falta {FormatearSoles(Importe - MontoPagado)} para completar el precio del pasaje. Regístrelo como reserva o complete el pago.";

            var mostrado = MontoPagado > Importe
                ? PedirDialogo("PAG-01", "No se guardó el pasaje", mensajeDePago)
                : PedirDialogo("PAG-02", "No se guardó la venta", mensajeDePago);

            if (!mostrado)
            {
                ErrorPago = mensajeDePago;
            }

            return false;
        }

        if (!EsVenta && MontoPagado == Importe)
        {
            ErrorPago =
                $"Paga ahora cubre todo el precio del pasaje ({FormatearSoles(Importe)}). " +
                "Regístrelo como venta para emitir el boleto.";
            return false;
        }

        await Task.CompletedTask;
        return true;
    }

    private static bool EsMontoValido(string texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }

        return decimal.TryParse(
            texto.Trim().Replace(',', '.'),
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out var monto) &&
            monto >= 0 &&
            decimal.Round(monto, 2) == monto;
    }

    private static decimal LeerMonto(string texto) =>
        decimal.TryParse(
            texto.Trim().Replace(',', '.'),
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out var monto) &&
        monto > 0
            ? monto
            : 0m;

    private void LimpiarPasajero()
    {
        NombrePasajero = string.Empty;
        NumeroDocumento = string.Empty;
        Celular = string.Empty;
        EsMenor = false;
        NombrePadreMadre = string.Empty;
        MotivoMenor = string.Empty;
        ReiniciarElCobro();
        MontoTotal = string.Empty;
        TipoDocumentoSeleccionado = TiposDeDocumento[0];
        AsientoSeleccionado = null;
    }

    private async Task ManejarErrorDeRegistroAsync(ResultadoDeLaApi resultado)
    {
        if (resultado.SesionExpirada)
        {
            await CerrarSesionAsync();
            return;
        }

        if (resultado.AsientoOcupado is { } ocupado)
        {
            var mensajeOcupado =
                $"[VAL-02] El asiento {ocupado.NumeroAsiento} ya está ocupado. Elija otro: el dibujo ya está actualizado.";
            await CargarSalidaAsync();

            if (!PedirDialogo("VAL-02", "No se guardó el pasaje", mensajeOcupado))
            {
                MensajeDeError = mensajeOcupado;
                ErrorAsiento = mensajeOcupado;
            }

            return;
        }

        if (resultado.SinPermiso)
        {
            MensajeDeError = "No tiene permiso para registrar pasajes.";
            return;
        }

        var error = resultado.Errores.FirstOrDefault();
        if (error is not null &&
            resultado.CodigoDeError is "PAG-01" or "PAG-02" &&
            PedirDialogo(
                resultado.CodigoDeError,
                resultado.CodigoDeError == "PAG-02" ? "No se guardó la venta" : "No se guardó el pasaje",
                error.Mensaje))
        {
            return;
        }

        if (error is not null)
        {
            MensajeDeError = resultado.CodigoDeError == "PAG-01" ||
                             resultado.CodigoDeError == "PAG-02"
                ? error.Mensaje
                : error.Mensaje;

            if (error.Campo == "numeroAsiento")
            {
                ErrorAsiento = error.Mensaje;
            }
            else if (error.Campo is "pagos" or "importe" || resultado.CodigoDeError is "PAG-01" or "PAG-02")
            {
                ErrorPago = error.Mensaje;
            }
            else if (error.Campo == "nombrePasajero")
            {
                ErrorNombre = error.Mensaje;
            }
            else if (error.Campo == "numeroDocumento")
            {
                ErrorDocumento = error.Mensaje;
            }
            else if (error.Campo == "celular")
            {
                ErrorCelular = error.Mensaje;
            }

            return;
        }

        if (resultado.CodigoDeError == "CON-03" &&
            PedirDialogo("CON-03", "No se pudo confirmar el registro", MensajesComunes.NoSeSabeSiSeGuardo, conReintento: true))
        {
            return;
        }

        MensajeDeError = resultado.CodigoDeError switch
        {
            "CON-01" => MensajesComunes.SinInternet,
            "CON-02" => MensajesComunes.ServidorNoResponde,
            "CON-03" => MensajesComunes.NoSeSabeSiSeGuardo,
            _ => MensajesComunes.ErrorInesperado
        };

        await Task.CompletedTask;
    }

    private async Task ManejarErrorAsync(ResultadoDeLaApi resultado, string mensajePredeterminado)
    {
        if (resultado.SesionExpirada)
        {
            await CerrarSesionAsync();
            return;
        }

        MensajeDeError = resultado.SinPermiso
            ? "No tiene permiso para usar esta función."
            : resultado.CodigoDeError switch
            {
                "CON-01" => MensajesComunes.SinInternet,
                "CON-02" => MensajesComunes.ServidorNoResponde,
                _ => mensajePredeterminado
            };
    }

    public async Task CerrarSesionAsync()
    {
        _cliente.CerrarSesion();
        _tema.Aplicar(null);
        await _navegacion.IrAlInicioDeSesionAsync();
    }

    private static string FormatearSoles(decimal valor) =>
        $"S/ {valor.ToString("N2", Cultura)}";
}
