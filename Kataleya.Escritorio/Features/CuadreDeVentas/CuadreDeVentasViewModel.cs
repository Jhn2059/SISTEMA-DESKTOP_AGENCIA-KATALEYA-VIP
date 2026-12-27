using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kataleya.Cliente;
using Kataleya.Contratos.Cuadre;
using Kataleya.Escritorio.Servicios;

namespace Kataleya.Escritorio.Features.CuadreDeVentas;

public partial class CuadreDeVentasViewModel : ObservableObject
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-PE");

    private readonly ClienteApi _cliente;
    private readonly INavegacion _navegacion;
    private IReadOnlyList<DatosDeCuadrePorEmisor> _emisoresDelCuadre = [];

    [ObservableProperty]
    private DateTime desde = DateTime.Today;

    [ObservableProperty]
    private DateTime hasta = DateTime.Today;

    [ObservableProperty]
    private OpcionDeEmisor emisorSeleccionado = null!;

    [ObservableProperty]
    private FilaDeCuadre? filaSeleccionada;

    [ObservableProperty]
    private bool estaCargando;

    [ObservableProperty]
    private string mensajeDeError = string.Empty;

    [ObservableProperty]
    private string generado = string.Empty;

    public CuadreDeVentasViewModel(ClienteApi cliente, INavegacion navegacion)
    {
        _cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
        _navegacion = navegacion ?? throw new ArgumentNullException(nameof(navegacion));
        Emisores = [new OpcionDeEmisor(null, "Todos")];
        EmisorSeleccionado = Emisores[0];
    }

    public ObservableCollection<OpcionDeEmisor> Emisores { get; }

    public ObservableCollection<FilaDeCuadre> Filas { get; } = [];

    public string Sede => _cliente.CuentaActual?.Sede ?? string.Empty;

    public bool EsAdministrador => _cliente.EsAdministrador;

    public bool TieneSeleccion => FilaSeleccionada is not null;

    public bool SinResultados => !EstaCargando && Filas.Count == 0;

    [RelayCommand]
    private async Task CargarAsync()
    {
        if (EstaCargando)
        {
            return;
        }

        if (Desde.Date > Hasta.Date)
        {
            MensajeDeError = "La fecha inicial no puede ser posterior a la final.";
            return;
        }

        EstaCargando = true;
        MensajeDeError = string.Empty;

        try
        {
            var resultado = await _cliente.ObtenerCuadreAsync(
                DateOnly.FromDateTime(Desde),
                DateOnly.FromDateTime(Hasta));

            if (!resultado.Exito || resultado.Datos is null)
            {
                await ManejarErrorAsync(resultado);
                return;
            }

            _emisoresDelCuadre = resultado.Datos.Emisores;

            var emisorAnterior = EmisorSeleccionado?.Nombre;

            Emisores.Clear();
            Emisores.Add(new OpcionDeEmisor(null, "Todos"));

            foreach (var emisor in resultado.Datos.Emisores
                .OrderBy(e => e.Emisor, StringComparer.OrdinalIgnoreCase))
            {
                Emisores.Add(new OpcionDeEmisor(emisor.EmisorId, emisor.Emisor));
            }

            EmisorSeleccionado =
                Emisores.FirstOrDefault(opcion =>
                    string.Equals(opcion.Nombre, emisorAnterior, StringComparison.OrdinalIgnoreCase)) ??
                Emisores[0];

            AplicarFiltro();
            Generado = $"Generado el {DateTime.Now.ToString("dd/MM/yyyy HH:mm", Cultura)} por " +
                $"{_cliente.CuentaActual?.NombreUsuario} · Sede {Sede}.";
        }
        finally
        {
            EstaCargando = false;
            OnPropertyChanged(nameof(SinResultados));
        }
    }

    [RelayCommand]
    private Task VerDetalleAsync() =>
        TieneSeleccion ? _navegacion.IrAListaDePasajesAsync() : Task.CompletedTask;

    public void SeleccionarFila(FilaDeCuadre fila)
    {
        foreach (var candidata in Filas)
        {
            candidata.EstaSeleccionada = ReferenceEquals(candidata, fila);
        }

        FilaSeleccionada = fila;
        OnPropertyChanged(nameof(TieneSeleccion));
    }

    partial void OnFilaSeleccionadaChanged(FilaDeCuadre? value) =>
        OnPropertyChanged(nameof(TieneSeleccion));

    partial void OnEmisorSeleccionadoChanged(OpcionDeEmisor value) =>
        AplicarFiltro();

    private void AplicarFiltro()
    {
        Filas.Clear();

        var seleccionado = EmisorSeleccionado?.EmisorId;
        var origen = seleccionado is null
            ? _emisoresDelCuadre
            : _emisoresDelCuadre.Where(emisor => emisor.EmisorId == seleccionado).ToList();

        var indice = 0;
        foreach (var emisor in origen)
        {
            Filas.Add(new FilaDeCuadre(emisor, indice++));
        }

        FilaSeleccionada = null;
        OnPropertyChanged(nameof(TieneSeleccion));
        OnPropertyChanged(nameof(SinResultados));
    }

    private async Task ManejarErrorAsync(ResultadoDeLaApi resultado)
    {
        if (resultado.SesionExpirada)
        {
            _cliente.CerrarSesion();
            await _navegacion.IrAlInicioDeSesionAsync();
            return;
        }

        MensajeDeError = resultado.SinPermiso
            ? "No tiene permiso para consultar el cuadre."
            : resultado.Errores.FirstOrDefault()?.Mensaje ??
              "No se pudo consultar el cuadre de ventas.";
    }

    public async Task CerrarSesionAsync()
    {
        _cliente.CerrarSesion();
        await _navegacion.IrAlInicioDeSesionAsync();
    }

    // En Windows, el Picker deja su selección en null mientras carga la lista: se conserva la anterior.
    partial void OnEmisorSeleccionadoChanged(OpcionDeEmisor? oldValue, OpcionDeEmisor newValue)
    {
        if (newValue is null && oldValue is not null)
        {
            EmisorSeleccionado = oldValue;
        }
    }
}

public sealed class OpcionDeEmisor
{
    public OpcionDeEmisor(int? emisorId, string nombre)
    {
        EmisorId = emisorId;
        Nombre = nombre;
    }

    public int? EmisorId { get; }

    public string Nombre { get; }

    public override string ToString() => Nombre;
}

public sealed class FilaDeCuadre : INotifyPropertyChanged
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-PE");
    private bool estaSeleccionada;

    public event PropertyChangedEventHandler? PropertyChanged;

    public FilaDeCuadre(DatosDeCuadrePorEmisor datos, int indice)
    {
        Emisor = datos.Emisor;
        Pasajes = datos.Movimientos
            .Where(movimiento => movimiento.PasajeId is not null)
            .Select(movimiento => movimiento.PasajeId)
            .Distinct()
            .Count();
        Efectivo = datos.Totales.CobradoEfectivo;
        Yape = datos.Totales.CobradoYape;
        Plin = datos.Totales.CobradoPlin;
        AdelantosPorCobrar = datos.Totales.ImporteAdelantosPendientes;
        AdelantosRetenidos = datos.Totales.AdelantosRetenidos;
        Devoluciones = datos.Totales.Devoluciones;
        CantidadAnulados = datos.Totales.CantidadPasajesAnulados;
        ImporteAnulados = datos.Totales.ImportePasajesAnulados;
        TotalNeto = datos.Totales.TotalNeto;
        EsAlterna = indice % 2 == 1;
    }

    public string Emisor { get; }

    public int Pasajes { get; }

    public decimal Efectivo { get; }

    public decimal Yape { get; }

    // Plin, como Yape (llamada del 25/12/2026, l. 5).
    public decimal Plin { get; }

    public decimal AdelantosPorCobrar { get; }

    public decimal AdelantosRetenidos { get; }

    public decimal Devoluciones { get; }

    public int CantidadAnulados { get; }

    public decimal ImporteAnulados { get; }

    public decimal TotalNeto { get; }

    public bool EsAlterna { get; }

    public bool EstaSeleccionada
    {
        get => estaSeleccionada;
        set
        {
            if (estaSeleccionada == value)
            {
                return;
            }

            estaSeleccionada = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(EstaSeleccionada)));
        }
    }

    public string TextoPasajes => Pasajes.ToString(Cultura);

    public string TextoEfectivo => Formatear(Efectivo);

    public string TextoYape => Formatear(Yape);

    public string TextoPlin => Formatear(Plin);

    public string TextoAdelantosPorCobrar => Formatear(AdelantosPorCobrar);

    public string TextoAdelantosRetenidos => Formatear(AdelantosRetenidos);

    public string TextoDevoluciones => Formatear(Devoluciones);

    public string TextoAnulados => $"{CantidadAnulados} · {Formatear(ImporteAnulados)}";

    public string TextoTotalNeto => Formatear(TotalNeto);

    private static string Formatear(decimal importe) =>
        $"S/ {importe.ToString("N2", Cultura)}";
}
