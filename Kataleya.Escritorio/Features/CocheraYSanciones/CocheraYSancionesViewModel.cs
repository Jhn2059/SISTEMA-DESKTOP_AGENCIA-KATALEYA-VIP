using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kataleya.Cliente;
using Kataleya.Contratos.Configuracion;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;
using Kataleya.Escritorio.Features.Comun;
using Kataleya.Escritorio.Servicios;

namespace Kataleya.Escritorio.Features.CocheraYSanciones;

/// <summary>IU-P17: la mensualidad de cada vehículo y las sanciones de los conductores (CDU-34 y CDU-35).</summary>
public sealed partial class CocheraYSancionesViewModel : ModuloViewModel
{
    private const int PorPagina = 50;

    private EstadoDeLaCocheraDelMes? _cochera;
    private List<DatosDeTipoDeVehiculo> _tipos = [];
    private List<VehiculoDelPadron> _vehiculos = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EnCochera))]
    [NotifyPropertyChangedFor(nameof(EnSanciones))]
    private int pestana;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayMesSiguiente))]
    private DateOnly mes = PrimerDia(DateOnly.FromDateTime(HoraDeLima.Ahora));

    [ObservableProperty]
    private string textoDelMes = string.Empty;

    [ObservableProperty]
    private string textoDeMensualidad = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeRegistrarPago))]
    private EstadoCocheraDelVehiculo? vehiculo;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeSancionar))]
    [NotifyPropertyChangedFor(nameof(TituloDeSanciones))]
    private ConductorDelPadron? conductor;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayAnterior))]
    private int pagina = 1;

    [ObservableProperty]
    private bool haySiguiente;

    public CocheraYSancionesViewModel(ClienteApi cliente, INavegacion navegacion, IDialogos dialogos)
        : base(cliente, navegacion, dialogos)
    {
    }

    public ObservableCollection<FilaDeTabla> Vehiculos { get; } = [];

    public ObservableCollection<FilaDeTabla> Conductores { get; } = [];

    public ObservableCollection<FilaDeTabla> Sanciones { get; } = [];

    /// <summary>Solo en el celular: las sanciones de todos, de la más reciente a la más antigua.</summary>
    public ObservableCollection<FilaDeTabla> TodasLasSanciones { get; } = [];

    public bool ConTodasLasSanciones { get; set; }

    public bool EnCochera => Pestana == 0;

    public bool EnSanciones => Pestana == 1;

    public bool HayMesSiguiente => Mes < PrimerDia(DateOnly.FromDateTime(HoraDeLima.Ahora));

    public bool PuedeRegistrarPago => Vehiculo?.Situacion == SituacionDeLaCochera.Pendiente;

    public bool PuedeSancionar => Conductor is { Estado: not EstadoConductor.Retirado };

    public bool HayAnterior => Pagina > 1;

    public string TituloDeSanciones => Conductor is null ? "Elija un conductor" : $"Sanciones de {Conductor.NombreCompleto}";

    // El aviso de la otra pestaña no se arrastra.
    partial void OnPestanaChanged(int value)
    {
        MensajeDeExito = MensajeDeError = string.Empty;
        if (ConTodasLasSanciones && EnSanciones)
        {
            CargarCommand.Execute(null);
        }
    }

    partial void OnMesChanged(DateOnly value) => CargarCommand.Execute(null);

    protected override async Task LeerAsync()
    {
        DateOnly pedido;
        do
        {
            pedido = Mes;
            await LeerUnaVezAsync();
        }
        while (pedido != Mes);
    }

    private async Task LeerUnaVezAsync()
    {
        var cochera = DatosAsync(Cliente.ObtenerCocheraAsync(Mes), "No se pudo leer la cochera.");
        var conductores = DatosAsync(Cliente.ObtenerConductoresAsync(), "No se pudieron leer los conductores.");
        var vehiculos = DatosAsync(Cliente.ObtenerVehiculosAsync(), "No se pudieron leer los vehículos.");
        var tipos = DatosAsync(Cliente.ObtenerTiposDeVehiculoAsync(), "No se pudieron leer los tipos de vehículo.");
        await Task.WhenAll(cochera, conductores, vehiculos, tipos);
        _cochera = await cochera;
        _vehiculos = await vehiculos ?? _vehiculos;
        _tipos = await tipos ?? _tipos;

        TextoDelMes = _cochera is null
            ? $"Mes: {Formato.Mes(Mes)}"
            : $"Mes: {Formato.Mes(Mes)} · mensualidad {Formato.Soles(_cochera.Mensualidad)} por vehículo";
        TextoDeMensualidad = _cochera is null ? string.Empty : $"Mensualidad: {Formato.Soles(_cochera.Mensualidad)} por vehículo.";
        var idVehiculo = Vehiculo?.VehiculoId;
        Reemplazar(Vehiculos, (_cochera?.Vehiculos ?? []).OrderBy(v => v.Placa).Select(CrearFila));
        ElegirVehiculo(Vehiculos.FirstOrDefault(f => ((EstadoCocheraDelVehiculo)f.Dato).VehiculoId == idVehiculo));

        if (await conductores is not { } lista)
        {
            return;
        }

        if (ConTodasLasSanciones && EnSanciones)
        {
            await LeerTodasLasSancionesAsync(lista);
        }

        var idConductor = Conductor?.Id;
        Reemplazar(Conductores, lista
            .Where(c => c.Estado != EstadoConductor.Retirado)
            .OrderBy(c => c.NombreCompleto)
            .Select(c => new FilaDeTabla(
                c,
                c.NombreCompleto,
                c.VehiculoPlaca ?? "—",
                c.Suspendido
                    ? new Celda(c.FinSuspension is DateOnly fin ? $"Hasta el {Formato.Dia(fin)}" : "Suspendido", Tono.Rojo)
                    : new Celda("Activo", Tono.Verde))));
        await MostrarConductorAsync(
            Conductores.FirstOrDefault(f => ((ConductorDelPadron)f.Dato).Id == idConductor) ?? Conductores.FirstOrDefault());
    }

    // El mes que ya terminó sin pago está vencido: ese conductor no puede marcar turno (RN-65).
    private bool EstaVencido(EstadoCocheraDelVehiculo v) => v.Situacion == SituacionDeLaCochera.Pendiente && HayMesSiguiente;

    private FilaDeTabla CrearFila(EstadoCocheraDelVehiculo v)
    {
        var tipo = _vehiculos.FirstOrDefault(x => x.Id == v.VehiculoId) is { } registrado
            ? _tipos.FirstOrDefault(t => t.Id == registrado.TipoVehiculoId)?.Nombre
            : null;
        return new FilaDeTabla(
            v,
            tipo is null ? v.Placa : $"{v.Placa} · {tipo}",
            v.Titular == TitularDelVehiculo.Propio ? "Propio del conductor" : "De la empresa",
            v.Conductor ?? "—",
            v.Situacion == SituacionDeLaCochera.NoPaga ? "—" : Formato.Soles(v.Importe ?? _cochera?.Mensualidad ?? 0),
            v.Situacion switch
            {
                SituacionDeLaCochera.Pagado => new Celda("Pagado", Tono.Verde),
                SituacionDeLaCochera.NoPaga => new Celda(v.ConductorRetirado ? "Retirado" : "No paga", Tono.Neutro),
                _ when EstaVencido(v) => new Celda("Vencido", Tono.Rojo),
                _ => new Celda("Pendiente", Tono.Ambar)
            },
            v.Pago is { } pago ? $"{pago.FechaHora.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)} · {pago.Medio}" : "—",
            $"{v.Conductor ?? "Sin conductor"} · {(v.Titular == TitularDelVehiculo.Propio ? "propio del conductor" : "de la empresa")}",
            v.Pago is { } hecho
                ? $"Pagado el {hecho.FechaHora.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)} · {hecho.Medio}"
                : v.Situacion == SituacionDeLaCochera.Pendiente
                    ? $"{(EstaVencido(v) ? "Venció" : "Vence")} el {Formato.Dia(Mes.AddMonths(1).AddDays(-1))}"
                    : string.Empty);
    }

    private async Task LeerTodasLasSancionesAsync(List<ConductorDelPadron> padron)
    {
        var leidas = await Task.WhenAll(padron.Select(async c =>
            (Conductor: c, Sanciones: await DatosAsync(Cliente.ObtenerSancionesAsync(c.Id), "No se pudieron leer las sanciones.") ?? [])));
        Reemplazar(TodasLasSanciones, leidas
            .SelectMany(x => x.Sanciones.Select(s => (x.Conductor, Sancion: s)))
            .OrderByDescending(x => x.Sancion.Fecha)
            .ThenByDescending(x => x.Sancion.Id)
            .Select(x => CrearFila(x.Conductor, x.Sancion)));
    }

    private static FilaDeTabla CrearFila(ConductorDelPadron c, SancionDelConductor s)
    {
        var sigueSuspendido = s.Tipo == TipoDeSancion.Suspension && c.Suspendido;
        return new FilaDeTabla(
            s,
            s.Tipo switch
            {
                TipoDeSancion.Multa => $"Multa de {Formato.Soles(s.Importe ?? 0)}",
                TipoDeSancion.Suspension => $"Suspensión de {s.Dias} {(s.Dias == 1 ? "día" : "días")}",
                _ => "Amonestación"
            },
            c.NombreCompleto,
            $"{(c.VehiculoPlaca is null ? string.Empty : $"{c.VehiculoPlaca} · ")}{Formato.Dia(s.Fecha)} · {s.Motivo}",
            sigueSuspendido && c.FinSuspension is DateOnly fin ? $"Hasta el {Formato.Dia(fin)}" : string.Empty,
            s.Tipo switch
            {
                TipoDeSancion.Multa => s.MultaPagada ? new Celda("Pagado", Tono.Verde) : new Celda("Sin pagar", Tono.Ambar),
                TipoDeSancion.Suspension when sigueSuspendido => new Celda("Suspendido", Tono.Rojo),
                _ => string.Empty
            });
    }

    private static DateOnly PrimerDia(DateOnly fecha) => new(fecha.Year, fecha.Month, 1);

    public void ElegirVehiculo(FilaDeTabla? fila)
    {
        Marcar(Vehiculos, fila);
        Vehiculo = fila?.Dato as EstadoCocheraDelVehiculo;
    }

    public async Task ElegirConductorAsync(FilaDeTabla fila)
    {
        MensajeDeError = string.Empty;
        MensajeDeExito = string.Empty;
        Pagina = 1;
        await MostrarConductorAsync(fila);
    }

    private async Task MostrarConductorAsync(FilaDeTabla? fila)
    {
        Marcar(Conductores, fila);
        Conductor = fila?.Dato as ConductorDelPadron;
        Sanciones.Clear();
        HaySiguiente = false;
        if (Conductor is not { } c)
        {
            return;
        }

        var lista = await DatosAsync(Cliente.ObtenerSancionesAsync(c.Id, Pagina), "No se pudieron leer las sanciones.");
        if (lista is null || Conductor?.Id != c.Id)
        {
            return;
        }

        HaySiguiente = lista.Count == PorPagina;
        Reemplazar(Sanciones, lista.Select(s => new FilaDeTabla(
            s,
            Formato.Dia(s.Fecha),
            NombreDe(s.Tipo),
            s.Motivo,
            s.Tipo switch
            {
                TipoDeSancion.Multa => s.MultaPagada
                    ? new Celda($"{Formato.Soles(s.Importe ?? 0)} · pagada", Tono.Verde)
                    : new Celda($"{Formato.Soles(s.Importe ?? 0)} · sin pagar", Tono.Ambar),
                TipoDeSancion.Suspension => new Celda($"{s.Dias} días", Tono.Rojo),
                _ => "—"
            })));
    }

    private static string NombreDe(TipoDeSancion tipo) => tipo switch
    {
        TipoDeSancion.Amonestacion => "Amonestación",
        TipoDeSancion.Suspension => "Suspensión",
        _ => "Multa"
    };

    [RelayCommand]
    private void MesAnterior() => Mes = Mes.AddMonths(-1);

    [RelayCommand]
    private void MesSiguiente()
    {
        if (HayMesSiguiente)
        {
            Mes = Mes.AddMonths(1);
        }
    }

    [RelayCommand]
    private Task AnteriorAsync() => CambiarPaginaAsync(-1);

    [RelayCommand]
    private Task SiguienteAsync() => CambiarPaginaAsync(1);

    private async Task CambiarPaginaAsync(int paso)
    {
        Pagina = Math.Max(1, Pagina + paso);
        await MostrarConductorAsync(Conductores.FirstOrDefault(f => f.EstaSeleccionada));
    }

    [RelayCommand]
    private async Task RegistrarPagoAsync()
    {
        if (Vehiculo is not { } v || _cochera is not { } cochera)
        {
            return;
        }

        var mesDelPago = cochera.Mes;
        var importe = new Campo("Monto (S/)")
        {
            Numerico = true,
            LongitudMaxima = 10,
            Texto = (v.Importe ?? cochera.Mensualidad).ToString("0.00", CultureInfo.InvariantCulture)
        };
        var medio = new Campo("Medio de pago", TipoDeCampo.Lista) { Opciones = Medios.Simples, Indice = 0 };
        var guardado = await Dialogos.PedirDatosAsync(
            $"Cochera de {Formato.Mes(mesDelPago)} · {v.Placa}",
            "Registrar pago",
            [importe, medio],
            async () => !Formato.LeerMonto(importe.Texto, out var monto) || monto <= 0
                ? "Escriba un monto mayor que cero, con dos decimales como máximo."
                : await GuardarFormularioAsync(
                    async () => await Cliente.RegistrarPagoDeCocheraAsync(
                        new(v.VehiculoId, mesDelPago, monto, Medios.Simple(medio.Indice))),
                    "No se pudo registrar el pago."),
            "El pago entra solo como ingreso de la oficina.");
        await TerminarAsync(guardado, $"Pago registrado: cochera de {v.Placa}.");
    }

    [RelayCommand]
    private async Task RegistrarSancionAsync()
    {
        if (Conductor is not { } c ||
            await DatosAsync(Cliente.ObtenerSancionPropuestaAsync(c.Id), "No se pudo proponer la sanción.") is not { } propuesta)
        {
            return;
        }

        var tipo = new Campo("Sanción", TipoDeCampo.Lista)
        {
            Ancho = true,
            Opciones = ["Amonestación", "Multa", "Suspensión"],
            Indice = propuesta.Tipo is { } sugerida ? (int)sugerida : -1
        };
        bool EsMulta() => tipo.Indice == (int)TipoDeSancion.Multa;
        var motivo = new Campo("Motivo")
        {
            Ancho = true,
            LongitudMaxima = 200,
            Texto = propuesta.Tipo is null ? string.Empty : propuesta.Motivo
        };
        var importe = new Campo("Multa (S/)")
        {
            Numerico = true,
            LongitudMaxima = 10,
            Obligatorio = false,
            Ayuda = "La de Configuración",
            Texto = propuesta.Importe?.ToString("0.00", CultureInfo.InvariantCulture) ?? string.Empty,
            VisibleSi = EsMulta
        };
        var pagada = new Campo("Pago de la multa", TipoDeCampo.Lista)
        {
            Opciones = ["Todavía no paga", .. Medios.Simples.Select(m => $"Pagó en {m}")],
            Indice = 0,
            VisibleSi = EsMulta
        };
        var dias = new Campo("Días de suspensión")
        {
            Numerico = true,
            LongitudMaxima = 3,
            Texto = (propuesta.Dias ?? 10).ToString(CultureInfo.InvariantCulture),
            VisibleSi = () => tipo.Indice == (int)TipoDeSancion.Suspension
        };

        var guardado = await Dialogos.PedirDatosAsync(
            $"Sanción a {c.NombreCompleto}",
            "Registrar sanción",
            [tipo, motivo, importe, pagada, dias],
            async () =>
            {
                decimal? monto = null;
                short? cantidad = null;
                List<PagoSolicitado>? pagos = null;
                if (EsMulta())
                {
                    if (!string.IsNullOrWhiteSpace(importe.Texto))
                    {
                        if (!Formato.LeerMonto(importe.Texto, out var leido) || leido <= 0)
                        {
                            return "Escriba una multa mayor que cero, con dos decimales como máximo.";
                        }

                        monto = leido;
                    }

                    if (pagada.Indice > 0)
                    {
                        if (monto is null)
                        {
                            return "Escriba el monto de la multa que pagó.";
                        }

                        pagos = [new PagoSolicitado(Medios.Simple(pagada.Indice - 1), monto.Value)];
                    }
                }
                else if (tipo.Indice == (int)TipoDeSancion.Suspension)
                {
                    if (!short.TryParse(dias.Texto, NumberStyles.None, CultureInfo.InvariantCulture, out var numero) || numero <= 0)
                    {
                        return "Escriba los días de suspensión, mayores que cero.";
                    }

                    cantidad = numero;
                }

                return await GuardarFormularioAsync(
                    async () => await Cliente.RegistrarSancionAsync(new SolicitudDeSancion(
                        c.Id, (TipoDeSancion)tipo.Indice, motivo.Texto.Trim(), monto, cantidad, null, pagos)),
                    "No se pudo registrar la sanción.");
            },
            propuesta.Tipo is { } sugerido
                ? $"Ausencias en turno: {propuesta.Ausencias}. Corresponde: {NombreDe(sugerido).ToLowerInvariant()}."
                : "No tiene ausencias en turno: elija la sanción y escriba el motivo.");
        await TerminarAsync(guardado, "Sanción registrada.");
    }
}
