using CommunityToolkit.Mvvm.ComponentModel;
using Kataleya.Contratos.Configuracion;

namespace Kataleya.Escritorio.Features.RegistroDePasaje;

public sealed partial class IntegranteAdicional : ObservableObject
{
    public IntegranteAdicional(
        int numero,
        IReadOnlyList<OpcionDeTipoDocumento> tiposDeDocumento)
    {
        Numero = numero;
        TiposDeDocumento = tiposDeDocumento;
        TipoDocumentoSeleccionado = tiposDeDocumento[0];
    }

    [ObservableProperty]
    private int numero;

    [ObservableProperty]
    private string nombre = string.Empty;

    [ObservableProperty]
    private OpcionDeTipoDocumento tipoDocumentoSeleccionado;

    [ObservableProperty]
    private string numeroDocumento = string.Empty;

    [ObservableProperty]
    private string error = string.Empty;

    /// <summary>El responsable ocupa la fila 1 de la tabla del diseño; los demás, desde la 2.</summary>
    public string TextoDocumento =>
        string.IsNullOrWhiteSpace(NumeroDocumento)
            ? string.Empty
            : $"{TipoDocumentoSeleccionado?.Nombre} {NumeroDocumento.Trim()}";

    partial void OnNumeroDocumentoChanged(string value) => OnPropertyChanged(nameof(TextoDocumento));

    public IReadOnlyList<OpcionDeTipoDocumento> TiposDeDocumento { get; }

    /// <summary>Pasaje que ya tiene el integrante en un grupo guardado; nulo si se agrega al modificarlo.</summary>
    public long? PasajeId { get; init; }

    /// <summary>Al modificar un grupo guardado no se quitan integrantes (RF-31): solo los recién agregados.</summary>
    public bool SePuedeQuitar => PasajeId is null;

    // En Windows, el Picker deja su selección en null mientras carga la lista: se conserva la anterior.
    partial void OnTipoDocumentoSeleccionadoChanged(OpcionDeTipoDocumento? oldValue, OpcionDeTipoDocumento newValue)
    {
        if (newValue is null && oldValue is not null)
        {
            TipoDocumentoSeleccionado = oldValue;
            return;
        }

        OnPropertyChanged(nameof(TextoDocumento));
    }
}

/// <summary>
/// Unidad del grupo. En el diseño cada unidad tiene su selector de vehículo («Minivan · 8 asientos»),
/// así que el tipo se puede cambiar; el modelo pregunta antes si el cambio deja sitio para todos.
/// </summary>
public sealed partial class UnidadDelGrupoVisible : ObservableObject
{
    private bool _restaurando;

    public UnidadDelGrupoVisible(
        int numero,
        DatosDeTipoDeVehiculo tipo,
        IReadOnlyList<OpcionDeVehiculo>? opciones = null)
    {
        Numero = numero;
        Opciones = opciones ?? [new OpcionDeVehiculo(tipo)];
        opcionSeleccionada = Opciones.FirstOrDefault(opcion => opcion.Tipo.Id == tipo.Id) ?? new OpcionDeVehiculo(tipo);
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Texto))]
    private int numero;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TipoVehiculoId))]
    [NotifyPropertyChangedFor(nameof(Vehiculo))]
    [NotifyPropertyChangedFor(nameof(CantidadAsientos))]
    [NotifyPropertyChangedFor(nameof(Texto))]
    [NotifyPropertyChangedFor(nameof(TextoAsientos))]
    private OpcionDeVehiculo opcionSeleccionada;

    public IReadOnlyList<OpcionDeVehiculo> Opciones { get; }

    /// <summary>Lo asigna el modelo de la pantalla: devuelve false si el cambio no se permite (VAL-04).</summary>
    public Func<UnidadDelGrupoVisible, DatosDeTipoDeVehiculo, bool>? PuedeCambiarA { get; set; }

    public event EventHandler? TipoCambiado;

    public bool EsPrimera => Numero == 1;

    public bool SePuedeQuitar => Numero > 1;

    public short TipoVehiculoId => OpcionSeleccionada.Tipo.Id;

    public string Vehiculo => OpcionSeleccionada.Tipo.Nombre;

    public int CantidadAsientos => OpcionSeleccionada.Tipo.CantidadDeAsientos;

    public string Texto => $"Unidad {Numero} · {Vehiculo}";

    public string TextoAsientos => $"{CantidadAsientos} asientos";

    partial void OnNumeroChanged(int value)
    {
        OnPropertyChanged(nameof(EsPrimera));
        OnPropertyChanged(nameof(SePuedeQuitar));
    }

    partial void OnOpcionSeleccionadaChanged(OpcionDeVehiculo? oldValue, OpcionDeVehiculo newValue)
    {
        if (_restaurando)
        {
            return;
        }

        // En Windows el Picker deja la selección en null al cargar; y un cambio rechazado vuelve atrás.
        if (oldValue is not null &&
            (newValue is null || (PuedeCambiarA is not null && !PuedeCambiarA(this, newValue.Tipo))))
        {
            _restaurando = true;
            OpcionSeleccionada = oldValue;
            _restaurando = false;
            return;
        }

        TipoCambiado?.Invoke(this, EventArgs.Empty);
    }

    public override string ToString() => Texto;
}

public sealed class OpcionDeVehiculo
{
    public OpcionDeVehiculo(DatosDeTipoDeVehiculo tipo)
    {
        Tipo = tipo;
    }

    public DatosDeTipoDeVehiculo Tipo { get; }

    /// <summary>Como en el diseño: «Minivan · 8 asientos».</summary>
    public string Texto
    {
        get
        {
            var nombre = Tipo.Nombre;
            var corte = nombre.IndexOf(" de ", StringComparison.OrdinalIgnoreCase);
            var clase = corte > 0 ? nombre[..corte] : nombre;
            return $"{clase} · {Tipo.CantidadDeAsientos} asientos";
        }
    }

    public override string ToString() => Texto;
}
