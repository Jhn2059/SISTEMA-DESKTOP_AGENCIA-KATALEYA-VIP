using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kataleya.Cliente;
using Kataleya.Contratos;
using Kataleya.Contratos.Configuracion;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;
using Kataleya.Escritorio.Servicios;
using Kataleya.Escritorio.Servicios.Impresion;

namespace Kataleya.Escritorio.Features.RegistroDePasaje;

public partial class RegistroDeGrupoViewModel : ObservableObject
{
    private const int LongitudMaximaNombre = 100;
    private const int LongitudMaximaOrigenDestino = 50;
    private const int LongitudMaximaLugarDeRecojo = 100;
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-PE");

    private readonly ClienteApi _cliente;
    private readonly INavegacion _navegacion;
    private readonly TemaServicio _tema;
    // Nulo en el celular, que no imprime (IH-07).
    private readonly IImpresionDeBoletos? _impresionDelEquipo;

    // La impresión del equipo, solo si está lista para usarse: en la laptop siempre; en el
    // celular, cuando se eligió una impresora Bluetooth (si no, se comporta como antes, sin imprimir).
    private IImpresionDeBoletos? Impresion => _impresionDelEquipo is { EstaDisponible: true } ? _impresionDelEquipo : null;
    private bool _catalogosCargados;

    public RegistroDeGrupoViewModel(
        ClienteApi cliente,
        INavegacion navegacion,
        TemaServicio tema,
        IImpresionDeBoletos? impresion = null)
    {
        _cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
        _navegacion = navegacion ?? throw new ArgumentNullException(nameof(navegacion));
        _tema = tema ?? throw new ArgumentNullException(nameof(tema));
        _impresionDelEquipo = impresion;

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

        TipoDocumentoResponsable = TiposDeDocumento[0];
        TipoRegistroSeleccionado = TiposDeRegistro[0];
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeRegistrar))]
    [NotifyPropertyChangedFor(nameof(PuedeAgregarUnidad))]
    private bool estaCargando;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EsPaso1))]
    [NotifyPropertyChangedFor(nameof(EsPaso2))]
    [NotifyPropertyChangedFor(nameof(MostrarGuardarReserva))]
    private int pasoActual = 1;

    [ObservableProperty]
    private string mensajeDeError = string.Empty;

    [ObservableProperty]
    private string mensajeDeExito = string.Empty;

    [ObservableProperty]
    private string errorGrupo = string.Empty;

    [ObservableProperty]
    private string errorFecha = string.Empty;

    [ObservableProperty]
    private string errorTelefono = string.Empty;

    [ObservableProperty]
    private string errorPrecio = string.Empty;

    [ObservableProperty]
    private string errorUnidades = string.Empty;

    [ObservableProperty]
    private string errorPago = string.Empty;

    [ObservableProperty]
    private string errorNombreResponsable = string.Empty;

    [ObservableProperty]
    private string errorDocumentoResponsable = string.Empty;

    [ObservableProperty]
    private string origen = "Huancayo";

    [ObservableProperty]
    private IReadOnlyList<string> lugares = [];

    [ObservableProperty]
    private string destino = "Ica";

    [ObservableProperty]
    private string lugarDeRecojo = string.Empty;

    [ObservableProperty]
    private string telefonoContacto = string.Empty;

    [ObservableProperty]
    private DateTime fechaSalida = PrimerDiaPosible();

    [ObservableProperty]
    private TimeSpan horaSalida = new(7, 0, 0);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoTotal))]
    [NotifyPropertyChangedFor(nameof(TextoPorPersona))]
    [NotifyPropertyChangedFor(nameof(TextoSaldo))]
    private string precioAcordado = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResponsableCompleto))]
    private string nombreResponsable = string.Empty;

    [ObservableProperty]
    private OpcionDeTipoDocumento tipoDocumentoResponsable;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResponsableCompleto))]
    private string documentoResponsable = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EsVenta))]
    [NotifyPropertyChangedFor(nameof(MostrarPago))]
    [NotifyPropertyChangedFor(nameof(TextoBotonRegistrar))]
    [NotifyPropertyChangedFor(nameof(TextoSaldo))]
    private OpcionDeTipoDeRegistro tipoRegistroSeleccionado;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeAgregarUnidad))]
    private DatosDeTipoDeVehiculo? tipoVehiculoSeleccionado;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoPagado))]
    [NotifyPropertyChangedFor(nameof(TextoSaldo))]
    private string montoEfectivo = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoPagado))]
    [NotifyPropertyChangedFor(nameof(TextoSaldo))]
    private string montoYape = string.Empty;

    // Plin, como Yape (llamada del 25/12/2026, l. 5).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoPagado))]
    [NotifyPropertyChangedFor(nameof(TextoSaldo))]
    private string montoPlin = string.Empty;

    public ObservableCollection<DatosDeTipoDeVehiculo> TiposDeVehiculo { get; } = [];

    public ObservableCollection<UnidadDelGrupoVisible> UnidadesDelGrupo { get; } = [];

    public ObservableCollection<IntegranteAdicional> Integrantes { get; } = [];

    public ObservableCollection<OpcionDeTipoDocumento> TiposDeDocumento { get; }

    public ObservableCollection<OpcionDeTipoDeRegistro> TiposDeRegistro { get; }

    public string Nombre => _cliente.CuentaActual?.NombrePersona ?? string.Empty;

    public string Rol => _cliente.CuentaActual?.Rol ?? string.Empty;

    public string Sede => _cliente.CuentaActual?.Sede ?? string.Empty;

    public bool EsAdministrador => _cliente.EsAdministrador;

    public bool EsPaso1 => PasoActual == 1;

    public bool EsPaso2 => PasoActual == 2;

    public bool PuedeRegistrar => !EstaCargando;

    public bool PuedeAgregarUnidad => !EstaCargando && TipoVehiculoSeleccionado is not null;

    public bool EsVenta => TipoRegistroSeleccionado?.EsVenta ?? true;

    public bool MostrarPago => EsVenta;

    public string TextoBotonRegistrar => EsModificacion
        ? "Guardar cambios"
        : EsVenta
        ? Impresion is null ? "Registrar grupo" : "Registrar grupo e imprimir boleto"
        : "Registrar reserva del grupo";

    public int CantidadIntegrantes => 1 + Integrantes.Count;

    public int CapacidadTotal => UnidadesDelGrupo.Sum(unidad => unidad.CantidadAsientos);

    public bool UnidadesLlenas => CapacidadTotal > 0 && CantidadIntegrantes >= CapacidadTotal;

    public string AvisoUnidadesLlenas =>
        $"Las unidades están llenas: {CantidadIntegrantes} de {CapacidadTotal} asientos. " +
        "Agregue otra unidad para añadir más integrantes.";

    public bool ResponsableCompleto =>
        !string.IsNullOrWhiteSpace(NombreResponsable) &&
        DocumentoResponsableValido;

    public string TextoCapacidad =>
        $"{CantidadIntegrantes} integrantes · {CapacidadTotal} asientos disponibles";

    public decimal Precio => LeerMonto(PrecioAcordado);

    public decimal MontoPagado =>
        LeerMonto(MontoEfectivo) + LeerMonto(MontoYape) + LeerMonto(MontoPlin);

    public string TextoTotal => FormatearSoles(Precio);

    public string TextoPorPersona => CantidadIntegrantes > 0
        ? $"Por persona: {FormatearSoles(Precio / CantidadIntegrantes)}"
        : string.Empty;

    public string TextoPagado => FormatearSoles(MontoPagado);

    public string TextoSaldo => EsVenta
        ? $"Saldo: {FormatearSoles(Math.Max(0, Precio - MontoPagado))}"
        : "Reserva sin pago; el saldo queda pendiente.";

    [RelayCommand]
    private async Task CargarAsync()
    {
        if (EstaCargando)
        {
            return;
        }

        EstaCargando = true;

        try
        {
            OnPropertyChanged(nameof(Nombre));
            OnPropertyChanged(nameof(Rol));
            OnPropertyChanged(nameof(Sede));
            OnPropertyChanged(nameof(EsAdministrador));
            OnPropertyChanged(nameof(TextoBotonRegistrar)); // la impresora del celular pudo cambiar

            if (_catalogosCargados)
            {
                if (EsModificacion && !_grupoCargado)
                {
                    await CargarGrupoAModificarAsync();
                }

                return;
            }

            var tipos = await _cliente.ObtenerTiposDeVehiculoAsync();
            if (!tipos.Exito || tipos.Datos is null)
            {
                await ManejarErrorAsync(
                    tipos,
                    "No se pudieron cargar los tipos de vehículo.");
                return;
            }

            // Los lugares de la lista son una ayuda: el grupo puede ir a otro, así que si no llegan se sigue.
            var destinos = await _cliente.ObtenerDestinosAsync();
            Lugares = destinos.Datos?.Select(destino => destino.Nombre).ToList() ?? ["Huancayo", "Ica"];

            // El origen es la sede del usuario (RP-3); al modificar, manda el del grupo.
            if (!EsModificacion && string.Equals(Sede, "Ica", StringComparison.OrdinalIgnoreCase))
            {
                Origen = "Ica";
                Destino = "Huancayo";
            }

            TiposDeVehiculo.Clear();
            foreach (var tipo in tipos.Datos)
            {
                TiposDeVehiculo.Add(tipo);
            }

            TipoVehiculoSeleccionado = TiposDeVehiculo.FirstOrDefault();

            if (TipoVehiculoSeleccionado is not null && UnidadesDelGrupo.Count == 0 && !EsModificacion)
            {
                AgregarUnidadAlGrupo(TipoVehiculoSeleccionado);
            }

            _catalogosCargados = true;

            if (EsModificacion)
            {
                await CargarGrupoAModificarAsync();
            }
        }
        finally
        {
            EstaCargando = false;
        }
    }

    [RelayCommand]
    private void AgregarUnidad()
    {
        if (TipoVehiculoSeleccionado is null)
        {
            ErrorUnidades = "Elija el tipo de vehículo para agregar una unidad.";
            return;
        }

        AgregarUnidadAlGrupo(TipoVehiculoSeleccionado);
        ErrorUnidades = string.Empty;
    }

    private void AgregarUnidadAlGrupo(DatosDeTipoDeVehiculo tipo)
    {
        var unidad = new UnidadDelGrupoVisible(
            UnidadesDelGrupo.Count + 1,
            tipo,
            ObtenerOpcionesDeVehiculo());
        PrepararUnidad(unidad);
        UnidadesDelGrupo.Add(unidad);
        ActualizarResumen();
    }

    [RelayCommand]
    private void QuitarUnidad(UnidadDelGrupoVisible? unidad)
    {
        if (unidad is null)
        {
            return;
        }

        var capacidadRestante = CapacidadTotal - unidad.CantidadAsientos;
        if (CantidadIntegrantes > capacidadRestante)
        {
            ErrorUnidades =
                $"[VAL-04] No se puede quitar la Unidad {unidad.Numero}: quedarían {CantidadIntegrantes} integrantes " +
                $"para {capacidadRestante} asientos. Quite integrantes primero o cambie la Unidad {(unidad.Numero == 1 ? 2 : 1)} por un vehículo más grande.";
            return;
        }

        ErrorUnidades = string.Empty;
        UnidadesDelGrupo.Remove(unidad);

        for (var indice = 0; indice < UnidadesDelGrupo.Count; indice++)
        {
            UnidadesDelGrupo[indice].Numero = indice + 1;
        }

        ActualizarResumen();
    }

    [RelayCommand(CanExecute = nameof(PuedeAgregarIntegrante))]
    private void AgregarIntegrante()
    {
        Integrantes.Add(new IntegranteAdicional(
            Integrantes.Count + 2,
            TiposDeDocumento));
        ActualizarResumen();
    }

    [RelayCommand]
    private void QuitarIntegrante(IntegranteAdicional? integrante)
    {
        if (integrante is null || !integrante.SePuedeQuitar)
        {
            return;
        }

        Integrantes.Remove(integrante);

        for (var indice = 0; indice < Integrantes.Count; indice++)
        {
            Integrantes[indice].Numero = indice + 2;
        }

        ActualizarResumen();
    }

    [RelayCommand]
    private async Task RegistrarGrupoAsync()
    {
        if (EstaCargando)
        {
            return;
        }

        if (!Validar())
        {
            return;
        }

        if (EsModificacion)
        {
            await GuardarModificacionAsync();
            return;
        }

        EstaCargando = true;

        try
        {
            var integrantes = new List<IntegranteDeGrupo>
            {
                new(
                    NombreResponsable.Trim(),
                    TipoDocumentoResponsable.Valor,
                    DocumentoResponsable.Trim(),
                    true)
            };

            integrantes.AddRange(Integrantes.Select(integrante =>
                new IntegranteDeGrupo(
                    integrante.Nombre.Trim(),
                    integrante.TipoDocumentoSeleccionado.Valor,
                    integrante.NumeroDocumento.Trim(),
                    false)));

            var solicitud = new SolicitudDeGrupo(
                Origen.Trim(),
                Destino.Trim(),
                LugarDeRecojo.Trim(),
                ObtenerFechaHoraSalida(),
                Precio,
                string.IsNullOrWhiteSpace(TelefonoContacto)
                    ? null
                    : TelefonoContacto.Trim(),
                UnidadesDelGrupo.Select(unidad => unidad.TipoVehiculoId).ToList(),
                integrantes,
                EsVenta ? ConstruirPagos() : null);

            var resultado = await _cliente.RegistrarGrupoAsync(solicitud);

            if (!resultado.Exito || resultado.Datos is null)
            {
                await ManejarErrorDeRegistroAsync(resultado);
                return;
            }

            var grupo = resultado.Datos;
            grupo.Boleto ??= grupo.Pasajes.FirstOrDefault(pasaje => pasaje.EsResponsable)?.Boleto
                ?? grupo.Pasajes.FirstOrDefault(pasaje => pasaje.Boleto is not null)?.Boleto;

            // Un solo boleto, a nombre del responsable (punto 15); la lista de integrantes
            // se imprime después desde el detalle («Imprimir con los integrantes»).
            ResultadoDeImpresion? impresion = grupo.Boleto is null || Impresion is null
                ? null
                : await Impresion.ImprimirBoletoDelGrupoAsync(grupo, conIntegrantes: false);

            LimpiarDespuesDeRegistrar();

            if (grupo.Boleto is not null && Impresion is null)
            {
                // Celular (punto 27): el boleto del grupo se imprime desde la laptop.
                MensajeDeExito = $"Grupo {grupo.Codigo} registrado: {grupo.Pasajes.Count} pasajes. El boleto se imprime desde la laptop de la agencia.";
            }
            else if (impresion is null)
            {
                MensajeDeExito = $"Grupo {grupo.Codigo} registrado: {grupo.Pasajes.Count} pasajes.";
            }
            else if (impresion.Impreso)
            {
                MensajeDeExito = $"Grupo {grupo.Codigo} registrado: {grupo.Pasajes.Count} pasajes; boleto enviado a la impresora.";
            }
            else
            {
                MensajeDeExito = $"Grupo {grupo.Codigo} registrado: {grupo.Pasajes.Count} pasajes. Imprima el boleto desde el detalle.";
                var (codigo, mensaje) = impresion.Estado switch
                {
                    EstadoImpresora.SinPapel => ("IMP-02",
                        "El grupo quedó registrado, pero la impresora no tiene papel. Cambie el rollo e imprima el boleto desde el detalle del pasaje."),
                    EstadoImpresora.NoConfigurada => ("IMP-03", impresion.Mensaje),
                    _ => ("IMP-01",
                        "El grupo quedó registrado, pero la impresora no responde. Revise que esté encendida y conectada, e imprima el boleto desde el detalle del pasaje.")
                };
                DialogoSolicitado?.Invoke(this, new SolicitudDeDialogo(codigo, "No se imprimió el boleto", mensaje));
            }
        }
        finally
        {
            EstaCargando = false;
        }
    }

    [RelayCommand]
    private Task IrAlPasajeIndividualAsync() =>
        _navegacion.IrARegistroDePasajeAsync();

    [RelayCommand]
    private void SiguientePaso() => PasoActual = 2;

    [RelayCommand]
    private void PasoAnterior() => PasoActual = 1;

    [RelayCommand]
    private Task CancelarRegistroAsync() =>
        EsModificacion ? DescartarModificacionAsync() : _navegacion.IrAlPanelAsync();

    private bool Validar()
    {
        LimpiarErrores();

        if (string.IsNullOrWhiteSpace(Origen))
        {
            ErrorGrupo = "Escriba el origen.";
        }
        else if (Origen.Trim().Length > LongitudMaximaOrigenDestino)
        {
            ErrorGrupo = $"El origen no puede superar los {LongitudMaximaOrigenDestino} caracteres.";
        }

        if (string.IsNullOrWhiteSpace(Destino))
        {
            ErrorGrupo = "Escriba el destino.";
        }
        else if (Destino.Trim().Length > LongitudMaximaOrigenDestino)
        {
            ErrorGrupo = $"El destino no puede superar los {LongitudMaximaOrigenDestino} caracteres.";
        }
        else if (string.Equals(
                     Origen.Trim(),
                     Destino.Trim(),
                     StringComparison.OrdinalIgnoreCase))
        {
            ErrorGrupo = "El origen y el destino no pueden ser el mismo lugar.";
        }

        if (string.IsNullOrWhiteSpace(LugarDeRecojo))
        {
            ErrorGrupo = "Escriba el lugar de recojo.";
        }
        else if (LugarDeRecojo.Trim().Length > LongitudMaximaLugarDeRecojo)
        {
            ErrorGrupo =
                $"El lugar de recojo no puede superar los {LongitudMaximaLugarDeRecojo} caracteres.";
        }

        if (!string.IsNullOrWhiteSpace(TelefonoContacto) &&
            (TelefonoContacto.Trim().Length != 9 ||
             !TelefonoContacto.Trim().All(char.IsDigit) ||
             !TelefonoContacto.Trim().StartsWith("9", StringComparison.Ordinal)))
        {
            ErrorTelefono = "El celular debe tener 9 dígitos y empezar con 9.";
        }

        var precio = Precio;
        if (string.IsNullOrWhiteSpace(PrecioAcordado))
        {
            ErrorPrecio = "Escriba el precio acordado.";
        }
        else if (!EsMontoValido(PrecioAcordado) || precio <= 0)
        {
            ErrorPrecio = "Escriba un precio mayor que cero.";
        }

        if (ObtenerFechaHoraSalida() <= DateTime.Now)
        {
            ErrorFecha = "La salida debe ser posterior a la fecha y hora actual.";
        }

        if (UnidadesDelGrupo.Count == 0)
        {
            ErrorUnidades = "Elija al menos una unidad para el grupo.";
        }
        else if (CantidadIntegrantes > CapacidadTotal)
        {
            ErrorUnidades =
                $"Hay {CantidadIntegrantes} integrantes y {CapacidadTotal} asientos. " +
                "Agregue otra unidad o elija un vehículo más grande.";
        }

        // Sin tapar otro error del grupo: en el paso 1 solo se quita este, que es del paso 2.
        if (CantidadIntegrantes < 2 && ErrorGrupo.Length == 0)
        {
            ErrorGrupo = "[VAL-03] Un grupo tiene al menos dos integrantes. Agregue otro o regístrelo como pasaje individual.";
        }

        ErrorNombreResponsable = ValidarNombre(NombreResponsable);
        ErrorDocumentoResponsable = ValidarDocumento(
            TipoDocumentoResponsable,
            DocumentoResponsable);

        foreach (var integrante in Integrantes)
        {
            var nombre = ValidarNombre(integrante.Nombre);
            var documento = ValidarDocumento(
                integrante.TipoDocumentoSeleccionado,
                integrante.NumeroDocumento);
            integrante.Error = nombre.Length > 0 ? nombre : documento;
        }

        // Al modificar un grupo guardado no se cobra: el precio acordado y sus pagos no cambian (RF-31).
        if (EsVenta && !EsModificacion)
        {
            if (!EsMontoValido(MontoEfectivo) || !EsMontoValido(MontoYape) || !EsMontoValido(MontoPlin))
            {
                ErrorPago = "Escriba montos válidos con hasta dos decimales.";
            }
            else if (MontoPagado > precio)
            {
                ErrorPago =
                    $"Lo que paga ahora ({FormatearSoles(MontoPagado)}) es mayor que el precio " +
                    $"({FormatearSoles(precio)}). Corríjalo.";
            }
            else if (MontoPagado < precio)
            {
                ErrorPago =
                    $"Falta {FormatearSoles(precio - MontoPagado)} para completar el precio acordado. " +
                    "Regístrelo como reserva o complete el pago.";
            }
        }

        var error = PrimerError();
        if (error is null)
        {
            return true;
        }

        MensajeDeError = error;
        return false;
    }

    private void LimpiarErrores()
    {
        MensajeDeError = string.Empty;
        MensajeDeExito = string.Empty;
        ErrorGrupo = string.Empty;
        ErrorFecha = string.Empty;
        ErrorTelefono = string.Empty;
        ErrorPrecio = string.Empty;
        ErrorUnidades = string.Empty;
        ErrorPago = string.Empty;
        ErrorNombreResponsable = string.Empty;
        ErrorDocumentoResponsable = string.Empty;

        foreach (var integrante in Integrantes)
        {
            integrante.Error = string.Empty;
        }
    }

    private string? PrimerError()
    {
        var errores = new[]
        {
            ErrorGrupo,
            ErrorFecha,
            ErrorTelefono,
            ErrorPrecio,
            ErrorUnidades,
            ErrorNombreResponsable,
            ErrorDocumentoResponsable,
            ErrorPago,
            Integrantes.Select(integrante => integrante.Error)
                .FirstOrDefault(error => !string.IsNullOrWhiteSpace(error)) ?? string.Empty
        };

        return errores.FirstOrDefault(error => !string.IsNullOrWhiteSpace(error));
    }

    private static string ValidarNombre(string nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre))
        {
            return "Escriba el nombre del integrante.";
        }

        return nombre.Trim().Length > LongitudMaximaNombre
            ? $"El nombre no puede superar los {LongitudMaximaNombre} caracteres."
            : string.Empty;
    }

    private static string ValidarDocumento(
        OpcionDeTipoDocumento tipo,
        string numeroDocumento)
    {
        var numero = numeroDocumento.Trim();

        if (tipo.Valor == TipoDocumento.DNI)
        {
            return numero.Length == 8 && numero.All(char.IsDigit)
                ? string.Empty
                : "El DNI debe tener 8 dígitos.";
        }

        if (string.IsNullOrWhiteSpace(numero))
        {
            return "Escriba el número de documento.";
        }

        return numero.Length <= 12 && numero.All(char.IsLetterOrDigit)
            ? string.Empty
            : "El documento tiene hasta 12 caracteres alfanuméricos.";
    }

    private List<PagoSolicitado> ConstruirPagos()
    {
        var pagos = new List<PagoSolicitado>();
        var efectivo = LeerMonto(MontoEfectivo);
        var yape = LeerMonto(MontoYape);

        if (efectivo > 0)
        {
            pagos.Add(new PagoSolicitado(MedioPago.Efectivo, efectivo));
        }

        if (yape > 0)
        {
            pagos.Add(new PagoSolicitado(MedioPago.Yape, yape));
        }

        var plin = LeerMonto(MontoPlin);
        if (plin > 0)
        {
            pagos.Add(new PagoSolicitado(MedioPago.Plin, plin));
        }

        return pagos;
    }

    private DateTime ObtenerFechaHoraSalida() =>
        FechaSalida.Date.Add(HoraSalida);

    private bool PuedeAgregarIntegrante() => !UnidadesLlenas;

    private void ActualizarResumen()
    {
        OnPropertyChanged(nameof(UnidadesLlenas));
        OnPropertyChanged(nameof(AvisoUnidadesLlenas));
        AgregarIntegranteCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CantidadIntegrantes));
        OnPropertyChanged(nameof(CapacidadTotal));
        OnPropertyChanged(nameof(TextoCapacidad));
        OnPropertyChanged(nameof(TextoPorPersona));
        OnPropertyChanged(nameof(TextoTotal));
        OnPropertyChanged(nameof(TextoPagado));
        OnPropertyChanged(nameof(TextoSaldo));
        NotificarResumenDelGrupo();
    }

    // En Windows, el Picker deja su selección en null mientras carga la lista: se conserva la anterior.
    partial void OnTipoDocumentoResponsableChanged(OpcionDeTipoDocumento? oldValue, OpcionDeTipoDocumento newValue)
    {
        if (newValue is null && oldValue is not null)
        {
            TipoDocumentoResponsable = oldValue;
        }
    }

    partial void OnTipoRegistroSeleccionadoChanged(OpcionDeTipoDeRegistro? oldValue, OpcionDeTipoDeRegistro newValue)
    {
        if (newValue is null && oldValue is not null)
        {
            TipoRegistroSeleccionado = oldValue;
        }
    }

    partial void OnTipoRegistroSeleccionadoChanged(OpcionDeTipoDeRegistro value)
    {
        if (value is null)
        {
            return;
        }

        if (!value.EsVenta)
        {
            MontoEfectivo = string.Empty;
            MontoYape = string.Empty;
            MontoPlin = string.Empty;
            ErrorPago = string.Empty;
        }

        OnPropertyChanged(nameof(EsVenta));
        OnPropertyChanged(nameof(MostrarPago));
        OnPropertyChanged(nameof(TextoBotonRegistrar));
        OnPropertyChanged(nameof(TextoSaldo));
        NotificarResumenDelGrupo();
    }

    // La hora propuesta es las 07:00: si hoy ya pasó, se propone el día siguiente.
    private static DateTime PrimerDiaPosible() =>
        DateTime.Now.TimeOfDay < new TimeSpan(7, 0, 0) ? DateTime.Today : DateTime.Today.AddDays(1);

    private void LimpiarDespuesDeRegistrar()
    {
        Integrantes.Clear();
        NombreResponsable = string.Empty;
        DocumentoResponsable = string.Empty;
        TipoDocumentoResponsable = TiposDeDocumento[0];
        TelefonoContacto = string.Empty;
        PrecioAcordado = string.Empty;
        MontoEfectivo = string.Empty;
        MontoYape = string.Empty;
        MontoPlin = string.Empty;
        ErrorPago = string.Empty;
        ReiniciarCamposDelDiseno();
        PasoActual = 1;
        ActualizarResumen();
    }

    private static bool EsMontoValido(string texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }

        return decimal.TryParse(
            texto.Trim().Replace("S/", string.Empty).Replace(',', '.'),
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out var monto) &&
            monto >= 0 &&
            decimal.Round(monto, 2) == monto;
    }

    private static decimal LeerMonto(string texto) =>
        decimal.TryParse(
            texto.Trim().Replace("S/", string.Empty).Replace(',', '.'),
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out var monto) &&
        monto > 0
            ? monto
            : 0m;

    private static string FormatearSoles(decimal valor) =>
        $"S/ {valor.ToString("N2", Cultura)}";

    private async Task ManejarErrorDeRegistroAsync(ResultadoDeLaApi resultado)
    {
        if (resultado.SesionExpirada)
        {
            await CerrarSesionAsync();
            return;
        }

        if (resultado.SinPermiso)
        {
            MensajeDeError = EsModificacion
                ? "Solo el Administrador modifica grupos."
                : "No tiene permiso para registrar grupos.";
            return;
        }

        var error = resultado.Errores.FirstOrDefault();
        if (error is not null)
        {
            MensajeDeError = error.Mensaje;
            AsignarErrorDeCampo(error.Campo, error.Mensaje);
            return;
        }

        MensajeDeError = resultado.CodigoDeError switch
        {
            "CON-01" => MensajesComunes.SinInternet,
            "CON-02" => MensajesComunes.ServidorNoResponde,
            "VAL-04" => "No hay asientos suficientes para el grupo. Agregue otra unidad.",
            _ => EsModificacion
                ? "No se pudo modificar el grupo. Vuelva a intentarlo."
                : "No se pudo registrar el grupo. Vuelva a intentarlo."
        };

        await Task.CompletedTask;
    }

    private void AsignarErrorDeCampo(string campo, string mensaje)
    {
        if (campo.StartsWith("integrantes[", StringComparison.OrdinalIgnoreCase))
        {
            var inicio = campo.IndexOf('[') + 1;
            var cierre = campo.IndexOf(']');
            if (inicio > 0 &&
                cierre > inicio &&
                int.TryParse(campo[inicio..cierre], out var indice))
            {
                if (indice == 0)
                {
                    if (campo.Contains("nombre", StringComparison.OrdinalIgnoreCase))
                    {
                        ErrorNombreResponsable = mensaje;
                    }
                    else
                    {
                        ErrorDocumentoResponsable = mensaje;
                    }
                }
                else if (Integrantes.ElementAtOrDefault(indice - 1) is { } integrante)
                {
                    integrante.Error = mensaje;
                }

                return;
            }
        }

        switch (campo)
        {
            case "precioAcordado":
                ErrorPrecio = mensaje;
                break;
            case "telefonoContacto":
                ErrorTelefono = mensaje;
                break;
            case "tiposDeVehiculo":
                ErrorUnidades = mensaje;
                break;
            case "pagos":
                ErrorPago = mensaje;
                break;
            case "fechaHoraSalida":
                ErrorFecha = mensaje;
                break;
            case "origen":
            case "destino":
            case "lugarDeRecojo":
            case "responsable":
                ErrorGrupo = mensaje;
                break;
            default:
                ErrorGrupo = mensaje;
                break;
        }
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
}
