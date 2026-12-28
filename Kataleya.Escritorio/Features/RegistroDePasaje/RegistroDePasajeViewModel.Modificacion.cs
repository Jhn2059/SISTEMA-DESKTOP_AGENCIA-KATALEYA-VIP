using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using Kataleya.Contratos;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.ValueObjects;
using Kataleya.Escritorio.Components.Common;

namespace Kataleya.Escritorio.Features.RegistroDePasaje;

/// <summary>
/// Modificar un pasaje individual (RF-03, CDU-03): los mismos dos pasos del registro con los datos
/// guardados. El origen, el destino y el precio no cambian; con menos de 3 horas para la salida,
/// el cambio de fecha u horario admite un cobro adicional opcional.
/// </summary>
public partial class RegistroDePasajeViewModel
{
    private DatosDePasaje? _pasajeAModificar;
    private Action<string>? _alGuardarModificacion;
    private DateTime? _salidaMostrada;
    private int? _numeroDeUnidadAnterior;

    public bool EsModificacion => _pasajeAModificar is not null;

    public bool NoEsModificacion => !EsModificacion;

    public string TituloDePantalla => _pasajeAModificar is { } pasaje
        ? $"Modificar pasaje {CodigoDe(pasaje)}"
        : "Registro de pasaje";

    public string EstadoClave => _pasajeAModificar?.Estado ?? string.Empty;

    public string EstadoTexto { get; private set; } = string.Empty;

    public string NotaDelViaje => EsModificacion
        ? "Hasta 7 días de anticipación. El origen y el destino no se modifican."
        : "Hasta 7 días de anticipación. Origen y destino no pueden ser el mismo lugar.";

    public bool MostrarBotonesDeRegistro => EsPaso2 && !EsModificacion;

    // ---- Lo que cambia ----

    private DateTime? SalidaElegida => HoraSeleccionada is null ? null : ObtenerFechaHoraSalida();

    private bool CambiaLaSalida =>
        _pasajeAModificar is { } pasaje && SalidaElegida is { } elegida && elegida != pasaje.FechaHoraSalida;

    public bool CambiaLaFecha => _pasajeAModificar is { } pasaje && FechaSalida.Date != pasaje.FechaHoraSalida.Date;

    public bool CambiaElHorario =>
        _pasajeAModificar is { } pasaje &&
        HoraSeleccionada is { } hora &&
        hora.Hora != TimeOnly.FromDateTime(pasaje.FechaHoraSalida);

    public string TextoFechaAnterior => $"Antes: {_pasajeAModificar?.FechaHoraSalida:dd/MM/yyyy}";

    public string TextoHorarioAnterior => $"Antes: {_pasajeAModificar?.FechaHoraSalida:HH:mm}";

    private bool CambiaElAsiento =>
        _pasajeAModificar is { } pasaje &&
        AsientoSeleccionado is int numero &&
        (numero != pasaje.NumeroAsiento || UnidadSeleccionada?.Id != pasaje.UnidadDeSalidaId);

    private string TextoResumenDelAsientoAModificar(DatosDePasaje pasaje)
    {
        var unidad = _numeroDeUnidadAnterior ?? 1;
        if (AsientoSeleccionado is not int numero || UnidadSeleccionada is null)
        {
            return $"Se elige en el paso 2 (antes: Unidad {unidad} · N.º {pasaje.NumeroAsiento})";
        }

        var elegido = $"N.º {numero} · Unidad {UnidadSeleccionada.Datos.Numero}";
        return CambiaElAsiento
            ? $"{elegido} (antes: N.º {pasaje.NumeroAsiento} · Unidad {unidad})"
            : elegido;
    }

    // ---- El importe ----

    public bool FaltanMenosDeTresHoras =>
        _pasajeAModificar is { } pasaje && pasaje.FechaHoraSalida - DateTime.Now < TimeSpan.FromHours(3);

    public bool NoFaltanMenosDeTresHoras => EsModificacion && !FaltanMenosDeTresHoras;

    /// <summary>El cobro adicional solo corresponde al cambiar la fecha o el horario a menos de 3 horas.</summary>
    public bool PideCobroAdicional => FaltanMenosDeTresHoras && CambiaLaSalida;

    private decimal CobroAdicional => PideCobroAdicional ? LeerMonto(PrimerMonto) : 0m;

    public string TextoPrecioModificado => _pasajeAModificar is not { } pasaje
        ? string.Empty
        : CobroAdicional > 0
            ? $"{FormatearSoles(pasaje.Importe + CobroAdicional)} ({Corto(pasaje.Importe)} + {Corto(CobroAdicional)})"
            : FormatearSoles(pasaje.Importe);

    public string TextoPagadoModificado => FormatearSoles((_pasajeAModificar?.Pagado ?? 0m) + CobroAdicional);

    public string TextoSaldoModificado => FormatearSoles(_pasajeAModificar?.Saldo ?? 0m);

    public bool TieneSaldoPorCobrar => _pasajeAModificar is { Saldo: > 0 };

    public string NotaDelImporte
    {
        get
        {
            if (_pasajeAModificar is not { } pasaje)
            {
                return string.Empty;
            }

            var falta = pasaje.FechaHoraSalida - DateTime.Now;
            var plazo = falta.TotalHours < 48 ? $"{(int)falta.TotalHours} horas" : $"{(int)falta.TotalDays} días";
            return $"Faltan {plazo} para la salida: cambiar la fecha o el horario no tiene costo y el precio no cambia." +
                (pasaje.Saldo > 0 ? " El saldo se cobra desde el detalle («Cobrar saldo»)." : string.Empty);
        }
    }

    // ---- Abrir con los datos guardados ----

    /// <summary>El detalle del pasaje la abre así; los datos se ponen al aparecer, con los catálogos.</summary>
    public void PrepararModificacion(DatosDePasaje pasaje, string estadoTexto, Action<string>? alGuardar)
    {
        ArgumentNullException.ThrowIfNull(pasaje);
        _pasajeAModificar = pasaje;
        _alGuardarModificacion = alGuardar;
        EstadoTexto = estadoTexto;
        OnPropertyChanged(string.Empty);
    }

    // Va antes de dar por cargados los catálogos: así poner la fecha no vuelve a consultar la salida.
    private void PonerDatosDelPasajeAModificar()
    {
        if (_pasajeAModificar is not { } pasaje)
        {
            return;
        }

        _viajePropuesto = true;
        if (DatosDelViaje.TryDeterminarSentido(pasaje.Origen, pasaje.Destino, out var sentido))
        {
            SentidoSeleccionado = Sentidos.First(opcion => opcion.Valor == sentido);
        }

        OrigenSeleccionado = BuscarDestino(pasaje.Origen) ?? OrigenSeleccionado;
        DestinoSeleccionado = BuscarDestino(pasaje.Destino) ?? DestinoSeleccionado;
        FechaSalida = pasaje.FechaHoraSalida.Date;
        HoraSeleccionada = PonerHorarioDelPasaje();

        // El nombre va primero: con el campo lleno no se busca por el DNI.
        NombrePasajero = pasaje.NombrePasajero;
        TipoDocumentoSeleccionado = TiposDeDocumento.FirstOrDefault(tipo => tipo.Valor == pasaje.TipoDocumento)
            ?? TiposDeDocumento[0];
        NumeroDocumento = pasaje.NumeroDocumento;
        Celular = pasaje.Celular ?? string.Empty;
        EsMenor = pasaje.EsMenor;
        NombrePadreMadre = pasaje.NombrePadreMadre ?? string.Empty;
        MotivoMenor = pasaje.MotivoMenor ?? string.Empty;
    }

    // El horario del pasaje se conserva en su fecha aunque ya no esté en Configuración.
    private OpcionDeHora? PonerHorarioDelPasaje()
    {
        if (_pasajeAModificar is not { } pasaje || FechaSalida.Date != pasaje.FechaHoraSalida.Date)
        {
            return null;
        }

        var hora = TimeOnly.FromDateTime(pasaje.FechaHoraSalida);
        if (Horas.FirstOrDefault(opcion => opcion.Hora == hora) is { } existente)
        {
            return existente;
        }

        var propia = new OpcionDeHora(hora);
        Horas.Insert(Horas.Count(opcion => opcion.Hora < hora), propia);
        return propia;
    }

    // Al mostrar otra salida se vuelve a elegir el asiento; en la del pasaje, el suyo cuenta como libre.
    private bool PrepararAsientosDeLaModificacion(DateTime fechaHora, List<DatosDeUnidad> unidades)
    {
        if (_pasajeAModificar is not { } pasaje)
        {
            return false;
        }

        if (unidades.FirstOrDefault(unidad => unidad.Id > 0 && unidad.Id == pasaje.UnidadDeSalidaId) is { } propia)
        {
            _numeroDeUnidadAnterior = propia.Numero;
            foreach (var asiento in propia.Asientos.Where(asiento => asiento.Numero == pasaje.NumeroAsiento))
            {
                asiento.Ocupado = false;
            }
        }

        if (_salidaMostrada == fechaHora)
        {
            return false;
        }

        _salidaMostrada = fechaHora;
        if (fechaHora != pasaje.FechaHoraSalida)
        {
            return false;
        }

        _unidadPorElegir = pasaje.UnidadDeSalidaId;
        return true;
    }

    private void ElegirElAsientoDelPasaje()
    {
        var celda = FilasDeAsientos
            .SelectMany(fila => fila.Celdas)
            .FirstOrDefault(celda => celda.EsAsiento && celda.Numero == _pasajeAModificar?.NumeroAsiento);
        if (celda is not null && UnidadSeleccionada?.Id == _pasajeAModificar?.UnidadDeSalidaId)
        {
            SeleccionarAsiento(celda);
        }
    }

    private void NotificarModificacion()
    {
        if (!EsModificacion)
        {
            return;
        }

        OnPropertyChanged(nameof(CambiaLaFecha));
        OnPropertyChanged(nameof(CambiaElHorario));
        OnPropertyChanged(nameof(PideCobroAdicional));
        OnPropertyChanged(nameof(TextoResumenAsiento));
        OnPropertyChanged(nameof(TextoPrecioModificado));
        OnPropertyChanged(nameof(TextoPagadoModificado));
    }

    // ---- Guardar o descartar ----

    // «Fecha: 26/09/2026 → 27/09/2026», una línea por dato que cambia.
    private List<string> DescribirCambios(DatosDePasaje pasaje)
    {
        var cambios = new List<string>();
        void Anotar(string dato, string? antes, string? ahora)
        {
            antes = string.IsNullOrWhiteSpace(antes) ? "sin dato" : antes.Trim();
            ahora = string.IsNullOrWhiteSpace(ahora) ? "sin dato" : ahora.Trim();
            if (antes != ahora)
            {
                cambios.Add($"{dato}: {antes} → {ahora}");
            }
        }

        string Documento(OpcionDeTipoDocumento? tipo, string numero) => $"{tipo?.Nombre} {numero.Trim()}";

        Anotar("Fecha", $"{pasaje.FechaHoraSalida:dd/MM/yyyy}", $"{FechaSalida:dd/MM/yyyy}");
        Anotar("Horario", $"{pasaje.FechaHoraSalida:HH:mm}", HoraSeleccionada?.Texto);
        if (CambiaElAsiento)
        {
            cambios.Add(
                $"Asiento: Unidad {_numeroDeUnidadAnterior ?? 1} · N.º {pasaje.NumeroAsiento} → " +
                $"Unidad {UnidadSeleccionada!.Datos.Numero} · N.º {AsientoSeleccionado}");
        }

        Anotar("Pasajero", pasaje.NombrePasajero, NombrePasajero);
        Anotar(
            "Documento",
            Documento(TiposDeDocumento.FirstOrDefault(tipo => tipo.Valor == pasaje.TipoDocumento), pasaje.NumeroDocumento),
            Documento(TipoDocumentoSeleccionado, NumeroDocumento));
        Anotar("Teléfono", pasaje.Celular, Celular);
        Anotar("Menor sin sus padres", pasaje.EsMenor ? "Sí" : "No", EsMenor ? "Sí" : "No");
        if (EsMenor && pasaje.EsMenor)
        {
            Anotar("Padre o madre", pasaje.NombrePadreMadre, NombrePadreMadre);
            Anotar("Motivo del viaje", pasaje.MotivoMenor, MotivoMenor);
        }

        return cambios;
    }

    private async Task DescartarModificacionAsync(DatosDePasaje pasaje)
    {
        var sinCambios = !_catalogosCargados || DescribirCambios(pasaje).Count == 0;
        if (sinCambios || await Dialogo.ConfirmarAsync(
                "¿Descartar los cambios?",
                $"Los cambios del pasaje {CodigoDe(pasaje)} no se guardarán.",
                "Sí, descartar"))
        {
            await _navegacion.VolverAsync();
        }
    }

    [RelayCommand]
    private async Task GuardarModificacionAsync()
    {
        if (_pasajeAModificar is not { } pasaje || EstaCargando)
        {
            return;
        }

        MensajeDeError = string.Empty;
        MensajeDeExito = string.Empty;
        ErrorPago = string.Empty;

        if (UnidadSeleccionada is null || AsientoSeleccionado is null)
        {
            ErrorAsiento = "Elija un asiento.";
            MensajeDeError = ErrorAsiento;
            return;
        }

        if (PideCobroAdicional && !EsMontoValido(PrimerMonto))
        {
            ErrorPago = "Escriba un cobro adicional válido, con hasta dos decimales, o déjelo vacío.";
            return;
        }

        var cambios = DescribirCambios(pasaje);
        if (cambios.Count == 0)
        {
            MensajeDeError = "No hay cambios por guardar.";
            return;
        }

        var notas = new List<string>();
        if (CambiaElAsiento)
        {
            notas.Add($"El asiento N.º {pasaje.NumeroAsiento} de la salida del {pasaje.FechaHoraSalida:dd/MM/yyyy HH:mm} queda libre.");
        }

        notas.Add(CobroAdicional > 0
            ? $"Cobro adicional: {FormatearSoles(CobroAdicional)} en {MedioDePagoSeleccionado.Nombre}."
            : "El importe no cambia.");

        if (await Dialogo.ConfirmarAccionAsync(
                $"¿Guardar los cambios del pasaje {CodigoDe(pasaje)}?",
                string.Join(Environment.NewLine, cambios) +
                    Environment.NewLine + Environment.NewLine +
                    string.Join(Environment.NewLine, notas),
                "Sí, guardar",
                "No, volver",
                "IconoEditar"))
        {
            await EnviarModificacionAsync(pasaje);
        }
    }

    private async Task EnviarModificacionAsync(DatosDePasaje pasaje)
    {
        if (EstaCargando || UnidadSeleccionada is null || AsientoSeleccionado is not int asiento)
        {
            return;
        }

        EstaCargando = true;
        try
        {
            var cambiaElAsiento = CambiaElAsiento;
            var unidad = UnidadSeleccionada.Id;

            // La salida no tiene unidades todavía: se abre la propuesta (Unidad 1) antes del cambio.
            if (unidad <= 0)
            {
                var abierta = await _cliente.AbrirUnidadAsync(
                    SentidoSeleccionado.Valor,
                    ObtenerFechaHoraSalida(),
                    UnidadSeleccionada.TipoVehiculoId);
                if (!abierta.Exito || abierta.Datos is null)
                {
                    await ManejarErrorAsync(abierta, "No se pudo abrir la unidad de esa salida.");
                    return;
                }

                unidad = abierta.Datos.Id;
            }

            var resultado = await _cliente.ModificarPasajeAsync(
                pasaje.Id,
                new CambiosDelPasaje(
                    IdUnidadDeSalida: cambiaElAsiento ? unidad : null,
                    NumeroAsiento: cambiaElAsiento ? asiento : null,
                    NombrePasajero: NombrePasajero.Trim(),
                    TipoDocumento: TipoDocumentoSeleccionado.Valor,
                    NumeroDocumento: NumeroDocumento.Trim(),
                    Telefono: Celular.Trim(),
                    EsMenorSinPadres: EsMenor,
                    NombrePadre: EsMenor ? NombrePadreMadre.Trim() : null,
                    MotivoViajeMenor: EsMenor ? MotivoMenor.Trim() : null,
                    PagosAdicionales: CobroAdicional > 0
                        ? [new PagoSolicitado(MedioDePagoSeleccionado.Valor, CobroAdicional)]
                        : null));

            if (!resultado.Exito || resultado.Datos is null)
            {
                await ManejarErrorDeRegistroAsync(resultado);
                return;
            }

            _alGuardarModificacion?.Invoke(!resultado.Datos.RequiereReimpresion
                ? "Cambios del pasaje guardados."
                : resultado.Datos.Boleto?.FechaHoraImpresion is not null
                    ? "Cambios del pasaje guardados. Los datos del boleto cambiaron: pulse «Reimprimir» para entregar el boleto actualizado."
                    : "Cambios del pasaje guardados. El boleto todavía no se imprimió: pulse «Imprimir boleto» para entregarlo con los datos nuevos.");
            await _navegacion.VolverAsync();
        }
        finally
        {
            EstaCargando = false;
        }
    }

    private static string CodigoDe(DatosDePasaje pasaje) => $"P-{pasaje.Id:D4}";

    private static string Corto(decimal monto) => monto.ToString("0.##", CultureInfo.InvariantCulture);
}
