using Kataleya.Escritorio.Components.Common;
using Microsoft.Maui.Controls.Shapes;

namespace Kataleya.Movil.Components;

/// <summary>Una opción de la hoja: clave, texto, ícono (clave de Iconos.xaml) y, si hay, su grupo.</summary>
public sealed record OpcionDeHoja(string Clave, string Texto, string Icono, string? Grupo = null, bool EsPeligro = false);

/// <summary>
/// Hoja inferior del celular: «Más opciones», la cuenta, las listas (MOV-2), el calendario y el
/// selector de hora. Sube desde abajo sobre la pantalla oscurecida, mide como máximo el 85 % del alto
/// y se cierra con la «X», tocando el fondo, deslizándola hacia abajo o con «atrás».
/// </summary>
public static class HojaInferior
{
    private const double AltoMaximo = 0.85;

    private static Action? _cerrarLaAbierta;

    /// <summary>«Atrás» de Android cierra primero la hoja abierta.</summary>
    public static bool CerrarSiEstaAbierta()
    {
        if (_cerrarLaAbierta is null)
        {
            return false;
        }

        _cerrarLaAbierta();
        return true;
    }

    /// <summary>Hoja con contenido libre y el botón «Cerrar» (p. ej. «Acerca del sistema»).</summary>
    public static Task MostrarContenidoAsync(ContentPage pagina, View cuerpo) =>
        MostrarAsync(pagina, null, [], cuerpo, conBotonCerrar: true);

    public static async Task<string?> MostrarAsync(
        ContentPage pagina,
        string? titulo,
        IReadOnlyList<OpcionDeHoja> opciones,
        View? encabezado = null,
        bool conBotonCerrar = false,
        string? ayuda = null)
    {
        string? elegida = null;
        await AbrirAsync(pagina, titulo, ayuda, cerrar =>
        {
            var contenido = new VerticalStackLayout { Spacing = 0 };
            if (encabezado is not null)
            {
                contenido.Add(encabezado);
            }

            string? grupo = null;
            foreach (var opcion in opciones)
            {
                if (opcion.Grupo is not null && opcion.Grupo != grupo)
                {
                    grupo = opcion.Grupo;
                    var texto = new Label { Text = grupo, FontFamily = "InterMedium", FontSize = 13, Margin = new Thickness(0, 10, 0, 6) };
                    texto.SetDynamicResource(Label.TextColorProperty, "TextoSuave");
                    contenido.Add(texto);
                }

                contenido.Add(CrearOpcion(opcion, () =>
                {
                    elegida = opcion.Clave;
                    cerrar();
                }));
            }

            if (conBotonCerrar)
            {
                var boton = new Button { Text = "Cerrar", Margin = new Thickness(0, 16, 0, 0), Style = Estilo("BotonContornoMovil") };
                boton.Clicked += (_, _) => cerrar();
                contenido.Add(boton);
            }

            return contenido;
        });
        return elegida;
    }

    /// <summary>Abre la hoja con el cuerpo que crea <paramref name="crearCuerpo"/> y espera a que se cierre.</summary>
    public static async Task AbrirAsync(ContentPage pagina, string? titulo, string? ayuda, Func<Action, View> crearCuerpo)
    {
        if (Dialogo.ObtenerContenedor(pagina) is not Grid raiz)
        {
            return;
        }

        var cerrada = new TaskCompletionSource();
        void Cerrar() => cerrada.TrySetResult();

        // Encima de los formularios (100): sus listas también se abren en una hoja.
        var capa = new Grid { ZIndex = 120 };
        Dialogo.AjustarAlContenedor(raiz, capa);
        var velo = new BoxView
        {
            Color = Colors.Black,
            Opacity = Application.Current?.RequestedTheme == AppTheme.Dark ? 0.6 : 0.48
        };
        var tocarFuera = new TapGestureRecognizer();
        tocarFuera.Tapped += (_, _) => Cerrar();
        velo.GestureRecognizers.Add(tocarFuera);
        capa.Add(velo);

        var alto = pagina.Height > 0 ? pagina.Height * AltoMaximo : 640;
        var filas = new Grid { RowDefinitions = { new(GridLength.Auto), new(GridLength.Auto) } };
        filas.Add(CrearCabecera(titulo, ayuda, Cerrar), 0, 0);
        filas.Add(new ScrollView
        {
            Content = crearCuerpo(Cerrar),
            MaximumHeightRequest = alto - (titulo is null ? 50 : 100)
        }, 0, 1);

        var hoja = new Border
        {
            Padding = new Thickness(16, 10, 16, 24),
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(20, 20, 0, 0) },
            VerticalOptions = LayoutOptions.End,
            Content = filas,
            TranslationY = alto
        };
        hoja.SetDynamicResource(VisualElement.BackgroundColorProperty, "Superficie");
        capa.Add(hoja);

        var anterior = _cerrarLaAbierta;
        _cerrarLaAbierta = Cerrar;
        raiz.Add(capa);
        await hoja.TranslateToAsync(0, 0, 180, Easing.CubicOut);
        try
        {
            await cerrada.Task;
        }
        finally
        {
            _cerrarLaAbierta = anterior;
            await hoja.TranslateToAsync(0, alto, 140, Easing.CubicIn);
            raiz.Remove(capa);
        }
    }

    private static View CrearCabecera(string? titulo, string? ayuda, Action cerrar)
    {
        var asa = new BoxView
        {
            WidthRequest = 32,
            HeightRequest = 4,
            CornerRadius = 2,
            HorizontalOptions = LayoutOptions.Center,
            Margin = new Thickness(0, 0, 0, 14)
        };
        asa.SetDynamicResource(BoxView.ColorProperty, "BordeControl");
        var cabecera = new VerticalStackLayout { BackgroundColor = Colors.Transparent, Children = { asa } };

        if (titulo is not null)
        {
            var texto = new Label { Text = titulo, FontFamily = "InterSemiBold", FontSize = 18, VerticalOptions = LayoutOptions.Center };
            texto.SetDynamicResource(Label.TextColorProperty, "Texto");
            var x = new Grid { WidthRequest = 44, HeightRequest = 36, BackgroundColor = Colors.Transparent };
            x.Add(BarraSuperiorMovil.Icono("IconoCerrar", "TextoSuave", 16));
            SemanticProperties.SetDescription(x, "Cerrar");
            var tocar = new TapGestureRecognizer();
            tocar.Tapped += (_, _) => cerrar();
            x.GestureRecognizers.Add(tocar);
            var fila = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
            fila.Add(texto, 0);
            fila.Add(x, 1);
            cabecera.Add(fila);
            if (!string.IsNullOrWhiteSpace(ayuda))
            {
                var nota = new Label { Text = ayuda, FontSize = 12 };
                nota.SetDynamicResource(Label.TextColorProperty, "TextoSuave");
                cabecera.Add(nota);
            }

            cabecera.Add(new BoxView { HeightRequest = 8, Color = Colors.Transparent });
        }

        // Deslizar hacia abajo desde la cabecera: el cuerpo se queda con su propio desplazamiento.
        var deslizar = new SwipeGestureRecognizer { Direction = SwipeDirection.Down };
        deslizar.Swiped += (_, _) => cerrar();
        cabecera.GestureRecognizers.Add(deslizar);
        return cabecera;
    }

    private static View CrearOpcion(OpcionDeHoja opcion, Action alTocar)
    {
        var color = opcion.EsPeligro ? "PeligroTexto" : "Texto";
        var texto = new Label { Text = opcion.Texto, FontSize = 15, VerticalOptions = LayoutOptions.Center };
        texto.SetDynamicResource(Label.TextColorProperty, color);
        var flecha = BarraSuperiorMovil.Icono("IconoChevron", "TextoSuave", 14);
        flecha.Rotation = -90;
        var fila = new Grid
        {
            HeightRequest = 48,
            ColumnDefinitions = { new(20), new(GridLength.Star), new(GridLength.Auto) },
            ColumnSpacing = 12,
            BackgroundColor = Colors.Transparent
        };
        fila.Add(BarraSuperiorMovil.Icono(opcion.Icono, color, 20), 0);
        fila.Add(texto, 1);
        fila.Add(flecha, 2);
        SemanticProperties.SetDescription(fila, opcion.Texto);
        var toque = new TapGestureRecognizer();
        toque.Tapped += (_, _) => alTocar();
        fila.GestureRecognizers.Add(toque);
        return fila;
    }

    internal static Style? Estilo(string clave) =>
        Application.Current?.Resources.TryGetValue(clave, out var valor) == true ? valor as Style : null;
}
