using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;

using Button = Microsoft.UI.Xaml.Controls.Button;
using Geometry = Microsoft.UI.Xaml.Media.Geometry;
using HorizontalAlignment = Microsoft.UI.Xaml.HorizontalAlignment;
using Orientation = Microsoft.UI.Xaml.Controls.Orientation;
using Path = Microsoft.UI.Xaml.Shapes.Path;
using PenLineCap = Microsoft.UI.Xaml.Media.PenLineCap;
using PenLineJoin = Microsoft.UI.Xaml.Media.PenLineJoin;
using StackPanel = Microsoft.UI.Xaml.Controls.StackPanel;
using Stretch = Microsoft.UI.Xaml.Media.Stretch;
using TextBlock = Microsoft.UI.Xaml.Controls.TextBlock;
using Thickness = Microsoft.UI.Xaml.Thickness;
using VerticalAlignment = Microsoft.UI.Xaml.VerticalAlignment;
using AutomationProperties = Microsoft.UI.Xaml.Automation.AutomationProperties;

namespace Kataleya.Escritorio.Plataforma;

/// <summary>
/// Menú de la cuenta (botón con el nombre del usuario, arriba a la derecha): tarjeta de Kataleya
/// (los mismos colores, borde y esquinas que las listas y los diálogos) con «Acerca del sistema» y
/// «Cerrar sesión», cada una con su ícono. Se abre como tarjeta flotante de Windows: dibujada
/// dentro de la página, la zona de la barra de título de la ventana se quedaba con sus clics.
/// </summary>
internal static class MenuDeCuentaKataleya
{
    // Trazos de Resources/Styles/Iconos.xaml (Penpot, cuadrícula de 24).
    private static readonly Dictionary<string, string> Iconos = new()
    {
        ["IconoInfo"] =
            "M2 12 A10 10 0 1 0 22 12 A10 10 0 1 0 2 12 Z M12 16 L12 12 M12 8 L12.01 8",
        ["IconoSalir"] =
            "M9 21 L5 21 C3.9 21 3 20.11 3 19 L3 5 C3 3.9 3.9 3 5 3 L9 3 M16 17 L21 12 L16 7 M21 12 L9 12"
    };

    public static Task<string?> MostrarAsync(
        Microsoft.Maui.Controls.View ancla,
        IReadOnlyList<(string Texto, string Icono)> opciones)
    {
        var resultado = new TaskCompletionSource<string?>();

        if (ancla.Handler?.PlatformView is not FrameworkElement campo)
        {
            resultado.SetResult(null);
            return resultado.Task;
        }

        Flyout? tarjeta = null;
        var lista = new StackPanel { Spacing = 2, Width = 220 };
        var letra = EstiloKataleya.Letra("InterRegular");
        var hover = EstiloKataleya.Pincel("SuperficieHover", "#F3F4F6");

        foreach (var (texto, clave) in opciones)
        {
            var fila = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 12,
                VerticalAlignment = VerticalAlignment.Center
            };
            fila.Children.Add(new Path
            {
                Data = (Geometry)XamlBindingHelper.ConvertValue(typeof(Geometry), Iconos[clave]),
                Width = 18,
                Height = 18,
                Stretch = Stretch.Uniform,
                Stroke = EstiloKataleya.Texto,
                StrokeThickness = 1.75,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                VerticalAlignment = VerticalAlignment.Center
            });
            fila.Children.Add(new TextBlock
            {
                Text = texto,
                FontFamily = letra,
                FontSize = 14,
                Foreground = EstiloKataleya.Texto,
                VerticalAlignment = VerticalAlignment.Center
            });

            var boton = new Button
            {
                Content = fila,
                Height = 40,
                Padding = new Thickness(12, 0, 12, 0),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Background = EstiloKataleya.Transparente,
                BorderThickness = new Thickness(0),
                CornerRadius = new Microsoft.UI.Xaml.CornerRadius(8)
            };
            // Al pasar el puntero: el fondo suave de Kataleya, no el gris de Windows.
            boton.Resources["ButtonBackgroundPointerOver"] = hover;
            boton.Resources["ButtonBackgroundPressed"] = hover;
            boton.Resources["ButtonBorderBrushPointerOver"] = EstiloKataleya.Transparente;
            boton.Resources["ButtonBorderBrushPressed"] = EstiloKataleya.Transparente;
            boton.Resources["ButtonForegroundPointerOver"] = EstiloKataleya.Texto;
            boton.Resources["ButtonForegroundPressed"] = EstiloKataleya.Texto;
            AutomationProperties.SetName(boton, texto);

            var elegida = texto;
            boton.Click += (_, _) =>
            {
                resultado.TrySetResult(elegida);
                tarjeta?.Hide();
            };

            lista.Children.Add(boton);
        }

        tarjeta = EstiloKataleya.CrearTarjeta(lista, campo, 6, igualarAncho: false);
        tarjeta.Placement = FlyoutPlacementMode.BottomEdgeAlignedRight;
        tarjeta.Closed += (_, _) => resultado.TrySetResult(null);
        tarjeta.ShowAt(campo);

        return resultado.Task;
    }
}
