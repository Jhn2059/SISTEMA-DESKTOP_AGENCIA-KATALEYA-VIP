using Kataleya.Escritorio.Features.Comun;
using Microsoft.Maui.Controls.Shapes;
using Path = Microsoft.Maui.Controls.Shapes.Path;

namespace Kataleya.Escritorio.Components.Common;

internal static class Tonos
{
    /// <summary>Claves de color (fondo, borde, texto) de cada tono, en los dos temas.</summary>
    public static (string Fondo, string Borde, string Texto) Claves(Tono tono) => tono switch
    {
        Tono.Azul => ("InfoFondo", "InfoBorde", "InfoTexto"),
        Tono.Verde => ("ExitoFondo", "ExitoBorde", "Exito"),
        Tono.Ambar => ("AdvertenciaFondo", "AdvertenciaBorde", "AdvertenciaTexto"),
        Tono.Rojo => ("AcentoFondo", "AcentoBorde", "PeligroTexto"),
        _ => ("SuperficieActiva", "Borde", "TextoSuave")
    };
}

/// <summary>Insignia de estado: «En viaje», «Autorizada», «Pendiente»…</summary>
public sealed class Insignia : Border
{
    private readonly Label _texto = new()
    {
        FontFamily = "InterSemiBold",
        FontSize = 12,
        VerticalOptions = LayoutOptions.Center
    };

    public Insignia()
    {
        StrokeThickness = 1;
        StrokeShape = new RoundRectangle { CornerRadius = 12 };
        Padding = new Thickness(10, 0);
        HeightRequest = 24;
        HorizontalOptions = LayoutOptions.Start;
        VerticalOptions = LayoutOptions.Center;
        Content = _texto;
        Tono = Tono.Neutro;
    }

    public string Texto
    {
        get => _texto.Text;
        set => _texto.Text = value;
    }

    public Tono Tono
    {
        set
        {
            var (fondo, borde, texto) = Tonos.Claves(value);
            SetDynamicResource(BackgroundColorProperty, fondo);
            SetDynamicResource(StrokeProperty, borde);
            _texto.SetDynamicResource(Label.TextColorProperty, texto);
        }
    }
}

/// <summary>Recuadro de aviso con ícono. Sin texto, no ocupa lugar.</summary>
public sealed class Aviso : Border
{
    public static readonly BindableProperty TextoProperty = BindableProperty.Create(
        nameof(Texto), typeof(string), typeof(Aviso), string.Empty,
        propertyChanged: (aviso, _, _) => ((Aviso)aviso).Actualizar());

    public static readonly BindableProperty TonoProperty = BindableProperty.Create(
        nameof(Tono), typeof(Tono), typeof(Aviso), Tono.Azul,
        propertyChanged: (aviso, _, _) => ((Aviso)aviso).Actualizar());

    private readonly Label _texto = new() { FontSize = 13, LineBreakMode = LineBreakMode.WordWrap, VerticalOptions = LayoutOptions.Center };
    private readonly Path _icono = new() { WidthRequest = 18, HeightRequest = 18, VerticalOptions = LayoutOptions.Start };

    private string? _otroIcono;

    public Aviso()
    {
        StrokeThickness = 1;
        StrokeShape = new RoundRectangle { CornerRadius = 8 };
        Padding = new Thickness(12, 10);
        var rejilla = new Grid
        {
            ColumnDefinitions = { new(18), new(GridLength.Star) },
            ColumnSpacing = 10
        };
        rejilla.Add(_icono, 0);
        rejilla.Add(_texto, 1);
        Content = rejilla;
        Actualizar();
    }

    public string? Texto
    {
        get => (string?)GetValue(TextoProperty);
        set => SetValue(TextoProperty, value);
    }

    /// <summary>Otro ícono en lugar del que toca por el tono.</summary>
    public string? Icono
    {
        get => _otroIcono;
        set
        {
            _otroIcono = value;
            Actualizar();
        }
    }

    public Tono Tono
    {
        get => (Tono)GetValue(TonoProperty);
        set => SetValue(TonoProperty, value);
    }

    private void Actualizar()
    {
        IsVisible = !string.IsNullOrWhiteSpace(Texto);
        _texto.Text = Texto;
        var (fondo, borde, texto) = Tonos.Claves(Tono);
        SetDynamicResource(BackgroundColorProperty, fondo);
        SetDynamicResource(StrokeProperty, borde);
        _texto.SetDynamicResource(Label.TextColorProperty, texto);
        _icono.SetDynamicResource(Shape.StrokeProperty, texto);
        _icono.Data = Iconos.Buscar(_otroIcono ?? Tono switch
        {
            Tono.Rojo => "IconoAlerta",
            Tono.Ambar => "IconoAlertaTriangulo",
            Tono.Verde => "IconoCheckCirculo",
            _ => "IconoInfo"
        });
    }
}

internal static class Iconos
{
    public static Geometry? Buscar(string clave) =>
        Application.Current?.Resources.TryGetValue(clave, out var valor) == true ? valor as Geometry : null;
}

/// <summary>Selector de pestañas del diseño: caja gris con la opción elegida en azul.</summary>
public sealed class Segmentos : Border
{
    public static readonly BindableProperty IndiceProperty = BindableProperty.Create(
        nameof(Indice), typeof(int), typeof(Segmentos), 0, BindingMode.TwoWay,
        propertyChanged: (segmentos, _, _) => ((Segmentos)segmentos).Actualizar());

    private readonly HorizontalStackLayout _fila = new() { Spacing = 0 };

    public Segmentos()
    {
        StrokeThickness = 1;
        StrokeShape = new RoundRectangle { CornerRadius = 10 };
        Padding = new Thickness(3);
        HeightRequest = 40;
        HorizontalOptions = LayoutOptions.Start;
        SetDynamicResource(BackgroundColorProperty, "BarraOcupacion");
        SetDynamicResource(StrokeProperty, "Borde");
        Content = _fila;
    }

    public double AnchoDeOpcion { get; set; } = 176;

    /// <summary>«Conductores|Vehículos».</summary>
    public string Opciones
    {
        set
        {
            _fila.Clear();
            foreach (var texto in value.Split('|'))
            {
                var indice = _fila.Count;
                var boton = new Button
                {
                    Text = texto,
                    HeightRequest = 32,
                    WidthRequest = AnchoDeOpcion,
                    Padding = new Thickness(8, 0),
                    CornerRadius = 7,
                    BorderWidth = 0
                };
                boton.Clicked += (_, _) => Indice = indice;
                _fila.Add(boton);
            }

            Actualizar();
        }
    }

    public int Indice
    {
        get => (int)GetValue(IndiceProperty);
        set => SetValue(IndiceProperty, value);
    }

    private void Actualizar()
    {
        for (var i = 0; i < _fila.Count; i++)
        {
            var boton = (Button)_fila[i];
            var elegida = i == Indice;
            boton.SetDynamicResource(BackgroundColorProperty, elegida ? "BotonPrimario" : "BarraOcupacion");
            boton.SetDynamicResource(Button.TextColorProperty, elegida ? "BotonPrimarioTexto" : "Texto");
            SemanticProperties.SetHint(boton, elegida ? "Elegida" : string.Empty);
        }
    }
}

/// <summary>Botón con el ícono del diseño a la izquierda del texto.</summary>
public sealed class BotonConIcono : Grid
{
    public static readonly BindableProperty ComandoProperty = BindableProperty.Create(
        nameof(Comando), typeof(System.Windows.Input.ICommand), typeof(BotonConIcono), null,
        propertyChanged: (boton, _, valor) => ((BotonConIcono)boton)._boton.Command = (System.Windows.Input.ICommand?)valor);

    private readonly Button _boton = new() { Padding = new Thickness(44, 0, 16, 0) };
    private readonly Path _icono = new()
    {
        WidthRequest = 18,
        HeightRequest = 18,
        Margin = new Thickness(16, 0, 0, 0),
        HorizontalOptions = LayoutOptions.Start,
        VerticalOptions = LayoutOptions.Center,
        InputTransparent = true
    };

    public BotonConIcono()
    {
        HorizontalOptions = LayoutOptions.Start;
        VerticalOptions = LayoutOptions.Center;
        Add(_boton);
        Add(_icono);
        Principal = false;
    }

    public string Texto
    {
        set => _boton.Text = value;
    }

    /// <summary>Solo el ícono, en un botón de 36 × 36; <paramref name="value"/> es el nombre que se lee.</summary>
    public string SoloIcono
    {
        set
        {
            _boton.WidthRequest = 36;
            _boton.Padding = new Thickness(0);
            _icono.Margin = new Thickness(0);
            _icono.HorizontalOptions = LayoutOptions.Center;
            _icono.WidthRequest = _icono.HeightRequest = 12;
            SemanticProperties.SetDescription(_boton, value);
        }
    }

    /// <summary>Gira el ícono: la flecha hacia abajo, con -90, apunta a la derecha.</summary>
    public double Giro
    {
        set
        {
            _icono.Rotation = value;
            _icono.WidthRequest = _icono.HeightRequest = 12;
        }
    }

    protected override void OnPropertyChanged(string? propertyName = null)
    {
        base.OnPropertyChanged(propertyName);
        if (propertyName == nameof(IsEnabled))
        {
            Opacity = IsEnabled ? 1 : 0.5;
        }
    }

    public string Icono
    {
        set => _icono.Data = Iconos.Buscar(value);
    }

    public bool Principal
    {
        set
        {
            _boton.BorderWidth = value ? 0 : 1;
            _boton.SetDynamicResource(BackgroundColorProperty, value ? "BotonPrimario" : "BotonOscuro");
            _boton.SetDynamicResource(Button.TextColorProperty, value ? "BotonPrimarioTexto" : "Texto");
            _icono.SetDynamicResource(Shape.StrokeProperty, value ? "BotonPrimarioTexto" : "Texto");
        }
    }

    public System.Windows.Input.ICommand? Comando
    {
        get => (System.Windows.Input.ICommand?)GetValue(ComandoProperty);
        set => SetValue(ComandoProperty, value);
    }
}

/// <summary>Tarjeta blanca con ícono, título y nota.</summary>
[ContentProperty(nameof(Cuerpo))]
public sealed class Tarjeta : Border
{
    public static readonly BindableProperty TituloProperty = BindableProperty.Create(
        nameof(Titulo), typeof(string), typeof(Tarjeta), string.Empty,
        propertyChanged: (tarjeta, _, valor) => ((Tarjeta)tarjeta)._titulo.Text = (string?)valor);

    public static readonly BindableProperty NotaProperty = BindableProperty.Create(
        nameof(Nota), typeof(string), typeof(Tarjeta), string.Empty,
        propertyChanged: (tarjeta, _, valor) => ((Tarjeta)tarjeta)._nota.Text = (string?)valor);

    private readonly Label _titulo = new() { FontFamily = "InterSemiBold", FontSize = 16, VerticalOptions = LayoutOptions.Center };
    private readonly Label _nota = new() { FontSize = 12, VerticalOptions = LayoutOptions.Center };
    private readonly Path _icono = new() { WidthRequest = 20, HeightRequest = 20, VerticalOptions = LayoutOptions.Center };
    private readonly Grid _raiz = new() { RowDefinitions = { new(GridLength.Auto), new(GridLength.Star) }, RowSpacing = 12 };

    public Tarjeta()
    {
        StrokeThickness = 1;
        StrokeShape = new RoundRectangle { CornerRadius = 12 };
        Padding = new Thickness(20, 14, 20, 16);
        SetDynamicResource(BackgroundColorProperty, "Superficie");
        SetDynamicResource(StrokeProperty, "Borde");
        _nota.SetDynamicResource(Label.TextColorProperty, "TextoSuave");
        _titulo.SetDynamicResource(Label.TextColorProperty, "Texto");
        _icono.SetDynamicResource(Shape.StrokeProperty, "Texto");
        _raiz.Add(new HorizontalStackLayout { Spacing = 12, HeightRequest = 26, Children = { _icono, _titulo, _nota } });
        Content = _raiz;
    }

    public string? Titulo
    {
        get => (string?)GetValue(TituloProperty);
        set => SetValue(TituloProperty, value);
    }

    public string? Nota
    {
        get => (string?)GetValue(NotaProperty);
        set => SetValue(NotaProperty, value);
    }

    public string Icono
    {
        set => _icono.Data = Iconos.Buscar(value);
    }

    public View Cuerpo
    {
        set => _raiz.Add(value, 0, 1);
    }
}
