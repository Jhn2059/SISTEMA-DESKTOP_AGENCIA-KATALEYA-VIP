using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kataleya.Cliente;
using Kataleya.Contratos;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.ValueObjects;
using Kataleya.Escritorio.Components.Common;
using Kataleya.Escritorio.Servicios;
using Kataleya.Escritorio.Servicios.Impresion;

namespace Kataleya.Escritorio.Features.DetalleDePasaje;

public partial class DetalleDePasajeViewModel : ObservableObject
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-PE");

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
    private long idPasaje;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EsGrupo))]
    [NotifyPropertyChangedFor(nameof(NoEsGrupo))]
    [NotifyPropertyChangedFor(nameof(Titulo))]
    [NotifyPropertyChangedFor(nameof(TituloDeSeccion))]
    [NotifyPropertyChangedFor(nameof(EtiquetaPasajero))]
    [NotifyPropertyChangedFor(nameof(TituloDeAcciones))]
    private long? grupoId;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EstadoClave))]
    [NotifyPropertyChangedFor(nameof(EstadoTexto))]
    [NotifyPropertyChangedFor(nameof(NombrePasajero))]
    [NotifyPropertyChangedFor(nameof(DocumentoTexto))]
    [NotifyPropertyChangedFor(nameof(TelefonoTexto))]
    [NotifyPropertyChangedFor(nameof(BoletoTexto))]
    [NotifyPropertyChangedFor(nameof(SalidaTexto))]
    [NotifyPropertyChangedFor(nameof(UnidadYAsientoTexto))]
    [NotifyPropertyChangedFor(nameof(Emisor))]
    [NotifyPropertyChangedFor(nameof(ImporteTexto))]
    [NotifyPropertyChangedFor(nameof(PrecioCambiado))]
    [NotifyPropertyChangedFor(nameof(TextoPrecioCambiado))]
    [NotifyPropertyChangedFor(nameof(PagadoTexto))]
    [NotifyPropertyChangedFor(nameof(SaldoTexto))]
    [NotifyPropertyChangedFor(nameof(SaldoCero))]
    [NotifyPropertyChangedFor(nameof(EsGrupo))]
    [NotifyPropertyChangedFor(nameof(PuedeCobrar))]
    [NotifyPropertyChangedFor(nameof(PuedeAnular))]
    [NotifyPropertyChangedFor(nameof(PuedeMarcarNoSePresento))]
    [NotifyPropertyChangedFor(nameof(PuedeModificar))]
    [NotifyPropertyChangedFor(nameof(PuedeImprimir))]
    [NotifyPropertyChangedFor(nameof(PuedeReimprimir))]
    [NotifyPropertyChangedFor(nameof(BoletoPorImprimir))]
    [NotifyPropertyChangedFor(nameof(PuedeImprimirDelGrupo))]
    [NotifyPropertyChangedFor(nameof(TextoBotonDelGrupo))]
    [NotifyPropertyChangedFor(nameof(NotaDelBoletoDelGrupo))]
    [NotifyPropertyChangedFor(nameof(AvisoDeTiempo))]
    [NotifyPropertyChangedFor(nameof(TituloDelGrupoTexto))]
    [NotifyPropertyChangedFor(nameof(MensajeDeCobro))]
    [NotifyPropertyChangedFor(nameof(EtiquetaUnidad))]
    [NotifyPropertyChangedFor(nameof(PuedeModificarGrupo))]
    private DatosDePasaje? pasaje;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EsGrupo))]
    [NotifyPropertyChangedFor(nameof(TituloDelGrupoTexto))]
    [NotifyPropertyChangedFor(nameof(ImporteTexto))]
    [NotifyPropertyChangedFor(nameof(PagadoTexto))]
    [NotifyPropertyChangedFor(nameof(SaldoTexto))]
    [NotifyPropertyChangedFor(nameof(SaldoCero))]
    [NotifyPropertyChangedFor(nameof(UnidadYAsientoTexto))]
    [NotifyPropertyChangedFor(nameof(LugarDeRecojoTexto))]
    [NotifyPropertyChangedFor(nameof(EtiquetaUnidad))]
    [NotifyPropertyChangedFor(nameof(BoletoPorImprimir))]
    [NotifyPropertyChangedFor(nameof(PuedeImprimirDelGrupo))]
    [NotifyPropertyChangedFor(nameof(TextoBotonDelGrupo))]
    [NotifyPropertyChangedFor(nameof(NotaDelBoletoDelGrupo))]
    [NotifyPropertyChangedFor(nameof(PuedeModificarGrupo))]
    [NotifyPropertyChangedFor(nameof(PuedeCancelarGrupo))]
    [NotifyPropertyChangedFor(nameof(GrupoCancelado))]
    [NotifyPropertyChangedFor(nameof(EstadoClave))]
    [NotifyPropertyChangedFor(nameof(EstadoTexto))]
    [NotifyPropertyChangedFor(nameof(DetalleDelPagoTexto))]
    [NotifyPropertyChangedFor(nameof(PuedeCobrar))]
    [NotifyPropertyChangedFor(nameof(MensajeDeCobro))]
    private DatosDeGrupo? grupo;

    /// <summary>El integrante elegido en la lista del grupo para marcarlo «No se presentó».</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeMarcarNoSePresento))]
    private FilaDeIntegrante? integranteElegido;

    [ObservableProperty]
    private bool estaCargando;

    [ObservableProperty]
    private string mensajeDeError = string.Empty;

    [ObservableProperty]
    private string mensajeDeExito = string.Empty;

    [ObservableProperty]
    private bool mostrarCobro;

    /// <summary>Medio del cobro del saldo, como en el diseño: uno solo o dos («Efectivo y Yape», «Efectivo y Plin», «Yape y Plin»).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CobroConDosMedios))]
    [NotifyPropertyChangedFor(nameof(CobroConUnMedio))]
    [NotifyPropertyChangedFor(nameof(PrimerMontoDelCobro))]
    [NotifyPropertyChangedFor(nameof(SegundoMontoDelCobro))]
    [NotifyPropertyChangedFor(nameof(EtiquetaDelPrimerMonto))]
    [NotifyPropertyChangedFor(nameof(EtiquetaDelSegundoMonto))]
    private string medioDeCobro = MedioDeCobroEfectivo;

    /// <summary>Monto del cobro con un solo medio.</summary>
    [ObservableProperty]
    private string montoDelCobro = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PrimerMontoDelCobro))]
    [NotifyPropertyChangedFor(nameof(SegundoMontoDelCobro))]
    private string montoEfectivo = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PrimerMontoDelCobro))]
    [NotifyPropertyChangedFor(nameof(SegundoMontoDelCobro))]
    private string montoYape = string.Empty;

    // Plin, como Yape (llamada del 25/12/2026, l. 5).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PrimerMontoDelCobro))]
    [NotifyPropertyChangedFor(nameof(SegundoMontoDelCobro))]
    private string montoPlin = string.Empty;

    private const string MedioDeCobroEfectivo = "Efectivo";
    private const string MedioDeCobroYape = "Yape";
    private const string MedioDeCobroPlin = "Plin";
    private const string MedioDeCobroAmbos = "Efectivo y Yape";
    private const string MedioDeCobroEfectivoYPlin = "Efectivo y Plin";
    private const string MedioDeCobroYapeYPlin = "Yape y Plin";

    public IReadOnlyList<string> MediosDeCobro { get; } =
    [
        MedioDeCobroEfectivo,
        MedioDeCobroYape,
        MedioDeCobroPlin,
        MedioDeCobroAmbos,
        MedioDeCobroEfectivoYPlin,
        MedioDeCobroYapeYPlin
    ];

    public bool CobroConDosMedios => MediosDe(MedioDeCobro).Segundo is not null;

    public bool CobroConUnMedio => !CobroConDosMedios;

    /// <summary>Con dos medios: el monto del primero (Efectivo o Yape).</summary>
    public string PrimerMontoDelCobro
    {
        get => LeerTextoDe(MediosDe(MedioDeCobro).Primero);
        set => EscribirTextoDe(MediosDe(MedioDeCobro).Primero, value);
    }

    /// <summary>Con dos medios: el monto del segundo (Yape o Plin).</summary>
    public string SegundoMontoDelCobro
    {
        get => LeerTextoDe(MediosDe(MedioDeCobro).Segundo ?? MedioPago.Yape);
        set => EscribirTextoDe(MediosDe(MedioDeCobro).Segundo ?? MedioPago.Yape, value);
    }

    public string EtiquetaDelPrimerMonto => EtiquetaDelMonto(MediosDe(MedioDeCobro).Primero);

    public string EtiquetaDelSegundoMonto => EtiquetaDelMonto(MediosDe(MedioDeCobro).Segundo ?? MedioPago.Yape);

    private static (MedioPago Primero, MedioPago? Segundo) MediosDe(string? opcion) => opcion switch
    {
        MedioDeCobroYape => (MedioPago.Yape, null),
        MedioDeCobroPlin => (MedioPago.Plin, null),
        MedioDeCobroAmbos => (MedioPago.Efectivo, MedioPago.Yape),
        MedioDeCobroEfectivoYPlin => (MedioPago.Efectivo, MedioPago.Plin),
        MedioDeCobroYapeYPlin => (MedioPago.Yape, MedioPago.Plin),
        _ => (MedioPago.Efectivo, null)
    };

    private string LeerTextoDe(MedioPago medio) => medio switch
    {
        MedioPago.Yape => MontoYape,
        MedioPago.Plin => MontoPlin,
        _ => MontoEfectivo
    };

    private void EscribirTextoDe(MedioPago medio, string valor)
    {
        switch (medio)
        {
            case MedioPago.Yape:
                MontoYape = valor;
                break;
            case MedioPago.Plin:
                MontoPlin = valor;
                break;
            default:
                MontoEfectivo = valor;
                break;
        }
    }

    private static string EtiquetaDelMonto(MedioPago medio) => medio switch
    {
        MedioPago.Yape => "Paga ahora por Yape *",
        MedioPago.Plin => "Paga ahora por Plin *",
        _ => "Paga ahora en efectivo *"
    };

    partial void OnMedioDeCobroChanged(string? oldValue, string newValue)
    {
        // El Picker puede soltar la selección (null) al recrearse: se conserva el medio anterior.
        if (newValue is null && oldValue is not null)
        {
            MedioDeCobro = oldValue;
            return;
        }

        ErrorDeCobro = string.Empty;
    }

    [ObservableProperty]
    private string errorDeCobro = string.Empty;

    [ObservableProperty]
    private bool mostrarModificacion;

    [ObservableProperty]
    private string nombreEditado = string.Empty;

    [ObservableProperty]
    private string documentoEditado = string.Empty;

    [ObservableProperty]
    private string celularEditado = string.Empty;

    [ObservableProperty]
    private string errorDeModificacion = string.Empty;

    // Modificar (RF-03): además de los datos del pasajero, la fecha, el horario y el asiento,
    // con el cobro adicional opcional cuando faltan menos de 3 horas para la salida.
    private const string NombreDeHorarios = "horarios_salida";
    private const string NombreDelPlazo = "plazo_maximo_reserva_dias";
    private const string HorariosPredeterminados = "06:00,10:00,13:00,15:00,20:00";
    private bool _preparandoModificacion;
    private int _turnoDeAsientos;

    public IReadOnlyList<OpcionDeDocumentoEditable> TiposDeDocumentoEditables { get; } =
    [
        new(TipoDocumento.DNI, "DNI"),
        new(TipoDocumento.Pasaporte, "Pasaporte"),
        new(TipoDocumento.CarneExtranjeria, "Carné de extranjería")
    ];

    [ObservableProperty]
    private OpcionDeDocumentoEditable? tipoDocumentoEditado;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CambiaFechaUHorario))]
    [NotifyPropertyChangedFor(nameof(PideCobroAdicional))]
    private DateTime fechaEditada = DateTime.Today;

    [ObservableProperty]
    private DateTime fechaMaximaEditable = DateTime.Today.AddDays(7);

    public DateTime FechaMinimaEditable => DateTime.Today;

    public ObservableCollection<string> HorariosEditables { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CambiaFechaUHorario))]
    [NotifyPropertyChangedFor(nameof(PideCobroAdicional))]
    private string? horarioEditado;

    public ObservableCollection<OpcionDeAsientoEditable> AsientosEditables { get; } = [];

    [ObservableProperty]
    private OpcionDeAsientoEditable? asientoEditado;

    [ObservableProperty]
    private bool cargandoAsientos;

    [ObservableProperty]
    private string montoAdicional = string.Empty;

    public IReadOnlyList<string> MediosAdicionales { get; } = [MedioDeCobroEfectivo, MedioDeCobroYape, MedioDeCobroPlin];

    [ObservableProperty]
    private string medioAdicional = MedioDeCobroEfectivo;

    /// <summary>Fecha y hora de salida elegidas en «Modificar», o null si el horario no es válido.</summary>
    public DateTime? FechaHoraEditada =>
        TimeOnly.TryParseExact(HorarioEditado, ["H:mm", "HH:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var hora)
            ? FechaEditada.Date.Add(hora.ToTimeSpan())
            : null;

    public bool CambiaFechaUHorario =>
        Pasaje is not null &&
        FechaHoraEditada is DateTime nueva &&
        nueva != Pasaje.FechaHoraSalida;

    /// <summary>El cobro adicional solo corresponde al cambiar la fecha o el horario a menos de 3 horas.</summary>
    public bool PideCobroAdicional => CambiaFechaUHorario && FaltanMenosDeTresHoras;

    partial void OnFechaEditadaChanged(DateTime value) => _ = CargarAsientosEditablesAsync();

    partial void OnHorarioEditadoChanged(string? value) => _ = CargarAsientosEditablesAsync();

    partial void OnMedioAdicionalChanged(string? oldValue, string newValue)
    {
        if (newValue is null && oldValue is not null)
        {
            MedioAdicional = oldValue;
        }
    }

    public DetalleDePasajeViewModel(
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

    public ObservableCollection<FilaDePago> Pagos { get; } = [];

    public ObservableCollection<FilaDeIntegrante> Integrantes { get; } = [];

    public bool EsAdministradorPanel => _cliente.EsAdministrador;

    // El de un grupo es el suyo: que falte el responsable no cambia el estado de todos.
    public string EstadoClave => (EsGrupo ? Grupo?.Estado : null) ?? Pasaje?.Estado ?? string.Empty;

    // Un grupo no se anula: se cancela.
    public string EstadoTexto => EsGrupo && EstadoClave == "Anulado" ? "Cancelado" : TraducirEstado(EstadoClave);

    public string CodigoDelPasaje => Pasaje is null ? string.Empty : $"P-{Pasaje.Id:D4}";

    public bool FaltanMenosDeTresHoras =>
        Pasaje is not null &&
        Pasaje.FechaHoraSalida - DateTime.Now < TimeSpan.FromHours(3) &&
        Pasaje.FechaHoraSalida > DateTime.Now;

    public string Titulo => EsGrupo
        ? $"Detalle del grupo {Grupo?.Codigo ?? string.Empty}"
        : "Detalle del pasaje";

    public string TituloDeSeccion => EsGrupo ? "Responsable y viaje" : "Pasajero y viaje";

    public string EtiquetaPasajero => EsGrupo ? "Responsable" : "Pasajero";

    public string TituloDeAcciones => EsGrupo ? "Pago y acciones" : "Acciones";

    public string TituloDeIntegrantes => $"Integrantes ({Integrantes.Count})";

    public string DetalleDelPagoTexto
    {
        get
        {
            if (GrupoCancelado && Grupo is not null)
            {
                var devuelto = Grupo.Pagos.Where(item => item.Tipo == "Devolucion").Sum(item => item.Monto);
                return $"Cancelado{(Pasaje?.FechaAnulacion is DateTime fecha ? $" el {fecha.ToString("dd/MM/yyyy HH:mm", Cultura)}" : string.Empty)}" +
                    $" · Devuelto: {FormatearSoles(devuelto)} · Retenido: {FormatearSoles(Grupo.Pagado)}" +
                    $" · Motivo: {Pasaje?.MotivoAnulacion}";
            }

            var pago = Pagos.FirstOrDefault();
            return pago is null
                ? string.Empty
                : $"Pagado el {pago.FechaTexto} · {pago.MedioTexto} · {pago.Cobrador}";
        }
    }

    public bool NoEsGrupo => !EsGrupo;

    public bool SaldoCero =>
        (EsGrupo ? Grupo?.Saldo ?? Pasaje?.Saldo ?? 0m : Pasaje?.Saldo ?? 0m) <= 0;

    public string NombrePasajero => Pasaje?.NombrePasajero ?? string.Empty;

    public string DocumentoTexto => Pasaje is null
        ? string.Empty
        : $"{TraducirDocumento(Pasaje.TipoDocumento)} {Pasaje.NumeroDocumento}";

    public string TelefonoTexto => string.IsNullOrWhiteSpace(Pasaje?.Celular)
        ? "Sin teléfono registrado"
        : Pasaje.Celular;

    public string BoletoTexto => Pasaje?.Boleto is { Numero.Length: > 0 } boleto
        ? boleto.Numero
        : "— (se asigna al quedar pagado)";

    public string SalidaTexto => Pasaje is null
        ? string.Empty
        : $"{Pasaje.FechaHoraSalida.ToString("dd/MM/yyyy HH:mm", Cultura)} · {Pasaje.Origen} → {Pasaje.Destino}";

    public string EtiquetaUnidad => EsGrupo ? "Unidades del grupo" : "Unidad y asiento";

    public string UnidadYAsientoTexto => EsGrupo
        ? TextoDeUnidades()
        : Pasaje?.NumeroAsiento is int asiento
            ? $"N.º {asiento}"
            : "Sin asiento";

    public string LugarDeRecojoTexto => Grupo?.LugarDeRecojo ?? "—";

    public string Emisor => Pasaje?.Emisor ?? string.Empty;

    public string ImporteTexto => FormatearSoles(
        EsGrupo ? Grupo?.PrecioAcordado ?? Pasaje?.Importe ?? 0m : Pasaje?.Importe ?? 0m);

    // R5 de la llamada del 25/12/2026: si el precio se cambió al registrar, se muestra la tarifa original.
    public bool PrecioCambiado =>
        !EsGrupo && Pasaje is { PrecioCambiado: true, TarifaOriginal: decimal };

    public string TextoPrecioCambiado =>
        PrecioCambiado && Pasaje?.TarifaOriginal is decimal tarifa
            ? $"Precio cambiado (tarifa {FormatearSoles(tarifa)})"
            : string.Empty;

    public string PagadoTexto => FormatearSoles(
        EsGrupo ? Grupo?.Pagado ?? Pasaje?.Pagado ?? 0m : Pasaje?.Pagado ?? 0m);

    public string SaldoTexto => FormatearSoles(
        EsGrupo ? Grupo?.Saldo ?? Pasaje?.Saldo ?? 0m : Pasaje?.Saldo ?? 0m);

    public bool EsGrupo => GrupoId is not null || Pasaje?.GrupoId is not null;

    public string TituloDelGrupoTexto => Grupo is null
        ? "Pasaje de grupo"
        : $"Grupo {Grupo.Codigo} · {Grupo.Pasajes.Count} integrantes";

    public bool PuedeCobrar =>
        Pasaje is not null &&
        (EsGrupo
            ? Grupo is { Saldo: > 0 } && Grupo.Pasajes.Any(pasaje => pasaje.Estado is not ("Anulado" or "NoSePresento"))
            : Pasaje.Saldo > 0 && Pasaje.Estado is not ("Pagado" or "Anulado" or "NoSePresento"));

    private decimal SaldoPorCobrar => (EsGrupo ? Grupo?.Saldo : Pasaje?.Saldo) ?? 0m;

    public bool PuedeAnular =>
        Pasaje is not null &&
        !EsGrupo &&
        Pasaje.Estado is not ("Anulado" or "NoSePresento");

    // En un grupo se marca al integrante elegido (RF-04).
    public bool PuedeMarcarNoSePresento =>
        Pasaje is not null &&
        DateTime.Now > Pasaje.FechaHoraSalida &&
        (EsGrupo
            ? _cliente.EsAdministrador && IntegranteElegido is { PuedeMarcarse: true }
            : Pasaje.Estado is not ("Anulado" or "NoSePresento"));

    /// <summary>Después de la salida, tocar a un integrante lo elige; tocarlo otra vez lo deja.</summary>
    public void ElegirIntegrante(FilaDeIntegrante fila)
    {
        if (!_cliente.EsAdministrador || !fila.PuedeMarcarse || Pasaje is null || DateTime.Now <= Pasaje.FechaHoraSalida)
        {
            return;
        }

        var elegido = ReferenceEquals(IntegranteElegido, fila) ? null : fila;
        foreach (var integrante in Integrantes)
        {
            integrante.EstaElegido = ReferenceEquals(integrante, elegido);
        }

        IntegranteElegido = elegido;
    }

    public string MensajeDeNoSePresento => EsGrupo && IntegranteElegido is { } integrante
        ? $"{integrante.Nombre} no se presentó a la salida. No tendrá devolución y el precio acordado del grupo no cambia."
        : "El pasajero no se presentó a la salida. El pasaje no tendrá devolución.";

    public bool GrupoCancelado => EsGrupo && Grupo?.Estado == "Anulado";

    /// <summary>Un grupo no se anula: el Administrador lo cancela antes de su salida.</summary>
    public bool PuedeCancelarGrupo => PuedeModificarGrupo;

    public string MensajeDeCancelacion => Grupo is not { Pagado: > 0 } grupo
        ? "El grupo no tiene pagos. Sus unidades quedan libres. No se puede deshacer."
        : FaltanMenosDeTresHoras
        ? $"El grupo pagó {FormatearSoles(grupo.Pagado)}. Sus unidades quedan libres. No se puede deshacer."
        : $"Se devolverá todo lo pagado ({FormatearSoles(grupo.Pagado)}) por Yape. Sus unidades quedan libres. No se puede deshacer.";

    /// <summary>Con menos de 3 horas la agencia decide cuánto devuelve; antes, se devuelve todo.</summary>
    public MontoDeDialogo? CrearMontoADevolver() =>
        FaltanMenosDeTresHoras && Grupo is { Pagado: > 0 } grupo
            ? new MontoDeDialogo(
                "Monto que se devuelve por Yape (S/)",
                grupo.Pagado,
                $"Escriba un monto de 0 a {grupo.Pagado.ToString("N2", Cultura)}. Escriba 0 si no se devuelve nada.",
                monto => $"La agencia se queda con {FormatearSoles(grupo.Pagado - monto)}.")
            : null;

    public async Task CancelarGrupoAsync(string motivo, decimal? montoADevolver)
    {
        if (Grupo is null || EstaCargando)
        {
            return;
        }

        MensajeDeError = string.Empty;
        MensajeDeExito = string.Empty;
        EstaCargando = true;
        try
        {
            var resultado = await _cliente.CancelarGrupoAsync(
                Grupo.Id,
                new SolicitudDeCancelacionDeGrupo(motivo.Trim(), montoADevolver));
            if (!resultado.Exito || resultado.Datos is null)
            {
                await ManejarErrorAsync(resultado, "No se pudo cancelar el grupo.");
                return;
            }

            MensajeDeExito = $"Grupo {Grupo.Codigo} cancelado.";
        }
        finally
        {
            EstaCargando = false;
        }

        await RecargarAsync();
    }

    public bool PuedeModificar =>
        Pasaje is not null &&
        !EsGrupo &&
        Pasaje.Estado is not ("Anulado" or "NoSePresento") &&
        Pasaje.FechaHoraSalida > DateTime.Now;

    /// <summary>
    /// RF-31: el Administrador modifica un grupo guardado antes de su salida, con los mismos pasos
    /// de su registro. El servidor solo lo permite a ese rol.
    /// </summary>
    public bool PuedeModificarGrupo =>
        EsGrupo &&
        Grupo is not null &&
        _cliente.EsAdministrador &&
        Grupo.Estado is not ("Anulado" or "NoSePresento") &&
        Grupo.FechaHoraSalida > DateTime.Now;

    public Task AbrirModificacionDelGrupoAsync()
    {
        if (!PuedeModificarGrupo || Grupo is null)
        {
            return Task.CompletedTask;
        }

        MensajeDeError = string.Empty;
        MensajeDeExito = string.Empty;
        // Al volver, el detalle se recarga solo (al aparecer) y muestra el aviso verde.
        return _navegacion.IrAModificarGrupoAsync(Grupo.Id, mensaje => MensajeDeExito = mensaje);
    }

    // Punto 29: «Imprimir boleto» imprime el que todavía no se imprimió; después, «Reimprimir».
    /// <summary>La laptop imprime; el celular no (punto 27).</summary>
    public bool ImprimeEnEsteEquipo => Impresion is not null;

    public bool NoImprimeEnEsteEquipo => Impresion is null;

    public bool PuedeImprimir =>
        ImprimeEnEsteEquipo &&
        Pasaje?.Boleto is not null &&
        Pasaje.Estado == "Pagado" &&
        Pasaje.Boleto.FechaHoraImpresion is null;

    public bool PuedeReimprimir =>
        ImprimeEnEsteEquipo &&
        Pasaje?.Boleto is not null &&
        Pasaje.Estado == "Pagado" &&
        Pasaje.Boleto.FechaHoraImpresion is not null;

    private DatosDeBoleto? BoletoDelGrupo =>
        Grupo?.Boleto
        ?? Grupo?.Pasajes.FirstOrDefault(integrante => integrante.EsResponsable)?.Boleto
        ?? (Pasaje?.EsResponsable == true ? Pasaje.Boleto : null);

    /// <summary>Punto 30: pagado, con el boleto todavía sin imprimir (celular o falla de la impresora).</summary>
    public bool BoletoPorImprimir => ImprimeEnEsteEquipo && EsGrupo
        ? !GrupoCancelado && BoletoDelGrupo is { FechaHoraImpresion: null }
        : ImprimeEnEsteEquipo && Pasaje is { Estado: "Pagado", Boleto.FechaHoraImpresion: null };

    public bool PuedeImprimirDelGrupo => ImprimeEnEsteEquipo && !GrupoCancelado && BoletoDelGrupo is not null;

    public string TextoBotonDelGrupo => BoletoPorImprimir ? "Imprimir boleto" : "Reimprimir boleto";

    public string NotaDelBoletoDelGrupo => GrupoCancelado
        ? "El grupo está cancelado: no viaja y su boleto ya no se imprime."
        : BoletoDelGrupo is null
        ? "El boleto del grupo se emite cuando los pagos cubren el precio acordado."
        : NoImprimeEnEsteEquipo
        ? "El boleto del grupo, con el responsable o con la lista de integrantes, se imprime desde la laptop de la agencia."
        : BoletoPorImprimir
        ? "El boleto todavía no se imprimió: se registró en el celular o falló la impresora. «Imprimir boleto» lo imprime con el responsable; «Imprimir con los integrantes», con la lista de nombres."
        : "El boleto se imprimió al registrar el grupo, con el responsable. «Imprimir con los integrantes» saca el mismo boleto, con el mismo número, y la lista de nombres.";

    public string MensajeDeCobro =>
        Pasaje is null
            ? "Registre el pago pendiente del pasaje."
            : EsGrupo
            ? $"Grupo {Grupo?.Codigo} · saldo pendiente: {SaldoTexto}. Se paga completo, en una sola vez."
            : $"Pasaje #{Pasaje.Id} · saldo pendiente: {SaldoTexto}.";

    public string AvisoDeTiempo
    {
        get
        {
            if (Pasaje is null)
            {
                return string.Empty;
            }

            var restante = Pasaje.FechaHoraSalida - DateTime.Now;

            if (restante <= TimeSpan.Zero)
            {
                return "La hora de salida ya pasó. «No se presentó» está disponible; anular ya no tiene devolución.";
            }

            return restante >= TimeSpan.FromHours(3)
                ? $"Faltan {Math.Floor(restante.TotalHours)} horas para la salida: anular devuelve el adelanto y cambiar la fecha o el horario no tiene costo."
                : "Faltan menos de 3 horas para la salida: anular retiene el adelanto y el cambio solo se permite a una salida con asiento libre, con un cobro adicional opcional.";
        }
    }

    public void Preparar(long id, long? idDelGrupo)
    {
        IdPasaje = id;
        GrupoId = idDelGrupo;
        Pasaje = null;
        Grupo = null;
        Pagos.Clear();
        Integrantes.Clear();
        MostrarCobro = false;
        MedioDeCobro = MedioDeCobroEfectivo;
        MontoDelCobro = string.Empty;
        MontoEfectivo = string.Empty;
        MontoYape = string.Empty;
        MontoPlin = string.Empty;
        ErrorDeCobro = string.Empty;
        MostrarModificacion = false;
        NombreEditado = string.Empty;
        DocumentoEditado = string.Empty;
        CelularEditado = string.Empty;
        ErrorDeModificacion = string.Empty;
        MensajeDeError = string.Empty;
        MensajeDeExito = string.Empty;
    }

    public void AbrirModificacion()
    {
        if (!PuedeModificar || Pasaje is null)
        {
            return;
        }

        _preparandoModificacion = true;
        try
        {
            NombreEditado = Pasaje.NombrePasajero;
            TipoDocumentoEditado = TiposDeDocumentoEditables.FirstOrDefault(opcion => opcion.Valor == Pasaje.TipoDocumento)
                ?? TiposDeDocumentoEditables[0];
            DocumentoEditado = Pasaje.NumeroDocumento;
            CelularEditado = Pasaje.Celular ?? string.Empty;
            MontoAdicional = string.Empty;
            MedioAdicional = MedioDeCobroEfectivo;
            ErrorDeModificacion = string.Empty;

            var hora = Pasaje.FechaHoraSalida.ToString("HH:mm", CultureInfo.InvariantCulture);
            HorariosEditables.Clear();
            HorariosEditables.Add(hora);
            HorarioEditado = hora;
            FechaEditada = Pasaje.FechaHoraSalida.Date;
        }
        finally
        {
            _preparandoModificacion = false;
        }

        MostrarModificacion = true;
        _ = CargarHorariosEditablesAsync();
        _ = CargarAsientosEditablesAsync();
    }

    // Los horarios y el plazo se leen de los parámetros; si no se pueden leer, se usan los de siempre.
    private async Task CargarHorariosEditablesAsync()
    {
        var valor = HorariosPredeterminados;
        var parametros = await _cliente.ObtenerParametrosAsync();

        if (parametros.Exito && parametros.Datos is not null)
        {
            var configurado = parametros.Datos.FirstOrDefault(parametro => parametro.Nombre == NombreDeHorarios)?.Valor;
            if (!string.IsNullOrWhiteSpace(configurado))
            {
                valor = configurado;
            }

            var plazo = parametros.Datos.FirstOrDefault(parametro => parametro.Nombre == NombreDelPlazo)?.Valor;
            if (int.TryParse(plazo, out var dias) && dias > 0)
            {
                FechaMaximaEditable = DateTime.Today.AddDays(dias);
            }
        }

        var actual = HorarioEditado;
        var horas = valor
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(texto => TimeOnly.TryParseExact(texto, ["H:mm", "HH:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var hora)
                ? hora.ToString("HH:mm", CultureInfo.InvariantCulture)
                : null)
            .Where(texto => texto is not null)
            .Select(texto => texto!)
            .Append(actual ?? string.Empty)
            .Where(texto => texto.Length > 0)
            .Distinct()
            .OrderBy(texto => texto, StringComparer.Ordinal)
            .ToList();

        _preparandoModificacion = true;
        try
        {
            HorariosEditables.Clear();
            foreach (var hora in horas)
            {
                HorariosEditables.Add(hora);
            }

            HorarioEditado = actual;
        }
        finally
        {
            _preparandoModificacion = false;
        }
    }

    // Asientos libres de la salida elegida, por unidad. El asiento actual del pasaje cuenta como libre.
    private async Task CargarAsientosEditablesAsync()
    {
        if (_preparandoModificacion || Pasaje is null || FechaHoraEditada is not DateTime fechaHora)
        {
            return;
        }

        if (!DatosDelViaje.TryDeterminarSentido(Pasaje.Origen, Pasaje.Destino, out var sentido))
        {
            return;
        }

        var turno = ++_turnoDeAsientos;
        CargandoAsientos = true;

        try
        {
            var resultado = await _cliente.ObtenerAsientosAsync(sentido, fechaHora);
            if (turno != _turnoDeAsientos)
            {
                return;
            }

            AsientosEditables.Clear();
            AsientoEditado = null;

            if (!resultado.Exito || resultado.Datos is null)
            {
                ErrorDeModificacion = DescribirError(resultado, "No se pudieron consultar los asientos de esa salida.");
                return;
            }

            ErrorDeModificacion = string.Empty;
            foreach (var unidad in resultado.Datos.OrderBy(unidad => unidad.Numero))
            {
                foreach (var asiento in unidad.Asientos.OrderBy(asiento => asiento.Numero))
                {
                    var esElActual = unidad.Id != 0 &&
                        unidad.Id == Pasaje.UnidadDeSalidaId &&
                        asiento.Numero == Pasaje.NumeroAsiento;

                    if (!asiento.Ocupado || esElActual)
                    {
                        AsientosEditables.Add(new OpcionDeAsientoEditable(
                            unidad.Id,
                            unidad.Numero,
                            unidad.TipoVehiculoId,
                            asiento.Numero,
                            $"Unidad {unidad.Numero} · N.º {asiento.Numero}" + (esElActual ? " (actual)" : string.Empty)));
                    }
                }
            }

            AsientoEditado =
                AsientosEditables.FirstOrDefault(opcion => opcion.UnidadDeSalidaId == Pasaje.UnidadDeSalidaId && opcion.NumeroAsiento == Pasaje.NumeroAsiento)
                ?? AsientosEditables.FirstOrDefault(opcion => opcion.NumeroAsiento == Pasaje.NumeroAsiento)
                ?? AsientosEditables.FirstOrDefault();

            if (AsientosEditables.Count == 0)
            {
                ErrorDeModificacion = "No quedan asientos libres en esa salida. Elija otra fecha u horario.";
            }
        }
        finally
        {
            if (turno == _turnoDeAsientos)
            {
                CargandoAsientos = false;
            }
        }
    }

    [RelayCommand]
    private async Task CargarAsync()
    {
        if (IdPasaje <= 0 || EstaCargando)
        {
            return;
        }

        await _turnoDeCarga.WaitAsync();
        EstaCargando = true;
        MensajeDeError = string.Empty;

        try
        {
            var resultado = await _cliente.ObtenerDetalleAsync(IdPasaje);

            if (resultado.SesionExpirada)
            {
                await CerrarSesionAsync();
                return;
            }

            if (!resultado.Exito || resultado.Datos is null)
            {
                await ManejarErrorAsync(resultado, "No se pudo consultar el pasaje.");
                return;
            }

            Pasaje = resultado.Datos;
            GrupoId = resultado.Datos.GrupoId;
            ActualizarPagos(resultado.Datos);

            if (resultado.DesdeCopiaLocal is DateTime hora)
            {
                // RNF-16: sin conexión se ve la copia local, de solo lectura.
                MensajeDeError =
                    "Sin conexión con el servidor: estos datos son de la copia local " +
                    $"(solo lectura, guardada a las {hora:HH:mm}).";
            }

            if (GrupoId is not null)
            {
                await CargarGrupoAsync(GrupoId.Value);
            }
        }
        finally
        {
            EstaCargando = false;
            _turnoDeCarga.Release();
        }
    }

    private void ActualizarPagos(DatosDePasaje datos)
    {
        Pagos.Clear();

        // Como en el diseño: el pago con que se reservó es el «Adelanto» y el que lo completa, el «Saldo».
        // Cada cobro es una operación (sus pagos llegan juntos, con dos medios); un único cobro completo es «Pago».
        var ordenados = datos.Pagos.OrderBy(pago => pago.FechaPago).ToList();
        var operaciones = new List<List<DatosDePago>>();
        foreach (var pago in ordenados)
        {
            if (operaciones.Count > 0 &&
                pago.FechaPago - operaciones[^1][^1].FechaPago <= TimeSpan.FromSeconds(5))
            {
                operaciones[^1].Add(pago);
            }
            else
            {
                operaciones.Add([pago]);
            }
        }

        var importe = datos.Importe;
        for (var i = 0; i < operaciones.Count; i++)
        {
            var primera = i == 0;
            var completaSola = operaciones.Count == 1 && operaciones[0].Sum(pago => pago.Monto) >= importe;
            var tipo = !primera ? "Saldo"
                : datos.Adelanto > 0 && !completaSola ? "Adelanto"
                : "Pago";
            foreach (var pago in operaciones[i])
            {
                Pagos.Add(new FilaDePago(pago, EsPagoNormal(pago) ? tipo : null));
            }
        }

        OnPropertyChanged(nameof(DetalleDelPagoTexto));
    }

    private async Task CargarGrupoAsync(long id)
    {
        var resultado = await _cliente.ObtenerGrupoAsync(id);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return;
        }

        Grupo = resultado.Datos;
        IntegranteElegido = null;
        Integrantes.Clear();

        var numero = 0;
        foreach (var integrante in resultado.Datos.Pasajes)
        {
            numero++;
            Integrantes.Add(new FilaDeIntegrante(integrante, numero)
            {
                EsAlterna = (numero - 1) % 2 == 1
            });
        }

        OnPropertyChanged(nameof(TituloDeIntegrantes));
    }

    [RelayCommand]
    private void AlternarCobro()
    {
        MostrarCobro = !MostrarCobro;
        ErrorDeCobro = string.Empty;
        MensajeDeExito = string.Empty;

        if (MostrarCobro)
        {
            MedioDeCobro = MedioDeCobroEfectivo;
            MontoDelCobro = SaldoPorCobrar.ToString("0.00", Cultura);
            MontoEfectivo = MontoDelCobro;
            MontoYape = string.Empty;
            MontoPlin = string.Empty;
        }
    }

    [RelayCommand]
    private async Task ConfirmarCobroAsync()
    {
        if (Pasaje is null || EstaCargando)
        {
            return;
        }

        ErrorDeCobro = string.Empty;
        MensajeDeExito = string.Empty;

        // Con un solo medio se cobra «Monto» con ese medio; con dos medios, los dos montos.
        var (primerMedio, segundoMedio) = MediosDe(MedioDeCobro);
        var textoPrimero = segundoMedio is null ? MontoDelCobro : PrimerMontoDelCobro;
        var textoSegundo = segundoMedio is null ? string.Empty : SegundoMontoDelCobro;

        if (!EsMontoValido(textoPrimero) || !EsMontoValido(textoSegundo))
        {
            ErrorDeCobro = "Escriba montos válidos con hasta dos decimales.";
            return;
        }

        var pagos = new List<PagoSolicitado>();

        if (LeerMonto(textoPrimero) is var primero && primero > 0)
        {
            pagos.Add(new PagoSolicitado(primerMedio, primero));
        }

        if (segundoMedio is MedioPago medioDos && LeerMonto(textoSegundo) is var segundo && segundo > 0)
        {
            pagos.Add(new PagoSolicitado(medioDos, segundo));
        }

        if (pagos.Count == 0)
        {
            ErrorDeCobro = "Escriba un monto mayor que cero.";
            return;
        }

        var total = pagos.Sum(pago => pago.Importe);

        if (total > SaldoPorCobrar)
        {
            ErrorDeCobro =
                $"[PAG-01] Lo que paga ahora ({FormatearSoles(total)}) es mayor que el saldo ({SaldoTexto}). Corríjalo.";
            return;
        }

        if (EsGrupo && total < SaldoPorCobrar)
        {
            // RF-31: el grupo se cobra una sola vez, por el monto total.
            ErrorDeCobro = $"El grupo se paga completo, en una sola vez: faltan {FormatearSoles(SaldoPorCobrar - total)}.";
            return;
        }

        if (EsGrupo)
        {
            await CobrarGrupoAsync(pagos);
            return;
        }

        EstaCargando = true;
        string? boletoPorImprimir = null;

        try
        {
            var resultado = await _cliente.RegistrarCobroDelSaldoAsync(
                Pasaje.Id,
                pagos);

            if (resultado.SesionExpirada)
            {
                await CerrarSesionAsync();
                return;
            }

            if (!resultado.Exito || resultado.Datos is null)
            {
                await ManejarErrorAsync(resultado, "No se pudo registrar el cobro.");
                ErrorDeCobro = MensajeDeError;
                MensajeDeError = string.Empty;
                return;
            }

            Pasaje = resultado.Datos;
            GrupoId = resultado.Datos.GrupoId;
            ActualizarPagos(resultado.Datos);
            MostrarCobro = false;
            MontoDelCobro = string.Empty;
            MontoEfectivo = string.Empty;
            MontoYape = string.Empty;
            MontoPlin = string.Empty;
            ErrorDeCobro = string.Empty;
            if (resultado.Datos.Estado == "Pagado" &&
                (resultado.Datos.Boleto is { Numero.Length: > 0 } || EsGrupo))
            {
                boletoPorImprimir = resultado.Datos.Boleto?.Numero ?? string.Empty;
                MensajeDeExito = Impresion is null
                    ? "Pago registrado. El pasaje quedó Pagado; el boleto se imprime desde la laptop de la agencia."
                    : "Pago registrado. El pasaje quedó Pagado.";
            }
            else
            {
                MensajeDeExito = "Pago registrado.";
            }
        }
        finally
        {
            EstaCargando = false;
        }

        // Al quedar pagado se emite el boleto y se imprime, como en la venta (CDU-05).
        if (boletoPorImprimir is not null && Impresion is not null)
        {
            var falla = await ImprimirAsync();
            if (!string.IsNullOrEmpty(falla))
            {
                MensajeDeExito = boletoPorImprimir.Length > 0
                    ? $"Pago registrado. El pasaje quedó Pagado; boleto N.º {boletoPorImprimir} por imprimir."
                    : "Pago registrado. El pasaje quedó Pagado; boleto por imprimir.";
                MensajeDeError = falla;
            }
        }
    }

    private async Task CobrarGrupoAsync(List<PagoSolicitado> pagos)
    {
        if (Grupo is not { } grupo)
        {
            return;
        }

        EstaCargando = true;
        try
        {
            var resultado = await _cliente.CobrarGrupoAsync(grupo.Id, pagos);
            if (resultado.SesionExpirada)
            {
                await CerrarSesionAsync();
                return;
            }

            if (!resultado.Exito)
            {
                await ManejarErrorAsync(resultado, "No se pudo registrar el cobro.");
                ErrorDeCobro = MensajeDeError;
                MensajeDeError = string.Empty;
                return;
            }
        }
        finally
        {
            EstaCargando = false;
        }

        MostrarCobro = false;
        await RecargarAsync();
        MensajeDeExito = Impresion is null
            ? "Pago registrado. El grupo quedó Pagado; el boleto se imprime desde la laptop de la agencia."
            : "Pago registrado. El grupo quedó Pagado.";
        if (Impresion is not null && await ImprimirAsync() is { Length: > 0 } falla)
        {
            MensajeDeExito = "Pago registrado. El grupo quedó Pagado; boleto por imprimir.";
            MensajeDeError = falla;
        }
    }

    [RelayCommand]
    private void AlternarModificacion()
    {
        MostrarModificacion = false;
        ErrorDeModificacion = string.Empty;
    }

    /// <summary>Revisa los datos antes de pedir la confirmación; deja el error en el formulario.</summary>
    public bool ValidarModificacion()
    {
        ErrorDeModificacion = ErrorDeLaModificacion() ?? string.Empty;
        return ErrorDeModificacion.Length == 0;
    }

    private string? ErrorDeLaModificacion()
    {
        var documento = DocumentoEditado.Trim();
        var celular = CelularEditado.Trim();

        if (NombreEditado.Trim().Length < 3)
        {
            return "Escriba el nombre completo del pasajero.";
        }

        if ((TipoDocumentoEditado?.Valor ?? TipoDocumento.DNI) == TipoDocumento.DNI)
        {
            if (documento.Length != 8 || !documento.All(char.IsAsciiDigit))
            {
                return "El DNI tiene 8 dígitos, sin espacios ni guiones.";
            }
        }
        else if (documento.Length is 0 or > 12 || !documento.All(char.IsAsciiLetterOrDigit))
        {
            return "El pasaporte o el carné de extranjería tiene hasta 12 letras o números.";
        }

        if (celular.Length > 0 && (celular.Length != 9 || celular[0] != '9' || !celular.All(char.IsAsciiDigit)))
        {
            return "El celular tiene 9 dígitos y empieza con 9.";
        }

        if (FechaHoraEditada is null)
        {
            return "Elija el horario de salida.";
        }

        if (CargandoAsientos)
        {
            return "Espere a que se carguen los asientos de esa salida.";
        }

        if (AsientoEditado is null)
        {
            return "Elija un asiento libre.";
        }

        if (MontoAdicional.Trim().Length > 0 && (!EsMontoValido(MontoAdicional) || LeerMonto(MontoAdicional) <= 0))
        {
            return "Escriba un cobro adicional válido, con hasta dos decimales, o déjelo vacío.";
        }

        return null;
    }

    [RelayCommand]
    private async Task ConfirmarModificacionAsync()
    {
        if (Pasaje is null || EstaCargando)
        {
            return;
        }

        if (!ValidarModificacion() || AsientoEditado is not { } asiento || FechaHoraEditada is not DateTime fechaHora)
        {
            return;
        }

        var nombre = NombreEditado.Trim();
        var documento = DocumentoEditado.Trim();
        var cambiaAsiento = asiento.UnidadDeSalidaId != Pasaje.UnidadDeSalidaId ||
            asiento.NumeroAsiento != Pasaje.NumeroAsiento;
        var pagosAdicionales = PideCobroAdicional && LeerMonto(MontoAdicional) > 0
            ? new List<PagoSolicitado>
            {
                new(MediosDe(MedioAdicional).Primero, LeerMonto(MontoAdicional))
            }
            : null;

        EstaCargando = true;

        try
        {
            var unidadDeSalidaId = asiento.UnidadDeSalidaId;

            // La salida no tiene unidades todavía: se abre la unidad propuesta (Unidad 1) antes del cambio.
            if (cambiaAsiento && unidadDeSalidaId == 0)
            {
                if (!DatosDelViaje.TryDeterminarSentido(Pasaje.Origen, Pasaje.Destino, out var sentido))
                {
                    ErrorDeModificacion = "No se pudo determinar el sentido del viaje.";
                    return;
                }

                var abierta = await _cliente.AbrirUnidadAsync(sentido, fechaHora, asiento.TipoVehiculoId);
                if (abierta.SesionExpirada)
                {
                    await CerrarSesionAsync();
                    return;
                }

                if (!abierta.Exito || abierta.Datos is null)
                {
                    ErrorDeModificacion = DescribirError(abierta, "No se pudo abrir la unidad de esa salida.");
                    return;
                }

                unidadDeSalidaId = abierta.Datos.Id;
            }

            var resultado = await _cliente.ModificarPasajeAsync(
                Pasaje.Id,
                new CambiosDelPasaje(
                    IdUnidadDeSalida: cambiaAsiento ? unidadDeSalidaId : null,
                    NumeroAsiento: cambiaAsiento ? asiento.NumeroAsiento : null,
                    NombrePasajero: nombre,
                    TipoDocumento: TipoDocumentoEditado?.Valor,
                    NumeroDocumento: documento,
                    Telefono: string.IsNullOrWhiteSpace(CelularEditado)
                        ? null
                        : CelularEditado.Trim(),
                    PagosAdicionales: pagosAdicionales));

            if (resultado.SesionExpirada)
            {
                await CerrarSesionAsync();
                return;
            }

            if (!resultado.Exito || resultado.Datos is null)
            {
                ErrorDeModificacion = DescribirError(
                    resultado,
                    "No se pudo modificar el pasaje.");
                return;
            }

            Pasaje = resultado.Datos;
            GrupoId = resultado.Datos.GrupoId;
            ActualizarPagos(resultado.Datos);
            MostrarModificacion = false;
            MensajeDeExito = !resultado.Datos.RequiereReimpresion
                ? "Cambios del pasaje guardados."
                : !ImprimeEnEsteEquipo
                    ? "Cambios del pasaje guardados. Los datos del boleto cambiaron: imprímalo de nuevo desde la laptop de la agencia."
                : PuedeReimprimir
                    ? "Cambios del pasaje guardados. Los datos del boleto cambiaron: pulse «Reimprimir» para entregar el boleto actualizado."
                    : "Cambios del pasaje guardados. El boleto todavía no se imprimió: pulse «Imprimir boleto» para entregarlo con los datos nuevos.";
        }
        finally
        {
            EstaCargando = false;
        }
    }

    public async Task<string> CambiarAsientoAsync(int numeroAsiento)
    {
        if (Pasaje is null)
        {
            return "No se cargó el pasaje.";
        }

        if (Pasaje.UnidadDeSalidaId is not long unidad)
        {
            return "El pasaje no tiene una unidad de salida asociada.";
        }

        if (numeroAsiento <= 0)
        {
            return "Escriba un número de asiento válido.";
        }

        if (numeroAsiento == Pasaje.NumeroAsiento)
        {
            return "El pasaje ya ocupa ese asiento.";
        }

        var resultado = await _cliente.ModificarPasajeAsync(
            Pasaje.Id,
            new CambiosDelPasaje(
                IdUnidadDeSalida: unidad,
                NumeroAsiento: numeroAsiento));

        if (resultado.SesionExpirada)
        {
            await CerrarSesionAsync();
            return "La sesión expiró. Vuelva a iniciar sesión.";
        }

        if (!resultado.Exito || resultado.Datos is null)
        {
            return resultado.AsientoOcupado is { } ocupado
                ? $"El asiento N.º {ocupado.NumeroAsiento} ya está ocupado (pasaje {ocupado.CodigoPasaje})."
                : DescribirError(resultado, "No se pudo cambiar el asiento.");
        }

        Pasaje = resultado.Datos;
        GrupoId = resultado.Datos.GrupoId;
        ActualizarPagos(resultado.Datos);
        MensajeDeExito = $"Asiento cambiado a N.º {numeroAsiento}.";
        return MensajeDeExito;
    }

    /// <summary>
    /// Imprime o reimprime el boleto en la impresora de la laptop. En un grupo imprime el boleto
    /// del responsable o, con <paramref name="conIntegrantes"/>, el mismo boleto con la lista de nombres.
    /// Devuelve vacío si salió; si no, el mensaje con su código (IMP-01, IMP-02).
    /// </summary>
    public async Task<string> ImprimirAsync(bool conIntegrantes = false)
    {
        ResultadoDeImpresion impresion;

        if (Impresion is null)
        {
            return "El boleto se imprime desde la laptop de la agencia.";
        }

        if (EsGrupo && Grupo is not null)
        {
            if (BoletoDelGrupo is null)
            {
                return "El grupo aún no tiene boleto emitido. Complete el pago para generarlo.";
            }

            Grupo.Boleto ??= BoletoDelGrupo;
            impresion = await Impresion.ImprimirBoletoDelGrupoAsync(Grupo, conIntegrantes);
        }
        else if (Pasaje?.Boleto is not null)
        {
            impresion = await Impresion.ImprimirBoletoAsync(Pasaje);
        }
        else
        {
            return "El pasaje aún no tiene boleto emitido. Complete el pago para generarlo.";
        }

        if (impresion.Impreso)
        {
            MensajeDeExito = impresion.Mensaje;
            await RecargarAsync();
            return string.Empty;
        }

        return impresion.Estado == EstadoImpresora.NoConfigurada
            ? impresion.Mensaje
            : $"[{impresion.Codigo}] {impresion.Mensaje} Revísela y vuelva a pulsar «Imprimir».";
    }

    // Vuelve a leer el pasaje para que «Imprimir boleto» pase a «Reimprimir».
    private async Task RecargarAsync()
    {
        if (EstaCargando)
        {
            return;
        }

        var mensaje = MensajeDeExito;
        await CargarAsync();
        MensajeDeExito = mensaje;
    }

    /// <summary>«Devolver el adelanto (S/ 60.00) como excepción»: solo si hay algo retenido que devolver.</summary>
    public string? CasillaDeExcepcion => FaltanMenosDeTresHoras && Pasaje is { Pagado: > 0 } pasaje
        ? $"Devolver {(pasaje.Saldo > 0 ? "el adelanto" : "lo pagado")} ({FormatearSoles(pasaje.Pagado)}) como excepción"
        : null;

    public async Task AnularAsync(string motivo, bool devolverComoExcepcion = false)
    {
        if (Pasaje is null || EstaCargando)
        {
            return;
        }

        MensajeDeError = string.Empty;
        MensajeDeExito = string.Empty;

        if (string.IsNullOrWhiteSpace(motivo))
        {
            MensajeDeError = "Escriba el motivo de la anulación.";
            return;
        }

        EstaCargando = true;

        try
        {
            var resultado = await _cliente.AnularPasajeAsync(
                Pasaje.Id,
                new SolicitudDeAnulacionDePasaje(motivo.Trim(), devolverComoExcepcion));

            if (resultado.SesionExpirada)
            {
                await CerrarSesionAsync();
                return;
            }

            if (!resultado.Exito || resultado.Datos is null)
            {
                await ManejarErrorAsync(resultado, "No se pudo anular el pasaje.");
                return;
            }

            Pasaje = resultado.Datos;
            ActualizarPagos(resultado.Datos);
            MensajeDeExito = $"Pasaje {CodigoDelPasaje} anulado.";
        }
        finally
        {
            EstaCargando = false;
        }
    }

    public async Task MarcarNoSePresentoAsync()
    {
        if (Pasaje is null || EstaCargando)
        {
            return;
        }

        MensajeDeError = string.Empty;
        MensajeDeExito = string.Empty;
        EstaCargando = true;

        try
        {
            var integrante = EsGrupo ? IntegranteElegido : null;
            if (EsGrupo && integrante is null)
            {
                MensajeDeError = "Elija al integrante que no se presentó.";
                return;
            }

            var resultado = await _cliente.MarcarNoSePresentoAsync(integrante?.PasajeId ?? Pasaje.Id);

            if (resultado.SesionExpirada)
            {
                await CerrarSesionAsync();
                return;
            }

            if (!resultado.Exito || resultado.Datos is null)
            {
                await ManejarErrorAsync(resultado, "No se pudo marcar el pasaje como No se presentó.");
                return;
            }

            if (integrante is null)
            {
                Pasaje = resultado.Datos;
                MensajeDeExito = "El pasaje quedó como «No se presentó».";
                return;
            }

            MensajeDeExito = $"{integrante.Nombre} quedó como «No se presentó».";
        }
        finally
        {
            EstaCargando = false;
        }

        await RecargarAsync();
    }

    [RelayCommand]
    private Task VolverALaListaAsync() =>
        _navegacion.IrAListaDePasajesAsync();

    public async Task CerrarSesionAsync()
    {
        _cliente.CerrarSesion();
        _tema.Aplicar(null);
        await _navegacion.IrAlInicioDeSesionAsync();
    }

    private async Task ManejarErrorAsync(
        ResultadoDeLaApi resultado,
        string mensajePredeterminado)
    {
        if (resultado.SesionExpirada)
        {
            await CerrarSesionAsync();
            return;
        }

        MensajeDeError = DescribirError(resultado, mensajePredeterminado);
    }

    private static string DescribirError(
        ResultadoDeLaApi resultado,
        string mensajePredeterminado) =>
        resultado.SinPermiso
            ? "No tiene permiso para realizar esta operación."
            : resultado.Errores.FirstOrDefault()?.Mensaje ??
              resultado.CodigoDeError switch
              {
                  "CON-01" => MensajesComunes.SinInternet,
                  "CON-02" => MensajesComunes.ServidorNoResponde,
                  "PAG-01" => "[PAG-01] No se registró el cobro. Verifique el monto e intente nuevamente.",
                  _ => mensajePredeterminado
              };

    private string TextoDeUnidades()
    {
        if (Grupo is null || Grupo.Unidades.Count == 0)
        {
            return "—";
        }

        var unidad = Grupo.Unidades[0];
        var tipo = string.IsNullOrWhiteSpace(unidad.TipoVehiculoNombre)
            ? "unidad"
            : unidad.TipoVehiculoNombre.ToLower(Cultura);

        // El nombre del tipo ya trae los asientos («Auto de 4»): no se repite («1 auto de 4 de 4»).
        if (Grupo.Unidades.Count == 1)
        {
            return tipo.Any(char.IsDigit)
                ? $"1 {tipo}"
                : $"1 {tipo} de {unidad.CantidadAsientos} asientos";
        }

        return $"{Grupo.Unidades.Count} unidades · {Grupo.Unidades.Sum(item => item.CantidadAsientos)} asientos";
    }

    private static string TraducirEstado(string estado) => estado switch
    {
        "Reservado" => "Reservado",
        "ReservadoConAdelanto" => "Reservado con adelanto",
        "Pagado" => "Pagado",
        "Anulado" => "Anulado",
        "NoSePresento" => "No se presentó",
        _ => estado
    };

    private static string TraducirDocumento(TipoDocumento tipo) => tipo switch
    {
        TipoDocumento.DNI => "DNI",
        TipoDocumento.Pasaporte => "Pasaporte",
        TipoDocumento.CarneExtranjeria => "Carné de extranjería",
        _ => tipo.ToString()
    };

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

    private static bool EsPagoNormal(DatosDePago pago) =>
        string.Equals(pago.Tipo, "Pago", StringComparison.OrdinalIgnoreCase);

    private static string FormatearSoles(decimal valor) =>
        $"S/ {valor.ToString("N2", Cultura)}";
}

public sealed record OpcionDeDocumentoEditable(TipoDocumento Valor, string Texto)
{
    public override string ToString() => Texto;
}

public sealed record OpcionDeAsientoEditable(
    long UnidadDeSalidaId,
    int NumeroUnidad,
    short TipoVehiculoId,
    int NumeroAsiento,
    string Texto)
{
    public override string ToString() => Texto;
}

public sealed class FilaDePago
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-PE");

    public FilaDePago(DatosDePago pago, string? tipo = null)
    {
        FechaTexto = pago.FechaPago.ToString("dd/MM/yyyy HH:mm", Cultura);
        TipoTexto = tipo ?? (pago.Tipo == "Devolucion" ? "Devolución" : pago.Tipo);
        MedioTexto = TraducirMedio(pago.MedioDePago);
        MontoTexto = $"S/ {pago.Monto.ToString("N2", Cultura)}";
        Cobrador = pago.Cobrador;
    }

    public string FechaTexto { get; }

    public string TipoTexto { get; }

    public string MedioTexto { get; }

    public string MontoTexto { get; }

    public string Cobrador { get; }

    private static string TraducirMedio(MedioPago medio) => medio switch
    {
        MedioPago.Efectivo => "Efectivo",
        MedioPago.Yape => "Yape",
        MedioPago.Plin => "Plin",
        _ => medio.ToString()
    };
}

public sealed partial class FilaDeIntegrante : ObservableObject
{
    [ObservableProperty]
    private bool estaElegido;

    public long PasajeId { get; }

    /// <summary>No viaja: se muestra junto a su documento.</summary>
    public string EstadoAparte { get; }

    public bool PuedeMarcarse => EstadoAparte.Length == 0;

    public bool NoViaja => !PuedeMarcarse;

    public bool EsAlterna { get; set; }

    public FilaDeIntegrante(DatosDePasaje pasaje, int numero)
    {
        Numero = numero;
        PasajeId = pasaje.Id;
        EstadoAparte = pasaje.Estado switch
        {
            "NoSePresento" => "No se presentó",
            "Anulado" => "Cancelado",
            _ => string.Empty
        };
        Nombre = pasaje.NombrePasajero;
        Documento = $"{TraducirDocumento(pasaje.TipoDocumento)} {pasaje.NumeroDocumento}";
        Asiento = pasaje.NumeroAsiento is int asiento
            ? $"N.º {asiento}"
            : "—";
        Estado = TraducirEstado(pasaje.Estado);
        EsResponsable = pasaje.EsResponsable;
        RolTexto = pasaje.EsResponsable ? "Responsable" : "Integrante";
    }

    public int Numero { get; }

    public string Nombre { get; }

    public string Documento { get; }

    public string Asiento { get; }

    public string Estado { get; }

    public bool EsResponsable { get; }

    public bool NoEsResponsable => !EsResponsable;

    public string RolTexto { get; }

    private static string TraducirDocumento(TipoDocumento tipo) => tipo switch
    {
        TipoDocumento.DNI => "DNI",
        TipoDocumento.Pasaporte => "Pasaporte",
        TipoDocumento.CarneExtranjeria => "Carné de extranjería",
        _ => tipo.ToString()
    };

    private static string TraducirEstado(string estado) => estado switch
    {
        "Reservado" => "Reservado",
        "ReservadoConAdelanto" => "Reservado con adelanto",
        "Pagado" => "Pagado",
        "Anulado" => "Anulado",
        "NoSePresento" => "No se presentó",
        _ => estado
    };
}
