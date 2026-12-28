using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Kataleya.Cliente;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;
using Kataleya.Escritorio.Features.Comun;
using Kataleya.Escritorio.Servicios;

namespace Kataleya.Escritorio.Features.Turnos;

/// <summary>IU-P13: las colas de Huancayo e Ica, por orden de llegada, y «Ausente» (CDU-26 y CDU-27).</summary>
public sealed partial class TurnosViewModel : ModuloViewModel
{
    [ObservableProperty]
    private string notaDeHuancayo = string.Empty;

    [ObservableProperty]
    private string notaDeIca = string.Empty;

    /// <summary>En el celular cada cola lleva la misma nota, con su hora.</summary>
    [ObservableProperty]
    private string notaDeIcaEnElCelular = string.Empty;

    public TurnosViewModel(ClienteApi cliente, INavegacion navegacion, IDialogos dialogos)
        : base(cliente, navegacion, dialogos)
    {
    }

    public ObservableCollection<FilaDeTabla> Huancayo { get; } = [];

    public ObservableCollection<FilaDeTabla> Ica { get; } = [];

    protected override async Task LeerAsync()
    {
        var turnos = DatosAsync(Cliente.ObtenerTurnosAsync(), "No se pudieron leer los turnos.");
        var parametros = Cliente.ObtenerParametrosAsync();
        var vehiculos = Cliente.ObtenerVehiculosAsync();
        var tipos = Cliente.ObtenerTiposDeVehiculoAsync();
        await Task.WhenAll(turnos, parametros, vehiculos, tipos);

        var valores = (await parametros).Datos ?? [];
        string Limite(string nombre) =>
            valores.FirstOrDefault(p => p.Nombre == nombre)?.Valor is { Length: > 0 } hora ? $"Hora límite: {hora.TrimStart('0')}. " : string.Empty;
        NotaDeHuancayo = Limite("hora_limite_huancayo") + "Después, el turno entra al final, «Fuera de hora».";
        NotaDeIca = Limite("hora_limite_ica") + "Las fotos del turno se borran a los 7 días.";

        NotaDeIcaEnElCelular = Limite("hora_limite_ica") + "Después, el turno entra al final, «Fuera de hora».";

        if (await turnos is not { } lista)
        {
            return;
        }

        // Sin el padrón, la cola se muestra igual, solo con la placa.
        var nombres = ((await tipos).Datos ?? []).ToDictionary(t => t.Id, t => t.Nombre);
        var descripciones = ((await vehiculos).Datos ?? []).ToDictionary(
            v => v.Placa,
            v => $"{v.Placa} · {nombres.GetValueOrDefault(v.TipoVehiculoId, "vehículo")} · {Formato.Titular(v.Titular)}");
        Reemplazar(Huancayo, FilasDe(lista, "Huancayo", descripciones));
        Reemplazar(Ica, FilasDe(lista, "Ica", descripciones));
    }

    private IEnumerable<FilaDeTabla> FilasDe(
        IEnumerable<TurnoListado> turnos,
        string sede,
        Dictionary<string, string> vehiculos) => turnos
        .Where(t => string.Equals(t.Sede, sede, StringComparison.OrdinalIgnoreCase))
        .OrderBy(t => t.Estado == EstadoTurno.Ausente)
        .ThenBy(t => t.Lugar ?? short.MaxValue)
        .Select(t => new FilaDeTabla(
            t,
            t.Lugar?.ToString(CultureInfo.InvariantCulture) ?? "—",
            t.VehiculoPlaca is null ? $"{t.Conductor} · sin vehículo" : $"{t.Conductor} — {vehiculos.GetValueOrDefault(t.VehiculoPlaca, t.VehiculoPlaca)}",
            Formato.Hora(t.FechaHoraLlegada),
            EstadoDe(t),
            new Celda("Ver foto", Accion: () => VerFotoAsync(t)),
            t.Estado == EstadoTurno.EnCola ? new Celda("Marcar ausente", Accion: () => MarcarAusenteAsync(t)) : string.Empty,
            t.Conductor,
            t.VehiculoPlaca is null ? "Sin vehículo" : vehiculos.GetValueOrDefault(t.VehiculoPlaca, t.VehiculoPlaca)));

    private static Celda EstadoDe(TurnoListado turno) => turno.Estado switch
    {
        EstadoTurno.Ausente => new Celda("Ausente", Tono.Rojo),
        EstadoTurno.Asignado => new Celda("Asignado", Tono.Verde),
        EstadoTurno.Terminado => new Celda("Salió", Tono.Verde),
        _ when turno.FueraDeHora => new Celda("Fuera de hora", Tono.Ambar),
        _ => new Celda("En la cola", Tono.Azul)
    };

    private async Task VerFotoAsync(TurnoListado turno)
    {
        if (await DatosAsync(Cliente.ObtenerFotoDelTurnoAsync(turno.Id), "No se pudo leer la foto del turno.") is not { } foto)
        {
            return;
        }

        var ubicacion = foto is { Latitud: decimal latitud, Longitud: decimal longitud }
            ? string.Create(CultureInfo.InvariantCulture, $"Ubicación al marcar: {latitud:0.00000}, {longitud:0.00000}")
            : "Sin ubicación.";
        await Dialogos.MostrarFotosAsync(
            $"Turno de {turno.Conductor}",
            [new FotoParaVer($"{turno.Sede} · {Formato.Hora(turno.FechaHoraLlegada)}", foto.Enlace)],
            ubicacion);
    }

    private async Task MarcarAusenteAsync(TurnoListado turno)
    {
        if (!await Dialogos.ConfirmarAsync(
                $"¿Marcar ausente a {turno.Conductor}?",
                "Pierde su lugar en la cola y la ausencia queda anotada para la sanción.",
                "Sí, marcar ausente",
                "No, volver"))
        {
            return;
        }

        await GuardarAsync(
            async () => await Cliente.MarcarAusenteAsync(turno.Id),
            "No se pudo marcar la ausencia.",
            $"{turno.Conductor} quedó ausente.");
    }
}
