using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kataleya.Dominio.Enums;

namespace Kataleya.Escritorio.Features.RegistroDePasaje;

/// <summary>
/// Textos y estados que pide el diseño de IU-P03b (Penpot): resumen con marcas de «Completo»,
/// «Medio de pago» con un solo monto o dos («Efectivo y Yape», «Efectivo y Plin», «Yape y Plin»)
/// y el paso 1 validado antes de seguir.
/// Reutiliza los montos, validaciones y el registro que ya tenía el modelo.
/// </summary>
public sealed partial class RegistroDeGrupoViewModel
{
    // Plin como Yape (llamada del 25/12/2026, l. 5): solo, o con Efectivo o con Yape.
    public IReadOnlyList<OpcionDeMedioDelGrupo> MediosDelGrupo { get; } = OpcionDeMedioDelGrupo.Todos;

    [ObservableProperty]
    private OpcionDeMedioDelGrupo? medioDelGrupo;

    public bool SinMedioDelGrupo => MedioDelGrupo is null;

    public bool HayMedioDelGrupo => MedioDelGrupo is not null;

    /// <summary>El diseño muestra «Monto» aunque aún no se elija el medio; con dos medios, dos montos.</summary>
    public bool MostrarCampoMonto => MostrarPago && !MostrarDosMontos;

    public bool MostrarMontoUnico => MostrarPago && MedioDelGrupo is { SegundoMedio: null };

    public bool MostrarDosMontos => MostrarPago && MedioDelGrupo is { SegundoMedio: not null };

    /// <summary>El campo «Paga ahora» del diseño: escribe en el monto del medio elegido.</summary>
    public string MontoUnico
    {
        get => LeerMontoDe(MedioDelGrupo?.PrimerMedio ?? MedioPago.Efectivo);
        set => EscribirMontoDe(MedioDelGrupo?.PrimerMedio ?? MedioPago.Efectivo, value);
    }

    /// <summary>Con dos medios: el monto del primero (Efectivo o Yape).</summary>
    public string PrimerMonto
    {
        get => LeerMontoDe(MedioDelGrupo?.PrimerMedio ?? MedioPago.Efectivo);
        set => EscribirMontoDe(MedioDelGrupo?.PrimerMedio ?? MedioPago.Efectivo, value);
    }

    /// <summary>Con dos medios: el monto del segundo (Yape o Plin).</summary>
    public string SegundoMonto
    {
        get => LeerMontoDe(MedioDelGrupo?.SegundoMedio ?? MedioPago.Yape);
        set => EscribirMontoDe(MedioDelGrupo?.SegundoMedio ?? MedioPago.Yape, value);
    }

    public string EtiquetaDelPrimerMonto => OpcionDeMedioDelGrupo.EtiquetaDe(MedioDelGrupo?.PrimerMedio ?? MedioPago.Efectivo);

    public string EtiquetaDelSegundoMonto => OpcionDeMedioDelGrupo.EtiquetaDe(MedioDelGrupo?.SegundoMedio ?? MedioPago.Yape);

    private string LeerMontoDe(MedioPago medio) => medio switch
    {
        MedioPago.Yape => MontoYape,
        MedioPago.Plin => MontoPlin,
        _ => MontoEfectivo
    };

    private void EscribirMontoDe(MedioPago medio, string valor)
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

    public bool DocumentoResponsableValido =>
        TipoDocumentoResponsable is not null &&
        ValidarDocumento(TipoDocumentoResponsable, DocumentoResponsable).Length == 0;

    public bool ViajeCompleto =>
        !string.IsNullOrWhiteSpace(Origen) &&
        !string.IsNullOrWhiteSpace(Destino) &&
        !string.IsNullOrWhiteSpace(LugarDeRecojo) &&
        Precio > 0;

    public bool IntegrantesCompletos =>
        EsPaso2 &&
        UnidadesDelGrupo.Count > 0 &&
        CantidadIntegrantes >= 2 &&
        CantidadIntegrantes <= CapacidadTotal &&
        Integrantes.All(integrante =>
            !string.IsNullOrWhiteSpace(integrante.Nombre) &&
            !string.IsNullOrWhiteSpace(integrante.NumeroDocumento));

    // ---- Formulario «Nuevo integrante» del diseño (IU-P03b paso 2) ----

    private ModelosBuscadorDeNombre? _nombreDelResponsable;
    private ModelosBuscadorDeNombre? _nombreDelIntegrante;
    private IntegranteAdicional? _integranteEnEdicion;
    private IReadOnlyList<OpcionDeVehiculo>? _opcionesDeVehiculo;

    /// <summary>Errores con código que el diseño muestra en un diálogo (VAL-04).</summary>
    public event EventHandler<SolicitudDeDialogo>? DialogoSolicitado;

    [ObservableProperty]
    private bool formularioDeIntegranteVisible;

    [ObservableProperty]
    private string nuevoNombre = string.Empty;

    [ObservableProperty]
    private OpcionDeTipoDocumento? nuevoTipoDocumento;

    [ObservableProperty]
    private string nuevoDocumento = string.Empty;

    [ObservableProperty]
    private string errorNuevoNombre = string.Empty;

    [ObservableProperty]
    private string errorNuevoDocumento = string.Empty;

    public string TituloDelFormulario => _integranteEnEdicion is null
        ? "Nuevo integrante"
        : $"Editar integrante {_integranteEnEdicion.Numero}";

    public string TextoBotonDelFormulario => _integranteEnEdicion is null ? "Añadir" : "Guardar";

    [RelayCommand(CanExecute = nameof(PuedeAgregarIntegrante))]
    private void AbrirNuevoIntegrante()
    {
        _integranteEnEdicion = null;
        CargarFormulario(string.Empty, TiposDeDocumento[0], string.Empty);
    }

    [RelayCommand]
    private void EditarIntegrante(IntegranteAdicional? integrante)
    {
        if (integrante is null)
        {
            return;
        }

        _integranteEnEdicion = integrante;
        CargarFormulario(integrante.Nombre, integrante.TipoDocumentoSeleccionado, integrante.NumeroDocumento);
    }

    /// <summary>El responsable se corrige en el paso 1, donde están sus datos.</summary>
    [RelayCommand]
    private void EditarResponsable() => PasoActual = 1;

    [RelayCommand]
    private void CerrarFormularioDeIntegrante()
    {
        FormularioDeIntegranteVisible = false;
        _integranteEnEdicion = null;
    }

    [RelayCommand]
    private void GuardarIntegrante()
    {
        var tipo = NuevoTipoDocumento ?? TiposDeDocumento[0];
        ErrorNuevoNombre = string.IsNullOrWhiteSpace(NuevoNombre)
            ? "Escriba el nombre del integrante."
            : ValidarNombre(NuevoNombre);
        ErrorNuevoDocumento = string.IsNullOrWhiteSpace(NuevoDocumento)
            ? "Escriba el número de documento."
            : ValidarDocumento(tipo, NuevoDocumento);

        if (ErrorNuevoNombre.Length > 0 || ErrorNuevoDocumento.Length > 0)
        {
            return;
        }

        var integrante = _integranteEnEdicion;
        if (integrante is null)
        {
            if (UnidadesLlenas)
            {
                return;
            }

            integrante = new IntegranteAdicional(Integrantes.Count + 2, TiposDeDocumento);
            Integrantes.Add(integrante);
        }

        integrante.Nombre = NuevoNombre.Trim();
        integrante.TipoDocumentoSeleccionado = tipo;
        integrante.NumeroDocumento = NuevoDocumento.Trim();
        integrante.Error = string.Empty;

        CerrarFormularioDeIntegrante();
        ErrorGrupo = string.Empty;
        ActualizarResumen();
    }

    private void CargarFormulario(string nombre, OpcionDeTipoDocumento tipo, string documento)
    {
        NuevoNombre = nombre;
        NuevoTipoDocumento = tipo;
        NuevoDocumento = documento;
        ErrorNuevoNombre = string.Empty;
        ErrorNuevoDocumento = string.Empty;
        OnPropertyChanged(nameof(TituloDelFormulario));
        OnPropertyChanged(nameof(TextoBotonDelFormulario));
        FormularioDeIntegranteVisible = true;
    }

    partial void OnNuevoTipoDocumentoChanged(OpcionDeTipoDocumento? oldValue, OpcionDeTipoDocumento? newValue)
    {
        if (newValue is null && oldValue is not null)
        {
            NuevoTipoDocumento = oldValue;
        }
    }

    // ---- Unidades con selector de vehículo ----

    private IReadOnlyList<OpcionDeVehiculo> ObtenerOpcionesDeVehiculo() =>
        _opcionesDeVehiculo ??= TiposDeVehiculo.Select(tipo => new OpcionDeVehiculo(tipo)).ToList();

    private void PrepararUnidad(UnidadDelGrupoVisible unidad)
    {
        unidad.PuedeCambiarA = PuedeCambiarUnidad;
        unidad.TipoCambiado += (_, _) => ActualizarResumen();
    }

    private bool PuedeCambiarUnidad(UnidadDelGrupoVisible unidad, Kataleya.Contratos.Configuracion.DatosDeTipoDeVehiculo tipo)
    {
        var capacidad = CapacidadTotal - unidad.CantidadAsientos + tipo.CantidadDeAsientos;
        if (CantidadIntegrantes <= capacidad)
        {
            return true;
        }

        ErrorUnidades =
            $"[VAL-04] No se puede cambiar la Unidad {unidad.Numero}: quedarían {CantidadIntegrantes} integrantes " +
            $"para {capacidad} asientos. Quite integrantes primero o elija un vehículo más grande.";
        return false;
    }

    // VAL-04 se muestra en el diálogo del diseño: «[VAL-04] No se puede quitar la Unidad 2».
    partial void OnErrorUnidadesChanged(string value)
    {
        if (DialogoSolicitado is null || !value.StartsWith("[VAL-04]", StringComparison.Ordinal))
        {
            return;
        }

        var separador = value.IndexOf(": ", StringComparison.Ordinal);
        if (separador < 0)
        {
            return;
        }

        var titulo = value[9..separador];
        var cuerpo = value[(separador + 2)..];
        cuerpo = char.ToUpperInvariant(cuerpo[0]) + cuerpo[1..];
        ErrorUnidades = string.Empty;
        DialogoSolicitado.Invoke(this, new SolicitudDeDialogo("VAL-04", titulo, cuerpo));
    }

    public bool UnidadesCompletas =>
        UnidadesDelGrupo.Count > 0 && CantidadIntegrantes <= CapacidadTotal;

    public bool CobroCompleto =>
        EsVenta && Precio > 0 && MontoPagado == Precio;

    public string TextoResumenResponsable => ResponsableCompleto
        ? $"{NombreResponsable.Trim()} · {TipoDocumentoResponsable?.Nombre} {DocumentoResponsable.Trim()}"
        : "Faltan datos";

    public string TextoResumenViaje => ViajeCompleto
        ? $"{Origen.Trim()} → {Destino.Trim()} · {FechaSalida:dd/MM/yyyy} · {HoraSalida:hh\\:mm}" +
          (EsPaso2 && CambioLaSalida ? $" (antes {SalidaAnterior})" : string.Empty)
        : "Falta el precio acordado";

    public string TextoResumenIntegrantes
    {
        get
        {
            if ((EsPaso1 && !EsModificacion) || UnidadesDelGrupo.Count == 0)
            {
                return "Se agregan en el paso 2";
            }

            // Como en el diseño: «8 integrantes · 1 minivan de 8» o «9 integrantes · 2 unidades, 12 asientos».
            var unidades = UnidadesDelGrupo.Count == 1
                ? $"1 {MinusculaInicial(UnidadesDelGrupo[0].Vehiculo)}"
                : $"{UnidadesDelGrupo.Count} unidades, {CapacidadTotal} asientos";

            return $"{TextoIntegrantes} · {unidades}{(EsPaso1 ? " (paso 2)" : string.Empty)}";
        }
    }

    private string TextoIntegrantes =>
        CantidadIntegrantes == 1 ? "1 integrante" : $"{CantidadIntegrantes} integrantes";

    /// <summary>La tarjeta de integrantes cede alto a cada unidad que se agrega (diseño: 386 px con una unidad).</summary>
    public double AltoDeIntegrantes => Math.Max(254, 386 - (44 * Math.Max(0, UnidadesDelGrupo.Count - 1)));

    public string TextoSaldoDelGrupo => FormatearSoles(Math.Max(0, Precio - MontoPagado));

    public string TextoCapacidadDelGrupo =>
        $"Capacidad total: {CapacidadTotal} asientos · {TextoIntegrantes}, con el responsable. " +
        "La primera unidad no se quita.";

    public string TextoOcupacion => UnidadesLlenas
        ? $"{CantidadIntegrantes} de {CapacidadTotal} asientos · lleno"
        : $"{CantidadIntegrantes} de {CapacidadTotal} asientos";

    public double ProporcionOcupada =>
        CapacidadTotal == 0 ? 0 : Math.Min(1, (double)CantidadIntegrantes / CapacidadTotal);

    /// <summary>
    /// «Guardar reserva»: la reserva del grupo ya existía como «Tipo de registro»; se ofrece con el
    /// mismo botón secundario que el diseño usa en IU-P03, en lugar de un selector que el diseño no tiene.
    /// </summary>
    [RelayCommand]
    private async Task GuardarReservaDelGrupoAsync()
    {
        var efectivo = MontoEfectivo;
        var yape = MontoYape;
        var plin = MontoPlin;
        TipoRegistroSeleccionado = TiposDeRegistro[1];

        try
        {
            await RegistrarGrupoCommand.ExecuteAsync(null);
        }
        finally
        {
            var seQuedoEnElPaso2 = PasoActual == 2;
            TipoRegistroSeleccionado = TiposDeRegistro[0];
            if (seQuedoEnElPaso2)
            {
                MontoEfectivo = efectivo;
                MontoYape = yape;
                MontoPlin = plin;
            }
        }
    }

    [RelayCommand]
    private void CerrarAvisoDeExito() => MensajeDeExito = string.Empty;

    [RelayCommand]
    private void IrAlPaso2()
    {
        // Reutiliza la validación completa y se queda con los errores que son del paso 1.
        Validar();
        ErrorNombreResponsable = string.IsNullOrWhiteSpace(NombreResponsable)
            ? "Escriba el nombre del responsable."
            : ValidarNombre(NombreResponsable);
        ErrorDocumentoResponsable = string.IsNullOrWhiteSpace(DocumentoResponsable)
            ? "Escriba el número de documento."
            : ValidarDocumento(TipoDocumentoResponsable, DocumentoResponsable);
        ErrorUnidades = string.Empty;
        ErrorPago = string.Empty;
        if (ErrorGrupo.StartsWith("[VAL-03]", StringComparison.Ordinal))
        {
            ErrorGrupo = string.Empty;
        }

        foreach (var integrante in Integrantes)
        {
            integrante.Error = string.Empty;
        }

        MensajeDeError = string.Empty;

        if (ErrorNombreResponsable.Length > 0 ||
            ErrorDocumentoResponsable.Length > 0 ||
            ErrorTelefono.Length > 0 ||
            ErrorGrupo.Length > 0 ||
            ErrorFecha.Length > 0 ||
            ErrorPrecio.Length > 0)
        {
            return;
        }

        PasoActual = 2;

        // Sin integrantes todavía: el diseño abre el formulario «Nuevo integrante».
        if (Integrantes.Count == 0 && !UnidadesLlenas)
        {
            AbrirNuevoIntegrante();
        }
    }

    private bool _reiniciandoMedio;

    /// <summary>Tras registrar, el siguiente grupo empieza como el diseño: una unidad, sin medio de pago ni recojo.</summary>
    private void ReiniciarCamposDelDiseno()
    {
        _reiniciandoMedio = true;
        MedioDelGrupo = null;
        _reiniciandoMedio = false;
        LugarDeRecojo = string.Empty;
        CerrarFormularioDeIntegrante();

        while (UnidadesDelGrupo.Count > 1)
        {
            UnidadesDelGrupo.RemoveAt(UnidadesDelGrupo.Count - 1);
        }

        if (UnidadesDelGrupo.Count == 1 && TipoVehiculoSeleccionado is not null)
        {
            var primera = ObtenerOpcionesDeVehiculo().FirstOrDefault(opcion => opcion.Tipo.Id == TipoVehiculoSeleccionado.Id);
            if (primera is not null)
            {
                UnidadesDelGrupo[0].OpcionSeleccionada = primera;
            }
        }
    }

    partial void OnMedioDelGrupoChanged(OpcionDeMedioDelGrupo? oldValue, OpcionDeMedioDelGrupo? newValue)
    {
        if (newValue is null && oldValue is not null && !_reiniciandoMedio)
        {
            MedioDelGrupo = oldValue;
            return;
        }

        if (newValue is not null)
        {
            // Lo escrito en un medio que ya no está elegido se borra; si el primer medio nuevo
            // está vacío, recibe ese monto (como antes, al pasar de Efectivo a Yape).
            var sueltos = new List<string>();
            foreach (var medio in new[] { MedioPago.Efectivo, MedioPago.Yape, MedioPago.Plin })
            {
                if (!newValue.Incluye(medio) && !string.IsNullOrWhiteSpace(LeerMontoDe(medio)))
                {
                    sueltos.Add(LeerMontoDe(medio));
                    EscribirMontoDe(medio, string.Empty);
                }
            }

            if (sueltos.Count > 0 && string.IsNullOrWhiteSpace(LeerMontoDe(newValue.PrimerMedio)))
            {
                EscribirMontoDe(newValue.PrimerMedio, sueltos[0]);
            }
        }

        OnPropertyChanged(nameof(SinMedioDelGrupo));
        OnPropertyChanged(nameof(HayMedioDelGrupo));
        OnPropertyChanged(nameof(MostrarCampoMonto));
        OnPropertyChanged(nameof(MostrarMontoUnico));
        OnPropertyChanged(nameof(MostrarDosMontos));
        OnPropertyChanged(nameof(MontoUnico));
        OnPropertyChanged(nameof(PrimerMonto));
        OnPropertyChanged(nameof(SegundoMonto));
        OnPropertyChanged(nameof(EtiquetaDelPrimerMonto));
        OnPropertyChanged(nameof(EtiquetaDelSegundoMonto));
    }

    partial void OnNombreResponsableChanged(string value)
    {
        ErrorNombreResponsable = string.Empty;
        NotificarResumenDelGrupo();
    }

    partial void OnDocumentoResponsableChanged(string value)
    {
        ErrorDocumentoResponsable = string.Empty;
        // El nombre a partir del DNI (punto 77), también para el responsable.
        _nombreDelResponsable ??= new ModelosBuscadorDeNombre(
            _cliente, () => NombreResponsable, nombre => NombreResponsable = nombre);
        _ = _nombreDelResponsable.BuscarAsync(TipoDocumentoResponsable?.Valor == TipoDocumento.DNI, value);
        NotificarResumenDelGrupo();
    }

    partial void OnNuevoDocumentoChanged(string value)
    {
        _nombreDelIntegrante ??= new ModelosBuscadorDeNombre(
            _cliente, () => NuevoNombre, nombre => NuevoNombre = nombre);
        _ = _nombreDelIntegrante.BuscarAsync(NuevoTipoDocumento?.Valor == TipoDocumento.DNI, value);
    }

    partial void OnTipoDocumentoResponsableChanged(OpcionDeTipoDocumento value) => NotificarResumenDelGrupo();

    partial void OnOrigenChanged(string value) => NotificarResumenDelGrupo();

    partial void OnDestinoChanged(string value) => NotificarResumenDelGrupo();

    partial void OnLugarDeRecojoChanged(string value) => NotificarResumenDelGrupo();

    partial void OnFechaSalidaChanged(DateTime value)
    {
        ErrorFecha = string.Empty;
        NotificarResumenDelGrupo();
    }

    partial void OnHoraSalidaChanged(TimeSpan value)
    {
        ErrorFecha = string.Empty;
        NotificarResumenDelGrupo();
    }

    partial void OnPrecioAcordadoChanged(string value)
    {
        ErrorPrecio = string.Empty;
        NotificarResumenDelGrupo();
    }

    partial void OnMontoEfectivoChanged(string value) => NotificarResumenDelGrupo();

    partial void OnMontoYapeChanged(string value) => NotificarResumenDelGrupo();

    partial void OnMontoPlinChanged(string value) => NotificarResumenDelGrupo();

    partial void OnPasoActualChanged(int value) => NotificarResumenDelGrupo();

    private void NotificarResumenDelGrupo()
    {
        OnPropertyChanged(nameof(DocumentoResponsableValido));
        OnPropertyChanged(nameof(ResponsableCompleto));
        OnPropertyChanged(nameof(TextoResumenResponsable));
        OnPropertyChanged(nameof(ViajeCompleto));
        OnPropertyChanged(nameof(TextoResumenViaje));
        OnPropertyChanged(nameof(IntegrantesCompletos));
        OnPropertyChanged(nameof(UnidadesCompletas));
        OnPropertyChanged(nameof(TextoResumenIntegrantes));
        OnPropertyChanged(nameof(CobroCompleto));
        OnPropertyChanged(nameof(TextoSaldoDelGrupo));
        OnPropertyChanged(nameof(TextoCapacidadDelGrupo));
        OnPropertyChanged(nameof(TextoOcupacion));
        OnPropertyChanged(nameof(ProporcionOcupada));
        OnPropertyChanged(nameof(CambioLaSalida));
        OnPropertyChanged(nameof(TextoSalidaAnterior));
        OnPropertyChanged(nameof(NotaDelPrecioAcordado));
        OnPropertyChanged(nameof(AltoDeIntegrantes));
        OnPropertyChanged(nameof(MostrarMontoUnico));
        OnPropertyChanged(nameof(MostrarDosMontos));
        OnPropertyChanged(nameof(MostrarCampoMonto));
        OnPropertyChanged(nameof(MontoUnico));
        OnPropertyChanged(nameof(PrimerMonto));
        OnPropertyChanged(nameof(SegundoMonto));
        AbrirNuevoIntegranteCommand.NotifyCanExecuteChanged();
    }

    private static string MinusculaInicial(string texto) =>
        string.IsNullOrEmpty(texto) ? texto : char.ToLowerInvariant(texto[0]) + texto[1..];
}

/// <summary>Medio de pago del registro, individual o de grupo: uno solo o dos (PR-3).</summary>
public sealed class OpcionDeMedioDelGrupo
{
    public static IReadOnlyList<OpcionDeMedioDelGrupo> Todos { get; } =
    [
        new("Efectivo", MedioPago.Efectivo),
        new("Yape", MedioPago.Yape),
        new("Plin", MedioPago.Plin),
        new("Efectivo y Yape", MedioPago.Efectivo, MedioPago.Yape),
        new("Efectivo y Plin", MedioPago.Efectivo, MedioPago.Plin),
        new("Yape y Plin", MedioPago.Yape, MedioPago.Plin)
    ];

    public static string EtiquetaDe(MedioPago medio) => medio switch
    {
        MedioPago.Yape => "Paga ahora por Yape",
        MedioPago.Plin => "Paga ahora por Plin",
        _ => "Paga ahora en efectivo"
    };

    public OpcionDeMedioDelGrupo(string nombre, MedioPago primerMedio, MedioPago? segundoMedio = null)
    {
        Nombre = nombre;
        PrimerMedio = primerMedio;
        SegundoMedio = segundoMedio;
    }

    public string Nombre { get; }

    public MedioPago PrimerMedio { get; }

    public MedioPago? SegundoMedio { get; }

    public bool ConEfectivo => Incluye(MedioPago.Efectivo);

    public bool ConYape => Incluye(MedioPago.Yape);

    public bool ConPlin => Incluye(MedioPago.Plin);

    public bool Incluye(MedioPago medio) => PrimerMedio == medio || SegundoMedio == medio;

    public override string ToString() => Nombre;
}
