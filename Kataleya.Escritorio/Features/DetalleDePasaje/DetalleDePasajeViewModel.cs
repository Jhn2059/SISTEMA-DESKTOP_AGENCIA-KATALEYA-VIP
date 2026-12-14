using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kataleya.Cliente;
using Kataleya.Contratos;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;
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
    private readonly IImpresionDeBoletos? _impresion;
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
    private DatosDeGrupo? grupo;

    [ObservableProperty]
    private bool estaCargando;

    [ObservableProperty]
    private string mensajeDeError = string.Empty;

    [ObservableProperty]
    private string mensajeDeExito = string.Empty;

    [ObservableProperty]
    private bool mostrarCobro;

    /// <summary>Medio del cobro del saldo, como en el diseño: uno solo o «Efectivo y Yape».</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CobroConDosMedios))]
    [NotifyPropertyChangedFor(nameof(CobroConUnMedio))]
    private string medioDeCobro = MedioDeCobroEfectivo;

    /// <summary>Monto del cobro con un solo medio.</summary>
    [ObservableProperty]
    private string montoDelCobro = string.Empty;

    [ObservableProperty]
    private string montoEfectivo = string.Empty;

    [ObservableProperty]
    private string montoYape = string.Empty;

    private const string MedioDeCobroEfectivo = "Efectivo";
    private const string MedioDeCobroYape = "Yape";
    private const string MedioDeCobroAmbos = "Efectivo y Yape";

    public IReadOnlyList<string> MediosDeCobro { get; } =
        [MedioDeCobroEfectivo, MedioDeCobroYape, MedioDeCobroAmbos];

    public bool CobroConDosMedios => MedioDeCobro == MedioDeCobroAmbos;

    public bool CobroConUnMedio => !CobroConDosMedios;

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

    public DetalleDePasajeViewModel(
        ClienteApi cliente,
        INavegacion navegacion,
        TemaServicio tema,
        IImpresionDeBoletos? impresion = null)
    {
        _cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
        _navegacion = navegacion ?? throw new ArgumentNullException(nameof(navegacion));
        _tema = tema ?? throw new ArgumentNullException(nameof(tema));
        _impresion = impresion;
    }

    public ObservableCollection<FilaDePago> Pagos { get; } = [];

    public ObservableCollection<FilaDeIntegrante> Integrantes { get; } = [];

    public bool EsAdministradorPanel => _cliente.EsAdministrador;

    public string EstadoClave => Pasaje?.Estado ?? string.Empty;

    public string EstadoTexto => TraducirEstado(EstadoClave);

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
        !EsGrupo &&
        Pasaje.Saldo > 0 &&
        Pasaje.Estado is not ("Pagado" or "Anulado" or "NoSePresento");

    public bool PuedeAnular =>
        Pasaje is not null &&
        !EsGrupo &&
        Pasaje.Estado is not ("Anulado" or "NoSePresento");

    public bool PuedeMarcarNoSePresento =>
        Pasaje is not null &&
        Pasaje.Estado is not ("Anulado" or "NoSePresento") &&
        DateTime.Now > Pasaje.FechaHoraSalida;

    public bool PuedeModificar =>
        Pasaje is not null &&
        !EsGrupo &&
        Pasaje.Estado is not ("Anulado" or "NoSePresento") &&
        Pasaje.FechaHoraSalida > DateTime.Now;

    // Punto 29: «Imprimir boleto» imprime el que todavía no se imprimió; después, «Reimprimir».
    /// <summary>La laptop imprime; el celular no (punto 27).</summary>
    public bool ImprimeEnEsteEquipo => _impresion is not null;

    public bool NoImprimeEnEsteEquipo => _impresion is null;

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
        ? BoletoDelGrupo is { FechaHoraImpresion: null }
        : ImprimeEnEsteEquipo && Pasaje is { Estado: "Pagado", Boleto.FechaHoraImpresion: null };

    public bool PuedeImprimirDelGrupo => ImprimeEnEsteEquipo && BoletoDelGrupo is not null;

    public string TextoBotonDelGrupo => BoletoPorImprimir ? "Imprimir boleto" : "Reimprimir boleto";

    public string NotaDelBoletoDelGrupo => NoImprimeEnEsteEquipo
        ? "El boleto del grupo, con el responsable o con la lista de integrantes, se imprime desde la laptop de la agencia."
        : BoletoPorImprimir
        ? "El boleto todavía no se imprimió: se registró en el celular o falló la impresora. «Imprimir boleto» lo imprime con el responsable; «Imprimir con los integrantes», con la lista de nombres."
        : "El boleto se imprimió al registrar el grupo, con el responsable. «Imprimir con los integrantes» saca el mismo boleto, con el mismo número, y la lista de nombres.";

    public string MensajeDeCobro =>
        Pasaje is null
            ? "Registre el pago pendiente del pasaje."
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

        NombreEditado = Pasaje.NombrePasajero;
        DocumentoEditado = Pasaje.NumeroDocumento;
        CelularEditado = Pasaje.Celular ?? string.Empty;
        ErrorDeModificacion = string.Empty;
        MostrarModificacion = true;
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
            MontoDelCobro = (Pasaje?.Saldo ?? 0m).ToString("0.00", Cultura);
            MontoEfectivo = MontoDelCobro;
            MontoYape = string.Empty;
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

        // Con un solo medio se cobra «Monto» con ese medio; con «Efectivo y Yape», los dos montos.
        var textoEfectivo = CobroConDosMedios ? MontoEfectivo
            : MedioDeCobro == MedioDeCobroEfectivo ? MontoDelCobro : string.Empty;
        var textoYape = CobroConDosMedios ? MontoYape
            : MedioDeCobro == MedioDeCobroYape ? MontoDelCobro : string.Empty;
        var efectivo = LeerMonto(textoEfectivo);
        var yape = LeerMonto(textoYape);

        if (!EsMontoValido(textoEfectivo) || !EsMontoValido(textoYape))
        {
            ErrorDeCobro = "Escriba montos válidos con hasta dos decimales.";
            return;
        }

        var pagos = new List<PagoSolicitado>();

        if (efectivo > 0)
        {
            pagos.Add(new PagoSolicitado(MedioPago.Efectivo, efectivo));
        }

        if (yape > 0)
        {
            pagos.Add(new PagoSolicitado(MedioPago.Yape, yape));
        }

        if (pagos.Count == 0)
        {
            ErrorDeCobro = "Escriba un monto mayor que cero.";
            return;
        }

        var total = pagos.Sum(pago => pago.Importe);

        if (total > Pasaje.Saldo)
        {
            ErrorDeCobro =
                $"[PAG-01] El monto (S/ {total.ToString("0.00", CultureInfo.InvariantCulture)}) es mayor que el saldo ({SaldoTexto}). Corrija el monto.";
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
            ErrorDeCobro = string.Empty;
            if (resultado.Datos.Estado == "Pagado" &&
                (resultado.Datos.Boleto is { Numero.Length: > 0 } || EsGrupo))
            {
                boletoPorImprimir = resultado.Datos.Boleto?.Numero ?? string.Empty;
                MensajeDeExito = _impresion is null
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
        if (boletoPorImprimir is not null && _impresion is not null)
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

    [RelayCommand]
    private void AlternarModificacion()
    {
        MostrarModificacion = false;
        ErrorDeModificacion = string.Empty;
    }

    /// <summary>Revisa los datos antes de pedir la confirmación; deja el error en el formulario.</summary>
    public bool ValidarModificacion()
    {
        var valido = NombreEditado.Trim().Length >= 3 && DocumentoEditado.Trim().Length >= 6;
        ErrorDeModificacion = valido ? string.Empty : "Escriba el nombre completo y un documento válido.";
        return valido;
    }

    [RelayCommand]
    private async Task ConfirmarModificacionAsync()
    {
        if (Pasaje is null || EstaCargando)
        {
            return;
        }

        ErrorDeModificacion = string.Empty;

        var nombre = NombreEditado.Trim();
        var documento = DocumentoEditado.Trim();

        if (nombre.Length < 3 || documento.Length < 6)
        {
            ErrorDeModificacion = "Escriba el nombre completo y un documento válido.";
            return;
        }

        EstaCargando = true;

        try
        {
            var resultado = await _cliente.ModificarPasajeAsync(
                Pasaje.Id,
                new SolicitudDeModificacionDePasaje(
                    NombrePasajero: nombre,
                    NumeroDocumento: documento,
                    Celular: string.IsNullOrWhiteSpace(CelularEditado)
                        ? null
                        : CelularEditado.Trim()));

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
            MensajeDeExito = "Cambios del pasaje guardados.";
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
            new SolicitudDeModificacionDePasaje(
                UnidadDeSalidaId: unidad,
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

        if (_impresion is null)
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
            impresion = await _impresion.ImprimirBoletoDelGrupoAsync(Grupo, conIntegrantes);
        }
        else if (Pasaje?.Boleto is not null)
        {
            impresion = await _impresion.ImprimirBoletoAsync(Pasaje);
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

    public async Task AnularAsync(string motivo)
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
                new SolicitudDeAnulacionDePasaje(motivo.Trim()));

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
            var resultado = await _cliente.MarcarNoSePresentoAsync(Pasaje.Id);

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

            Pasaje = resultado.Datos;
            MensajeDeExito = "El pasaje quedó como «No se presentó».";
        }
        finally
        {
            EstaCargando = false;
        }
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

        return Grupo.Unidades.Count == 1
            ? $"1 {tipo} de {unidad.CantidadAsientos}"
            : $"{Grupo.Unidades.Count} unidades · {Grupo.Unidades.Sum(item => item.CantidadAsientos)} asientos";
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
        _ => medio.ToString()
    };
}

public sealed partial class FilaDeIntegrante
{
    public bool EsAlterna { get; set; }

    public FilaDeIntegrante(DatosDePasaje pasaje, int numero)
    {
        Numero = numero;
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
