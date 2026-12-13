using Microsoft.Maui.Controls.Shapes;

namespace Kataleya.Movil.Components;

/// <summary>Una opción de la hoja: clave, texto e ícono (clave de Iconos.xaml).</summary>
public sealed record OpcionDeHoja(string Clave, string Texto, string Icono);

/// <summary>
/// Hoja inferior del diseño del celular («Más opciones» y el menú de la cuenta, IU-P02):
/// sube desde abajo sobre la pantalla oscurecida; tocar fuera la cierra.
/// </summary>
public static class HojaInferior
{
    /// <summary>Hoja con contenido libre y el botón «Cerrar» (p. ej. «Acerca del sistema»).</summary>
    public static Task MostrarContenidoAsync(ContentPage pagina, View cuerpo) =>
        MostrarAsync(pagina, null, [], cuerpo, conBotonCerrar: true);

    public static async Task<string?> MostrarAsync(
        ContentPage pagina,
        string? titulo,
        IReadOnlyList<OpcionDeHoja> opciones,
        View? encabezado = null,
        bool conBotonCerrar = false)
    {
        if (pagina.Content is not Grid raiz)
        {
            return null;
        }

        var resultado = new TaskCompletionSource<string?>();
        var capa = new Grid { ZIndex = 90 };
        if (raiz.RowDefinitions.Count > 1)
        {
            Grid.SetRowSpan(capa, raiz.RowDefinitions.Count);
        }

        var velo = new BoxView
        {
            Color = Colors.Black,
            Opacity = Application.Current?.RequestedTheme == AppTheme.Dark ? 0.6 : 0.38
        };
        var cerrar = new TapGestureRecognizer();
        cerrar.Tapped += (_, _) => resultado.TrySetResult(null);
        velo.GestureRecognizers.Add(cerrar);
        capa.Children.Add(velo);

        var contenido = new VerticalStackLayout { Spacing = 0 };
        var asa = new BoxView
        {
            WidthRequest = 36,
            HeightRequest = 4,
            CornerRadius = 2,
            HorizontalOptions = LayoutOptions.Center,
            Margin = new Thickness(0, 0, 0, 16)
        };
        asa.SetDynamicResource(BoxView.ColorProperty, "BordeControl");
        contenido.Children.Add(asa);

        if (encabezado is not null)
        {
            contenido.Children.Add(encabezado);
        }

        if (!string.IsNullOrWhiteSpace(titulo))
        {
            var etiqueta = new Label
            {
                Text = titulo,
                FontFamily = "InterSemiBold",
                FontSize = 17,
                Margin = new Thickness(0, 0, 0, 12)
            };
            etiqueta.SetDynamicResource(Label.TextColorProperty, "Texto");
            contenido.Children.Add(etiqueta);
        }

        for (var indice = 0; indice < opciones.Count; indice++)
        {
            var opcion = opciones[indice];
            if (indice > 0 || encabezado is not null)
            {
                var linea = new BoxView { HeightRequest = 1 };
                linea.SetDynamicResource(BoxView.ColorProperty, "Borde");
                contenido.Children.Add(linea);
            }

            var fila = new Grid
            {
                HeightRequest = 56,
                ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) },
                ColumnSpacing = 14,
                BackgroundColor = Colors.Transparent
            };
            var icono = new Microsoft.Maui.Controls.Shapes.Path
            {
                Data = Recurso<Geometry>(opcion.Icono),
                WidthRequest = 22,
                HeightRequest = 22,
                VerticalOptions = LayoutOptions.Center
            };
            icono.SetDynamicResource(Shape.StrokeProperty, "Texto");
            var texto = new Label
            {
                Text = opcion.Texto,
                FontFamily = "InterMedium",
                FontSize = 16,
                VerticalOptions = LayoutOptions.Center
            };
            texto.SetDynamicResource(Label.TextColorProperty, "Texto");
            var flecha = new Microsoft.Maui.Controls.Shapes.Path
            {
                Data = Recurso<Geometry>("IconoChevron"),
                WidthRequest = 16,
                HeightRequest = 16,
                Rotation = -90,
                VerticalOptions = LayoutOptions.Center
            };
            flecha.SetDynamicResource(Shape.StrokeProperty, "TextoSuave");
            fila.Add(icono, 0);
            fila.Add(texto, 1);
            fila.Add(flecha, 2);
            SemanticProperties.SetDescription(fila, opcion.Texto);

            var toque = new TapGestureRecognizer();
            toque.Tapped += (_, _) => resultado.TrySetResult(opcion.Clave);
            fila.GestureRecognizers.Add(toque);
            contenido.Children.Add(fila);
        }

        if (conBotonCerrar)
        {
            var botonCerrar = new Button
            {
                Text = "Cerrar",
                HeightRequest = 48,
                Margin = new Thickness(0, 16, 0, 0),
                CornerRadius = 8,
                FontFamily = "InterSemiBold",
                FontSize = 16,
                BorderWidth = 1
            };
            botonCerrar.SetDynamicResource(VisualElement.BackgroundColorProperty, "Superficie");
            botonCerrar.SetDynamicResource(Button.TextColorProperty, "Texto");
            botonCerrar.SetDynamicResource(Button.BorderColorProperty, "BordeControl");
            botonCerrar.Clicked += (_, _) => resultado.TrySetResult(null);
            contenido.Children.Add(botonCerrar);
        }

        var hoja = new Border
        {
            Padding = new Thickness(24, 10, 24, 24),
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(20, 20, 0, 0) },
            VerticalOptions = LayoutOptions.End,
            Content = contenido,
            TranslationY = 800
        };
        hoja.SetDynamicResource(VisualElement.BackgroundColorProperty, "Superficie");
        capa.Children.Add(hoja);

        raiz.Children.Add(capa);
        await hoja.TranslateToAsync(0, 0, 180, Easing.CubicOut);

        try
        {
            return await resultado.Task;
        }
        finally
        {
            await hoja.TranslateToAsync(0, 800, 140, Easing.CubicIn);
            raiz.Children.Remove(capa);
        }
    }

    private static T? Recurso<T>(string clave) where T : class =>
        Application.Current?.Resources.TryGetValue(clave, out var valor) == true ? valor as T : null;
}
