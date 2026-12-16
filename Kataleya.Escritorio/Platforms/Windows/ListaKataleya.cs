using Microsoft.Maui.Platform;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using Windows.UI.Core;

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
/// LD-1 · Lista desplegable del sistema. Reemplaza la lista de Windows en todos los
/// Picker del escritorio: el campo sigue siendo el mismo (con sus enlaces), pero al
/// abrirse muestra la tarjeta del diseño debajo del campo (o arriba si no cabe),
/// con opciones de 32 px, la elegida en azul, en negrita y con ✓, la opción bajo
/// el puntero o el teclado con fondo azul claro y hasta 6 opciones visibles.
/// </summary>
public sealed class ListaKataleya : Microsoft.UI.Xaml.Controls.ComboBox
{
    private const double AltoDeOpcion = 30;
    private const double SeparacionDeOpciones = 2;
    private const int OpcionesVisibles = 6;

    private Flyout? _tarjeta;
    private ScrollViewer? _desplazador;
    private readonly List<Grid> _filas = [];
    private int _resaltada = -1;
    private FontIcon? _flecha;
    private string _busqueda = string.Empty;
    private DateTime _ultimaTecla = DateTime.MinValue;

    public ListaKataleya()
    {
        DropDownOpened += AlAbrirseLaListaDeWindows;
    }

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _flecha = GetTemplateChild("DropDownGlyph") as FontIcon;
    }

    protected override void OnPointerPressed(PointerRoutedEventArgs e)
    {
        if (!IsEnabled)
        {
            return;
        }

        e.Handled = true;
        Focus(FocusState.Pointer);

        if (_tarjeta?.IsOpen == true)
        {
            _tarjeta.Hide();
            return;
        }

        Abrir();
    }

    protected override void OnPointerReleased(PointerRoutedEventArgs e) =>
        // No se llama a la base: es la que abre la lista de Windows.
        e.Handled = true;

    protected override void OnKeyDown(KeyRoutedEventArgs e)
    {
        var alt = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Menu).HasFlag(CoreVirtualKeyStates.Down);

        if (e.Key is VirtualKey.Enter or VirtualKey.Space or VirtualKey.F4 || (alt && e.Key == VirtualKey.Down))
        {
            e.Handled = true;
            Abrir();
            return;
        }

        base.OnKeyDown(e);
    }

    private void AlAbrirseLaListaDeWindows(object? remitente, object argumentos)
    {
        // Si algo abre la lista de Windows (p. ej. la automatización), se cambia por la del sistema.
        IsDropDownOpen = false;
        DispatcherQueue.TryEnqueue(Abrir);
    }

    private void Abrir()
    {
        if (_tarjeta?.IsOpen == true || !IsEnabled || Items.Count == 0)
        {
            return;
        }

        var campo = EstiloKataleya.CampoVisible(this);
        var regular = EstiloKataleya.Letra("InterRegular");
        var negrita = EstiloKataleya.Letra("InterSemiBold");

        var opciones = new StackPanel { Spacing = SeparacionDeOpciones };
        _filas.Clear();

        for (var indice = 0; indice < Items.Count; indice++)
        {
            var fila = CrearOpcion(indice, Items[indice]?.ToString() ?? string.Empty, indice == SelectedIndex, regular, negrita);
            _filas.Add(fila);
            opciones.Children.Add(fila);
        }

        _desplazador = new ScrollViewer
        {
            Content = opciones,
            MaxHeight = OpcionesVisibles * (AltoDeOpcion + SeparacionDeOpciones) - SeparacionDeOpciones,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalScrollMode = ScrollMode.Disabled
        };

        var contenedor = new ContentControl
        {
            Content = _desplazador,
            IsTabStop = true,
            UseSystemFocusVisuals = false,
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
        contenedor.KeyDown += AlPulsarTeclaEnLaLista;

        _tarjeta = EstiloKataleya.CrearTarjeta(contenedor, campo, 4, igualarAncho: true);
        _tarjeta.Opened += (_, _) =>
        {
            Resaltar(SelectedIndex >= 0 ? SelectedIndex : 0, desplazar: true);
            contenedor.Focus(FocusState.Programmatic);
            CambiarFlecha(abierta: true);
        };
        _tarjeta.Closed += (_, _) =>
        {
            CambiarFlecha(abierta: false);
            _tarjeta = null;
        };

        EstiloKataleya.Mostrar(_tarjeta, campo);
    }

    private Grid CrearOpcion(int indice, string texto, bool elegida, Microsoft.UI.Xaml.Media.FontFamily regular, Microsoft.UI.Xaml.Media.FontFamily negrita)
    {
        var fila = new Grid
        {
            Height = AltoDeOpcion,
            Padding = new Thickness(12, 0, 6, 0),
            CornerRadius = new CornerRadius(6),
            Background = EstiloKataleya.Transparente
        };
        fila.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        fila.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var etiqueta = new TextBlock
        {
            Text = texto,
            FontSize = 14,
            FontFamily = elegida ? negrita : regular,
            Foreground = elegida ? EstiloKataleya.AzulTexto : EstiloKataleya.Texto,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        // Nombre largo (la impresora, por ejemplo): se corta con «…» y se ve completo al pasar el puntero.
        etiqueta.IsTextTrimmedChanged += (_, _) =>
            ToolTipService.SetToolTip(fila, etiqueta.IsTextTrimmed ? texto : null);
        fila.Children.Add(etiqueta);

        if (elegida)
        {
            var marca = new FontIcon
            {
                Glyph = "",
                FontSize = 14,
                Foreground = EstiloKataleya.AzulTexto,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0)
            };
            Grid.SetColumn(marca, 1);
            fila.Children.Add(marca);
        }

        fila.PointerEntered += (_, _) => Resaltar(indice, desplazar: false);
        fila.Tapped += (_, argumentos) =>
        {
            argumentos.Handled = true;
            Elegir(indice);
        };

        AutomationProperties.SetName(fila, texto);
        return fila;
    }

    private void AlPulsarTeclaEnLaLista(object remitente, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case VirtualKey.Down:
                Resaltar(Math.Min(_resaltada + 1, _filas.Count - 1), desplazar: true);
                e.Handled = true;
                return;
            case VirtualKey.Up:
                Resaltar(Math.Max(_resaltada - 1, 0), desplazar: true);
                e.Handled = true;
                return;
            case VirtualKey.Home:
                Resaltar(0, desplazar: true);
                e.Handled = true;
                return;
            case VirtualKey.End:
                Resaltar(_filas.Count - 1, desplazar: true);
                e.Handled = true;
                return;
            case VirtualKey.Enter:
            case VirtualKey.Space:
                if (_resaltada >= 0)
                {
                    Elegir(_resaltada);
                }

                e.Handled = true;
                return;
            case VirtualKey.Tab:
                _tarjeta?.Hide();
                return;
        }

        // Búsqueda al escribir: las letras llevan a la primera opción que empieza así.
        var letra = LetraDe(e.Key);
        if (letra is null)
        {
            return;
        }

        var ahora = DateTime.UtcNow;
        _busqueda = (ahora - _ultimaTecla).TotalMilliseconds > 900 ? letra : _busqueda + letra;
        _ultimaTecla = ahora;

        for (var indice = 0; indice < Items.Count; indice++)
        {
            if ((Items[indice]?.ToString() ?? string.Empty).StartsWith(_busqueda, StringComparison.CurrentCultureIgnoreCase))
            {
                Resaltar(indice, desplazar: true);
                break;
            }
        }

        e.Handled = true;
    }

    private static string? LetraDe(VirtualKey tecla) =>
        tecla switch
        {
            >= VirtualKey.A and <= VirtualKey.Z => ((char)('a' + (tecla - VirtualKey.A))).ToString(),
            >= VirtualKey.Number0 and <= VirtualKey.Number9 => ((char)('0' + (tecla - VirtualKey.Number0))).ToString(),
            >= VirtualKey.NumberPad0 and <= VirtualKey.NumberPad9 => ((char)('0' + (tecla - VirtualKey.NumberPad0))).ToString(),
            _ => null
        };

    private void Resaltar(int indice, bool desplazar)
    {
        if (indice < 0 || indice >= _filas.Count)
        {
            return;
        }

        if (_resaltada >= 0 && _resaltada < _filas.Count)
        {
            _filas[_resaltada].Background = EstiloKataleya.Transparente;
        }

        _resaltada = indice;
        _filas[indice].Background = EstiloKataleya.Resalte;

        if (desplazar && _desplazador is not null)
        {
            var paso = AltoDeOpcion + SeparacionDeOpciones;
            var arriba = indice * paso;
            var abajo = arriba + AltoDeOpcion;
            var visible = _desplazador.ViewportHeight > 0 ? _desplazador.ViewportHeight : _desplazador.MaxHeight;

            if (arriba < _desplazador.VerticalOffset)
            {
                _desplazador.ChangeView(null, arriba, null, true);
            }
            else if (abajo > _desplazador.VerticalOffset + visible)
            {
                _desplazador.ChangeView(null, abajo - visible, null, true);
            }
        }
    }

    private void Elegir(int indice)
    {
        SelectedIndex = indice;
        _tarjeta?.Hide();
        Focus(FocusState.Programmatic);
    }

    private void CambiarFlecha(bool abierta)
    {
        if (_flecha is not null)
        {
            // La flecha apunta hacia abajo con la lista cerrada y hacia arriba con la lista abierta.
            _flecha.Glyph = abierta ? "" : "";
        }
    }
}
