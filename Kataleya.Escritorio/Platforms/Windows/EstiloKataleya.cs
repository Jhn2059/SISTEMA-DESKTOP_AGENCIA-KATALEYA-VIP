using Microsoft.Maui.Platform;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using ColorMaui = Microsoft.Maui.Graphics.Color;
using FuenteMaui = Microsoft.Maui.Font;

using SolidColorBrush = Microsoft.UI.Xaml.Media.SolidColorBrush;
using AutomationProperties = Microsoft.UI.Xaml.Automation.AutomationProperties;
using Brush = Microsoft.UI.Xaml.Media.Brush;
using Border = Microsoft.UI.Xaml.Controls.Border;
using Button = Microsoft.UI.Xaml.Controls.Button;
using Grid = Microsoft.UI.Xaml.Controls.Grid;
using ColumnDefinition = Microsoft.UI.Xaml.Controls.ColumnDefinition;
using RowDefinition = Microsoft.UI.Xaml.Controls.RowDefinition;
using GridLength = Microsoft.UI.Xaml.GridLength;
using GridUnitType = Microsoft.UI.Xaml.GridUnitType;
using HorizontalAlignment = Microsoft.UI.Xaml.HorizontalAlignment;
using VerticalAlignment = Microsoft.UI.Xaml.VerticalAlignment;
using Thickness = Microsoft.UI.Xaml.Thickness;
using CornerRadius = Microsoft.UI.Xaml.CornerRadius;
using ContentControl = Microsoft.UI.Xaml.Controls.ContentControl;
using StackPanel = Microsoft.UI.Xaml.Controls.StackPanel;
using ScrollViewer = Microsoft.UI.Xaml.Controls.ScrollViewer;
using TextBlock = Microsoft.UI.Xaml.Controls.TextBlock;
using FontIcon = Microsoft.UI.Xaml.Controls.FontIcon;
using Visibility = Microsoft.UI.Xaml.Visibility;
using FontFamily = Microsoft.UI.Xaml.Media.FontFamily;
using Style = Microsoft.UI.Xaml.Style;
using Setter = Microsoft.UI.Xaml.Setter;
using Orientation = Microsoft.UI.Xaml.Controls.Orientation;
using ScrollBarVisibility = Microsoft.UI.Xaml.Controls.ScrollBarVisibility;
using ScrollMode = Microsoft.UI.Xaml.Controls.ScrollMode;
using ToolTipService = Microsoft.UI.Xaml.Controls.ToolTipService;
using TextTrimming = Microsoft.UI.Xaml.TextTrimming;

namespace Kataleya.Escritorio.Plataforma;

/// <summary>
/// Colores, letras y tarjeta flotante comunes a la lista desplegable (LD-1) y al
/// calendario (CAL-1) del sistema. Toma los colores del tema que esté aplicado
/// (TemaServicio escribe la paleta en los recursos de la aplicación).
/// </summary>
internal static class EstiloKataleya
{
    public static Brush Pincel(string clave, string respaldo)
    {
        var color = Microsoft.Maui.Controls.Application.Current?.Resources.TryGetValue(clave, out var valor) == true &&
                    valor is ColorMaui encontrado
            ? encontrado
            : ColorMaui.FromArgb(respaldo);

        return new SolidColorBrush(color.ToWindowsColor());
    }

    public static Brush Superficie => Pincel("Superficie", "#FFFFFF");

    public static Brush Borde => Pincel("Borde", "#DDE0E5");

    public static Brush Texto => Pincel("Texto", "#1F2329");

    public static Brush TextoSuave => Pincel("TextoSuave", "#555B65");

    public static Brush TextoTenue => Pincel("TextoTenue", "#9AA0A8");

    public static Brush Azul => Pincel("BotonPrimario", "#2563EB");

    public static Brush AzulTexto => Pincel("SeleccionBorde", "#2563EB");

    public static Brush BlancoSobreAzul => Pincel("BotonPrimarioTexto", "#FFFFFF");

    public static Brush Resalte => Pincel("Seleccion", "#EAF1FE");

    public static Brush Transparente => new SolidColorBrush(Microsoft.UI.Colors.Transparent);

    public static FontFamily Letra(string nombre)
    {
        var servicios = IPlatformApplication.Current?.Services;
        var fuentes = servicios?.GetService(typeof(IFontManager)) as IFontManager;
        return fuentes?.GetFontFamily(FuenteMaui.OfSize(nombre, 14)) ?? new FontFamily("Segoe UI");
    }

    /// <summary>
    /// El campo que se ve: el Border del diseño que envuelve al control nativo
    /// (así la tarjeta flotante sale alineada con el borde del campo).
    /// </summary>
    public static FrameworkElement CampoVisible(FrameworkElement control) =>
        VisualTreeHelper.GetParent(control) is FrameworkElement padre &&
        padre.ActualWidth > 0 &&
        padre.ActualWidth - control.ActualWidth <= 16
            ? padre
            : control;

    /// <summary>Tarjeta flotante: borde gris, esquinas de 12 px y la sombra suave del sistema.</summary>
    /// <summary>
    /// Escala con la que se dibuja el campo: la pantalla del diseño (1366 × 768) se agranda o
    /// achica según la ventana (LienzoEscalado), y la tarjeta flotante debe verse igual.
    /// </summary>
    public static double Escala(FrameworkElement campo)
    {
        try
        {
            var caja = campo.TransformToVisual(null).TransformBounds(new global::Windows.Foundation.Rect(0, 0, 100, 100));
            return caja.Width > 0 ? caja.Width / 100 : 1;
        }
        catch (ArgumentException)
        {
            return 1;
        }
    }

    public static Style EstiloDeTarjeta(double anchoMinimo, double relleno, double escala = 1)
    {
        relleno *= escala;
        var estilo = new Style(typeof(FlyoutPresenter));
        estilo.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(relleno)));
        estilo.Setters.Add(new Setter(Control.CornerRadiusProperty, new CornerRadius(12 * escala)));
        estilo.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        estilo.Setters.Add(new Setter(Control.BorderBrushProperty, Borde));
        estilo.Setters.Add(new Setter(Control.BackgroundProperty, Superficie));
        estilo.Setters.Add(new Setter(FrameworkElement.MinWidthProperty, anchoMinimo));
        estilo.Setters.Add(new Setter(FrameworkElement.MaxWidthProperty, 720d));
        estilo.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 0d));
        estilo.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, 4, 0, 4)));
        estilo.Setters.Add(new Setter(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled));
        estilo.Setters.Add(new Setter(ScrollViewer.VerticalScrollModeProperty, ScrollMode.Disabled));
        estilo.Setters.Add(new Setter(ScrollViewer.HorizontalScrollModeProperty, ScrollMode.Disabled));
        return estilo;
    }

    /// <summary>
    /// Tarjeta flotante para <paramref name="campo"/>. Con <paramref name="igualarAncho"/> mide
    /// lo mismo que el campo o más (la lista); el contenido se agranda con la escala de la pantalla.
    /// </summary>
    public static Flyout CrearTarjeta(FrameworkElement contenido, FrameworkElement campo, double relleno, bool igualarAncho)
    {
        var escala = Escala(campo);
        var anchoInterior = igualarAncho ? Math.Max(0, campo.ActualWidth - 2 * relleno - 2) : 0;

        UIElement visible = contenido;
        if (Math.Abs(escala - 1) > 0.01)
        {
            contenido.Measure(new global::Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            var ancho = Math.Max(contenido.DesiredSize.Width, anchoInterior);
            if (igualarAncho)
            {
                contenido.Width = ancho;
            }

            visible = new Microsoft.UI.Xaml.Controls.Viewbox
            {
                Child = contenido,
                Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform,
                Width = ancho * escala
            };
        }

        return new Flyout
        {
            Content = visible,
            Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft,
            FlyoutPresenterStyle = EstiloDeTarjeta(igualarAncho ? campo.ActualWidth * escala : 0, relleno, escala),
            AreOpenCloseAnimationsEnabled = false
        };
    }

    public static void Mostrar(Flyout tarjeta, FrameworkElement campo) =>
        tarjeta.ShowAt(campo, new FlyoutShowOptions { Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft });
}
