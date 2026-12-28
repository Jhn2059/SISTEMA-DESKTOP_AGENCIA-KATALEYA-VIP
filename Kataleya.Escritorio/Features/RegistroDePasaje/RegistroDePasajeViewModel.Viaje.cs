using CommunityToolkit.Mvvm.ComponentModel;
using Kataleya.Contratos;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.ValueObjects;

namespace Kataleya.Escritorio.Features.RegistroDePasaje;

/// <summary>
/// «Viaje y pasajero» (puntos 76, 81 a 83): el viaje propuesto con la sede, la fecha y el primer
/// horario sin salir; los asientos libres de cada horario; y el cobro con uno o dos medios.
/// </summary>
public partial class RegistroDePasajeViewModel
{
    private const string SinPrecio = "Escriba un precio mayor que cero.";

    private int _consultaDeHorarios;
    private bool _viajePropuesto;
    private bool _ordenandoElViaje;
    private ModelosBuscadorDeNombre? _buscadorDeNombre;

    /// <summary>
    /// El registro diferido es de una venta ya hecha con el talonario: admite horarios que ya
    /// pasaron, así que no usa los horarios del día.
    /// </summary>
    public bool EsDiferido { get; set; }

    public DateTime FechaMinima => DateTime.Today;

    public DateTime FechaMaxima => DateTime.Today.AddDays(7);

    // ---- El viaje ----

    /// <summary>El origen es la sede del usuario (RP-3).</summary>
    private void ProponerOrigen()
    {
        if (_viajePropuesto)
        {
            return;
        }

        if (string.Equals(Sede, "Ica", StringComparison.OrdinalIgnoreCase))
        {
            SentidoSeleccionado = Sentidos[1];
        }
    }

    /// <summary>
    /// Lee los horarios de la fecha. Al abrir la pantalla, si hoy ya salieron todos, propone
    /// mañana con su primer horario (CDU-01 A6).
    /// </summary>
    private async Task CargarHorariosDelDiaAsync()
    {
        if (EsDiferido || SentidoSeleccionado is null)
        {
            return;
        }

        var consulta = ++_consultaDeHorarios;
        var resultado = await _cliente.ObtenerHorariosDelDiaAsync(
            SentidoSeleccionado.Valor,
            DateOnly.FromDateTime(FechaSalida));

        if (consulta != _consultaDeHorarios)
        {
            return;
        }

        if (!resultado.Exito || resultado.Datos is null)
        {
            // Quedan los horarios de Configuración; la Web API vuelve a revisar al guardar.
            return;
        }

        if (!_viajePropuesto)
        {
            _viajePropuesto = true;
            if (FechaSalida.Date == DateTime.Today &&
                resultado.Datos.Count > 0 &&
                resultado.Datos.All(horario => horario.YaSalio))
            {
                FechaSalida = DateTime.Today.AddDays(1);
                await CargarHorariosDelDiaAsync();
                return;
            }
        }

        PonerHorarios(resultado.Datos);
    }

    private void PonerHorarios(IReadOnlyList<HorarioDelDia> horarios)
    {
        var anterior = HoraSeleccionada?.Hora;
        Horas.Clear();
        foreach (var horario in horarios.OrderBy(horario => horario.Hora))
        {
            Horas.Add(new OpcionDeHora(horario.Hora, horario.AsientosLibres, horario.YaSalio));
        }

        PonerHorarioDelPasaje();
        HoraSeleccionada =
            Horas.FirstOrDefault(opcion => opcion.Hora == anterior && opcion.SePuedeElegir) ??
            Horas.FirstOrDefault(opcion => opcion.SePuedeElegir);
    }

    /// <summary>La pantalla lo llama al elegir el origen o el destino de la lista de destinos.</summary>
    public async Task CambiarOrigenODestinoAsync(bool cambioElOrigen)
    {
        if (_ordenandoElViaje || !_catalogosCargados ||
            OrigenSeleccionado is null || DestinoSeleccionado is null)
        {
            return;
        }

        var antes = SentidoSeleccionado;
        _ordenandoElViaje = true;
        try
        {
            // El mismo lugar en los dos campos: el otro pasa al extremo contrario de la ruta.
            if (OrigenSeleccionado.Id == DestinoSeleccionado.Id)
            {
                var extremo = BuscarDestino(EsLugar(OrigenSeleccionado, "Huancayo") ? "Ica" : "Huancayo");
                if (cambioElOrigen)
                {
                    DestinoSeleccionado = extremo ?? DestinoSeleccionado;
                }
                else
                {
                    OrigenSeleccionado = extremo ?? OrigenSeleccionado;
                }
            }

            // La misma regla con que la Web API revisa el viaje; el orden de la lista no sirve,
            // porque las paradas de la costa van después de Ica.
            if (DatosDelViaje.TryDeterminarSentido(OrigenSeleccionado.Nombre, DestinoSeleccionado.Nombre, out var sentido))
            {
                SentidoSeleccionado = Sentidos.First(opcion => opcion.Valor == sentido);
            }
        }
        finally
        {
            _ordenandoElViaje = false;
        }

        if (!ReferenceEquals(antes, SentidoSeleccionado))
        {
            await CargarHorariosDelDiaAsync();
            await CargarSalidaAsync();
        }
    }

    private static bool EsLugar(DatosDeDestino lugar, string nombre) =>
        string.Equals(lugar.Nombre, nombre, StringComparison.OrdinalIgnoreCase);

    // Número de la última unidad de la salida, aunque ya no venda: la nueva lleva el siguiente.
    private int _ultimaUnidad;

    /// <summary>La unidad autorizada o que ya salió no vende: no se ofrece (RP-6).</summary>
    private bool SigueVendiendo(DatosDeUnidad unidad) =>
        EsDiferido ||
        (unidad.Id > 0 && unidad.Id == _pasajeAModificar?.UnidadDeSalidaId) ||
        EstadosDeUnidadDeSalida.Interpretar(unidad.Estado) is EstadoUnidadDeSalida.Abierta or EstadoUnidadDeSalida.ConConductor;

    // ---- El nombre a partir del DNI ----

    private void BuscarNombre()
    {
        _buscadorDeNombre ??= new ModelosBuscadorDeNombre(
            _cliente,
            () => NombrePasajero,
            nombre => NombrePasajero = nombre);
        _ = _buscadorDeNombre.BuscarAsync(
            TipoDocumentoSeleccionado?.Valor == TipoDocumento.DNI,
            NumeroDocumento);
    }

    // ---- El cobro ----

    /// <summary>Los seis medios de PR-3; vacío («Seleccione») mientras no se paga nada.</summary>
    public IReadOnlyList<OpcionDeMedioDelGrupo> MediosDelCobro { get; } = OpcionDeMedioDelGrupo.Todos;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SinMedioDelCobro))]
    [NotifyPropertyChangedFor(nameof(CobroConDosMedios))]
    [NotifyPropertyChangedFor(nameof(CobroConUnMedio))]
    [NotifyPropertyChangedFor(nameof(EtiquetaDelPrimerMonto))]
    [NotifyPropertyChangedFor(nameof(EtiquetaDelSegundoMonto))]
    private OpcionDeMedioDelGrupo? medioDelCobro;

    private bool _reiniciandoMedio;

    [ObservableProperty]
    private string errorPrecio = string.Empty;

    public bool SinMedioDelCobro => MedioDelCobro is null;

    public bool CobroConDosMedios => MedioDelCobro?.SegundoMedio is not null;

    public bool CobroConUnMedio => !CobroConDosMedios;

    public string EtiquetaDelPrimerMonto => OpcionDeMedioDelGrupo.EtiquetaDe(MedioDelCobro?.PrimerMedio ?? MedioPago.Efectivo);

    public string EtiquetaDelSegundoMonto => OpcionDeMedioDelGrupo.EtiquetaDe(MedioDelCobro?.SegundoMedio ?? MedioPago.Yape);

    public bool HaySaldo => Importe > 0 && Importe > MontoPagado;

    partial void OnMedioDelCobroChanged(OpcionDeMedioDelGrupo? oldValue, OpcionDeMedioDelGrupo? newValue)
    {
        // El selector de Windows suelta la selección al armarse: se conserva la anterior.
        if (newValue is null && oldValue is not null && !_reiniciandoMedio)
        {
            MedioDelCobro = oldValue;
            return;
        }

        if (newValue?.SegundoMedio is null)
        {
            SegundoMonto = string.Empty;
        }

        ErrorPago = string.Empty;
        NotificarCobro();
    }

    private void ReiniciarElCobro()
    {
        PrimerMonto = string.Empty;
        SegundoMonto = string.Empty;
        _reiniciandoMedio = true;
        MedioDelCobro = null;
        _reiniciandoMedio = false;
        ErrorPrecio = string.Empty;
    }

    /// <summary>Un pago por medio; nulo si falta algo, con el motivo debajo del campo.</summary>
    private List<PagoSolicitado>? ConstruirPagos()
    {
        if (!EsMontoValido(PrimerMonto) || !EsMontoValido(SegundoMonto))
        {
            ErrorPago = "Escriba montos válidos con hasta dos decimales.";
            return null;
        }

        var primero = LeerMonto(PrimerMonto);
        var segundo = LeerMonto(SegundoMonto);

        if (MedioDelCobro is null)
        {
            if (primero > 0)
            {
                ErrorPago = "Elija el medio de pago.";
                return null;
            }

            return [];
        }

        if (MedioDelCobro.SegundoMedio is MedioPago segundoMedio)
        {
            // Con dos medios, los dos montos son obligatorios (CDU-01 A5).
            if (primero <= 0 || segundo <= 0)
            {
                ErrorPago = "Escriba un monto mayor que cero en cada medio de pago.";
                return null;
            }

            return
            [
                new PagoSolicitado(MedioDelCobro.PrimerMedio, primero),
                new PagoSolicitado(segundoMedio, segundo)
            ];
        }

        return primero > 0 ? [new PagoSolicitado(MedioDelCobro.PrimerMedio, primero)] : [];
    }
}
