using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kataleya.Cliente;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;
using Kataleya.Escritorio.Features.Comun;
using Kataleya.Escritorio.Servicios;

namespace Kataleya.Escritorio.Features.IngresosYEgresos;

/// <summary>IU-P16: movimientos de cada ámbito y, en la otra pestaña, el dinero del mes (CDU-33 y CDU-36).</summary>
public sealed partial class IngresosYEgresosViewModel : ModuloViewModel
{
    private const int PorPagina = 50;

    private int _enPagina;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EnMovimientos))]
    [NotifyPropertyChangedFor(nameof(EnDineroDelMes))]
    private int pestana;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EtiquetaDelSaldo))]
    private int ambito;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoDelMes))]
    [NotifyPropertyChangedFor(nameof(HayMesSiguiente))]
    private DateOnly mes = PrimerDia(DateOnly.FromDateTime(HoraDeLima.Ahora));

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayAnterior))]
    private int pagina = 1;

    [ObservableProperty]
    private bool haySiguiente;

    [ObservableProperty]
    private string textoDePagina = string.Empty;

    [ObservableProperty]
    private string ingresos = Formato.Soles(0);

    [ObservableProperty]
    private string egresos = Formato.Soles(0);

    [ObservableProperty]
    private string saldo = Formato.Soles(0);

    public IngresosYEgresosViewModel(ClienteApi cliente, INavegacion navegacion, IDialogos dialogos)
        : base(cliente, navegacion, dialogos)
    {
    }

    public ObservableCollection<FilaDeTabla> Movimientos { get; } = [];

    public ObservableCollection<FilaDeTabla> Ambitos { get; } = [];

    public ObservableCollection<FilaDeTabla> Conceptos { get; } = [];

    public ObservableCollection<FilaDeTabla> PorMedio { get; } = [];

    public ObservableCollection<FilaDeTabla> Comisiones { get; } = [];

    /// <summary>En el celular, «Ver más» agrega la página siguiente debajo en lugar de cambiarla.</summary>
    public bool Acumula { get; set; }

    public bool EnMovimientos => Pestana == 0;

    public bool EnDineroDelMes => Pestana == 1;

    public string TextoDelMes => $"Mes: {Formato.Mes(Mes)}";

    public bool HayMesSiguiente => Mes < PrimerDia(DateOnly.FromDateTime(HoraDeLima.Ahora));

    public bool HayAnterior => Pagina > 1;

    public string EtiquetaDelSaldo => Ambito switch
    {
        1 => "Saldo de los conductores",
        2 => "Saldo de los vehículos de la empresa",
        _ => "Saldo de la oficina"
    };

    // El aviso de la otra pestaña no se arrastra.
    partial void OnPestanaChanged(int value) => MensajeDeExito = MensajeDeError = string.Empty;

    partial void OnAmbitoChanged(int value) => VolverALaPrimera();

    partial void OnMesChanged(DateOnly value) => VolverALaPrimera();

    private void VolverALaPrimera()
    {
        Pagina = 1;
        CargarCommand.Execute(null);
    }

    protected override async Task LeerAsync()
    {
        // Si mientras se lee cambian el ámbito, el mes o la página, se vuelve a leer lo último pedido.
        (DateOnly, int, int) pedido;
        do
        {
            pedido = (Mes, Ambito, Pagina);
            await LeerUnaVezAsync();
        }
        while (pedido != (Mes, Ambito, Pagina));
    }

    private async Task LeerUnaVezAsync()
    {
        var (mesPedido, ambitoPedido, paginaPedida) = (Mes, (AmbitoDelMovimiento)Ambito, Pagina);
        var movimientos = LeerMovimientosAsync(mesPedido, ambitoPedido, paginaPedida);
        var dinero = DatosAsync(Cliente.ObtenerDineroDelMesAsync(mesPedido), "No se pudo leer el dinero del mes.");
        await Task.WhenAll(movimientos, dinero);

        // Sin datos no se deja a la vista lo del mes o el ámbito anterior (CDU-36 A3).
        var lista = await movimientos ?? [];
        _enPagina = lista.Count;
        Reemplazar(Movimientos, lista.Select(CrearFila));
        HaySiguiente = Acumula ? _enPagina == paginaPedida * PorPagina : _enPagina == PorPagina;
        var desde = (paginaPedida - 1) * PorPagina;
        TextoDePagina = _enPagina == 0
            ? string.Empty
            : Acumula
            ? $"Mostrando {_enPagina}{(HaySiguiente ? string.Empty : $" de {_enPagina}")} movimientos"
            : $"Mostrando {desde + 1} a {desde + _enPagina}{(HaySiguiente ? string.Empty : $" de {desde + _enPagina}")} movimientos";
        MostrarDinero(await dinero, ambitoPedido);
    }

    private async Task<List<MovimientoDelDinero>?> LeerMovimientosAsync(DateOnly mesPedido, AmbitoDelMovimiento ambitoPedido, int hasta)
    {
        List<MovimientoDelDinero> todos = [];
        for (var numero = Acumula ? 1 : hasta; numero <= hasta; numero++)
        {
            if (await DatosAsync(
                    Cliente.ObtenerMovimientosAsync(mesPedido, ambitoPedido, numero),
                    "No se pudieron leer los movimientos.") is not { } leidos)
            {
                return null;
            }

            todos.AddRange(leidos);
            if (leidos.Count < PorPagina)
            {
                break;
            }
        }

        return todos;
    }

    private static FilaDeTabla CrearFila(MovimientoDelDinero m) => new(
        m,
        Formato.Dia(m.Fecha),
        m.Concepto,
        m.Tipo == TipoDeMovimientoDeDinero.Ingreso ? Formato.Soles(m.Importe) : string.Empty,
        m.Tipo == TipoDeMovimientoDeDinero.Egreso ? Formato.Soles(m.Importe) : string.Empty,
        m.Medio.ToString(),
        m.Origen == OrigenDelMovimiento.Automatico ? new Celda("Automático", Tono.Neutro) : new Celda("A mano", Tono.Azul));

    private void MostrarDinero(DineroDelMes? dinero, AmbitoDelMovimiento elegido)
    {
        var resumen = dinero?.Ambitos.FirstOrDefault(a => a.Ambito == elegido);
        Ingresos = dinero is null ? "—" : Formato.Soles(resumen?.Ingresos ?? 0);
        Egresos = dinero is null ? "—" : Formato.Soles(resumen?.Egresos ?? 0);
        Saldo = dinero is null ? "—" : ConSigno(resumen?.Neto ?? 0);

        Reemplazar(Ambitos, dinero is null ? [] : Enum.GetValues<AmbitoDelMovimiento>().Select(a =>
        {
            var r = dinero.Ambitos.FirstOrDefault(x => x.Ambito == a) ?? new ResumenPorAmbitoDelMes(a, 0, 0);
            var nombre = a switch
            {
                AmbitoDelMovimiento.Conductor => "Conductores",
                AmbitoDelMovimiento.VehiculoDeLaEmpresa => "Vehículos de la empresa",
                _ => "Oficina"
            };
            return new FilaDeTabla(a, nombre, Formato.Soles(r.Ingresos), Formato.Soles(r.Egresos), ConSigno(r.Neto));
        }));
        Reemplazar(Conceptos, dinero is null ? [] : new (string Nombre, decimal Importe)[]
        {
            ("Comisiones", dinero.Comisiones),
            ("Cochera cobrada", dinero.CocheraCobrada),
            ("Cochera pendiente", dinero.CocheraPendiente),
            ("Reingresos", dinero.Reingresos),
            ("Multas", dinero.Multas)
        }.Select(c => new FilaDeTabla(c.Nombre, c.Nombre, Formato.Soles(c.Importe))));
        Reemplazar(PorMedio, dinero is null ? [] : new[] { MedioPago.Efectivo, MedioPago.Yape, MedioPago.Plin }.Select(medio =>
        {
            var r = dinero.PorMedio.FirstOrDefault(x => x.Medio == medio);
            return new FilaDeTabla(medio, medio.ToString(), Formato.Soles(r?.Ingresos ?? 0), Formato.Soles(r?.Egresos ?? 0));
        }));
        Reemplazar(Comisiones, dinero is null ? [] : dinero.ComisionesPorVehiculo
            .OrderByDescending(c => c.Comision)
            .Select(c => new FilaDeTabla(c, c.Placa, Formato.Soles(c.Comision))));
    }

    private static string ConSigno(decimal importe) => (importe < 0 ? "− " : string.Empty) + Formato.Soles(Math.Abs(importe));

    private static DateOnly PrimerDia(DateOnly fecha) => new(fecha.Year, fecha.Month, 1);

    /// <summary>CDU-36, paso 4: un total abre los movimientos que lo forman.</summary>
    public void VerMovimientosDe(FilaDeTabla fila)
    {
        Ambito = (int)(AmbitoDelMovimiento)fila.Dato;
        Pestana = 0;
    }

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
    private void Anterior()
    {
        if (HayAnterior)
        {
            Pagina--;
            CargarCommand.Execute(null);
        }
    }

    [RelayCommand]
    private void Siguiente()
    {
        if (HaySiguiente)
        {
            Pagina++;
            CargarCommand.Execute(null);
        }
    }

    [RelayCommand]
    private async Task RegistrarMovimientoAsync()
    {
        var leerConductores = DatosAsync(Cliente.ObtenerConductoresAsync(), "No se pudieron leer los conductores.");
        var leerVehiculos = DatosAsync(Cliente.ObtenerVehiculosAsync(), "No se pudieron leer los vehículos.");
        await Task.WhenAll(leerConductores, leerVehiculos);
        if (await leerConductores is not { } todos || await leerVehiculos is not { } flota)
        {
            return;
        }

        var conductores = todos.OrderBy(c => c.NombreCompleto).ToList();
        var vehiculos = flota.Where(v => v.Titular == TitularDelVehiculo.DeLaEmpresa).OrderBy(v => v.Placa).ToList();
        var ambitoElegido = new Campo("Ámbito", TipoDeCampo.Lista)
        {
            Opciones = ["Oficina", "Conductor", "Vehículo de la empresa"],
            Indice = Ambito
        };
        var tipo = new Campo("Tipo", TipoDeCampo.Lista) { Opciones = ["Ingreso", "Egreso"] };
        var conductor = new Campo("Conductor", TipoDeCampo.Lista)
        {
            Ancho = true,
            Opciones = conductores.Select(c => c.NombreCompleto).ToList(),
            VisibleSi = () => ambitoElegido.Indice == 1
        };
        var vehiculo = new Campo("Vehículo de la empresa", TipoDeCampo.Lista)
        {
            Ancho = true,
            Opciones = vehiculos.Select(v => v.Placa).ToList(),
            VisibleSi = () => ambitoElegido.Indice == 2
        };
        var concepto = new Campo("Concepto") { Ancho = true, LongitudMaxima = 120 };
        var importe = new Campo("Monto (S/)") { Numerico = true, LongitudMaxima = 10, Ayuda = "0.00" };
        var fecha = new Campo("Fecha", TipoDeCampo.Fecha) { Fecha = HoraDeLima.Ahora.Date, FechaMaxima = HoraDeLima.Ahora.Date };
        var medio = new Campo("Medio de pago", TipoDeCampo.Lista) { Opciones = Medios.Simples, Indice = 0 };

        var guardado = await Dialogos.PedirDatosAsync(
            "Registrar movimiento",
            "Guardar movimiento",
            [ambitoElegido, tipo, conductor, vehiculo, concepto, importe, fecha, medio],
            async () => !Formato.LeerMonto(importe.Texto, out var monto) || monto <= 0
                ? "Escriba un monto mayor que cero, con dos decimales como máximo."
                : await GuardarFormularioAsync(
                    async () => await Cliente.RegistrarMovimientoAsync(new SolicitudDeMovimiento(
                        (AmbitoDelMovimiento)ambitoElegido.Indice,
                        (TipoDeMovimientoDeDinero)tipo.Indice,
                        concepto.Texto.Trim(),
                        monto,
                        DateOnly.FromDateTime(fecha.Fecha),
                        Medios.Simple(medio.Indice),
                        ambitoElegido.Indice == 1 ? conductores[conductor.Indice].Id : null,
                        ambitoElegido.Indice == 2 ? vehiculos[vehiculo.Indice].Id : null)),
                    "No se pudo guardar el movimiento."),
            "Las comisiones, la cochera, los reingresos y las multas entran solos: no se registran aquí.");
        await TerminarAsync(guardado, "Movimiento registrado.");
    }
}
