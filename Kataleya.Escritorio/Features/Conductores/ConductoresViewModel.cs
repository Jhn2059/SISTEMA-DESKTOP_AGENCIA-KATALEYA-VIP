using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kataleya.Cliente;
using Kataleya.Contratos.Configuracion;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;
using Kataleya.Escritorio.Features.Comun;
using Kataleya.Escritorio.Servicios;

namespace Kataleya.Escritorio.Features.Conductores;

/// <summary>IU-P14: padrón de conductores y, en la otra pestaña, de vehículos (CDU-37 y CDU-38).</summary>
public sealed partial class ConductoresViewModel : ModuloViewModel
{
    private static readonly string[] Documentos = ["DNI", "Pasaporte", "Carné de extranjería"];

    private List<ConductorDelPadron> _conductores = [];
    private List<VehiculoDelPadron> _vehiculos = [];
    private List<DatosDeTipoDeVehiculo> _tipos = [];
    private decimal _reingreso;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EnConductores))]
    [NotifyPropertyChangedFor(nameof(EnVehiculos))]
    private int pestana;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeEditarConductor))]
    [NotifyPropertyChangedFor(nameof(PuedeRetirar))]
    [NotifyPropertyChangedFor(nameof(PuedeReincorporar))]
    private ConductorDelPadron? conductor;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeEditarVehiculo))]
    private VehiculoDelPadron? vehiculo;

    [ObservableProperty]
    private string nota = string.Empty;

    public ConductoresViewModel(ClienteApi cliente, INavegacion navegacion, IDialogos dialogos)
        : base(cliente, navegacion, dialogos)
    {
    }

    public ObservableCollection<FilaDeTabla> FilasDeConductores { get; } = [];

    public ObservableCollection<FilaDeTabla> FilasDeVehiculos { get; } = [];

    public bool EnConductores => Pestana == 0;

    public bool EnVehiculos => Pestana == 1;

    public bool PuedeEditarConductor => Conductor is not null;

    public bool PuedeRetirar => Conductor is { Estado: not EstadoConductor.Retirado };

    public bool PuedeReincorporar => Conductor?.Estado == EstadoConductor.Retirado;

    public bool PuedeEditarVehiculo => Vehiculo?.Estado == EstadoVehiculo.Activo;

    protected override async Task LeerAsync()
    {
        var conductores = DatosAsync(Cliente.ObtenerConductoresAsync(), "No se pudieron leer los conductores.");
        var vehiculos = DatosAsync(Cliente.ObtenerVehiculosAsync(), "No se pudieron leer los vehículos.");
        var tipos = DatosAsync(Cliente.ObtenerTiposDeVehiculoAsync(), "No se pudieron leer los tipos de vehículo.");
        var parametros = Cliente.ObtenerParametrosAsync();
        await Task.WhenAll(conductores, vehiculos, tipos, parametros);
        if (await conductores is not { } c || await vehiculos is not { } v || await tipos is not { } t)
        {
            return;
        }

        (_conductores, _vehiculos, _tipos) = (c, v, t);
        Formato.LeerMonto((await parametros).Datos?.FirstOrDefault(p => p.Nombre == "reingreso")?.Valor, out _reingreso);
        Nota = "La licencia que vence en 30 días o menos se marca en ámbar, y el sistema avisa al celular de la empresa. " +
               "Al retirar a un conductor, su cuenta se desactiva y su historial se conserva; al volver, paga " +
               $"{(_reingreso > 0 ? Formato.Soles(_reingreso) : "el monto")} de reingreso.";

        var (idConductor, idVehiculo) = (Conductor?.Id, Vehiculo?.Id);
        Reemplazar(FilasDeConductores, _conductores
            .OrderBy(x => x.Estado == EstadoConductor.Retirado)
            .ThenBy(x => x.NombreCompleto)
            .Select(CrearFila));
        Reemplazar(FilasDeVehiculos, _vehiculos
            .OrderBy(x => x.Estado)
            .ThenBy(x => x.Placa)
            .Select(CrearFila));
        ElegirConductor(FilasDeConductores.FirstOrDefault(f => ((ConductorDelPadron)f.Dato).Id == idConductor));
        ElegirVehiculo(FilasDeVehiculos.FirstOrDefault(f => ((VehiculoDelPadron)f.Dato).Id == idVehiculo));
    }

    public void ElegirConductor(FilaDeTabla? fila)
    {
        Marcar(FilasDeConductores, fila);
        Conductor = fila?.Dato as ConductorDelPadron;
    }

    public void ElegirVehiculo(FilaDeTabla? fila)
    {
        Marcar(FilasDeVehiculos, fila);
        Vehiculo = fila?.Dato as VehiculoDelPadron;
    }

    private string TipoDe(VehiculoDelPadron v) => _tipos.FirstOrDefault(t => t.Id == v.TipoVehiculoId)?.Nombre ?? "—";

    private string Describir(VehiculoDelPadron v) => $"{v.Placa} · {TipoDe(v)} · {Formato.Titular(v.Titular)}";

    private FilaDeTabla CrearFila(ConductorDelPadron c) => new(
        c,
        c.NombreCompleto,
        $"{Formato.Documento(c.TipoDocumento)} {c.NumeroDocumento}",
        c.Tipo == TipoDeConductor.Fijo ? "Fijo" : "Apoyo",
        _vehiculos.FirstOrDefault(v => v.Id == c.VehiculoId) is { } v ? Describir(v) : "—",
        c.LicenciaPorVencer
            ? new Celda($"Vence el {Formato.Dia(c.LicenciaVencimiento)}", Tono.Ambar)
            : Formato.Dia(c.LicenciaVencimiento),
        c.Estado == EstadoConductor.Retirado ? new Celda("Retirado", Tono.Neutro)
        : c.Suspendido ? new Celda("Suspendido", Tono.Rojo)
        : new Celda("Activo", Tono.Verde),
        new Celda($"Licencia vence el {Formato.Dia(c.LicenciaVencimiento)}", c.LicenciaPorVencer ? Tono.Ambar : Tono.Neutro));

    private FilaDeTabla CrearFila(VehiculoDelPadron v) => new(
        v,
        v.Placa,
        TipoDe(v),
        v.Titular == TitularDelVehiculo.Propio ? "Propio del conductor" : "De la empresa",
        string.Join(", ", _conductores
            .Where(c => c.VehiculoId == v.Id && c.Estado != EstadoConductor.Retirado)
            .Select(c => c.NombreCompleto)) is { Length: > 0 } nombres ? nombres : "—",
        v.Estado == EstadoVehiculo.Activo ? new Celda("Activo", Tono.Verde) : new Celda("Inactivo", Tono.Neutro),
        string.Join(", ", _conductores
            .Where(c => c.VehiculoId == v.Id && c.Estado != EstadoConductor.Retirado)
            .Select(c => $"{c.NombreCompleto} · {(c.Tipo == TipoDeConductor.Fijo ? "Fijo" : "Apoyo")}")) is { Length: > 0 } quienes
                ? quienes
                : "Se asigna al de apoyo al salir");

    [RelayCommand]
    private Task NuevoConductorAsync() => PedirConductorAsync(null);

    [RelayCommand]
    private Task EditarConductorAsync() => Conductor is { } c ? PedirConductorAsync(c) : Task.CompletedTask;

    private async Task PedirConductorAsync(ConductorDelPadron? c)
    {
        var vehiculos = _vehiculos
            .Where(v => v.Estado == EstadoVehiculo.Activo || v.Id == c?.VehiculoId)
            .OrderBy(v => v.Placa)
            .ToList();
        var nombre = new Campo("Nombre completo") { Ancho = true, Texto = c?.NombreCompleto ?? string.Empty };
        var tipoDocumento = new Campo("Documento", TipoDeCampo.Lista) { Opciones = Documentos, Indice = (int)(c?.TipoDocumento ?? TipoDocumento.DNI) };
        var numero = new Campo("Número") { LongitudMaxima = 12, Texto = c?.NumeroDocumento ?? string.Empty };
        var telefono = new Campo("Teléfono") { LongitudMaxima = 15, Texto = c?.Telefono ?? string.Empty };
        var tipo = new Campo("Tipo", TipoDeCampo.Lista) { Opciones = ["Fijo", "Apoyo"], Indice = (int)(c?.Tipo ?? TipoDeConductor.Fijo) };
        var maneja = new Campo("Vehículo que maneja", TipoDeCampo.Lista)
        {
            Ancho = true,
            Opciones = ["Sin vehículo", .. vehiculos.Select(Describir)],
            Indice = vehiculos.FindIndex(v => v.Id == c?.VehiculoId) + 1
        };
        var licencia = new Campo("Número de licencia") { LongitudMaxima = 15, Texto = c?.LicenciaNumero ?? string.Empty };
        var categoria = new Campo("Categoría") { LongitudMaxima = 10, Ayuda = "A-IIb", Texto = c?.LicenciaCategoria ?? string.Empty };
        var vence = new Campo("Licencia vence", TipoDeCampo.Fecha)
        {
            Fecha = (c?.LicenciaVencimiento ?? DateOnly.FromDateTime(HoraDeLima.Ahora).AddYears(1)).ToDateTime(TimeOnly.MinValue)
        };
        var contrato = new Campo("Contrato", TipoDeCampo.Lista)
        {
            Opciones = ["Sin fecha de fin", "Hasta una fecha"],
            Indice = c?.ContratoHasta is null ? 0 : 1
        };
        var hasta = new Campo("Contrato hasta", TipoDeCampo.Fecha)
        {
            Fecha = (c?.ContratoHasta ?? DateOnly.FromDateTime(HoraDeLima.Ahora).AddYears(1)).ToDateTime(TimeOnly.MinValue),
            VisibleSi = () => contrato.Indice == 1
        };

        var guardado = await Dialogos.PedirDatosAsync(
            c is null ? "Nuevo conductor" : "Editar conductor",
            c is null ? "Registrar conductor" : "Guardar cambios",
            [nombre, tipoDocumento, numero, telefono, tipo, maneja, licencia, categoria, vence, contrato, hasta],
            () => GuardarFormularioAsync(
                async () => await Cliente.GuardarConductorAsync(c?.Id, new SolicitudDeConductor(
                    nombre.Texto.Trim(),
                    (TipoDocumento)tipoDocumento.Indice,
                    numero.Texto.Trim(),
                    telefono.Texto.Trim(),
                    (TipoDeConductor)tipo.Indice,
                    licencia.Texto.Trim(),
                    categoria.Texto.Trim(),
                    DateOnly.FromDateTime(vence.Fecha),
                    contrato.Indice == 1 ? DateOnly.FromDateTime(hasta.Fecha) : null,
                    maneja.Indice <= 0 ? null : vehiculos[maneja.Indice - 1].Id)),
                "No se pudo guardar el conductor."),
            c is null ? "Para que use la aplicación, créele después una cuenta con el rol Conductor en Configuración." : null);
        await TerminarAsync(guardado, c is null ? "Conductor registrado." : "Se guardaron los cambios del conductor.");
    }

    [RelayCommand]
    private async Task RetirarConductorAsync()
    {
        if (Conductor is not { } c ||
            !await Dialogos.ConfirmarAsync(
                $"¿Retirar a {c.NombreCompleto}?",
                "Su cuenta se desactiva y su historial se conserva. Mientras esté fuera no paga cochera; al volver, paga el reingreso.",
                "Sí, retirar",
                "No, volver"))
        {
            return;
        }

        await GuardarAsync(
            async () => await Cliente.RetirarConductorAsync(c.Id),
            "No se pudo retirar al conductor.",
            $"{c.NombreCompleto} quedó retirado.");
    }

    [RelayCommand]
    private async Task ReincorporarConductorAsync()
    {
        if (Conductor is not { } c)
        {
            return;
        }

        var (medio, monto) = CamposDePago.Crear();
        var guardado = await Dialogos.PedirDatosAsync(
            $"Reincorporar a {c.NombreCompleto}",
            "Registrar reingreso",
            [medio, monto],
            async () => Medios.Repartir(medio.Indice, _reingreso, monto.Texto, out var pagos) ??
                await GuardarFormularioAsync(
                    async () => await Cliente.ReincorporarConductorAsync(c.Id, pagos),
                    "No se pudo reincorporar al conductor."),
            $"Paga {Formato.Soles(_reingreso)} de reingreso, que entra como ingreso de la oficina. Queda «Activo» y su cuenta se reactiva.");
        await TerminarAsync(guardado, $"{c.NombreCompleto} volvió a estar activo.");
    }

    [RelayCommand]
    private Task NuevoVehiculoAsync() => PedirVehiculoAsync(null);

    [RelayCommand]
    private Task EditarVehiculoAsync() => Vehiculo is { } v ? PedirVehiculoAsync(v) : Task.CompletedTask;

    private async Task PedirVehiculoAsync(VehiculoDelPadron? v)
    {
        var placa = new Campo("Placa") { LongitudMaxima = 10, Ayuda = "ABC-123", Texto = v?.Placa ?? string.Empty };
        var tipo = new Campo("Tipo", TipoDeCampo.Lista)
        {
            Opciones = _tipos.Select(t => $"{t.Nombre} · {t.CantidadDeAsientos} asientos").ToList(),
            Indice = _tipos.FindIndex(t => t.Id == v?.TipoVehiculoId)
        };
        var titular = new Campo("Titular", TipoDeCampo.Lista)
        {
            Ancho = true,
            Opciones = ["Propio del conductor", "De la empresa"],
            Indice = (int)(v?.Titular ?? TitularDelVehiculo.Propio)
        };
        var guardado = await Dialogos.PedirDatosAsync(
            v is null ? "Nuevo vehículo" : "Editar vehículo",
            v is null ? "Registrar vehículo" : "Guardar cambios",
            [placa, tipo, titular],
            () => GuardarFormularioAsync(
                async () => await Cliente.GuardarVehiculoAsync(v?.Id, new SolicitudDeVehiculo(
                    placa.Texto.Trim().ToUpperInvariant(),
                    _tipos[tipo.Indice].Id,
                    (TitularDelVehiculo)titular.Indice)),
                "No se pudo guardar el vehículo."),
            "Los ingresos y egresos de los vehículos de la empresa se llevan aparte.");
        await TerminarAsync(guardado, v is null ? "Vehículo registrado." : "Se guardaron los cambios del vehículo.");
    }

    [RelayCommand]
    private async Task DarDeBajaAsync()
    {
        if (Vehiculo is not { } v ||
            !await Dialogos.ConfirmarAsync(
                $"¿Dar de baja el vehículo {v.Placa}?",
                "Pasa a «Inactivo», ya no se asigna a salidas y conserva su historial.",
                "Sí, dar de baja",
                "No, volver"))
        {
            return;
        }

        await GuardarAsync(
            async () => await Cliente.DarDeBajaVehiculoAsync(v.Id),
            "No se pudo dar de baja el vehículo.",
            $"El vehículo {v.Placa} quedó inactivo.");
    }
}
