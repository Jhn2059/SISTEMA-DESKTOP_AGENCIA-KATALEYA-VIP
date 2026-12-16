using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Kataleya.Contratos;
using Kataleya.Contratos.Configuracion;
using Kataleya.Dominio.ValueObjects;
using Kataleya.Dominio.DataObjects;
using Kataleya.Escritorio.Features.RegistroDePasaje;

namespace Kataleya.Escritorio.Features.DetalleDePasaje;

/// <summary>
/// IU-P05 cambiar asiento: diálogo con la unidad de la salida, el dibujo del vehículo y la
/// leyenda (libre, ocupado, elegido y actual). Solo cambia el asiento de la misma salida;
/// la fecha o el horario se cambian con «Modificar».
/// </summary>
public partial class DetalleDePasajeViewModel
{
    private List<DatosDeTipoDeVehiculo> _tiposParaCambio = [];

    [ObservableProperty]
    private bool mostrarCambioDeAsiento;

    [ObservableProperty]
    private bool cargandoCambioDeAsiento;

    [ObservableProperty]
    private string errorDelCambioDeAsiento = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoAsientoNuevo))]
    [NotifyPropertyChangedFor(nameof(PuedeConfirmarCambioDeAsiento))]
    private int? asientoNuevo;

    [ObservableProperty]
    private UnidadParaCambioDeAsiento? unidadParaCambio;

    public ObservableCollection<UnidadParaCambioDeAsiento> UnidadesParaCambio { get; } = [];

    public ObservableCollection<FilaDeAsientos> FilasParaCambio { get; } = [];

    public bool MapaDeAutoParaCambio => FilasParaCambio.Count == 2;

    public bool MapaGenericoParaCambio => FilasParaCambio.Count > 0 && !MapaDeAutoParaCambio;

    public string SubtituloDelCambioDeAsiento =>
        Pasaje is null
            ? string.Empty
            : $"Pasaje {CodigoDelPasaje} · {Pasaje.NombrePasajero} · " +
              $"{Pasaje.FechaHoraSalida.ToString("dd/MM/yyyy HH:mm", Cultura)} · {Pasaje.Origen} → {Pasaje.Destino}";

    public string TextoAsientoActual =>
        Pasaje?.NumeroAsiento is int actual ? $"Asiento actual: N.º {actual}" : "Asiento actual: —";

    public string TextoAsientoNuevo =>
        AsientoNuevo is int nuevo ? $"Asiento nuevo: N.º {nuevo}" : "Asiento nuevo: elija uno libre";

    public bool PuedeConfirmarCambioDeAsiento => AsientoNuevo is not null && !CargandoCambioDeAsiento;

    partial void OnUnidadParaCambioChanged(UnidadParaCambioDeAsiento? value) => DibujarUnidadParaCambio();

    partial void OnCargandoCambioDeAsientoChanged(bool value) => OnPropertyChanged(nameof(PuedeConfirmarCambioDeAsiento));

    public async Task AbrirCambioDeAsientoAsync()
    {
        if (Pasaje is null)
        {
            return;
        }

        MensajeDeExito = string.Empty;
        ErrorDelCambioDeAsiento = string.Empty;
        AsientoNuevo = null;
        UnidadesParaCambio.Clear();
        FilasParaCambio.Clear();
        UnidadParaCambio = null;
        OnPropertyChanged(nameof(SubtituloDelCambioDeAsiento));
        OnPropertyChanged(nameof(TextoAsientoActual));
        MostrarCambioDeAsiento = true;

        if (!DatosDelViaje.TryDeterminarSentido(Pasaje.Origen, Pasaje.Destino, out var sentido))
        {
            ErrorDelCambioDeAsiento = "No se pudo saber el sentido del viaje de este pasaje.";
            return;
        }

        CargandoCambioDeAsiento = true;

        try
        {
            if (_tiposParaCambio.Count == 0)
            {
                var tipos = await _cliente.ObtenerTiposDeVehiculoAsync();
                if (tipos.Exito && tipos.Datos is not null)
                {
                    _tiposParaCambio = tipos.Datos;
                }
            }

            var unidades = await _cliente.ObtenerAsientosAsync(sentido, Pasaje.FechaHoraSalida);
            if (unidades.SesionExpirada)
            {
                MostrarCambioDeAsiento = false;
                await CerrarSesionAsync();
                return;
            }

            if (!unidades.Exito || unidades.Datos is null)
            {
                ErrorDelCambioDeAsiento = DescribirError(unidades, "No se pudieron consultar los asientos de esta salida.");
                return;
            }

            foreach (var unidad in unidades.Datos.Where(unidad => unidad.Id != 0).OrderBy(unidad => unidad.Numero))
            {
                UnidadesParaCambio.Add(new UnidadParaCambioDeAsiento(
                    unidad,
                    $"Unidad {unidad.Numero} · {unidad.TipoVehiculoNombre}"));
            }

            UnidadParaCambio =
                UnidadesParaCambio.FirstOrDefault(unidad => unidad.Datos.Id == Pasaje.UnidadDeSalidaId)
                ?? UnidadesParaCambio.FirstOrDefault();

            if (UnidadParaCambio is null)
            {
                ErrorDelCambioDeAsiento = "Esta salida no tiene unidades abiertas.";
            }
        }
        finally
        {
            CargandoCambioDeAsiento = false;
        }
    }

    public void CerrarCambioDeAsiento()
    {
        MostrarCambioDeAsiento = false;
        FilasParaCambio.Clear();
        AsientoNuevo = null;
    }

    public void ElegirAsientoParaCambio(CeldaDeAsiento celda)
    {
        if (!celda.EsAsiento || celda.EstaOcupado || celda.EsElActual)
        {
            return;
        }

        foreach (var fila in FilasParaCambio)
        {
            foreach (var candidata in fila.Celdas)
            {
                candidata.EstaSeleccionado = ReferenceEquals(candidata, celda);
            }
        }

        AsientoNuevo = celda.Numero;
        ErrorDelCambioDeAsiento = string.Empty;
    }

    /// <summary>«¿Cambiar el asiento de N.º 1 a N.º 3?» con los datos del pasaje y el asiento que queda libre.</summary>
    public (string Titulo, string Mensaje)? TextosDeConfirmacionDelAsiento()
    {
        if (Pasaje is null || AsientoNuevo is not int nuevo || UnidadParaCambio is null)
        {
            return null;
        }

        var actual = Pasaje.NumeroAsiento is int numero ? $"N.º {numero}" : "su asiento";
        return (
            $"¿Cambiar el asiento de {actual} a N.º {nuevo}?",
            $"Pasaje {CodigoDelPasaje} · {Pasaje.NombrePasajero} · Unidad {UnidadParaCambio.Datos.Numero} · " +
            $"{Pasaje.FechaHoraSalida.ToString("dd/MM/yyyy HH:mm", Cultura)}." +
            (Pasaje.NumeroAsiento is int libre ? $" El asiento N.º {libre} queda libre." : string.Empty));
    }

    /// <summary>Guarda el asiento elegido. Devuelve vacío si se cambió; si no, el mensaje del error.</summary>
    public async Task<string> ConfirmarCambioDeAsientoAsync()
    {
        if (Pasaje is null || AsientoNuevo is not int nuevo || UnidadParaCambio is null)
        {
            return "Elija un asiento libre.";
        }

        var anterior = Pasaje.NumeroAsiento;
        var unidad = UnidadParaCambio.Datos;
        CargandoCambioDeAsiento = true;

        try
        {
            var resultado = await _cliente.ModificarPasajeAsync(
                Pasaje.Id,
                new SolicitudDeModificacionDePasaje(
                    UnidadDeSalidaId: unidad.Id,
                    NumeroAsiento: nuevo));

            if (resultado.SesionExpirada)
            {
                MostrarCambioDeAsiento = false;
                await CerrarSesionAsync();
                return "La sesión expiró. Vuelva a iniciar sesión.";
            }

            if (!resultado.Exito || resultado.Datos is null)
            {
                var error = resultado.AsientoOcupado is { } ocupado
                    ? $"El asiento N.º {ocupado.NumeroAsiento} ya está ocupado (pasaje {ocupado.CodigoPasaje}). Elija otro."
                    : DescribirError(resultado, "No se pudo cambiar el asiento.");
                ErrorDelCambioDeAsiento = error;
                return error;
            }

            var impreso = Pasaje.Boleto?.FechaHoraImpresion is not null;
            Pasaje = resultado.Datos;
            GrupoId = resultado.Datos.GrupoId;
            ActualizarPagos(resultado.Datos);
            CerrarCambioDeAsiento();

            var desde = anterior is int numero ? $"N.º {numero}" : "sin asiento";
            MensajeDeExito = $"Asiento cambiado: {desde} → N.º {nuevo} (Unidad {unidad.Numero})." +
                (impreso ? " Reimprima el boleto: el asiento cambió." : string.Empty);
            return string.Empty;
        }
        finally
        {
            CargandoCambioDeAsiento = false;
        }
    }

    private void DibujarUnidadParaCambio()
    {
        FilasParaCambio.Clear();
        AsientoNuevo = null;

        if (UnidadParaCambio is null || Pasaje is null)
        {
            NotificarMapaParaCambio();
            return;
        }

        var unidad = UnidadParaCambio.Datos;
        var tipo = _tiposParaCambio.FirstOrDefault(tipo => tipo.Id == unidad.TipoVehiculoId);
        var esLaUnidadActual = unidad.Id == Pasaje.UnidadDeSalidaId;

        foreach (var fila in RegistroDePasajeViewModel.ConstruirMapa(tipo?.Distribucion, unidad))
        {
            foreach (var celda in fila.Celdas)
            {
                if (esLaUnidadActual && celda.Numero is int numero && numero == Pasaje.NumeroAsiento)
                {
                    celda.EsElActual = true;
                    celda.EstaOcupado = false;
                }
            }

            FilasParaCambio.Add(fila);
        }

        NotificarMapaParaCambio();
    }

    private void NotificarMapaParaCambio()
    {
        OnPropertyChanged(nameof(MapaDeAutoParaCambio));
        OnPropertyChanged(nameof(MapaGenericoParaCambio));
    }
}

public sealed record UnidadParaCambioDeAsiento(DatosDeUnidad Datos, string Texto)
{
    public override string ToString() => Texto;
}
