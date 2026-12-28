using System.Collections.Specialized;
using Kataleya.Escritorio.Features.CuadreDeVentas;
using Kataleya.Movil.Components;

namespace Kataleya.Movil.Features.CuadreDeVentas;

/// <summary>IU-P06 en el celular: una tarjeta por emisor, con el total neto arriba.</summary>
public sealed class CuadreDeVentasPage : PaginaDeTarjetas
{
    private readonly CuadreDeVentasViewModel _modelo;
    private readonly VerticalStackLayout _tarjetas = new() { Spacing = 16 };
    private bool _pintarPendiente;

    // El Encargado tiene «Cuadre» en su barra inferior; el Administrador llega desde «Más».
    public CuadreDeVentasPage(CuadreDeVentasViewModel modelo)
        : base("Cuadre de ventas", modelo.EsAdministrador ? "mas" : "cuadre", conVolver: modelo.EsAdministrador)
    {
        _modelo = modelo;
        BindingContext = modelo;
        PiezasDeConsulta.PonerAvisos(Cuerpo, modelo);

        var sede = PiezasMovil.Texto(modelo.Sede);
        sede.VerticalOptions = LayoutOptions.Center;
        var filtros = PiezasMovil.Tarjeta(
            PiezasDeConsulta.DosColumnas(
                PiezasDeConsulta.Campo("Desde", new FechaMovil { Titulo = "Desde" }.Unir(FechaMovil.DateProperty, nameof(modelo.Desde))),
                PiezasDeConsulta.Campo("Hasta", new FechaMovil { Titulo = "Hasta" }.Unir(FechaMovil.DateProperty, nameof(modelo.Hasta)))),
            PiezasDeConsulta.DosColumnas(
                PiezasDeConsulta.Campo("Emisor", new ListaMovil { Titulo = "Emisor", Campo = "Nombre", ItemsSource = modelo.Emisores }
                    .Unir(ListaMovil.SelectedItemProperty, nameof(modelo.EmisorSeleccionado))),
                PiezasDeConsulta.Campo("Sede", sede, soloLectura: true)),
            PiezasMovil.Boton("Generar", "IconoCalculadora", principal: true, modelo.CargarCommand));
        ((VerticalStackLayout)filtros.Content!).Spacing = 12;
        Cuerpo.Add(filtros);
        Cuerpo.Add(PiezasDeConsulta.Vacio("No hubo cobros en el periodo.").VisibleSi(nameof(modelo.SinResultados)));
        Cuerpo.Add(_tarjetas);
        var generado = PiezasMovil.Nota(string.Empty).Unir(Label.TextProperty, nameof(modelo.Generado));
        generado.HorizontalTextAlignment = TextAlignment.Center;
        Cuerpo.Add(generado);
        modelo.Filas.CollectionChanged += AlCambiarFilas;
    }

    protected override Task RecargarAsync() => _modelo.CargarCommand.ExecuteAsync(null);

    private void AlCambiarFilas(object? remitente, NotifyCollectionChangedEventArgs cambio)
    {
        if (_pintarPendiente)
        {
            return;
        }

        _pintarPendiente = true;
        Dispatcher.Dispatch(() =>
        {
            _pintarPendiente = false;
            _tarjetas.Clear();
            foreach (var fila in _modelo.Filas)
            {
                _tarjetas.Add(CrearTarjeta(fila));
            }
        });
    }

    private Border CrearTarjeta(FilaDeCuadre fila)
    {
        var total = PiezasMovil.Texto(fila.TextoTotalNeto, tamano: 18, negrita: true);
        var etiqueta = PiezasMovil.Nota("Total neto");
        total.HorizontalTextAlignment = etiqueta.HorizontalTextAlignment = TextAlignment.End;
        var cabecera = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 8 };
        var circulo = PiezasDeConsulta.Circulo("IconoPersona", 32);
        circulo.VerticalOptions = LayoutOptions.Center;
        cabecera.Add(circulo, 0);
        cabecera.Add(new VerticalStackLayout
        {
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                PiezasMovil.Texto(fila.Emisor, negrita: true),
                PiezasMovil.Nota(fila.Pasajes == 1 ? "1 pasaje" : $"{fila.Pasajes} pasajes")
            }
        }, 1);
        cabecera.Add(new VerticalStackLayout { Children = { etiqueta, total } }, 2);

        return PiezasMovil.Tarjeta(
            cabecera,
            PiezasMovil.Linea(),
            Importe("Efectivo", fila.TextoEfectivo),
            Importe("Yape", fila.TextoYape),
            Importe("Plin", fila.TextoPlin),
            Importe("Adelantos por cobrar", fila.TextoAdelantosPorCobrar),
            Importe("Adelantos retenidos", fila.TextoAdelantosRetenidos),
            Importe("Devoluciones", fila.TextoDevoluciones),
            Importe("Anulados (no suman)", fila.TextoAnulados, "TextoSuave"),
            PiezasMovil.Enlace("Ver detalle", null, async () =>
            {
                _modelo.SeleccionarFila(fila);
                await _modelo.VerDetalleCommand.ExecuteAsync(null);
            }));
    }

    private static Grid Importe(string nombre, string importe, string color = "Texto")
    {
        var fila = PiezasMovil.Renglon(nombre, PiezasMovil.Texto(importe, color));
        fila.Margin = new Thickness(0, 1);
        return fila;
    }
}