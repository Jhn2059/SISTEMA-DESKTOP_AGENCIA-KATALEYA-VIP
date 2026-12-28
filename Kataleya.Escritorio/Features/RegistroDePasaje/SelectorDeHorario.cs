using Kataleya.Escritorio.Components.Common;
using Microsoft.Maui.Controls.Shapes;
using Path = Microsoft.Maui.Controls.Shapes.Path;

namespace Kataleya.Escritorio.Features.RegistroDePasaje;

/// <summary>
/// Lista de horarios del viaje (RP-4 y RP-5): cada uno con sus asientos libres; los que ya
/// salieron se ven grises, con «Ya salió», y no se pueden elegir. El selector de Windows no deja
/// desactivar una opción, por eso la lista es propia.
/// </summary>
public sealed class SelectorDeHorario : ContentView
{
    public static readonly BindableProperty HorariosProperty = BindableProperty.Create(
        nameof(Horarios), typeof(IEnumerable<OpcionDeHora>), typeof(SelectorDeHorario));

    public static readonly BindableProperty ElegidoProperty = BindableProperty.Create(
        nameof(Elegido), typeof(OpcionDeHora), typeof(SelectorDeHorario), null, BindingMode.TwoWay,
        propertyChanged: (selector, _, _) => ((SelectorDeHorario)selector).Actualizar());

    private const double AltoDeOpcion = 36;
    private const double AnchoDeLista = 172;

    private readonly Button _campo = new()
    {
        BackgroundColor = Colors.Transparent,
        BorderWidth = 0,
        Padding = new Thickness(8, 0),
        HeightRequest = 36,
        FontFamily = "InterRegular",
        FontSize = 14
    };

    private readonly Label _texto = new()
    {
        FontSize = 14,
        Margin = new Thickness(8, 0, 0, 0),
        InputTransparent = true,
        VerticalOptions = LayoutOptions.Center
    };

    private Grid? _capa;

    public SelectorDeHorario()
    {
        var flecha = new Path
        {
            Data = (Geometry)Application.Current!.Resources["IconoChevron"],
            WidthRequest = 12,
            HeightRequest = 12,
            StrokeThickness = 1.75,
            Margin = new Thickness(0, 0, 8, 0),
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.Center,
            InputTransparent = true
        };
        flecha.SetDynamicResource(Shape.StrokeProperty, "TextoSuave");
        _campo.Clicked += (_, _) => Alternar();
        Content = new Grid { _campo, _texto, flecha };
        Unloaded += (_, _) => Cerrar();
        Actualizar();
    }

    /// <summary>Se eligió un horario de la lista (no avisa cuando lo propone el sistema).</summary>
    public event EventHandler? HorarioElegido;

    public IEnumerable<OpcionDeHora>? Horarios
    {
        get => (IEnumerable<OpcionDeHora>?)GetValue(HorariosProperty);
        set => SetValue(HorariosProperty, value);
    }

    public OpcionDeHora? Elegido
    {
        get => (OpcionDeHora?)GetValue(ElegidoProperty);
        set => SetValue(ElegidoProperty, value);
    }

    private void Actualizar()
    {
        _texto.Text = Elegido?.Texto ?? "Seleccione";
        _texto.SetDynamicResource(Label.TextColorProperty, Elegido is null ? "TextoSuave" : "Texto");
        SemanticProperties.SetDescription(_campo, $"Horario: {_texto.Text}");
    }

    private void Alternar()
    {
        if (_capa is not null)
        {
            Cerrar();
            return;
        }

        var opciones = Horarios?.ToList() ?? [];
        if (opciones.Count == 0 || Dialogo.ObtenerContenedor(Pagina()) is not { } contenedor)
        {
            return;
        }

        var lista = new VerticalStackLayout { Spacing = 0 };
        foreach (var opcion in opciones)
        {
            lista.Add(CrearOpcion(opcion));
        }

        var alto = Math.Min(opciones.Count, 8) * AltoDeOpcion;
        var (x, y) = PosicionEn(contenedor);
        var marco = new Border
        {
            Padding = new Thickness(4),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 8 },
            WidthRequest = AnchoDeLista,
            HeightRequest = alto + 10,
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Start,
            Margin = new Thickness(Math.Max(0, x + Width - AnchoDeLista), y + 40, 0, 0),
            Shadow = new Shadow { Brush = Brush.Black, Opacity = 0.18f, Radius = 14, Offset = new Point(0, 4) },
            Content = new ScrollView { Content = lista }
        };
        marco.SetDynamicResource(BackgroundColorProperty, "Superficie");
        marco.SetDynamicResource(Border.StrokeProperty, "Borde");

        var fondo = new BoxView { Color = Colors.Transparent };
        var cierre = new TapGestureRecognizer();
        cierre.Tapped += (_, _) => Cerrar();
        fondo.GestureRecognizers.Add(cierre);

        _capa = new Grid { ZIndex = 50 };
        _capa.Add(fondo);
        _capa.Add(marco);
        Dialogo.AjustarAlContenedor(contenedor, _capa);
        contenedor.Children.Add(_capa);
    }

    private Button CrearOpcion(OpcionDeHora opcion)
    {
        var elegida = opcion.Hora == Elegido?.Hora;
        var boton = new Button
        {
            Text = opcion.TextoDeLaLista,
            HeightRequest = AltoDeOpcion,
            Padding = new Thickness(10, 0),
            CornerRadius = 6,
            BorderWidth = 0,
            FontFamily = elegida ? "InterSemiBold" : "InterRegular",
            FontSize = 14,
            HorizontalOptions = LayoutOptions.Fill,
            IsEnabled = opcion.SePuedeElegir
        };
        boton.SetDynamicResource(BackgroundColorProperty, elegida ? "InfoFondo" : "Superficie");
        boton.SetDynamicResource(
            Button.TextColorProperty,
            opcion.YaSalio ? "TextoSuave" : elegida ? "InfoTexto" : "Texto");
        boton.Opacity = opcion.YaSalio ? 0.6 : 1;
        boton.Clicked += (_, _) =>
        {
            Cerrar();
            Elegido = opcion;
            HorarioElegido?.Invoke(this, EventArgs.Empty);
        };
        return boton;
    }

    private void Cerrar()
    {
        if (_capa?.Parent is Layout padre)
        {
            padre.Children.Remove(_capa);
        }

        _capa = null;
    }

    private Page? Pagina()
    {
        Element? actual = this;
        while (actual is not null and not Page)
        {
            actual = actual.Parent;
        }

        return actual as Page;
    }

    private (double X, double Y) PosicionEn(VisualElement contenedor)
    {
        double x = 0, y = 0;
        for (Element? actual = this; actual is not null && !ReferenceEquals(actual, contenedor); actual = actual.Parent)
        {
            if (actual is not VisualElement vista)
            {
                continue;
            }

            x += vista.X;
            y += vista.Y;
            if (vista is ScrollView desplazable)
            {
                x -= desplazable.ScrollX;
                y -= desplazable.ScrollY;
            }
        }

        return (x, y);
    }
}
