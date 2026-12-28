using CommunityToolkit.Mvvm.ComponentModel;
using Kataleya.Contratos;
using Kataleya.Dominio.Enums;
using Kataleya.Escritorio.Features.Comun;

namespace Kataleya.Escritorio.Features.RegistroDePasaje;

public sealed class OpcionDeSentido
{
    public OpcionDeSentido(Sentido valor, string nombre)
    {
        Valor = valor;
        Nombre = nombre;
    }

    public Sentido Valor { get; }

    public string Nombre { get; }

    public string Origen => Nombre.Split('→')[0].Trim();

    public string Destino => Nombre.Split('→')[^1].Trim();
}

/// <summary>Error con código que el diseño muestra en un diálogo (p. ej. «[VAL-02] No se guardó el pasaje»).</summary>
public sealed record SolicitudDeDialogo(string Codigo, string Titulo, string Mensaje, bool ConReintento = false)
{
    public string TituloCompleto => $"[{Codigo}] {Titulo}";
}

public sealed class OpcionDeHora : IOpcionDeLista
{
    public OpcionDeHora(TimeOnly hora, int? asientosLibres = null, bool yaSalio = false)
    {
        Hora = hora;
        AsientosLibres = asientosLibres;
        YaSalio = yaSalio;
    }

    public TimeOnly Hora { get; }

    /// <summary>Nulo cuando no se leyeron los horarios del día (sin conexión o registro diferido).</summary>
    public int? AsientosLibres { get; }

    public bool YaSalio { get; }

    public bool SePuedeElegir => !YaSalio;

    /// <summary>La segunda línea de la opción en el celular: el periodo y los asientos libres.</summary>
    public string? Detalle => YaSalio
        ? "Ya salió"
        : AsientosLibres is int libres ? $"{Periodo} · {libres} {(libres == 1 ? "libre" : "libres")}" : Periodo;

    /// <summary>Como se ve en la lista: «10:00 · 3 libres» o «06:00 · Ya salió» (RP-4 y RP-5).</summary>
    public string TextoDeLaLista => YaSalio
        ? $"{Texto} · Ya salió"
        : AsientosLibres is int libres
            ? $"{Texto} · {libres} {(libres == 1 ? "libre" : "libres")}"
            : Texto;

    public string Texto => Hora.ToString("HH:mm");

    // Periodo del día con el que el diseño acompaña cada horario (Temprano, Mañana, …).
    public string Periodo =>
        Hora.Hour < 6 ? "Madrugada" :
        Hora.Hour < 9 ? "Temprano" :
        Hora.Hour < 12 ? "Mañana" :
        Hora.Hour < 15 ? "Mediodía" :
        Hora.Hour < 18 ? "Tarde" : "Noche";

    public string TextoConPeriodo => $"{Texto}   {Periodo}";
}

public sealed class OpcionDeTipoDocumento
{
    public OpcionDeTipoDocumento(TipoDocumento valor, string nombre)
    {
        Valor = valor;
        Nombre = nombre;
    }

    public TipoDocumento Valor { get; }

    public string Nombre { get; }
}

public sealed class OpcionDeTipoDeRegistro
{
    public OpcionDeTipoDeRegistro(bool esVenta, string nombre)
    {
        EsVenta = esVenta;
        Nombre = nombre;
    }

    public bool EsVenta { get; }

    public string Nombre { get; }
}

public sealed class OpcionDeMedioPago
{
    public OpcionDeMedioPago(MedioPago valor, string nombre)
    {
        Valor = valor;
        Nombre = nombre;
    }

    public MedioPago Valor { get; }

    public string Nombre { get; }
}

public sealed class UnidadEnMapa
{
    public UnidadEnMapa(DatosDeUnidad unidad) => Datos = unidad;

    public DatosDeUnidad Datos { get; }

    public long Id => Datos.Id;

    public short TipoVehiculoId => Datos.TipoVehiculoId;

    public string Texto =>
        $"Unidad {Datos.Numero} · {MinusculaInicial(Datos.TipoVehiculoNombre)}";

    // Para la lista de unidades disponibles del registro.
    public string Titulo => $"Unidad {Datos.Numero}";

    public string Vehiculo => Datos.TipoVehiculoNombre;

    public int Ocupados => Datos.Asientos.Count(asiento => asiento.Ocupado);

    public int Libres => Datos.CantidadAsientos - Ocupados;

    public string TextoOcupacion =>
        $"{Datos.TipoVehiculoNombre} · {Libres} de {Datos.CantidadAsientos} asientos libres";

    // Solo se elimina una unidad ya abierta (Id > 0) y sin pasajeros. La Web API además
    // revisa los pasajes anulados y que la salida no haya pasado.
    public bool SePuedeEliminar => Id > 0 && Ocupados == 0;

    private static string MinusculaInicial(string? texto) =>
        string.IsNullOrEmpty(texto) ? string.Empty : char.ToLowerInvariant(texto[0]) + texto[1..];

    public override string ToString() => Texto;
}

public sealed class FilaDeAsientos
{
    public FilaDeAsientos(IReadOnlyList<CeldaDeAsiento> celdas) => Celdas = celdas;

    public IReadOnlyList<CeldaDeAsiento> Celdas { get; }
}

public sealed partial class CeldaDeAsiento : ObservableObject
{
    public int? Numero { get; init; }

    public bool EsConductor { get; init; }

    public bool EsPasillo { get; init; }

    public bool EsAsiento => Numero is not null;

    [ObservableProperty]
    private bool estaOcupado;

    [ObservableProperty]
    private bool estaSeleccionado;

    /// <summary>El asiento que hoy ocupa el pasaje (IU-P05 cambiar asiento: «Actual»).</summary>
    [ObservableProperty]
    private bool esElActual;

    public string Texto => EsConductor ? "C" : Numero?.ToString() ?? string.Empty;

    public string Descripcion =>
        EsConductor
            ? "Conductor"
            : Numero is int numero
                ? $"Asiento {numero}"
                : "Pasillo";
}
