using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kataleya.Cliente;
using Kataleya.Contratos;
using Kataleya.Dominio.DataObjects;
using Kataleya.Escritorio.Servicios;
using Microsoft.Maui.ApplicationModel.DataTransfer;

namespace Kataleya.Escritorio.Features.ListaDePasajes;

public partial class ListaDePasajesViewModel : ObservableObject
{
    private const int CantidadMaximaDeDias = 31;
    private const int PorPagina = 50;
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-PE");

    private readonly ClienteApi _cliente;
    private readonly INavegacion _navegacion;
    private readonly TemaServicio _tema;
    private readonly SemaphoreSlim _turnoDeCarga = new(1, 1);

    private List<FilaDePasaje> _filasCompletas = [];
    private List<FilaDePasaje> _filtradas = [];
    private bool _cargado;
    private DateOnly _desdeCargado;
    private DateOnly _hastaCargado;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BuscarCommand))]
    private bool estaCargando;

    [ObservableProperty]
    private string mensajeDeError = string.Empty;

    [ObservableProperty]
    private string mensajeDeExito = string.Empty;

    [ObservableProperty]
    private bool sinResultados;

    // Muestra la leyenda de «Boleto por imprimir» solo si alguna fila la lleva (punto 30).
    [ObservableProperty]
    private bool hayBoletosPorImprimir;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayAnterior))]
    [NotifyPropertyChangedFor(nameof(HaySiguiente))]
    [NotifyPropertyChangedFor(nameof(HayPaginas))]
    [NotifyPropertyChangedFor(nameof(TextoDePagina))]
    [NotifyPropertyChangedFor(nameof(TextoCantidad))]
    private int pagina = 1;

    [ObservableProperty]
    private DateTime desde = DateTime.Today;

    [ObservableProperty]
    private DateTime hasta = DateTime.Today;

    [ObservableProperty]
    private OpcionDeFiltro horarioSeleccionado = null!;

    [ObservableProperty]
    private OpcionDeFiltro estadoSeleccionado = null!;

    [ObservableProperty]
    private OpcionDeFiltro tipoDePasajeSeleccionado = null!;

    [ObservableProperty]
    private OpcionDeFiltro emisorSeleccionado = null!;

    [ObservableProperty]
    private string pasajero = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HaySeleccion))]
    [NotifyCanExecuteChangedFor(nameof(AbrirDetalleCommand))]
    [NotifyCanExecuteChangedFor(nameof(CopiarDatosCommand))]
    private FilaDePasaje? filaSeleccionada;

    public ListaDePasajesViewModel(
        ClienteApi cliente,
        INavegacion navegacion,
        TemaServicio tema)
    {
        _cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
        _navegacion = navegacion ?? throw new ArgumentNullException(nameof(navegacion));
        _tema = tema ?? throw new ArgumentNullException(nameof(tema));

        Horarios =
        [
            new OpcionDeFiltro(string.Empty, "Todos")
        ];

        Estados =
        [
            new OpcionDeFiltro(string.Empty, "Todos"),
            new OpcionDeFiltro("Reservado", "Reservado"),
            new OpcionDeFiltro("ReservadoConAdelanto", "Reservado con adelanto"),
            new OpcionDeFiltro("Pagado", "Pagado"),
            new OpcionDeFiltro("Anulado", "Anulado o cancelado"),
            new OpcionDeFiltro("NoSePresento", "No se presentó")
        ];

        TiposDePasaje =
        [
            new OpcionDeFiltro(string.Empty, "Todos"),
            new OpcionDeFiltro("Individual", "Individual"),
            new OpcionDeFiltro("Grupo", "Grupo"),
            new OpcionDeFiltro("Diferido", "Diferido")
        ];

        Emisores =
        [
            new OpcionDeFiltro(string.Empty, "Todos")
        ];

        HorarioSeleccionado = Horarios[0];
        EstadoSeleccionado = Estados[0];
        TipoDePasajeSeleccionado = TiposDePasaje[0];
        EmisorSeleccionado = Emisores[0];
    }

    public ObservableCollection<OpcionDeFiltro> Horarios { get; }

    public ObservableCollection<OpcionDeFiltro> Estados { get; }

    public ObservableCollection<OpcionDeFiltro> TiposDePasaje { get; }

    public ObservableCollection<OpcionDeFiltro> Emisores { get; }

    public ObservableCollection<FilaDePasaje> Filas { get; } = [];

    public string Nombre => _cliente.CuentaActual?.NombrePersona ?? string.Empty;

    public string Rol => _cliente.CuentaActual?.Rol ?? string.Empty;

    public string Sede => _cliente.CuentaActual?.Sede ?? string.Empty;

    public bool EsAdministrador => _cliente.EsAdministrador;

    public bool HaySeleccion => FilaSeleccionada is not null;

    public bool PuedeBuscar => !EstaCargando;

    public bool HayAnterior => Pagina > 1;

    public bool HaySiguiente => _filtradas.Count > Pagina * PorPagina;

    public bool HayPaginas => _filtradas.Count > PorPagina;

    public string TextoCantidad => _filtradas.Count == 1 ? "1 pasaje" : $"{_filtradas.Count} pasajes";

    public string TextoDePagina =>
        $"Mostrando {((Pagina - 1) * PorPagina) + 1} a {Math.Min(Pagina * PorPagina, _filtradas.Count)} de {_filtradas.Count}";

    [RelayCommand]
    private void Anterior()
    {
        if (HayAnterior)
        {
            MostrarPagina(Pagina - 1);
        }
    }

    [RelayCommand]
    private void Siguiente()
    {
        if (HaySiguiente)
        {
            MostrarPagina(Pagina + 1);
        }
    }

    // OP-2: 50 a la vez en la pantalla. Del servidor llega el día completo porque esa misma lista
    // es la copia que se consulta sin conexión (RNF-16) y un grupo no se parte entre dos páginas.
    private void MostrarPagina(int numero)
    {
        FilaSeleccionada = null;
        Filas.Clear();
        foreach (var fila in _filtradas.Skip((numero - 1) * PorPagina).Take(PorPagina))
        {
            fila.EsAlterna = Filas.Count % 2 == 1;
            Filas.Add(fila);
        }

        Pagina = numero;
        // La cantidad cambia aunque el número de página sea el mismo.
        foreach (var propiedad in new[] { nameof(HaySiguiente), nameof(HayPaginas), nameof(TextoDePagina), nameof(TextoCantidad) })
        {
            OnPropertyChanged(propiedad);
        }
    }

    [RelayCommand]
    private async Task CargarAsync()
    {
        await _turnoDeCarga.WaitAsync();

        EstaCargando = true;

        try
        {
            OnPropertyChanged(nameof(Nombre));
            OnPropertyChanged(nameof(Rol));
            OnPropertyChanged(nameof(Sede));
            OnPropertyChanged(nameof(EsAdministrador));

            await ConsultarAsync();
        }
        finally
        {
            EstaCargando = false;
            OnPropertyChanged(nameof(PuedeBuscar));
            _turnoDeCarga.Release();
        }
    }

    [RelayCommand(CanExecute = nameof(PuedeBuscar))]
    private async Task BuscarAsync()
    {
        var fechaDesde = DateOnly.FromDateTime(Desde);
        var fechaHasta = DateOnly.FromDateTime(Hasta);

        if (!_cargado ||
            fechaDesde != _desdeCargado ||
            fechaHasta != _hastaCargado)
        {
            await CargarAsync();
            return;
        }

        MensajeDeError = string.Empty;
        MensajeDeExito = string.Empty;
        AplicarFiltros();
    }

    private async Task ConsultarAsync()
    {
        MensajeDeError = string.Empty;
        MensajeDeExito = string.Empty;
        SinResultados = false;

        var fechaDesde = DateOnly.FromDateTime(Desde);
        var fechaHasta = DateOnly.FromDateTime(Hasta);

        if (fechaDesde > fechaHasta)
        {
            MensajeDeError = "La fecha inicial no puede ser posterior a la final.";
            _filasCompletas = [];
            _filtradas = [];
            MostrarPagina(1);
            SinResultados = false;
            return;
        }

        if (fechaHasta.DayNumber - fechaDesde.DayNumber + 1 > CantidadMaximaDeDias)
        {
            MensajeDeError = $"El rango de fechas no puede superar los {CantidadMaximaDeDias} días.";
            _filasCompletas = [];
            _filtradas = [];
            MostrarPagina(1);
            SinResultados = true;
            return;
        }

        var acumulado = new List<DatosDePasaje>();
        DateTime? horaDeLaCopia = null;

        for (var fecha = fechaDesde; fecha <= fechaHasta; fecha = fecha.AddDays(1))
        {
            var resultado = await _cliente.ConsultarPasajesAsync(
                new FiltroDePasajes(fecha, null, null, null, null));

            if (resultado.SesionExpirada)
            {
                await CerrarSesionAsync();
                return;
            }

            if (!resultado.Exito || resultado.Datos is null)
            {
                await ManejarErrorAsync(
                    resultado,
                    "No se pudo consultar la lista de pasajes.");

                _filasCompletas = [];
                _filtradas = [];
                MostrarPagina(1);
                SinResultados = true;
                return;
            }

            acumulado.AddRange(resultado.Datos);
            horaDeLaCopia ??= resultado.DesdeCopiaLocal;
        }

        _filasCompletas = ConstruirFilas(acumulado);
        ActualizarOpciones();
        AplicarFiltros();
        _desdeCargado = fechaDesde;
        _hastaCargado = fechaHasta;

        // RNF-16: durante un corte se ve la copia local de los pasajes de hoy, de solo lectura.
        // No se da por cargada: al pulsar «Buscar» con la conexión de vuelta se consulta de nuevo.
        _cargado = horaDeLaCopia is null;
        if (horaDeLaCopia is DateTime hora)
        {
            MensajeDeError =
                "Sin conexión con el servidor: se muestran los pasajes de hoy de la copia local " +
                $"(solo lectura, guardada a las {hora:HH:mm}). Emita con talonario.";
        }
    }

    private static List<FilaDePasaje> ConstruirFilas(
        IReadOnlyList<DatosDePasaje> pasajes)
    {
        var filas = new List<FilaDePasaje>();
        var grupos = pasajes
            .Where(pasaje => pasaje.GrupoId is not null)
            .GroupBy(pasaje => pasaje.GrupoId!.Value);

        foreach (var grupo in grupos)
        {
            var miembros = grupo.ToList();
            var responsable = miembros.FirstOrDefault(pasaje => pasaje.EsResponsable) ?? miembros[0];

            filas.Add(new FilaDePasaje(responsable, Math.Max(0, miembros.Count - 1)));
        }

        foreach (var pasaje in pasajes.Where(pasaje => pasaje.GrupoId is null))
        {
            filas.Add(new FilaDePasaje(pasaje, 0));
        }

        return filas
            .OrderBy(fila => fila.Datos.FechaHoraSalida)
            .ThenBy(fila => fila.Documento)
            .ToList();
    }

    private void ActualizarOpciones()
    {
        var horarioActual = HorarioSeleccionado?.Valor;
        var emisorActual = EmisorSeleccionado?.Valor;

        var horarios = _filasCompletas
            .Select(fila => fila.Datos.FechaHoraSalida.ToString("HH:mm", Cultura))
            .Distinct()
            .OrderBy(hora => hora)
            .ToList();

        Horarios.Clear();
        Horarios.Add(new OpcionDeFiltro(string.Empty, "Todos"));
        foreach (var hora in horarios)
        {
            Horarios.Add(new OpcionDeFiltro(hora, hora));
        }

        HorarioSeleccionado =
            Horarios.FirstOrDefault(opcion => opcion.Valor == horarioActual) ??
            Horarios[0];

        var emisores = _filasCompletas
            .Select(fila => fila.Emisor)
            .Where(emisor => !string.IsNullOrWhiteSpace(emisor))
            .Distinct()
            .OrderBy(emisor => emisor)
            .ToList();

        Emisores.Clear();
        Emisores.Add(new OpcionDeFiltro(string.Empty, "Todos"));
        foreach (var emisor in emisores)
        {
            Emisores.Add(new OpcionDeFiltro(emisor, emisor));
        }

        EmisorSeleccionado =
            Emisores.FirstOrDefault(opcion => opcion.Valor == emisorActual) ??
            Emisores[0];
    }

    private void AplicarFiltros()
    {
        var filtradas = _filasCompletas
            .Where(CoincideHorario)
            .Where(CoincideEstado)
            .Where(CoincideTipoDePasaje)
            .Where(CoincideEmisor)
            .Where(CoincidePasajero)
            .ToList();

        foreach (var fila in _filasCompletas)
        {
            fila.EstaSeleccionado = false;
        }

        _filtradas = filtradas;
        MostrarPagina(1);
        SinResultados = filtradas.Count == 0;
        HayBoletosPorImprimir = filtradas.Any(fila => fila.BoletoPorImprimir);

        if (filtradas.Count > 0)
        {
            MensajeDeError = string.Empty;
        }
    }

    private bool CoincideHorario(FilaDePasaje fila) =>
        HorarioSeleccionado is null ||
        string.IsNullOrWhiteSpace(HorarioSeleccionado.Valor) ||
        string.Equals(
            fila.HoraTexto,
            HorarioSeleccionado.Valor,
            StringComparison.OrdinalIgnoreCase);

    private bool CoincideEstado(FilaDePasaje fila) =>
        EstadoSeleccionado is null ||
        string.IsNullOrWhiteSpace(EstadoSeleccionado.Valor) ||
        string.Equals(
            fila.EstadoClave,
            EstadoSeleccionado.Valor,
            StringComparison.OrdinalIgnoreCase);

    private bool CoincideTipoDePasaje(FilaDePasaje fila) =>
        TipoDePasajeSeleccionado is null ||
        string.IsNullOrWhiteSpace(TipoDePasajeSeleccionado.Valor) ||
        TipoDePasajeSeleccionado.Valor switch
        {
            "Individual" => !fila.EsGrupo && !fila.Datos.EsDiferido,
            "Grupo" => fila.EsGrupo,
            "Diferido" => fila.Datos.EsDiferido,
            _ => true
        };

    private bool CoincideEmisor(FilaDePasaje fila) =>
        EmisorSeleccionado is null ||
        string.IsNullOrWhiteSpace(EmisorSeleccionado.Valor) ||
        string.Equals(
            fila.Emisor,
            EmisorSeleccionado.Valor,
            StringComparison.OrdinalIgnoreCase);

    private bool CoincidePasajero(FilaDePasaje fila)
    {
        if (string.IsNullOrWhiteSpace(Pasajero))
        {
            return true;
        }

        var busqueda = Pasajero.Trim();

        return fila.Nombre.Contains(busqueda, StringComparison.OrdinalIgnoreCase) ||
            fila.Documento.Contains(busqueda, StringComparison.OrdinalIgnoreCase);
    }

    public void SeleccionarFila(FilaDePasaje fila) =>
        FilaSeleccionada = fila;

    partial void OnFilaSeleccionadaChanged(FilaDePasaje? value)
    {
        foreach (var fila in Filas)
        {
            fila.EstaSeleccionado = ReferenceEquals(fila, value);
        }
    }

    [RelayCommand(CanExecute = nameof(HaySeleccion))]
    private async Task AbrirDetalleAsync()
    {
        if (FilaSeleccionada is not FilaDePasaje fila)
        {
            return;
        }

        await _navegacion.IrADetalleDePasajeAsync(fila.Id, fila.GrupoId);
    }

    [RelayCommand(CanExecute = nameof(HaySeleccion))]
    private async Task CopiarDatosAsync()
    {
        if (FilaSeleccionada is not FilaDePasaje fila)
        {
            return;
        }

        var texto = $"{fila.Nombre}\t{fila.Documento}";

        try
        {
            await Clipboard.Default.SetTextAsync(texto);
            MensajeDeExito = "Datos del pasajero copiados.";
        }
        catch
        {
            MensajeDeError = "No se pudieron copiar los datos del pasajero.";
        }
    }

    [RelayCommand]
    private async Task CerrarSesionManualAsync() =>
        await CerrarSesionAsync();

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

        MensajeDeError = resultado.SinPermiso
            ? "No tiene permiso para consultar los pasajes."
            : resultado.CodigoDeError switch
            {
                "CON-01" => MensajesComunes.SinInternet,
                "CON-02" => MensajesComunes.ServidorNoResponde,
                _ => resultado.Errores.FirstOrDefault()?.Mensaje ?? mensajePredeterminado
            };
    }

    // En Windows, el Picker deja su selección en null mientras carga la lista: se conserva la anterior.
    partial void OnHorarioSeleccionadoChanged(OpcionDeFiltro? oldValue, OpcionDeFiltro newValue)
    {
        if (newValue is null && oldValue is not null)
        {
            HorarioSeleccionado = oldValue;
        }
    }

    partial void OnEstadoSeleccionadoChanged(OpcionDeFiltro? oldValue, OpcionDeFiltro newValue)
    {
        if (newValue is null && oldValue is not null)
        {
            EstadoSeleccionado = oldValue;
        }
    }

    partial void OnTipoDePasajeSeleccionadoChanged(OpcionDeFiltro? oldValue, OpcionDeFiltro newValue)
    {
        if (newValue is null && oldValue is not null)
        {
            TipoDePasajeSeleccionado = oldValue;
        }
    }

    partial void OnEmisorSeleccionadoChanged(OpcionDeFiltro? oldValue, OpcionDeFiltro newValue)
    {
        if (newValue is null && oldValue is not null)
        {
            EmisorSeleccionado = oldValue;
        }
    }
}
