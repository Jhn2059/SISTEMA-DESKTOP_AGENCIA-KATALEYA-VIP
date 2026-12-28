using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Kataleya.Contratos;
using Microsoft.Maui.Controls.Shapes;

namespace Kataleya.Escritorio.Features.ListaDePasajes;

public sealed class OpcionDeFiltro
{
    public OpcionDeFiltro(string valor, string texto)
    {
        Valor = valor;
        Texto = texto;
    }

    public string Valor { get; }

    public string Texto { get; }

    public override string ToString() => Texto;
}

public sealed partial class FilaDePasaje : ObservableObject
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-PE");

    public FilaDePasaje(DatosDePasaje datos, int integrantes)
    {
        Datos = datos;
        Integrantes = integrantes;
        EstadoClave = datos.Estado;
        // Un grupo no se anula: se cancela.
        EstadoTexto = datos.GrupoId is not null && datos.Estado == "Anulado" ? "Cancelado" : TraducirEstado(datos.Estado);
        IconoEstado = Icono(datos.Estado switch
        {
            "Pagado" => "IconoCheckCirculo",
            "ReservadoConAdelanto" => "IconoBilletera",
            "Anulado" => "IconoProhibido",
            "NoSePresento" => "IconoPersonaX",
            _ => "IconoReloj"
        });
    }

    public DatosDePasaje Datos { get; }

    public long Id => Datos.Id;

    public long? GrupoId => Datos.GrupoId;

    public bool EsGrupo => Datos.GrupoId is not null && !string.IsNullOrWhiteSpace(Datos.CodigoDeGrupo);

    public int Integrantes { get; }

    public bool MostrarIntegrantes => EsGrupo && Integrantes > 0;

    public bool MostrarAsientoIndividual => !EsGrupo;

    public string TextoIntegrantes => $"+{Integrantes}";

    /// <summary>
    /// Punto 30: pagado, con el boleto todavía sin imprimir (se pagó en el celular o falló la
    /// impresora). La fila crece para mostrar la marca debajo de «Pagado».
    /// </summary>
    public bool BoletoPorImprimir =>
        Datos.Estado == "Pagado" && Datos.Boleto is { FechaHoraImpresion: null };

    public double AltoDeFila => BoletoPorImprimir ? 58 : 40;

    public string FechaTexto
    {
        get
        {
            var fecha = Datos.FechaHoraSalida.Date;
            var hoy = DateTime.Today;

            return fecha == hoy
                ? "Hoy"
                : fecha == hoy.AddDays(1)
                    ? "Mañana"
                    : fecha.ToString("dd/MM", Cultura);
        }
    }

    public string HoraTexto => Datos.FechaHoraSalida.ToString("HH:mm", Cultura);

    public string Nombre => Datos.NombrePasajero;

    public string Documento => Datos.NumeroDocumento;

    public string Destino => Datos.Destino;

    public string TextoAsiento => EsGrupo
        ? $"Grupo {Datos.CodigoDeGrupo}"
        : $"N.º {Datos.NumeroAsiento}";

    public string ImporteTexto => FormatearSoles(Datos.Importe);

    public string SaldoTexto => EstadoClave == "Anulado"
        ? "—"
        : FormatearSoles(Datos.Saldo);

    public string Emisor => Datos.Emisor;

    public string EstadoClave { get; }

    public string EstadoTexto { get; }

    public Geometry? IconoDeSalida => Icono(Datos.FechaHoraSalida.Hour switch
    {
        < 5 => "IconoLuna",
        < 9 => "IconoAmanecer",
        < 12 => "IconoSolMedio",
        < 15 => "IconoSol",
        < 19 => "IconoAtardecer",
        _ => "IconoLuna"
    });

    public Geometry? IconoEstado { get; }

    [ObservableProperty]
    private bool estaSeleccionado;

    [ObservableProperty]
    private bool esAlterna;

    private static string TraducirEstado(string estado) => estado switch
    {
        "Reservado" => "Reservado",
        "ReservadoConAdelanto" => "Reservado con adelanto",
        "Pagado" => "Pagado",
        "Anulado" => "Anulado",
        "NoSePresento" => "No se presentó",
        _ => estado
    };

    private static string FormatearSoles(decimal valor) =>
        $"S/ {valor.ToString("N2", Cultura)}";

    private static Geometry? Icono(string clave)
    {
        if (Application.Current?.Resources.TryGetValue(clave, out var valor) == true)
        {
            return valor as Geometry;
        }

        return null;
    }
}
