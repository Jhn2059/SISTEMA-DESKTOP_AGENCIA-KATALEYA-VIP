using System.Collections.Specialized;
using System.Globalization;
using System.Text.RegularExpressions;
using Kataleya.Escritorio.Components.Common;
using Kataleya.Escritorio.Features.Comun;
using Microsoft.Maui.Controls.Shapes;

namespace Kataleya.Movil.Components;

/// <summary>
/// Las filas de las tablas de la laptop, como lista del celular. Cada texto es una plantilla con el
/// número de la celda entre corchetes: «Marcó su turno a las [2]». La línea que solo tiene celdas
/// vacías no se muestra.
/// </summary>
public sealed partial class ListaDeFilas : ContentView
{
    public static readonly BindableProperty FilasProperty = BindableProperty.Create(
        nameof(Filas), typeof(IEnumerable<FilaDeTabla>), typeof(ListaDeFilas), null,
        propertyChanged: (lista, anterior, nueva) => ((ListaDeFilas)lista).AlCambiarFilas(anterior, nueva));

    public static readonly BindableProperty FiltroProperty = BindableProperty.Create(
        nameof(Filtro), typeof(string), typeof(ListaDeFilas), string.Empty,
        propertyChanged: (lista, _, _) => ((ListaDeFilas)lista).Pintar());

    private readonly VerticalStackLayout _cuerpo = new();
    private bool _pintarPendiente;

    public ListaDeFilas()
    {
        // El margen de la primera y la última fila se junta con el de su tarjeta.
        Margin = new Thickness(0, -8);
        Content = _cuerpo;
    }

    public IEnumerable<FilaDeTabla>? Filas
    {
        get => (IEnumerable<FilaDeTabla>?)GetValue(FilasProperty);
        set => SetValue(FilasProperty, value);
    }

    /// <summary>Muestra solo las filas que contienen este texto, sin distinguir tildes.</summary>
    public string? Filtro
    {
        get => (string?)GetValue(FiltroProperty);
        set => SetValue(FiltroProperty, value);
    }

    /// <summary>Texto fijo a la izquierda: la hora o la fecha.</summary>
    public string? Izquierda { get; set; }

    public double AnchoDeLaIzquierda { get; set; } = 56;

    /// <summary>Solo los primeros caracteres: «24/09» de «24/09/2026».</summary>
    public int LargoDeLaIzquierda { get; set; } = int.MaxValue;

    /// <summary>Número en un círculo (el lugar en la cola).</summary>
    public string? Circulo { get; set; }

    /// <summary>Ícono en un círculo.</summary>
    public string? Icono { get; set; }

    public string Titulo { get; set; } = "[0]";

    /// <summary>Líneas debajo del título, separadas por «|».</summary>
    public string? Detalles { get; set; }

    /// <summary>Celda que va a la derecha como insignia; -1, ninguna.</summary>
    public int Insignia { get; set; } = -1;

    public string? Derecha { get; set; }

    /// <summary>Celdas con el ingreso («+», verde) y el egreso («−», rojo).</summary>
    public int Ingreso { get; set; } = -1;

    public int Egreso { get; set; } = -1;

    public string TextoVacio { get; set; } = "No hay datos.";

    /// <summary>Con un manejador, cada fila se puede tocar y lleva su flecha.</summary>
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

    private void Pintar()
    {
        _cuerpo.Clear();
        var filas = (Filas ?? []).Where(CumpleElFiltro).ToList();
        foreach (var fila in filas)
        {
            if (_cuerpo.Count > 0)
            {
                var linea = new BoxView { HeightRequest = 1 };
                linea.SetDynamicResource(BoxView.ColorProperty, "Borde");
                _cuerpo.Add(linea);
            }

            _cuerpo.Add(CrearFila(fila));
        }

        if (filas.Count == 0)
        {
            var vacio = Texto(string.IsNullOrWhiteSpace(Filtro) ? TextoVacio : "Nada coincide con la búsqueda.", "TextoSuave", 13);
            vacio.HorizontalTextAlignment = TextAlignment.Center;
            vacio.Margin = new Thickness(0, 16);
            _cuerpo.Add(vacio);
        }
    }

    private bool CumpleElFiltro(FilaDeTabla fila) =>
        string.IsNullOrWhiteSpace(Filtro) ||
        fila.Celdas.Any(celda => CultureInfo.GetCultureInfo("es-PE").CompareInfo.IndexOf(
            celda.Texto, Filtro.Trim(), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0);

    private View CrearFila(FilaDeTabla fila)
    {
        var rejilla = new Grid
        {
            Padding = new Thickness(0, 12),
            ColumnSpacing = 10,
            BackgroundColor = Colors.Transparent,
            ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto) }
        };

        if (Izquierda is not null)
        {
            var textoIzquierdo = Llenar(Izquierda, fila) ?? string.Empty;
            var izquierda = Texto(textoIzquierdo[..Math.Min(textoIzquierdo.Length, LargoDeLaIzquierda)], "Texto", 14, negrita: true);
            izquierda.WidthRequest = AnchoDeLaIzquierda;
            rejilla.Add(izquierda, 0);
        }
        else if (Circulo is not null || Icono is not null)
        {
            View dentro = Icono is not null
                ? BarraSuperiorMovil.Icono(Icono, "TextoSuave", 18)
                : Texto(Llenar(Circulo!, fila) ?? "—", "TextoSuave", 13, negrita: true);
            dentro.HorizontalOptions = dentro.VerticalOptions = LayoutOptions.Center;
            var lado = Icono is null ? 28 : 36;
            var circulo = new Border
            {
                WidthRequest = lado,
                HeightRequest = lado,
                StrokeThickness = 0,
                StrokeShape = new RoundRectangle { CornerRadius = lado / 2 },
                VerticalOptions = Icono is null ? LayoutOptions.Center : LayoutOptions.Start,
                Content = dentro
            };
            circulo.SetDynamicResource(BackgroundColorProperty, "SuperficieActiva");
            rejilla.Add(circulo, 0);
        }

        var textos = new VerticalStackLayout { Spacing = 1, VerticalOptions = LayoutOptions.Center };
        // La insignia va en el renglón del título: las líneas de abajo usan todo el ancho.
        var titulo = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 8 };
        var nombre = Texto(Llenar(Titulo, fila) ?? string.Empty, "Texto", 14, negrita: true);
        nombre.VerticalOptions = LayoutOptions.Center;
        titulo.Add(nombre, 0);
        if (CrearInsignia(fila) is { } insignia)
        {
            titulo.Add(insignia, 1);
        }

        textos.Add(titulo);
        foreach (var plantilla in (Detalles ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries))
        {
            if (Llenar(plantilla, fila) is { } linea)
            {
                var ambar = Celdas(plantilla, fila).Any(celda => celda.Tono == Tono.Ambar);
                textos.Add(Texto(linea, ambar ? "AdvertenciaTexto" : "TextoSuave", 12, negrita: ambar));
            }
        }

        rejilla.Add(textos, 1);
        if (CrearDerecha(fila) is { } derecha)
        {
            derecha.VerticalOptions = LayoutOptions.Start;
            rejilla.Add(derecha, 2);
        }

        if (FilaElegida is not null)
        {
            var flecha = BarraSuperiorMovil.Icono("IconoChevron", "TextoSuave", 13);
            flecha.Rotation = -90;
            rejilla.Add(flecha, 3);
            SemanticProperties.SetDescription(rejilla, string.Join(", ", fila.Celdas.Select(celda => celda.Texto)));
            var tocar = new TapGestureRecognizer();
            tocar.Tapped += (_, _) => FilaElegida?.Invoke(this, fila);
            rejilla.GestureRecognizers.Add(tocar);
        }

        return rejilla;
    }

    private Insignia? CrearInsignia(FilaDeTabla fila) =>
        Insignia >= 0 && Insignia < fila.Celdas.Count && fila.Celdas[Insignia] is { Texto: not ("—" or "") } celda
            ? new Insignia { Texto = celda.Texto, Tono = celda.Tono, VerticalOptions = LayoutOptions.Start }
            : null;

    private View? CrearDerecha(FilaDeTabla fila)
    {
        if (Ingreso >= 0 && fila.Celdas[Ingreso].Texto.Length > 0)
        {
            return Texto($"+ {fila.Celdas[Ingreso].Texto}", "Exito", 14, negrita: true);
        }

        if (Egreso >= 0 && fila.Celdas[Egreso].Texto.Length > 0)
        {
            return Texto($"− {fila.Celdas[Egreso].Texto}", "PeligroTexto", 14, negrita: true);
        }

        if (Derecha is null || Llenar(Derecha, fila) is not { } texto)
        {
            return null;
        }

        // «S/ 220.00|Recibió»: la segunda parte va debajo, en pequeño.
        var partes = texto.Split('|');
        var columna = new VerticalStackLayout { Spacing = 1 };
        for (var i = 0; i < partes.Length; i++)
        {
            var linea = i == 0 ? Texto(partes[i], "Texto", 14, negrita: true) : Texto(partes[i], "TextoSuave", 12);
            linea.HorizontalTextAlignment = TextAlignment.End;
            columna.Add(linea);
        }

        return columna;
    }

    private static IEnumerable<Celda> Celdas(string plantilla, FilaDeTabla fila) =>
        Hueco().Matches(plantilla)
            .Select(hueco => int.Parse(hueco.Groups[1].Value, CultureInfo.InvariantCulture))
            .Where(indice => indice < fila.Celdas.Count)
            .Select(indice => fila.Celdas[indice]);

    private static string? Llenar(string plantilla, FilaDeTabla fila)
    {
        if (Celdas(plantilla, fila).ToList() is { Count: > 0 } celdas && celdas.All(celda => celda.Texto is "—" or ""))
        {
            return null;
        }

        var texto = Hueco().Replace(plantilla, hueco =>
            fila.Celdas.ElementAtOrDefault(int.Parse(hueco.Groups[1].Value, CultureInfo.InvariantCulture))?.Texto ?? string.Empty);
        return texto == "1 pasajeros" ? "1 pasajero" : texto;
    }

    internal static Label Texto(string texto, string color, double tamano, bool negrita = false)
    {
        var etiqueta = new Label { Text = texto, FontSize = tamano, FontFamily = negrita ? "InterSemiBold" : "InterRegular" };
        etiqueta.SetDynamicResource(Label.TextColorProperty, color);
        return etiqueta;
    }

    [GeneratedRegex(@"\[(\d+)\]")]
    private static partial Regex Hueco();
}

/// <summary>Selector de dos opciones a todo el ancho del celular («Cochera | Sanciones»).</summary>
public sealed class PestanasMovil : ContentView
{
    public static readonly BindableProperty IndiceProperty = BindableProperty.Create(
        nameof(Indice), typeof(int), typeof(PestanasMovil), 0, BindingMode.TwoWay,
        propertyChanged: (pestanas, _, _) => ((PestanasMovil)pestanas).Pintar());

    private string[] _opciones = [];

    public int Indice
    {
        get => (int)GetValue(IndiceProperty);
        set => SetValue(IndiceProperty, value);
    }

    public string Opciones
    {
        set
        {
            _opciones = value.Split('|');
            Pintar();
        }
    }

    /// <summary>Como fichas que pasan de línea, para tres opciones o más («Oficina», «Conductores»…).</summary>
    public bool EnFichas { get; set; }

    protected override void OnParentSet()
    {
        base.OnParentSet();
        Pintar();
    }

    private void Pintar()
    {
        if (_opciones.Length == 0)
        {
            return;
        }

        if (EnFichas)
        {
            var fichas = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
            for (var i = 0; i < _opciones.Length; i++)
            {
                // Con su propio espacio alrededor: FlexLayout recorta los márgenes.
                fichas.Add(new Grid { HeightRequest = 44, Padding = new Thickness(0, 0, 8, 8), Children = { CrearFicha(i) } });
            }

            Content = fichas;
            return;
        }

        var rejilla = new Grid { HeightRequest = 40, ColumnSpacing = 4 };
        for (var i = 0; i < _opciones.Length; i++)
        {
            rejilla.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            rejilla.Add(CrearPestana(i), i);
        }

        var marco = new Border { Padding = 4, StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 10 }, Content = rejilla };
        marco.SetDynamicResource(BackgroundColorProperty, "SuperficieActiva");
        Content = marco;
    }

    private View CrearPestana(int indice)
    {
        var elegida = indice == Indice;
        var texto = ListaDeFilas.Texto(_opciones[indice], elegida ? "BotonPrimarioTexto" : "TextoSuave", 13, negrita: true);
        texto.HorizontalOptions = texto.VerticalOptions = LayoutOptions.Center;
        var pestana = new Border { StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 8 }, Content = texto };
        if (elegida)
        {
            pestana.SetDynamicResource(BackgroundColorProperty, "BotonPrimario");
        }
        else
        {
            // Un fondo puesto a mano gana al del tema: solo se pone en la que no está elegida.
            pestana.BackgroundColor = Colors.Transparent;
        }

        return ConToque(pestana, indice);
    }

    private View CrearFicha(int indice)
    {
        var elegida = indice == Indice;
        var texto = ListaDeFilas.Texto((elegida ? "✓  " : string.Empty) + _opciones[indice], elegida ? "Info" : "Texto", 13);
        texto.FontFamily = "InterMedium";
        texto.VerticalOptions = LayoutOptions.Center;
        var ficha = new Border
        {
            HeightRequest = 36,
            Padding = new Thickness(14, 0),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 18 },
            Content = texto
        };
        ficha.SetDynamicResource(BackgroundColorProperty, elegida ? "InfoFondo" : "Superficie");
        ficha.SetDynamicResource(Border.StrokeProperty, elegida ? "SeleccionBorde" : "BordeControl");
        return ConToque(ficha, indice);
    }

    private Border ConToque(Border vista, int indice)
    {
        SemanticProperties.SetDescription(vista, _opciones[indice]);
        var tocar = new TapGestureRecognizer();
        tocar.Tapped += (_, _) => Indice = indice;
        vista.GestureRecognizers.Add(tocar);
        return vista;
    }
}
