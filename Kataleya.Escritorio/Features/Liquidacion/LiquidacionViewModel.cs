using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kataleya.Cliente;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;
using Kataleya.Escritorio.Features.Comun;
using Kataleya.Escritorio.Servicios;

namespace Kataleya.Escritorio.Features.Liquidacion;

/// <summary>IU-P15: lo cobrado por la agencia menos la comisión, y cómo se entrega (CDU-32).</summary>
public sealed partial class LiquidacionViewModel : ModuloViewModel
{
    private UnidadPorLiquidar? _unidad;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayDatos))]
    [NotifyPropertyChangedFor(nameof(Titulo))]
    [NotifyPropertyChangedFor(nameof(Subtitulo))]
    [NotifyPropertyChangedFor(nameof(Efectivo))]
    [NotifyPropertyChangedFor(nameof(Yape))]
    [NotifyPropertyChangedFor(nameof(Plin))]
    [NotifyPropertyChangedFor(nameof(TotalCobrado))]
    [NotifyPropertyChangedFor(nameof(EtiquetaDeComision))]
    [NotifyPropertyChangedFor(nameof(Comision))]
    [NotifyPropertyChangedFor(nameof(EtiquetaDeDiferencia))]
    [NotifyPropertyChangedFor(nameof(Diferencia))]
    [NotifyPropertyChangedFor(nameof(ElConductorDebe))]
    [NotifyPropertyChangedFor(nameof(HayEntrega))]
    [NotifyPropertyChangedFor(nameof(ConDosMedios))]
    [NotifyPropertyChangedFor(nameof(TextoDelSegundo))]
    private PreparacionDeLiquidacion? datos;

    /// <summary>Efectivo, Yape, Plin o «Dos medios».</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConDosMedios))]
    private int medio;

    /// <summary>Efectivo y Yape, Efectivo y Plin, o Yape y Plin.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EtiquetaDelPrimero))]
    [NotifyPropertyChangedFor(nameof(TextoDelSegundo))]
    private int combinacion;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoDelSegundo))]
    private string montoDelPrimero = string.Empty;

    public LiquidacionViewModel(ClienteApi cliente, INavegacion navegacion, IDialogos dialogos)
        : base(cliente, navegacion, dialogos)
    {
    }

    public ObservableCollection<FilaDeTabla> Filas { get; } = [];

    /// <summary>Solo en el celular: las unidades de hoy que ya se liquidaron.</summary>
    public ObservableCollection<FilaDeTabla> Liquidadas { get; } = [];

    public bool ConLiquidadas { get; set; }

    public bool HayDatos => Datos is not null;

    public string Titulo => Datos is null
        ? "Elija una unidad"
        : $"Unidad {Datos.Numero} de las {Formato.Hora(Datos.FechaHoraSalida)} · {Formato.Ruta(_unidad?.Sentido)}";

    public string Subtitulo => _unidad is null ? string.Empty : ConductorDe(_unidad);

    public string Efectivo => Formato.Soles(Datos?.CobradoEfectivo ?? 0);

    public string Yape => Formato.Soles(Datos?.CobradoYape ?? 0);

    public string Plin => Formato.Soles(Datos?.CobradoPlin ?? 0);

    public string TotalCobrado => Formato.Soles(
        (Datos?.CobradoEfectivo ?? 0) + (Datos?.CobradoYape ?? 0) + (Datos?.CobradoPlin ?? 0));

    public string EtiquetaDeComision => Datos is null
        ? "Comisión"
        : $"Comisión: {Formato.Pasajeros(Datos.CantidadPasajeros)} × {Formato.Soles(Datos.ComisionPorPasajero)}";

    public string Comision => $"− {Formato.Soles(Datos?.Comision ?? 0)}";

    public bool ElConductorDebe => Datos?.Diferencia < 0;

    public string EtiquetaDeDiferencia => ElConductorDebe ? "El conductor debe" : "A entregar al conductor";

    public string Diferencia => Formato.Soles(Math.Abs(Datos?.Diferencia ?? 0));

    public bool HayEntrega => Datos?.Diferencia > 0;

    public bool ConDosMedios => HayEntrega && Medio == 3;

    private string[] Par => Medios.Todos[3 + Math.Max(0, Combinacion)].Split(" y ");

    public string EtiquetaDelPrimero => $"Monto en {Par[0]}";

    public string TextoDelSegundo =>
        Formato.LeerMonto(MontoDelPrimero, out var primero) && Datos?.Diferencia > primero
            ? $"En {Par[1]}: {Formato.Soles(Datos.Diferencia - primero)}"
            : $"El resto va en {Par[1]}.";

    protected override async Task LeerAsync()
    {
        if (await DatosAsync(Cliente.ObtenerPorLiquidarAsync(), "No se pudieron leer las unidades por liquidar.") is not { } lista)
        {
            return;
        }

        var anterior = _unidad?.UnidadId;
        Reemplazar(Filas, lista
            .OrderBy(u => u.FechaHoraSalida)
            .ThenBy(u => u.Numero)
            .Select(u => new FilaDeTabla(
                u,
                $"{(u.FechaHoraSalida.Date == HoraDeLima.Ahora.Date ? string.Empty : u.FechaHoraSalida.ToString("dd/MM ", CultureInfo.InvariantCulture))}" +
                $"{Formato.Hora(u.FechaHoraSalida)} · Unidad {u.Numero}",
                ConductorDe(u),
                u.PasajerosAlSalir.ToString(CultureInfo.InvariantCulture),
                new Celda("Por liquidar", Tono.Ambar))));
        if (ConLiquidadas)
        {
            await LeerLiquidadasAsync(lista);
        }

        await MostrarAsync(Filas.FirstOrDefault(f => ((UnidadPorLiquidar)f.Dato).UnidadId == anterior) ?? Filas.FirstOrDefault());
    }

    // Una unidad que ya salió hoy y no está por liquidar es que se liquidó.
    private async Task LeerLiquidadasAsync(List<UnidadPorLiquidar> porLiquidar)
    {
        if (await DatosAsync(Cliente.ObtenerSalidasDelDiaAsync(), "No se pudieron leer las unidades liquidadas hoy.") is not { } salidas)
        {
            return;
        }

        Reemplazar(Liquidadas, salidas
            .Where(s => s.FechaHoraSalidaReal is not null && s.ConductorId is not null &&
                s.Estado is EstadoUnidadDeSalida.EnViaje or EstadoUnidadDeSalida.Llego &&
                porLiquidar.All(u => u.UnidadId != s.Id))
            .OrderBy(s => s.FechaHoraSalida)
            .ThenBy(s => s.Numero)
            .Select(s => new FilaDeTabla(
                s,
                $"{Formato.Hora(s.FechaHoraSalida)} · Unidad {s.Numero}",
                s.VehiculoPlaca is null ? s.Conductor ?? "—" : $"{s.Conductor} — {s.VehiculoPlaca}",
                Formato.Pasajeros(s.PasajerosAlSalir ?? s.Pasajeros),
                new Celda("Liquidado", Tono.Verde),
                Formato.Ruta(s.Sentido))));
    }

    public async Task ElegirAsync(FilaDeTabla fila)
    {
        MensajeDeError = string.Empty;
        MensajeDeExito = string.Empty;
        await MostrarAsync(fila);
    }

    private async Task MostrarAsync(FilaDeTabla? fila)
    {
        Marcar(Filas, fila);
        var unidad = fila?.Dato as UnidadPorLiquidar;
        _unidad = unidad;
        Datos = null;
        MontoDelPrimero = string.Empty;
        if (unidad is null)
        {
            return;
        }

        var leidos = await DatosAsync(Cliente.PrepararLiquidacionAsync(unidad.UnidadId), "No se pudo calcular la liquidación.");
        // Si mientras tanto se eligió otra unidad, esta respuesta ya no va.
        if (ReferenceEquals(_unidad, unidad))
        {
            Datos = leidos;
        }
    }

    private static string ConductorDe(UnidadPorLiquidar u) =>
        u.VehiculoPlaca is null ? u.Conductor : $"{u.Conductor} — {u.VehiculoPlaca}";

    [RelayCommand]
    private async Task GuardarLiquidacionAsync()
    {
        if (Datos is not { } d)
        {
            return;
        }

        var indice = Medio == 3 ? 3 + Combinacion : Medio;
        if (Medios.Repartir(indice, d.Diferencia, MontoDelPrimero, out var pagos) is string falta)
        {
            MensajeDeExito = string.Empty;
            MensajeDeError = falta;
            return;
        }

        var como = pagos.Count == 0
            ? ElConductorDebe
                ? $"{d.Conductor} debe {Diferencia} a la agencia."
                : "No hay nada que entregar."
            : $"Se entrega a {d.Conductor}: {string.Join(" y ", pagos.Select(p => $"{Formato.Soles(p.Importe)} en {p.Medio}"))}.";
        if (!await Dialogos.ConfirmarAccionAsync(
                "¿Guardar la liquidación?",
                $"{como} Una vez guardada, no cambia.",
                "Sí, guardar",
                "No, volver",
                "IconoDinero"))
        {
            return;
        }

        await GuardarAsync(
            async () => await Cliente.LiquidarAsync(d.UnidadId, pagos),
            "No se pudo guardar la liquidación.",
            $"Liquidación guardada: Unidad {d.Numero} de las {Formato.Hora(d.FechaHoraSalida)}.");
    }
}
