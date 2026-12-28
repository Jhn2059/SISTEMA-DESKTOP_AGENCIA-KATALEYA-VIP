using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Kataleya.Cliente;
using Kataleya.Dominio.DataObjects;
using Kataleya.Escritorio.Features.Comun;
using Kataleya.Escritorio.Servicios;
using Kataleya.Movil.Components;
using static Kataleya.Movil.Components.PiezasMovil;

namespace Kataleya.Movil.Features.Conductor;

/// <summary>IU-P19: las salidas del conductor en un mes, con lo que recibió (CD-7). Solo lectura.</summary>
public sealed partial class MisSalidasViewModel : ModuloViewModel
{
    [ObservableProperty]
    private DateOnly mes = new(HoraDeLima.Ahora.Year, HoraDeLima.Ahora.Month, 1);

    [ObservableProperty]
    private string total = "—";

    [ObservableProperty]
    private string cantidad = string.Empty;

    public MisSalidasViewModel(ClienteApi cliente, INavegacion navegacion, IDialogos dialogos)
        : base(cliente, navegacion, dialogos)
    {
    }

    public ObservableCollection<FilaDeTabla> Filas { get; } = [];

    partial void OnMesChanged(DateOnly value) => CargarCommand.Execute(null);

    protected override async Task LeerAsync()
    {
        DateOnly pedido;
        do
        {
            pedido = Mes;
            var salidas = await DatosAsync(Cliente.ObtenerSalidasDelConductorAsync(pedido), "No se pudieron leer sus salidas.");
            // Sin datos no se deja a la vista lo de otro mes.
            Total = salidas is null ? "—" : $"{Formato.Soles(salidas.Sum(s => s.Liquidacion?.TotalEntregado ?? 0))} recibidos";
            Cantidad = salidas is null ? string.Empty : salidas.Count == 1 ? "1 salida" : $"{salidas.Count} salidas";
            Reemplazar(Filas, (salidas ?? []).OrderByDescending(s => s.FechaHoraSalida).Select(CrearFila));
        }
        while (pedido != Mes);
    }

    private static FilaDeTabla CrearFila(SalidaDelConductor s) => new(
        s,
        s.FechaHoraSalida.ToString("dd/MM", System.Globalization.CultureInfo.InvariantCulture),
        $"{Formato.Hora(s.FechaHoraSalida)} · Unidad {s.Numero}",
        $"{Formato.Ruta(s.Sentido)} · {Formato.Pasajeros(s.Liquidacion?.CantidadPasajeros ?? s.Pasajeros.Count)}",
        s.Liquidacion is { } l ? Formato.Soles(Math.Abs(l.Diferencia)) : string.Empty,
        s.Liquidacion is null ? "Sin liquidar" : s.Liquidacion.Diferencia < 0 ? "Debe a la agencia" : "Recibió");
}

public sealed class MisSalidasPage : PaginaDeModuloMovil<MisSalidasViewModel>
{
    public MisSalidasPage(MisSalidasViewModel modelo)
        : base(modelo, "Mis salidas", "mis-salidas", conVolver: false)
    {
        var mes = new MesMovil();
        mes.SetBinding(MesMovil.MesProperty, static (MisSalidasViewModel m) => m.Mes, mode: BindingMode.TwoWay);
        Cuerpo.Add(new VerticalStackLayout { Spacing = 6, Children = { Texto("Mes", tamano: 13, negrita: true), mes, Nota("Solo lectura.") } });

        var total = Texto(string.Empty, tamano: 22, negrita: true);
        total.SetBinding(Label.TextProperty, static (MisSalidasViewModel m) => m.Total);
        var cantidad = Texto(string.Empty, "TextoSuave", 13);
        cantidad.SetBinding(Label.TextProperty, static (MisSalidasViewModel m) => m.Cantidad);
        Cuerpo.Add(Tarjeta(Texto("Total del mes", "TextoSuave", 13), total, cantidad));

        var lista = new ListaDeFilas
        {
            Izquierda = "[0]",
            AnchoDeLaIzquierda = 48,
            Titulo = "[1]",
            Detalles = "[2]",
            Derecha = "[3]|[4]",
            TextoVacio = "No tiene salidas en este mes."
        };
        lista.Filas = modelo.Filas;
        Cuerpo.Add(Tarjeta(lista));
    }
}