using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kataleya.Cliente;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;
using Kataleya.Escritorio.Features.Comun;
using Kataleya.Escritorio.Servicios;

namespace Kataleya.Escritorio.Features.SalidasDelDia;

/// <summary>IU-P12: asignar el conductor, autorizar la salida, averías y fotos (CDU-27 a CDU-30).</summary>
public sealed partial class SalidasDelDiaViewModel : ModuloViewModel
{
    private List<SalidaDelDia> _salidas = [];
    private List<TurnoListado> _turnos = [];
    private long? _elegida;

    [ObservableProperty]
    private int sentido;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HaySalida))]
    [NotifyPropertyChangedFor(nameof(Titulo))]
    [NotifyPropertyChangedFor(nameof(TextoDelConductor))]
    [NotifyPropertyChangedFor(nameof(NotaDelConductor))]
    [NotifyPropertyChangedFor(nameof(Indicacion))]
    [NotifyPropertyChangedFor(nameof(TonoDeLaIndicacion))]
    [NotifyPropertyChangedFor(nameof(PuedeConfirmar))]
    [NotifyPropertyChangedFor(nameof(PuedeElegirOtro))]
    [NotifyPropertyChangedFor(nameof(PuedeMarcarAusente))]
    [NotifyPropertyChangedFor(nameof(PuedeAutorizar))]
    [NotifyPropertyChangedFor(nameof(PuedeRegistrarAveria))]
    [NotifyPropertyChangedFor(nameof(PuedeResolverAveria))]
    [NotifyPropertyChangedFor(nameof(PuedeVerFotos))]
    private SalidaDelDia? salida;

    public SalidasDelDiaViewModel(ClienteApi cliente, INavegacion navegacion, IDialogos dialogos)
        : base(cliente, navegacion, dialogos)
    {
    }

    public ObservableCollection<FilaDeTabla> Filas { get; } = [];

    public bool HaySalida => Salida is not null;

    private bool ConAveria => Salida is { AveriaId: not null, DestinoDeLaAveria: null };

    public string Titulo => Salida is null
        ? "Elija una unidad"
        : $"Unidad {Salida.Numero} de las {Formato.Hora(Salida.FechaHoraSalida)} · " +
          $"{Formato.Ruta(Salida.Sentido)} · {Formato.Pasajeros(Salida.Pasajeros)}";

    public string TextoDelConductor => Salida switch
    {
        null => string.Empty,
        { Conductor: not null } => ConductorAsignado(Salida),
        { Propuesta: string propuesta } => propuesta,
        { Pasajeros: 0 } => "Sin conductor: todavía no hay pasajeros",
        _ => "No queda nadie en la cola"
    };

    public string NotaDelConductor
    {
        get
        {
            if (Salida is null || Salida.Estado >= EstadoUnidadDeSalida.Autorizada)
            {
                return string.Empty;
            }

            if (Salida.ConductorId is not null)
            {
                return "Asignado. Puede elegir otro hasta autorizar la salida.";
            }

            return TurnoDelPropuesto() is { } turno
                ? $"Propuesto por el sistema: {turno.Lugar}.º en la cola de {turno.Sede}, marcó su turno a las {Formato.Hora(turno.FechaHoraLlegada)}."
                : "Elija a cualquier conductor activo.";
        }
    }

    public string Indicacion => Salida switch
    {
        null => string.Empty,
        _ when ConAveria => "Avería por resolver: indique si los pasajeros siguen en una unidad de apoyo o en carros ajenos.",
        { Estado: EstadoUnidadDeSalida.Abierta } => "Asigne el conductor para poder autorizar la salida.",
        { Estado: EstadoUnidadDeSalida.ConConductor } =>
            "Al autorizar, el conductor ve «Marcar salida» en su celular y, al salir, se descuenta la comisión.",
        { Estado: EstadoUnidadDeSalida.Autorizada } =>
            $"Autorizada por {Salida.AutorizadaPor} a las {Formato.Hora(Salida.FechaHoraAutorizacion)}. Falta que el conductor marque su salida.",
        { Estado: EstadoUnidadDeSalida.EnViaje } =>
            $"En viaje desde las {Formato.Hora(Salida.FechaHoraSalidaReal)} con {Formato.Pasajeros(Salida.PasajerosAlSalir ?? Salida.Pasajeros)}.",
        { Estado: EstadoUnidadDeSalida.Llego } => $"Llegó a las {Formato.Hora(Salida.FechaHoraLlegada)}.",
        _ => "Salida perdida: los pasajeros siguieron en carros ajenos."
    };

    public Tono TonoDeLaIndicacion =>
        ConAveria || Salida?.Estado == EstadoUnidadDeSalida.Perdida ? Tono.Rojo
        : Salida?.Estado == EstadoUnidadDeSalida.Llego ? Tono.Verde
        : Tono.Azul;

    public bool PuedeConfirmar => Salida is { ConductorId: null, PropuestaConductorId: not null };

    public bool PuedeElegirOtro => Salida?.Estado is EstadoUnidadDeSalida.Abierta or EstadoUnidadDeSalida.ConConductor;

    public bool PuedeMarcarAusente => TurnoDelPropuesto() is not null;

    public bool PuedeAutorizar => Salida?.Estado == EstadoUnidadDeSalida.ConConductor;

    public bool PuedeRegistrarAveria =>
        !ConAveria && Salida?.Estado is EstadoUnidadDeSalida.Autorizada or EstadoUnidadDeSalida.EnViaje;

    public bool PuedeResolverAveria => ConAveria;

    public bool PuedeVerFotos => Salida is { RutaFotoSalida: not null } or { RutaFotoLlegada: not null };

    partial void OnSentidoChanged(int value)
    {
        _elegida = null;
        Mostrar();
    }

    protected override async Task LeerAsync()
    {
        var salidas = DatosAsync(Cliente.ObtenerSalidasDelDiaAsync(), "No se pudieron leer las salidas del día.");
        var turnos = DatosAsync(Cliente.ObtenerTurnosAsync(), "No se pudieron leer los turnos.");
        if (await salidas is { } leidas)
        {
            _salidas = leidas;
        }

        if (await turnos is { } cola)
        {
            _turnos = cola;
        }

        Mostrar();
    }

    private void Mostrar()
    {
        var ruta = Sentido == 0 ? Dominio.Enums.Sentido.HuancayoIca : Dominio.Enums.Sentido.IcaHuancayo;
        Reemplazar(Filas, _salidas
            .Where(s => (s.Sentido ?? Dominio.Enums.Sentido.HuancayoIca) == ruta)
            .OrderBy(s => s.FechaHoraSalida)
            .ThenBy(s => s.Numero)
            .Select(CrearFila));
        Elegir(Filas.FirstOrDefault(fila => ((SalidaDelDia)fila.Dato).Id == _elegida) ?? Filas.FirstOrDefault());
    }

    public void Elegir(FilaDeTabla? fila)
    {
        Marcar(Filas, fila);
        Salida = fila?.Dato as SalidaDelDia;
        _elegida = Salida?.Id;
    }

    /// <summary>El estado como se muestra: una avería sin resolver manda sobre el de la salida.</summary>
    public static Celda EstadoDe(SalidaDelDia s) =>
        s is { AveriaId: not null, DestinoDeLaAveria: null }
            ? new Celda("Avería", Tono.Rojo)
            : s.Estado switch
            {
                EstadoUnidadDeSalida.ConConductor => new Celda("Con conductor", Tono.Azul),
                EstadoUnidadDeSalida.Autorizada => new Celda("Autorizada", Tono.Verde),
                EstadoUnidadDeSalida.EnViaje => new Celda("En viaje", Tono.Neutro),
                EstadoUnidadDeSalida.Llego => new Celda("Llegó", Tono.Verde),
                EstadoUnidadDeSalida.Perdida => new Celda("Perdida", Tono.Rojo),
                _ => new Celda("Abierta", Tono.Neutro)
            };

    private FilaDeTabla CrearFila(SalidaDelDia s)
    {
        var reporte = s.FechaHoraLlegada is not null
            ? $"Llegó {Formato.Hora(s.FechaHoraLlegada)} · foto"
            : s.FechaHoraSalidaReal is not null
                ? $"Salió {Formato.Hora(s.FechaHoraSalidaReal)} · foto"
                : null;

        return new FilaDeTabla(
            s,
            Formato.Hora(s.FechaHoraSalida),
            s.GrupoId is null ? $"Unidad {s.Numero}" : $"Unidad {s.Numero} · grupo",
            $"{s.Pasajeros} de {s.CantidadAsientos}",
            s.Conductor is not null
                ? ConductorAsignado(s)
                : s.Propuesta is string propuesta
                    ? $"Propuesto: {propuesta}"
                    : s.Pasajeros == 0 ? "Sin conductor: todavía no hay pasajeros" : "Sin conductor: no queda nadie en la cola",
            EstadoDe(s),
            reporte is null ? "—" : new Celda(reporte, Accion: () => MostrarFotosAsync(s)));
    }

    private static string ConductorAsignado(SalidaDelDia s) =>
        s.ConductorVehiculo ?? (s.VehiculoPlaca is null ? s.Conductor! : $"{s.Conductor} — {s.VehiculoPlaca}");

    private TurnoListado? TurnoDelPropuesto() =>
        Salida is { ConductorId: null, PropuestaConductorId: int propuesto }
            ? _turnos.FirstOrDefault(t => t.ConductorId == propuesto && t.Estado == EstadoTurno.EnCola)
            : null;

    [RelayCommand]
    private async Task ConfirmarPropuestaAsync()
    {
        if (Salida is { PropuestaConductorId: int conductor } s)
        {
            await GuardarAsync(
                async () => await Cliente.AsignarConductorAsync(s.Id, new(conductor, s.PropuestaVehiculoId)),
                "No se pudo asignar el conductor.",
                "Se asignó el conductor: ya ve la salida en su celular.");
        }
    }

    [RelayCommand]
    private async Task ElegirOtroAsync()
    {
        if (Salida is not { } s || await LeerPadronAsync() is not { } padron)
        {
            return;
        }

        var (conductor, vehiculo, campos) = CamposDeConductor(padron, "El suyo");
        var guardado = await Dialogos.PedirDatosAsync(
            "Elegir otro conductor",
            "Asignar conductor",
            campos,
            () => GuardarFormularioAsync(
                async () => await Cliente.AsignarConductorAsync(
                    s.Id,
                    new(
                        padron.Conductores[conductor.Indice].Id,
                        vehiculo.Indice <= 0 ? null : padron.Vehiculos[vehiculo.Indice - 1].Id)),
                "No se pudo asignar el conductor."),
            $"Unidad {s.Numero} de las {Formato.Hora(s.FechaHoraSalida)}: {Formato.Pasajeros(s.Pasajeros)}. " +
            "El vehículo debe tener al menos esos asientos.");
        await TerminarAsync(guardado, "Se asignó el conductor.");
    }

    [RelayCommand]
    private async Task MarcarAusenteAsync()
    {
        if (TurnoDelPropuesto() is not { } turno ||
            !await Dialogos.ConfirmarAsync(
                $"¿Marcar ausente a {turno.Conductor}?",
                "Pierde su lugar en la cola y la ausencia queda anotada para la sanción. El sistema propondrá al siguiente.",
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

    [RelayCommand]
    private async Task AutorizarAsync()
    {
        if (Salida is not { } s ||
            await DatosAsync(Cliente.RevisarAutorizacionAsync(s.Id), "No se pudo revisar la salida.") is not { } revision)
        {
            return;
        }

        var aviso = revision.Advertencias.Count == 0
            ? $"Salen {Formato.Pasajeros(revision.Pasajeros)}; el mínimo es {revision.MinimoDePasajeros}."
            : string.Join(" ", revision.Advertencias);
        if (!await Dialogos.ConfirmarAccionAsync(
                $"¿Autorizar la salida de la Unidad {s.Numero}?",
                $"{aviso} {ConductorAsignado(s)}.",
                "Sí, autorizar",
                "No, volver",
                "IconoCheckCirculo"))
        {
            return;
        }

        await GuardarAsync(
            async () => await Cliente.AutorizarSalidaAsync(s.Id),
            "No se pudo autorizar la salida.",
            "Salida autorizada: el conductor ya ve «Marcar salida».");
    }

    [RelayCommand]
    private async Task RegistrarAveriaAsync()
    {
        if (Salida is not { } s)
        {
            return;
        }

        var descripcion = new Campo("Qué pasó") { Ancho = true, LongitudMaxima = 200 };
        var guardado = await Dialogos.PedirDatosAsync(
            "Registrar avería",
            "Registrar avería",
            [descripcion],
            () => GuardarFormularioAsync(
                async () => await Cliente.RegistrarAveriaAsync(new(s.Id, descripcion.Texto.Trim())),
                "No se pudo registrar la avería."),
            $"{ConductorAsignado(s)}. Después indique qué pasa con los pasajeros.");
        await TerminarAsync(guardado, "Avería registrada: falta indicar qué pasa con los pasajeros.");
    }

    [RelayCommand]
    private async Task ResolverConApoyoAsync()
    {
        if (Salida is not { AveriaId: long averia } s || await LeerPadronAsync() is not { } padron)
        {
            return;
        }

        var (conductor, vehiculo, campos) = CamposDeConductor(padron, null);
        var guardado = await Dialogos.PedirDatosAsync(
            "Unidad de apoyo",
            "Pasar la salida al apoyo",
            campos,
            () => GuardarFormularioAsync(
                async () => await Cliente.ResolverAveriaConApoyoAsync(
                    averia,
                    new(padron.Conductores[conductor.Indice].Id, padron.Vehiculos[vehiculo.Indice].Id)),
                "No se pudo pasar la salida al apoyo."),
            $"La salida y su liquidación pasan al conductor de apoyo. {s.Conductor} le entrega todo el dinero de los pasajes.");
        await TerminarAsync(guardado, "La salida pasó a la unidad de apoyo.");
    }

    [RelayCommand]
    private async Task ResolverConCarrosAjenosAsync()
    {
        if (Salida is not { AveriaId: long averia } ||
            !await Dialogos.ConfirmarAsync(
                "¿Los pasajeros siguen en carros ajenos?",
                "La salida queda «Perdida» y ya no cambia. El conductor arregla el cobro con esas unidades.",
                "Sí, marcar perdida",
                "No, volver"))
        {
            return;
        }

        await GuardarAsync(
            async () => await Cliente.ResolverAveriaConCarrosAjenosAsync(averia),
            "No se pudo resolver la avería.",
            "La salida quedó «Perdida».");
    }

    [RelayCommand]
    private Task VerFotosAsync() => Salida is { } s ? MostrarFotosAsync(s) : Task.CompletedTask;

    private async Task MostrarFotosAsync(SalidaDelDia s)
    {
        if (await DatosAsync(Cliente.ObtenerFotosDeLaUnidadAsync(s.Id), "No se pudieron leer las fotos.") is not { } fotos)
        {
            return;
        }

        List<FotoParaVer> lista = [new($"Salida · {Formato.Hora(s.FechaHoraSalidaReal)}", fotos.EnlaceSalida)];
        if (s.FechaHoraLlegada is not null)
        {
            lista.Add(new($"Llegada · {Formato.Hora(s.FechaHoraLlegada)}", fotos.EnlaceLlegada));
        }

        await Dialogos.MostrarFotosAsync($"Unidad {s.Numero} de las {Formato.Hora(s.FechaHoraSalida)}", lista);
    }

    private sealed record Padron(List<ConductorDelPadron> Conductores, List<VehiculoDelPadron> Vehiculos, List<string> Nombres);

    private async Task<Padron?> LeerPadronAsync()
    {
        var conductores = DatosAsync(Cliente.ObtenerConductoresAsync(), "No se pudieron leer los conductores.");
        var vehiculos = DatosAsync(Cliente.ObtenerVehiculosAsync(), "No se pudieron leer los vehículos.");
        var tipos = DatosAsync(Cliente.ObtenerTiposDeVehiculoAsync(), "No se pudieron leer los tipos de vehículo.");
        await Task.WhenAll(conductores, vehiculos, tipos);
        if (await conductores is not { } c || await vehiculos is not { } v || await tipos is not { } t)
        {
            return null;
        }

        var activos = v.Where(x => x.Estado == EstadoVehiculo.Activo).OrderBy(x => x.Placa).ToList();
        var nombres = t.ToDictionary(x => x.Id, x => x.Nombre);
        return new Padron(
            c.Where(x => x.Estado != EstadoConductor.Retirado && !x.Suspendido).OrderBy(x => x.NombreCompleto).ToList(),
            activos,
            activos.Select(x => $"{x.Placa} · {nombres.GetValueOrDefault(x.TipoVehiculoId)} · {Formato.Titular(x.Titular)}").ToList());
    }

    private static (Campo Conductor, Campo Vehiculo, IReadOnlyList<Campo> Campos) CamposDeConductor(Padron padron, string? elSuyo)
    {
        var conductor = new Campo("Conductor", TipoDeCampo.Lista)
        {
            Ancho = true,
            Opciones = padron.Conductores
                .Select(c => c.NombreCompleto + (c.VehiculoPlaca is null ? " · sin vehículo" : $" — {c.VehiculoPlaca}") +
                             (c.Tipo == TipoDeConductor.Apoyo ? " · Apoyo" : string.Empty))
                .ToList()
        };
        var vehiculo = new Campo("Vehículo", TipoDeCampo.Lista)
        {
            Ancho = true,
            Opciones = elSuyo is null ? padron.Nombres : [elSuyo, .. padron.Nombres],
            Indice = elSuyo is null ? -1 : 0
        };
        return (conductor, vehiculo, [conductor, vehiculo]);
    }
}
