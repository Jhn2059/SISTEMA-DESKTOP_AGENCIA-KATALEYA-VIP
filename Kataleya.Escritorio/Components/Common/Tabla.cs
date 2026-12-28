using System.Collections.Specialized;
using System.ComponentModel;
using Kataleya.Escritorio.Features.Comun;
using Microsoft.Maui.Controls.Shapes;

namespace Kataleya.Escritorio.Components.Common;

/// <summary>
/// Tabla del diseño: cabecera gris, filas alternas de 40 px, insignias de estado y fila elegida con
/// borde azul. Cada fila es un botón, así que también se elige con el teclado.
/// </summary>
public sealed class Tabla : ContentView
{
    public static readonly BindableProperty FilasProperty = BindableProperty.Create(
        nameof(Filas), typeof(IEnumerable<FilaDeTabla>), typeof(Tabla), null,
        propertyChanged: (tabla, anterior, nueva) => ((Tabla)tabla).AlCambiarFilas(anterior, nueva));

    private readonly VerticalStackLayout _cuerpo = new() { Spacing = 0 };
    private readonly ScrollView _desplazable;
    private readonly Grid _raiz = new() { RowDefinitions = { new(GridLength.Auto), new(GridLength.Star) } };
    private readonly List<(FilaDeTabla Fila, PropertyChangedEventHandler Al)> _escuchas = [];
    private string _columnas = string.Empty;
    private bool _pintarPendiente;

    public Tabla()
    {
        _desplazable = new ScrollView { Content = _cuerpo };
        Grid.SetRow(_desplazable, 1);
        _raiz.Add(_desplazable);
        var marco = new Border
        {
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            Content = _raiz
        };
        marco.SetDynamicResource(BackgroundColorProperty, "Superficie");
        marco.SetDynamicResource(Border.StrokeProperty, "Borde");
        Content = marco;
        VerticalOptions = LayoutOptions.Start;
    }

    /// <summary>Títulos y anchos: «Horario:100|Unidad:130|Conductor y vehículo:*».</summary>
    public string Columnas
    {
        get => _columnas;
        set
        {
            _columnas = value;
            PintarCabecera();
            Pintar();
        }
    }

    public double AltoDeFila { get; set; } = 40;

    /// <summary>Alto máximo de las filas; a partir de ahí se desplazan.</summary>
    public double AltoMaximo
    {
        get => _desplazable.MaximumHeightRequest;
        set => _desplazable.MaximumHeightRequest = value;
    }

    public string TextoVacio { get; set; } = "No hay datos.";

    public IEnumerable<FilaDeTabla>? Filas
    {
        get => (IEnumerable<FilaDeTabla>?)GetValue(FilasProperty);
        set => SetValue(FilasProperty, value);
    }

    /// <summary>Con un manejador, las filas se pueden elegir.</summary>
    public event EventHandler<FilaDeTabla>? FilaElegida;

    private void AlCambiarFilas(object? anterior, object? nueva)
    {
        if (anterior is INotifyCollectionChanged vieja)
        {
            vieja.CollectionChanged -= AlCambiarColeccion;
        }

        if (nueva is INotifyCollectionChanged actual)
        {
            actual.CollectionChanged += AlCambiarColeccion;
        }

        Pintar();
    }

    // Al llenar la lista llegan muchos avisos seguidos: se pinta una sola vez al final.
    private void AlCambiarColeccion(object? remitente, NotifyCollectionChangedEventArgs argumentos)
    {
        if (_pintarPendiente)
        {
            return;
        }

        _pintarPendiente = true;
        Dispatcher.Dispatch(() =>
        {
            _pintarPendiente = false;
            Pintar();
        });
    }

    private Grid NuevaRejilla(double alto)
    {
        var rejilla = new Grid { HeightRequest = alto, Padding = new Thickness(12, 0, 4, 0), ColumnSpacing = 0 };
        foreach (var columna in _columnas.Split('|'))
        {
            var ancho = columna[(columna.LastIndexOf(':') + 1)..];
            rejilla.ColumnDefinitions.Add(new ColumnDefinition(
                ancho == "*" ? GridLength.Star : new GridLength(double.Parse(ancho, System.Globalization.CultureInfo.InvariantCulture))));
        }

        return rejilla;
    }

    private void PintarCabecera()
    {
        foreach (var vieja in _raiz.Children.Where(hijo => !ReferenceEquals(hijo, _desplazable)).ToList())
        {
            _raiz.Remove(vieja);
        }

        var cabecera = NuevaRejilla(40);
        cabecera.SetDynamicResource(BackgroundColorProperty, "SuperficieActiva");
        var indice = 0;
        foreach (var columna in _columnas.Split('|'))
        {
            var etiqueta = new Label
            {
                Text = columna[..columna.LastIndexOf(':')],
                FontFamily = "InterSemiBold",
                FontSize = 13,
                VerticalOptions = LayoutOptions.Center
            };
            etiqueta.SetDynamicResource(Label.TextColorProperty, "Texto");
            cabecera.Add(etiqueta, indice++);
        }

        _raiz.Add(cabecera, 0, 0);
    }

    private void Pintar()
    {
        foreach (var (fila, al) in _escuchas)
        {
            fila.PropertyChanged -= al;
        }

        _escuchas.Clear();
        _cuerpo.Clear();
        if (_columnas.Length == 0)
        {
            return;
        }

        var indice = 0;
        foreach (var fila in Filas ?? [])
        {
            _cuerpo.Add(CrearFila(fila, indice++));
        }

        if (indice == 0)
        {
            var vacio = new Label
            {
                Text = TextoVacio,
                HeightRequest = 56,
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalTextAlignment = TextAlignment.Center
            };
            vacio.SetDynamicResource(Label.TextColorProperty, "TextoSuave");
            _cuerpo.Add(vacio);
        }
    }

    private View CrearFila(FilaDeTabla fila, int indice)
    {
        var capa = new Grid { HeightRequest = AltoDeFila };
        var fondo = new Border { StrokeShape = new Rectangle() };
        capa.Add(fondo);

        void AplicarSeleccion()
        {
            fondo.StrokeThickness = fila.EstaSeleccionada ? 2 : 0;
            fondo.SetDynamicResource(Border.StrokeProperty, "SeleccionBorde");
            fondo.SetDynamicResource(
                BackgroundColorProperty,
                fila.EstaSeleccionada ? "Seleccion" : indice % 2 == 1 ? "SuperficieAlterna" : "Superficie");
        }

        AplicarSeleccion();
        PropertyChangedEventHandler al = (_, _) => AplicarSeleccion();
        fila.PropertyChanged += al;
        _escuchas.Add((fila, al));

        var linea = new BoxView { HeightRequest = 1, VerticalOptions = LayoutOptions.Start, InputTransparent = true };
        linea.SetDynamicResource(BoxView.ColorProperty, "Borde");
        capa.Add(linea);

        if (FilaElegida is not null)
        {
            var boton = new Button
            {
                BackgroundColor = Colors.Transparent,
                BorderWidth = 0,
                CornerRadius = 0,
                HeightRequest = AltoDeFila
            };
            SemanticProperties.SetDescription(boton, string.Join(", ", fila.Celdas.Take(NuevaRejilla(AltoDeFila).ColumnDefinitions.Count).Select(celda => celda.Texto)));
            boton.Clicked += (_, _) => FilaElegida?.Invoke(this, fila);
            capa.Add(boton);
        }

        // Las celdas dejan pasar el clic a la fila; los enlaces no.
        var rejilla = NuevaRejilla(AltoDeFila);
        rejilla.InputTransparent = true;
        rejilla.CascadeInputTransparent = false;
        for (var columna = 0; columna < fila.Celdas.Count && columna < rejilla.ColumnDefinitions.Count; columna++)
        {
            rejilla.Add(CrearCelda(fila.Celdas[columna]), columna);
        }

        capa.Add(rejilla);
        return capa;
    }

    private static View CrearCelda(Celda celda)
    {
        if (celda.Accion is { } accion)
        {
            var enlace = new Button
            {
                Text = celda.Texto,
                FontFamily = "InterMedium",
                FontSize = 14,
                Padding = new Thickness(0),
                HeightRequest = 30,
                BorderWidth = 0,
                BackgroundColor = Colors.Transparent,
                HorizontalOptions = LayoutOptions.Start,
                VerticalOptions = LayoutOptions.Center
            };
            enlace.SetDynamicResource(Button.TextColorProperty, "Info");
            enlace.Clicked += async (_, _) => await accion();
            return enlace;
        }

        if (celda.Tono != Tono.Ninguno)
        {
            return new Insignia { Texto = celda.Texto, Tono = celda.Tono, InputTransparent = true };
        }

        var etiqueta = new Label
        {
            Text = celda.Texto,
            FontSize = 14,
            Margin = new Thickness(0, 0, 8, 0),
            VerticalOptions = LayoutOptions.Center,
            LineBreakMode = LineBreakMode.TailTruncation,
            InputTransparent = true
        };
        etiqueta.SetDynamicResource(Label.TextColorProperty, "Texto");
        return etiqueta;
    }
}
