using Kataleya.Cliente;
using Kataleya.Dominio.Enums;
using Kataleya.Escritorio.Components.Common;
using Kataleya.Escritorio.Servicios;
using Kataleya.Movil.Servicios;
using Microsoft.Maui.Controls.Shapes;

namespace Kataleya.Movil.Components;

/// <summary>
/// Barra superior del celular (punto 85): el título de la pantalla y, a la derecha, el botón de la
/// cuenta. Las pantallas de «Más opciones», el detalle y los segundos pasos llevan la flecha de volver.
/// </summary>
public sealed class BarraSuperiorMovil : ContentView
{
    public static readonly BindableProperty TituloProperty = BindableProperty.Create(
        nameof(Titulo), typeof(string), typeof(BarraSuperiorMovil), string.Empty,
        propertyChanged: (barra, _, valor) => ((BarraSuperiorMovil)barra)._titulo.Text = (string?)valor);

    public static readonly BindableProperty SubtituloProperty = BindableProperty.Create(
        nameof(Subtitulo), typeof(string), typeof(BarraSuperiorMovil), string.Empty,
        propertyChanged: (barra, _, valor) =>
        {
            var texto = ((BarraSuperiorMovil)barra)._subtitulo;
            texto.Text = (string?)valor;
            texto.IsVisible = !string.IsNullOrEmpty(texto.Text);
        });

    public static readonly BindableProperty ConVolverProperty = BindableProperty.Create(
        nameof(ConVolver), typeof(bool), typeof(BarraSuperiorMovil), false,
        propertyChanged: (barra, _, valor) =>
        {
            var superior = (BarraSuperiorMovil)barra;
            superior._volver.IsVisible = (bool)valor;
            superior._cuenta.IsVisible = !(bool)valor;
        });

    private readonly Label _titulo = new() { FontFamily = "InterSemiBold", FontSize = 18, LineBreakMode = LineBreakMode.TailTruncation };
    private readonly Label _subtitulo = new() { FontSize = 12, IsVisible = false };
    private readonly Grid _volver;
    private readonly Border _cuenta;

    public BarraSuperiorMovil()
    {
        _titulo.SetDynamicResource(Label.TextColorProperty, "Texto");
        _subtitulo.SetDynamicResource(Label.TextColorProperty, "TextoSuave");

        _volver = new Grid
        {
            WidthRequest = 40,
            HeightRequest = 48,
            Margin = new Thickness(-8, 0, 0, 0),
            BackgroundColor = Colors.Transparent,
            IsVisible = false,
            Children = { Icono("IconoChevronIzquierda", "Texto", 18) }
        };
        SemanticProperties.SetDescription(_volver, "Volver");
        var tocarVolver = new TapGestureRecognizer();
        tocarVolver.Tapped += async (_, _) =>
        {
            if (Volver is not null)
            {
                Volver.Invoke(this, EventArgs.Empty);
                return;
            }

            await ServiciosMovil.Obtener<INavegacion>().VolverAsync();
        };
        _volver.GestureRecognizers.Add(tocarVolver);

        _cuenta = Avatar(40, 20);
        SemanticProperties.SetDescription(_cuenta, "Cuenta");
        var tocarCuenta = new TapGestureRecognizer();
        tocarCuenta.Tapped += async (_, _) => await AbrirCuentaAsync();
        _cuenta.GestureRecognizers.Add(tocarCuenta);

        var fila = new Grid
        {
            Padding = new Thickness(16, 0),
            ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) },
            HeightRequest = 64
        };
        fila.SetDynamicResource(VisualElement.BackgroundColorProperty, "Superficie");
        fila.Add(_volver, 0);
        fila.Add(new VerticalStackLayout { VerticalOptions = LayoutOptions.Center, Children = { _titulo, _subtitulo } }, 1);
        fila.Add(_cuenta, 2);

        var linea = new BoxView { HeightRequest = 1, VerticalOptions = LayoutOptions.End };
        linea.SetDynamicResource(BoxView.ColorProperty, "Borde");
        Content = new Grid { Children = { fila, linea } };
    }

    /// <summary>Lo que hace la flecha; sin manejador, vuelve a la pantalla anterior.</summary>
    public event EventHandler? Volver;

    public string? Titulo
    {
        get => (string?)GetValue(TituloProperty);
        set => SetValue(TituloProperty, value);
    }

    public string? Subtitulo
    {
        get => (string?)GetValue(SubtituloProperty);
        set => SetValue(SubtituloProperty, value);
    }

    public bool ConVolver
    {
        get => (bool)GetValue(ConVolverProperty);
        set => SetValue(ConVolverProperty, value);
    }

    /// <summary>La hoja de la cuenta: quién es, el tema, «Acerca del sistema» y «Cerrar sesión».</summary>
    private async Task AbrirCuentaAsync()
    {
        if (Pagina() is not { } pagina)
        {
            return;
        }

        var cuenta = ServiciosMovil.Obtener<ClienteApi>().CuentaActual;
        var nombre = new Label { Text = cuenta?.NombreUsuario, FontFamily = "InterSemiBold", FontSize = 15 };
        nombre.SetDynamicResource(Label.TextColorProperty, "Texto");
        var detalle = new Label { Text = $"{cuenta?.Rol} · Sede: {cuenta?.Sede}", FontSize = 12 };
        detalle.SetDynamicResource(Label.TextColorProperty, "TextoSuave");
        var encabezado = new VerticalStackLayout
        {
            Spacing = 16,
            Children =
            {
                new HorizontalStackLayout
                {
                    Spacing = 12,
                    Children = { Avatar(44, 22), new VerticalStackLayout { VerticalOptions = LayoutOptions.Center, Children = { nombre, detalle } } }
                },
                Linea(),
                CrearFilaDelTema(pagina),
                Linea()
            }
        };

        switch (await HojaInferior.MostrarAsync(
                    pagina,
                    null,
                    [new("acerca", "Acerca del sistema", "IconoInfo"), new("salir", "Cerrar sesión", "IconoSalir")],
                    encabezado))
        {
            case "acerca":
                await HojaInferior.MostrarContenidoAsync(pagina, AcercaDelSistema.Crear());
                break;
            case "salir" when await Dialogo.ConfirmarCierreDeSesionAsync():
                ServiciosMovil.Obtener<ClienteApi>().CerrarSesion();
                ServiciosMovil.Obtener<TemaServicio>().Aplicar(null);
                await ServiciosMovil.Obtener<INavegacion>().IrAlInicioDeSesionAsync();
                break;
        }
    }

    private static View CrearFilaDelTema(ContentPage pagina)
    {
        var titulo = new Label { Text = "Tema", FontSize = 15, VerticalOptions = LayoutOptions.Center };
        titulo.SetDynamicResource(Label.TextColorProperty, "Texto");
        var opciones = new HorizontalStackLayout();
        var marco = new Border
        {
            Padding = 4,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            Content = opciones
        };
        marco.SetDynamicResource(VisualElement.BackgroundColorProperty, "SuperficieActiva");

        void Pintar()
        {
            var oscuro = Application.Current?.RequestedTheme == AppTheme.Dark;
            opciones.Clear();
            opciones.Add(Crear("Claro", "IconoSol", Tema.Claro, !oscuro));
            opciones.Add(Crear("Oscuro", "IconoLuna", Tema.Oscuro, oscuro));
        }

        View Crear(string texto, string icono, Tema tema, bool activo)
        {
            var color = activo ? "BotonPrimarioTexto" : "TextoSuave";
            var etiqueta = new Label { Text = texto, FontFamily = "InterSemiBold", FontSize = 13, VerticalOptions = LayoutOptions.Center };
            etiqueta.SetDynamicResource(Label.TextColorProperty, color);
            var boton = new Border
            {
                HeightRequest = 32,
                Padding = new Thickness(10, 0),
                StrokeThickness = 0,
                StrokeShape = new RoundRectangle { CornerRadius = 8 },
                Content = new HorizontalStackLayout { Spacing = 6, Children = { Icono(icono, color, 16), etiqueta } }
            };
            if (activo)
            {
                boton.SetDynamicResource(VisualElement.BackgroundColorProperty, "BotonPrimario");
            }
            else
            {
                boton.BackgroundColor = Colors.Transparent;
            }

            SemanticProperties.SetDescription(boton, $"Tema {texto.ToLowerInvariant()}");
            var toque = new TapGestureRecognizer();
            toque.Tapped += async (_, _) =>
            {
                var cambio = MenuDeCuenta.CambiarTemaAsync(
                    pagina,
                    ServiciosMovil.Obtener<ClienteApi>(),
                    ServiciosMovil.Obtener<TemaServicio>(),
                    tema);
                Pintar();
                await cambio;
            };
            boton.GestureRecognizers.Add(toque);
            return boton;
        }

        Pintar();
        var fila = new Grid { ColumnDefinitions = { new(20), new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 12 };
        fila.Add(Icono("IconoTema", "Texto", 20), 0);
        fila.Add(titulo, 1);
        fila.Add(marco, 2);
        return fila;
    }

    private static BoxView Linea()
    {
        var linea = new BoxView { HeightRequest = 1 };
        linea.SetDynamicResource(BoxView.ColorProperty, "Borde");
        return linea;
    }

    private static Border Avatar(double tamano, double icono)
    {
        var avatar = new Border
        {
            WidthRequest = tamano,
            HeightRequest = tamano,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = tamano / 2 },
            VerticalOptions = LayoutOptions.Center,
            Content = Icono("IconoPersona", "TextoSuave", icono)
        };
        avatar.SetDynamicResource(VisualElement.BackgroundColorProperty, "SuperficieActiva");
        return avatar;
    }

    private ContentPage? Pagina()
    {
        Element? actual = this;
        while (actual is not null and not ContentPage)
        {
            actual = actual.Parent;
        }

        return actual as ContentPage;
    }

    internal static Microsoft.Maui.Controls.Shapes.Path Icono(string clave, string color, double tamano)
    {
        var icono = new Microsoft.Maui.Controls.Shapes.Path
        {
            Data = Application.Current?.Resources.TryGetValue(clave, out var valor) == true ? valor as Geometry : null,
            WidthRequest = tamano,
            HeightRequest = tamano,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center
        };
        icono.SetDynamicResource(Shape.StrokeProperty, color);
        return icono;
    }
}
