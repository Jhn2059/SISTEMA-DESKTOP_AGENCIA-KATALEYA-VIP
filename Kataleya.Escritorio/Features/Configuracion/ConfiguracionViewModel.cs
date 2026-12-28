using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kataleya.Cliente;
using Kataleya.Contratos.Configuracion;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Escritorio.Features.GestionDeUsuarios;
using Kataleya.Escritorio.Servicios;
using Kataleya.Escritorio.Servicios.Impresion;

namespace Kataleya.Escritorio.Features.Configuracion;

public partial class ConfiguracionViewModel : ObservableObject
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-PE");

    private readonly ClienteApi _cliente;
    // Nulo en el celular, que no imprime (IH-07).
    private readonly IImpresionDeBoletos? _impresion;
    private readonly INavegacion _navegacion;

    [ObservableProperty]
    private int pestanaSeleccionada;

    [ObservableProperty]
    private string tarifaRegularIda = string.Empty;

    [ObservableProperty]
    private string tarifaRegularVuelta = string.Empty;

    [ObservableProperty]
    private FilaDeTarifa? tarifaSeleccionada;

    [ObservableProperty]
    private string plazoMaximoDeReserva = string.Empty;

    [ObservableProperty]
    private string avisoPrevioParaAnular = string.Empty;

    /// <summary>Errores del formulario de tarifa programada, debajo de cada campo (como en el diseño).</summary>
    [ObservableProperty]
    private string errorDeNombreDeTarifa = string.Empty;

    [ObservableProperty]
    private string errorDeImporteDeTarifa = string.Empty;

    [ObservableProperty]
    private string errorDeFechasDeTarifa = string.Empty;

    [ObservableProperty]
    private string tituloDelFormularioDeTarifa = "Agregar tarifa programada";

    // Al corregir un campo se quita su error.
    partial void OnPlazoMaximoDeReservaChanged(string value) => ErrorDePlazo = string.Empty;

    partial void OnAvisoPrevioParaAnularChanged(string value) => ErrorDeAviso = string.Empty;

    partial void OnNombreDeTarifaChanged(string value) => ErrorDeNombreDeTarifa = string.Empty;

    partial void OnImporteDeTarifaChanged(string value) => ErrorDeImporteDeTarifa = string.Empty;

    partial void OnDesdeDeTarifaChanged(DateTime value) => ErrorDeFechasDeTarifa = string.Empty;

    partial void OnHastaDeTarifaChanged(DateTime value) => ErrorDeFechasDeTarifa = string.Empty;

    private void LimpiarErroresDeTarifa()
    {
        ErrorDeNombreDeTarifa = string.Empty;
        ErrorDeImporteDeTarifa = string.Empty;
        ErrorDeFechasDeTarifa = string.Empty;
    }

    /// <summary>Errores de cada parámetro, debajo de su campo (como en el diseño).</summary>
    [ObservableProperty]
    private string errorDePlazo = string.Empty;

    [ObservableProperty]
    private string errorDeAviso = string.Empty;

    [ObservableProperty]
    private string nuevoHorario = string.Empty;

    [ObservableProperty]
    private bool formularioDeTarifaVisible;

    [ObservableProperty]
    private int? tarifaEnEdicion;

    [ObservableProperty]
    private string nombreDeTarifa = string.Empty;

    [ObservableProperty]
    private string importeDeTarifa = string.Empty;

    [ObservableProperty]
    private DateTime desdeDeTarifa = DateTime.Today;

    [ObservableProperty]
    private DateTime hastaDeTarifa = DateTime.Today.AddDays(7);

    [ObservableProperty]
    private OpcionDeSentido sentidoDeTarifa = null!;

    // IU-P10 «Equipo»: la impresora se elige entre las instaladas en Windows y el papel es
    // de 57 mm por defecto, con 80 mm como opción (punto 32).
    [ObservableProperty]
    private string? impresora;

    [ObservableProperty]
    private string anchoDelPapel = "57 mm";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AvisoDeImpresoraLista))]
    [NotifyPropertyChangedFor(nameof(AvisoDeImpresoraConFalla))]
    private string mensajeDeLaImpresora = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AvisoDeImpresoraLista))]
    [NotifyPropertyChangedFor(nameof(AvisoDeImpresoraConFalla))]
    private bool impresoraLista = true;

    // Celular: el aviso verde o rojo bajo la impresora.
    public bool AvisoDeImpresoraLista => ImpresoraLista && MensajeDeLaImpresora.Length > 0;

    public bool AvisoDeImpresoraConFalla => !ImpresoraLista && MensajeDeLaImpresora.Length > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoProbandoImpresora))]
    private bool probandoImpresora;

    public bool NoProbandoImpresora => !ProbandoImpresora;

    [ObservableProperty]
    private string estadoDeLaCopia = "Consultando el estado de la copia de seguridad…";

    [ObservableProperty]
    private bool estaCargando;

    [ObservableProperty]
    private string mensajeDeError = string.Empty;

    [ObservableProperty]
    private string mensajeDeExito = string.Empty;

    public ConfiguracionViewModel(
        ClienteApi cliente,
        INavegacion navegacion,
        GestionDeUsuariosViewModel cuentas,
        IImpresionDeBoletos? impresion = null)
    {
        _impresion = impresion;
        _cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
        _navegacion = navegacion ?? throw new ArgumentNullException(nameof(navegacion));
        Cuentas = cuentas ?? throw new ArgumentNullException(nameof(cuentas));

        Sentidos =
        [
            new OpcionDeSentido(null, "Ambos"),
            new OpcionDeSentido(Sentido.HuancayoIca, "Huancayo → Ica"),
            new OpcionDeSentido(Sentido.IcaHuancayo, "Ica → Huancayo")
        ];

        SentidoDeTarifa = Sentidos[0];
        CargarImpresoras();
    }

    public ObservableCollection<string> Impresoras { get; } = [];

    public IReadOnlyList<string> AnchosDePapel { get; } = ["57 mm", "80 mm"];

    public bool SinImpresoras => Impresoras.Count == 0;

    /// <summary>Vuelve a leer las impresoras del equipo (Windows o Bluetooth) y la elegida.</summary>
    public void CargarImpresoras()
    {
        if (_impresion is null)
        {
            return;
        }

        var guardada = ConfiguracionDeImpresora.Leer();
        Impresoras.Clear();
        foreach (var nombre in _impresion.ListarImpresoras())
        {
            Impresoras.Add(nombre);
        }

        if (!string.IsNullOrWhiteSpace(guardada.NombreImpresora) && !Impresoras.Contains(guardada.NombreImpresora))
        {
            // Sigue elegida aunque ahora no aparezca (apagada o desconectada).
            Impresoras.Insert(0, guardada.NombreImpresora);
        }

        Impresora = string.IsNullOrWhiteSpace(guardada.NombreImpresora) ? null : guardada.NombreImpresora;
        AnchoDelPapel = guardada.AnchoDePapel == AnchoDePapel.Mm80 ? "80 mm" : "57 mm";
        OnPropertyChanged(nameof(SinImpresoras));
    }

    // El Picker de Windows pone el valor en null mientras carga su lista: se conserva el anterior.
    partial void OnImpresoraChanged(string? oldValue, string? newValue)
    {
        if (newValue is null && oldValue is not null && Impresoras.Contains(oldValue) && !_quitandoImpresora)
        {
            Impresora = oldValue;
        }
    }

    private bool _quitandoImpresora;

    partial void OnAnchoDelPapelChanged(string? oldValue, string newValue)
    {
        if (newValue is null && oldValue is not null)
        {
            AnchoDelPapel = oldValue;
        }
    }

    private ConfiguracionDeImpresora ConfiguracionElegida() =>
        new(Impresora?.Trim() ?? string.Empty, AnchoDelPapel == "80 mm" ? AnchoDePapel.Mm80 : AnchoDePapel.Mm57);

    public ObservableCollection<FilaDeTarifa> TarifasProgramadas { get; } = [];

    public ObservableCollection<HorarioEnLista> Horarios { get; } = [];

    public IReadOnlyList<OpcionDeSentido> Sentidos { get; }

    public GestionDeUsuariosViewModel Cuentas { get; }

    public bool EsPestanaTarifas => PestanaSeleccionada == 0;

    public bool EsPestanaCuentas => PestanaSeleccionada == 1;

    public bool EsPestanaEquipo => PestanaSeleccionada == 2;

    public bool TieneTarifaSeleccionada => TarifaSeleccionada is not null;

    public bool HayMensajeDeError => !string.IsNullOrWhiteSpace(MensajeDeError);

    public bool HayMensajeDeExito => !string.IsNullOrWhiteSpace(MensajeDeExito);

    public string Soporte => "Si hay que recuperar los datos de una copia, avise al equipo de soporte.";

    [RelayCommand]
    private void SeleccionarPestana(string? valor)
    {
        if (int.TryParse(valor, out var indice) && indice is >= 0 and <= 2)
        {
            PestanaSeleccionada = indice;
        }
    }

    [RelayCommand]
    public async Task CargarAsync()
    {
        if (EstaCargando)
        {
            return;
        }

        EstaCargando = true;
        LimpiarMensajes();

        try
        {
            await CargarTarifasAsync();
            await CargarParametrosAsync();
            await CargarDestinosAsync();
            await CargarEstadoDeCopiaAsync();
            await Cuentas.CargarAsync();
        }
        finally
        {
            EstaCargando = false;
        }
    }

    [RelayCommand]
    private async Task GuardarTarifaRegularIdaAsync() =>
        await GuardarTarifaRegularAsync(Sentido.HuancayoIca, TarifaRegularIda);

    [RelayCommand]
    private async Task GuardarTarifaRegularVueltaAsync() =>
        await GuardarTarifaRegularAsync(Sentido.IcaHuancayo, TarifaRegularVuelta);

    [RelayCommand]
    private void AbrirFormularioDeTarifa()
    {
        LimpiarMensajes();
        LimpiarErroresDeTarifa();
        TituloDelFormularioDeTarifa = "Agregar tarifa programada";
        TarifaEnEdicion = null;
        NombreDeTarifa = string.Empty;
        ImporteDeTarifa = string.Empty;
        DesdeDeTarifa = DateTime.Today;
        HastaDeTarifa = DateTime.Today.AddDays(7);
        SentidoDeTarifa = Sentidos[0];
        FormularioDeTarifaVisible = true;
    }

    [RelayCommand]
    private void EditarTarifa()
    {
        if (TarifaSeleccionada is null)
        {
            return;
        }

        LimpiarMensajes();
        LimpiarErroresDeTarifa();
        TituloDelFormularioDeTarifa = "Editar tarifa programada";
        TarifaEnEdicion = TarifaSeleccionada.Id;
        NombreDeTarifa = TarifaSeleccionada.Nombre;
        ImporteDeTarifa = TarifaSeleccionada.Importe.ToString("0.00", Cultura);
        DesdeDeTarifa = TarifaSeleccionada.Desde.ToDateTime(TimeOnly.MinValue);
        HastaDeTarifa = TarifaSeleccionada.Hasta.ToDateTime(TimeOnly.MinValue);
        SentidoDeTarifa = Sentidos.FirstOrDefault(opcion =>
            string.Equals(
                opcion.Valor?.ToString(),
                TarifaSeleccionada.Sentido,
                StringComparison.OrdinalIgnoreCase)) ?? Sentidos[0];
        FormularioDeTarifaVisible = true;
    }

    [RelayCommand]
    private void CancelarFormularioDeTarifa()
    {
        FormularioDeTarifaVisible = false;
        TarifaEnEdicion = null;
    }

    [RelayCommand]
    private async Task GuardarFormularioDeTarifaAsync()
    {
        LimpiarMensajes();

        // Se revisan todos los campos a la vez; cada error queda bajo su campo.
        ErrorDeNombreDeTarifa = string.IsNullOrWhiteSpace(NombreDeTarifa)
            ? "Indique un nombre para la tarifa."
            : string.Empty;
        ErrorDeImporteDeTarifa = TryParseImporte(ImporteDeTarifa, out var importe) && importe > 0
            ? string.Empty
            : "Escriba un importe mayor que cero.";
        ErrorDeFechasDeTarifa = DesdeDeTarifa.Date > HastaDeTarifa.Date
            ? "La fecha final no puede ser anterior a la inicial."
            : string.Empty;

        if (ErrorDeNombreDeTarifa.Length > 0 || ErrorDeImporteDeTarifa.Length > 0 || ErrorDeFechasDeTarifa.Length > 0)
        {
            return;
        }

        var solicitud = new SolicitudDeTarifa(
            NombreDeTarifa.Trim(),
            importe,
            new Periodo(
                DateOnly.FromDateTime(DesdeDeTarifa),
                DateOnly.FromDateTime(HastaDeTarifa)),
            SentidoDeTarifa?.Valor);

        var resultado = TarifaEnEdicion is int id
            ? await _cliente.ActualizarTarifaAsync(id, solicitud)
            : await _cliente.GuardarTarifaAsync(solicitud);

        if (!resultado.Exito)
        {
            await ManejarErrorAsync(resultado, "No se pudo guardar la tarifa programada.");
            return;
        }

        FormularioDeTarifaVisible = false;
        TarifaEnEdicion = null;
        MensajeDeExito = "La tarifa programada se guardó correctamente.";
        await CargarTarifasAsync();
    }

    public async Task QuitarTarifaAsync(FilaDeTarifa? fila)
    {
        if (fila is null)
        {
            return;
        }

        LimpiarMensajes();

        var resultado = await _cliente.QuitarTarifaAsync(fila.Id);
        if (!resultado.Exito)
        {
            await ManejarErrorAsync(resultado, "No se pudo quitar la tarifa programada.");
            return;
        }

        MensajeDeExito = "La tarifa programada se quitó correctamente.";
        await CargarTarifasAsync();
    }

    [RelayCommand]
    private async Task GuardarParametrosAsync()
    {
        LimpiarMensajes();

        // Se revisan los dos campos a la vez y cada error queda bajo su campo.
        ErrorDePlazo = int.TryParse(PlazoMaximoDeReserva, out var plazo) && plazo is >= 1 and <= 30
            ? string.Empty
            : "Escriba un plazo de 1 a 30 días.";
        ErrorDeAviso = int.TryParse(AvisoPrevioParaAnular, out var aviso) && aviso is >= 0 and <= 24
            ? string.Empty
            : "Escriba un aviso de 0 a 24 horas.";

        if (ErrorDePlazo.Length > 0 || ErrorDeAviso.Length > 0)
        {
            return;
        }

        var primero = await _cliente.GuardarParametroAsync(
            "plazo_maximo_reserva_dias",
            plazo.ToString(Cultura));

        if (!primero.Exito)
        {
            await ManejarErrorAsync(primero, "No se pudieron guardar los parámetros.");
            return;
        }

        var segundo = await _cliente.GuardarParametroAsync(
            "aviso_previo_horas",
            aviso.ToString(Cultura));

        if (!segundo.Exito)
        {
            await ManejarErrorAsync(segundo, "No se pudieron guardar los parámetros.");
            return;
        }

        MensajeDeExito = "Cambios guardados; quedan en la bitácora.";
    }

    [RelayCommand]
    private async Task AgregarHorarioAsync()
    {
        LimpiarMensajes();

        if (!TimeOnly.TryParseExact(NuevoHorario.Trim(), ["HH:mm", "H:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var hora))
        {
            MensajeDeError = "Escriba la hora en formato de 24 horas, por ejemplo 07:30.";
            return;
        }

        if (Horarios.Any(h => h.Hora == hora))
        {
            MensajeDeError = "Ese horario ya existe.";
            return;
        }

        var resultado = await _cliente.AgregarHorarioAsync(hora);
        if (!resultado.Exito)
        {
            await ManejarErrorAsync(resultado, "No se pudo agregar el horario.");
            return;
        }

        // Sin mensaje: el horario aparece entre los demás, en orden, y el campo queda vacío.
        NuevoHorario = string.Empty;
        await CargarParametrosAsync();
    }

    /// <summary>Lo que se avisa antes de quitar un horario: cuántos pasajes por viajar lo tienen.</summary>
    public async Task<string> AvisoDeQuitarHorarioAsync(HorarioEnLista horario)
    {
        const string inicio = "Ya no podrá elegirse en los pasajes nuevos, en ninguno de los dos sentidos. ";
        var plazo = int.TryParse(PlazoMaximoDeReserva, out var dias) ? Math.Clamp(dias, 1, 30) : 7;
        var hoy = DateOnly.FromDateTime(HoraDeLima.Ahora);
        var respuestas = await Task.WhenAll(Enumerable.Range(0, plazo + 1).Select(dia =>
            _cliente.ConsultarPasajesAsync(new FiltroDePasajes(hoy.AddDays(dia), horario.Hora, null, null, null))));
        if (respuestas.Any(respuesta => !respuesta.Exito || respuesta.Datos is null))
        {
            // Sin la cuenta exacta no se inventa un número.
            return inicio + "Los pasajes ya registrados para ese horario lo conservan; si hace falta, modifíquelos desde su detalle.";
        }

        var cantidad = respuestas
            .SelectMany(respuesta => respuesta.Datos!)
            .Count(pasaje => pasaje.GrupoId is null &&
                pasaje.FechaHoraSalida > HoraDeLima.Ahora &&
                pasaje.Estado is not (nameof(EstadoPasaje.Anulado) or nameof(EstadoPasaje.NoSePresento)));
        return inicio + cantidad switch
        {
            0 => "No hay pasajes registrados para ese horario en los próximos días.",
            1 => $"Hay 1 pasaje registrado para las {horario.Texto} en los próximos días: conserva su horario; si hace falta, modifíquelo desde su detalle.",
            _ => $"Hay {cantidad} pasajes registrados para las {horario.Texto} en los próximos días: conservan su horario; si hace falta, modifíquelos desde su detalle."
        };
    }

    public async Task QuitarHorarioAsync(HorarioEnLista? horario)
    {
        if (horario is null)
        {
            return;
        }

        LimpiarMensajes();

        var resultado = await _cliente.QuitarHorarioAsync(horario.Hora);
        if (!resultado.Exito)
        {
            await ManejarErrorAsync(resultado, "No se pudo quitar el horario.");
            return;
        }

        await CargarParametrosAsync();
    }

    [RelayCommand]
    private void GuardarImpresora()
    {
        if (string.IsNullOrWhiteSpace(Impresora))
        {
            ImpresoraLista = false;
            MensajeDeLaImpresora = "Elija la impresora de etiquetas.";
            return;
        }

        ConfiguracionElegida().Guardar();
        ImpresoraLista = true;
        MensajeDeLaImpresora = $"La configuración de «{Impresora.Trim()}» se guardó en este equipo.";
    }

    /// <summary>Celular: deja de imprimir (sin impresora elegida, como antes).</summary>
    [RelayCommand]
    private void QuitarImpresora()
    {
        new ConfiguracionDeImpresora(string.Empty, AnchoDelPapel == "80 mm" ? AnchoDePapel.Mm80 : AnchoDePapel.Mm57).Guardar();
        _quitandoImpresora = true;
        Impresora = null;
        _quitandoImpresora = false;
        ImpresoraLista = true;
        MensajeDeLaImpresora = "Este celular ya no imprime boletos. Elija una impresora para volver a imprimir.";
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task ImprimirPruebaAsync()
    {
        if (_impresion is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(Impresora))
        {
            ImpresoraLista = false;
            MensajeDeLaImpresora = "Elija la impresora de etiquetas.";
            return;
        }

        ProbandoImpresora = true;
        try
        {
            // La prueba usa lo elegido en pantalla y, si sale, lo deja guardado (CDU-21).
            var configuracion = ConfiguracionElegida();
            var resultado = await _impresion.ImprimirPruebaAsync(configuracion);
            ImpresoraLista = resultado.Impreso;
            MensajeDeLaImpresora = resultado.Codigo.Length > 0
                ? $"[{resultado.Codigo}] {resultado.Mensaje}"
                : resultado.Mensaje;

            if (resultado.Impreso)
            {
                configuracion.Guardar();
            }
        }
        finally
        {
            ProbandoImpresora = false;
        }
    }

    public void SeleccionarTarifa(FilaDeTarifa fila)
    {
        foreach (var candidata in TarifasProgramadas)
        {
            candidata.EstaSeleccionada = ReferenceEquals(candidata, fila);
        }

        TarifaSeleccionada = fila;
        OnPropertyChanged(nameof(TieneTarifaSeleccionada));
    }

    public async Task CerrarSesionAsync()
    {
        _cliente.CerrarSesion();
        await _navegacion.IrAlInicioDeSesionAsync();
    }

    partial void OnPestanaSeleccionadaChanged(int value)
    {
        OnPropertyChanged(nameof(EsPestanaTarifas));
        OnPropertyChanged(nameof(EsPestanaCuentas));
        OnPropertyChanged(nameof(EsPestanaEquipo));
    }

    partial void OnTarifaSeleccionadaChanged(FilaDeTarifa? value) =>
        OnPropertyChanged(nameof(TieneTarifaSeleccionada));

    partial void OnMensajeDeErrorChanged(string value) =>
        OnPropertyChanged(nameof(HayMensajeDeError));

    partial void OnMensajeDeExitoChanged(string value) =>
        OnPropertyChanged(nameof(HayMensajeDeExito));

    private async Task CargarTarifasAsync()
    {
        var resultado = await _cliente.ObtenerTarifasAsync();

        if (!resultado.Exito || resultado.Datos is null)
        {
            await ManejarErrorAsync(resultado, "No se pudieron consultar las tarifas.");
            return;
        }

        var regularIda = resultado.Datos
            .Where(tarifa => tarifa.Vigencia is null)
            .FirstOrDefault(tarifa =>
                string.Equals(tarifa.Sentido, nameof(Sentido.HuancayoIca), StringComparison.OrdinalIgnoreCase));

        var regularVuelta = resultado.Datos
            .Where(tarifa => tarifa.Vigencia is null)
            .FirstOrDefault(tarifa =>
                string.Equals(tarifa.Sentido, nameof(Sentido.IcaHuancayo), StringComparison.OrdinalIgnoreCase));

        TarifaRegularIda = regularIda?.Importe.ToString("0.00", Cultura) ?? string.Empty;
        TarifaRegularVuelta = regularVuelta?.Importe.ToString("0.00", Cultura) ?? string.Empty;

        var seleccionada = TarifaSeleccionada?.Id;
        TarifasProgramadas.Clear();

        var indice = 0;
        foreach (var tarifa in resultado.Datos
            .Where(tarifa => tarifa.Vigencia is not null)
            .OrderBy(tarifa => tarifa.Vigencia!.Desde))
        {
            TarifasProgramadas.Add(new FilaDeTarifa(tarifa, indice++));
        }

        TarifaSeleccionada = TarifasProgramadas.FirstOrDefault(fila => fila.Id == seleccionada);
        OnPropertyChanged(nameof(TieneTarifaSeleccionada));
    }

    private async Task CargarParametrosAsync()
    {
        var resultado = await _cliente.ObtenerParametrosAsync();

        if (!resultado.Exito || resultado.Datos is null)
        {
            await ManejarErrorAsync(resultado, "No se pudieron consultar los parámetros.");
            return;
        }

        var parametros = resultado.Datos.ToDictionary(
            parametro => parametro.Nombre,
            parametro => parametro.Valor,
            StringComparer.OrdinalIgnoreCase);

        PlazoMaximoDeReserva = parametros.GetValueOrDefault("plazo_maximo_reserva_dias", "7");
        AvisoPrevioParaAnular = parametros.GetValueOrDefault("aviso_previo_horas", "3");

        PonerMontos(parametros);

        Horarios.Clear();

        if (parametros.TryGetValue("horarios_salida", out var horarios))
        {
            foreach (var texto in horarios
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(texto => texto.Trim()))
            {
                if (TimeOnly.TryParseExact(texto, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var hora))
                {
                    Horarios.Add(new HorarioEnLista(hora));
                }
            }
        }
    }

    private async Task CargarEstadoDeCopiaAsync()
    {
        var resultado = await _cliente.ObtenerEstadoDeCopiaAsync();

        if (!resultado.Exito || resultado.Datos is null)
        {
            EstadoDeLaCopia = "No se pudo consultar el estado de la copia de seguridad.";
            return;
        }

        EstadoDeLaCopia = DescribirCopia(resultado.Datos);
    }

    private async Task GuardarTarifaRegularAsync(Sentido sentido, string texto)
    {
        LimpiarMensajes();

        if (!TryParseImporte(texto, out var importe) || importe <= 0)
        {
            MensajeDeError = "Escriba un importe mayor que cero.";
            return;
        }

        var resultado = await _cliente.FijarTarifaRegularAsync(sentido, importe);
        if (!resultado.Exito)
        {
            await ManejarErrorAsync(resultado, "No se pudo fijar la tarifa regular.");
            return;
        }

        var descripcion = sentido == Sentido.HuancayoIca ? "Huancayo → Ica" : "Ica → Huancayo";
        MensajeDeExito = $"Tarifa regular {descripcion}: S/ {importe.ToString("N2", CultureInfo.InvariantCulture)}. Se aplica a los pasajes nuevos.";
        await CargarTarifasAsync();
    }

    private static string DescribirCopia(EstadoDelRespaldo estado)
    {
        if (estado.FechaHoraUltimaCopia is not DateTime fecha)
        {
            return "Aún no se guardó ninguna copia de los datos.";
        }

        var local = fecha;
        var cuando = $"{local.ToString("dddd", Cultura)} {local.ToString("dd/MM/yyyy, HH:mm", Cultura)}";

        return estado.UltimaCopiaCorrecta
            ? $"Última copia: {cuando}. Se guardó bien."
            : $"Última copia: {cuando}. No se pudo guardar.";
    }

    private static bool TryParseImporte(string texto, out decimal importe) =>
        decimal.TryParse(texto, NumberStyles.Number, Cultura, out importe) ||
        decimal.TryParse(texto, NumberStyles.Number, CultureInfo.InvariantCulture, out importe);

    private void LimpiarMensajes()
    {
        MensajeDeError = string.Empty;
        MensajeDeExito = string.Empty;
    }

    private async Task ManejarErrorAsync(ResultadoDeLaApi resultado, string mensajePredeterminado)
    {
        if (resultado.SesionExpirada)
        {
            _cliente.CerrarSesion();
            await _navegacion.IrAlInicioDeSesionAsync();
            return;
        }

        MensajeDeError = resultado.SinPermiso
            ? "No tiene permiso para realizar esta operación."
            : resultado.Errores.FirstOrDefault()?.Mensaje ?? mensajePredeterminado;
    }

    // En Windows, el Picker deja su selección en null mientras carga la lista: se conserva la anterior.
    partial void OnSentidoDeTarifaChanged(OpcionDeSentido? oldValue, OpcionDeSentido newValue)
    {
        if (newValue is null && oldValue is not null)
        {
            SentidoDeTarifa = oldValue;
        }
    }
}

public sealed class OpcionDeSentido
{
    public OpcionDeSentido(Sentido? valor, string nombre)
    {
        Valor = valor;
        Nombre = nombre;
    }

    public Sentido? Valor { get; }

    public string Nombre { get; }

    public override string ToString() => Nombre;
}

public sealed class FilaDeTarifa
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-PE");

    public FilaDeTarifa(DatosDeTarifa datos, int indice)
    {
        Id = datos.Id;
        Nombre = datos.Nombre ?? "(Sin nombre)";
        Importe = datos.Importe;
        Desde = datos.Vigencia?.Desde ?? DateOnly.FromDateTime(DateTime.Today);
        Hasta = datos.Vigencia?.Hasta ?? Desde;
        Sentido = datos.Sentido ?? string.Empty;
        FijadaPor = datos.FijadaPor;
        EsAlterna = indice % 2 == 1;
    }

    public int Id { get; }

    public string Nombre { get; }

    public decimal Importe { get; }

    public DateOnly Desde { get; }

    public DateOnly Hasta { get; }

    public string Sentido { get; }

    public string FijadaPor { get; }

    public bool EsAlterna { get; }

    public bool EstaSeleccionada { get; set; }

    public string TextoImporte => $"S/ {Importe.ToString("N2", Cultura)}";

    public string TextoDesde => Desde.ToString("dd / MM / yyyy", Cultura);

    public string TextoHasta => Hasta.ToString("dd / MM / yyyy", Cultura);

    public string TextoSentido => Sentido switch
    {
        nameof(Dominio.Enums.Sentido.HuancayoIca) => "Huancayo → Ica",
        nameof(Dominio.Enums.Sentido.IcaHuancayo) => "Ica → Huancayo",
        _ => "Ambos"
    };
}

public sealed class HorarioEnLista
{
    public HorarioEnLista(TimeOnly hora) => Hora = hora;

    public TimeOnly Hora { get; }

    public string Texto => Hora.ToString("HH:mm", CultureInfo.InvariantCulture);

    public override string ToString() => Texto;
}
