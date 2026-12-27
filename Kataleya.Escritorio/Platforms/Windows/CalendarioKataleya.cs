using System.Globalization;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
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
/// CAL-1 · Calendario del sistema. Reemplaza el calendario de Windows en todos los
/// DatePicker del escritorio: el campo sigue siendo el mismo (con sus enlaces y su
/// rango), pero al abrirse muestra la tarjeta del diseño: mes en español con ‹ y ›,
/// semana desde el lunes, hoy con aro azul, el día elegido en un círculo azul, el día
/// bajo el puntero con fondo azul claro, los días fuera del rango en gris y «Hoy».
/// </summary>
public sealed class CalendarioKataleya : CalendarDatePicker
{
    private const double Dia = 32;
    private const double Separacion = 2;
    private static readonly CultureInfo Espanol = new("es-PE");
    private static readonly DateTime MinimoDeMaui = new(1900, 1, 2);
    private static readonly DateTime MaximoDeMaui = new(2100, 12, 30);

    private Flyout? _tarjeta;
    private DateTime _mes;
    private DateTime _resaltado;
    private TextBlock? _titulo;
    private Grid? _dias;
    private TextBlock? _notaDeRango;
    private Button? _botonHoy;
    private readonly Dictionary<DateTime, Border> _celdas = [];
    private FontFamily? _regular;
    private FontFamily? _negrita;

    public CalendarioKataleya()
    {
        Opened += AlAbrirseElCalendarioDeWindows;
    }

    private DateTime Minimo => MinDate.Date;

    private DateTime Maximo => MaxDate.Date;

    private bool EnRango(DateTime dia) => dia >= Minimo && dia <= Maximo;

    private bool TieneRango => Minimo > MinimoDeMaui || Maximo < MaximoDeMaui;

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
        // No se llama a la base: es la que abre el calendario de Windows.
        e.Handled = true;

    protected override void OnTapped(TappedRoutedEventArgs e) => e.Handled = true;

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

    private void AlAbrirseElCalendarioDeWindows(object? remitente, object argumentos)
    {
        IsCalendarOpen = false;
        DispatcherQueue.TryEnqueue(Abrir);
    }

    private void Abrir()
    {
        if (_tarjeta?.IsOpen == true || !IsEnabled)
        {
            return;
        }

        _regular ??= EstiloKataleya.Letra("InterRegular");
        _negrita ??= EstiloKataleya.Letra("InterSemiBold");

        var elegido = Date?.Date;
        var hoy = DateTime.Today;
        _resaltado = elegido ?? (EnRango(hoy) ? hoy : Minimo > hoy ? Minimo : Maximo);
        _mes = new DateTime(_resaltado.Year, _resaltado.Month, 1);

        var contenido = CrearContenido();
        var contenedor = new ContentControl
        {
            Content = contenido,
            IsTabStop = true,
            UseSystemFocusVisuals = false
        };
        contenedor.KeyDown += AlPulsarTeclaEnElCalendario;

        DibujarMes();
        _tarjeta = EstiloKataleya.CrearTarjeta(contenedor, EstiloKataleya.CampoVisible(this), 12, igualarAncho: false);
        _tarjeta.Opened += (_, _) => contenedor.Focus(FocusState.Programmatic);
        _tarjeta.Closed += (_, _) => _tarjeta = null;

        EstiloKataleya.Mostrar(_tarjeta, EstiloKataleya.CampoVisible(this));
    }

    private StackPanel CrearContenido()
    {
        var anchoDeSemana = 7 * Dia + 6 * Separacion;

        var encabezado = new Grid { Width = anchoDeSemana, Height = 28, Margin = new Thickness(0, 4, 0, 12) };
        _titulo = new TextBlock
        {
            FontFamily = _negrita,
            FontSize = 14,
            Foreground = EstiloKataleya.Texto,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        encabezado.Children.Add(_titulo);
        encabezado.Children.Add(CrearFlechaDeMes("", "Mes anterior", -1, HorizontalAlignment.Left));
        encabezado.Children.Add(CrearFlechaDeMes("", "Mes siguiente", 1, HorizontalAlignment.Right));

        // La semana empieza el lunes.
        var semana = new Grid { Width = anchoDeSemana, ColumnSpacing = Separacion, Margin = new Thickness(0, 0, 0, 6) };
        string[] nombres = ["lu", "ma", "mi", "ju", "vi", "sá", "do"];
        for (var columna = 0; columna < 7; columna++)
        {
            semana.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Dia) });
            var nombre = new TextBlock
            {
                Text = nombres[columna],
                FontFamily = _regular,
                FontSize = 12,
                Foreground = EstiloKataleya.TextoSuave,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            Grid.SetColumn(nombre, columna);
            semana.Children.Add(nombre);
        }

        _dias = new Grid { Width = anchoDeSemana, ColumnSpacing = Separacion, RowSpacing = Separacion };
        for (var columna = 0; columna < 7; columna++)
        {
            _dias.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Dia) });
        }

        for (var fila = 0; fila < 6; fila++)
        {
            _dias.RowDefinitions.Add(new RowDefinition { Height = new GridLength(Dia) });
        }

        var linea = new Border
        {
            Height = 1,
            Background = EstiloKataleya.Borde,
            Margin = new Thickness(0, 8, 0, 8)
        };

        _botonHoy = new Button
        {
            Content = "Hoy",
            FontFamily = _negrita,
            FontSize = 13,
            Width = 60,
            Height = 28,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(6),
            Background = EstiloKataleya.Transparente,
            BorderThickness = new Thickness(0),
            Foreground = EstiloKataleya.AzulTexto
        };
        _botonHoy.Click += (_, _) => Elegir(DateTime.Today);

        _notaDeRango = new TextBlock
        {
            Text = "Días grises: fuera del rango.",
            FontFamily = _regular,
            FontSize = 11,
            Foreground = EstiloKataleya.TextoTenue,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0)
        };

        var pie = new StackPanel { Orientation = Orientation.Horizontal };
        pie.Children.Add(_botonHoy);
        pie.Children.Add(_notaDeRango);

        var contenido = new StackPanel();
        contenido.Children.Add(encabezado);
        contenido.Children.Add(semana);
        contenido.Children.Add(_dias);
        contenido.Children.Add(linea);
        contenido.Children.Add(pie);
        return contenido;
    }

    private Button CrearFlechaDeMes(string glifo, string nombre, int meses, HorizontalAlignment lado)
    {
        var boton = new Button
        {
            Content = new FontIcon { Glyph = glifo, FontSize = 12, Foreground = EstiloKataleya.TextoSuave },
            Width = 28,
            Height = 28,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(6),
            Background = EstiloKataleya.Transparente,
            BorderThickness = new Thickness(0),
            HorizontalAlignment = lado,
            IsTabStop = false
        };
        AutomationProperties.SetName(boton, nombre);
        boton.Click += (_, _) => CambiarDeMes(meses);
        return boton;
    }

    private void CambiarDeMes(int meses)
    {
        _mes = _mes.AddMonths(meses);
        var dia = Math.Min(_resaltado.Day, DateTime.DaysInMonth(_mes.Year, _mes.Month));
        _resaltado = new DateTime(_mes.Year, _mes.Month, dia);
        DibujarMes();
    }

    private void DibujarMes()
    {
        if (_dias is null || _titulo is null)
        {
            return;
        }

        var nombreDelMes = _mes.ToString("MMMM yyyy", Espanol);
        _titulo.Text = char.ToUpper(nombreDelMes[0], Espanol) + nombreDelMes[1..];

        _dias.Children.Clear();
        _celdas.Clear();

        var desfase = ((int)_mes.DayOfWeek + 6) % 7;
        var primero = _mes.AddDays(-desfase);
        var elegido = Date?.Date;
        var hoy = DateTime.Today;

        for (var posicion = 0; posicion < 42; posicion++)
        {
            var dia = primero.AddDays(posicion);
            var celda = CrearDia(dia, dia == elegido, dia == hoy, dia.Month == _mes.Month);
            Grid.SetRow(celda, posicion / 7);
            Grid.SetColumn(celda, posicion % 7);
            _dias.Children.Add(celda);
            _celdas[dia] = celda;
        }

        if (_botonHoy is not null)
        {
            _botonHoy.IsEnabled = EnRango(hoy);
        }

        if (_notaDeRango is not null)
        {
            _notaDeRango.Visibility = TieneRango ? Visibility.Visible : Visibility.Collapsed;
        }

        PintarResalte();
    }

    private Border CrearDia(DateTime dia, bool elegido, bool hoy, bool delMes)
    {
        var valido = EnRango(dia);
        var numero = new TextBlock
        {
            Text = dia.Day.ToString(Espanol),
            FontSize = 13,
            FontFamily = elegido || hoy ? _negrita : _regular,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = elegido
                ? EstiloKataleya.BlancoSobreAzul
                : !valido || !delMes
                    ? EstiloKataleya.TextoTenue
                    : EstiloKataleya.Texto
        };

        var celda = new Border
        {
            Width = Dia,
            Height = Dia,
            CornerRadius = new CornerRadius(Dia / 2),
            Background = elegido ? EstiloKataleya.Azul : EstiloKataleya.Transparente,
            BorderBrush = hoy && !elegido ? EstiloKataleya.Azul : null,
            BorderThickness = new Thickness(hoy && !elegido ? 1 : 0),
            Child = numero,
            Tag = elegido
        };
        AutomationProperties.SetName(celda, dia.ToString("dddd d 'de' MMMM 'de' yyyy", Espanol));

        if (valido)
        {
            celda.PointerEntered += (_, _) =>
            {
                _resaltado = dia;
                PintarResalte();
            };
            celda.Tapped += (_, argumentos) =>
            {
                argumentos.Handled = true;
                Elegir(dia);
            };
        }

        return celda;
    }

    private void PintarResalte()
    {
        foreach (var (dia, celda) in _celdas)
        {
            if (celda.Tag is true)
            {
                continue;
            }

            celda.Background = dia == _resaltado && EnRango(dia)
                ? EstiloKataleya.Resalte
                : EstiloKataleya.Transparente;
        }
    }

    private void AlPulsarTeclaEnElCalendario(object remitente, KeyRoutedEventArgs e)
    {
        var nuevo = e.Key switch
        {
            VirtualKey.Left => _resaltado.AddDays(-1),
            VirtualKey.Right => _resaltado.AddDays(1),
            VirtualKey.Up => _resaltado.AddDays(-7),
            VirtualKey.Down => _resaltado.AddDays(7),
            VirtualKey.PageUp => _resaltado.AddMonths(-1),
            VirtualKey.PageDown => _resaltado.AddMonths(1),
            _ => (DateTime?)null
        };

        if (nuevo is DateTime dia)
        {
            e.Handled = true;
            _resaltado = dia;
            var mes = new DateTime(dia.Year, dia.Month, 1);
            if (mes != _mes)
            {
                _mes = mes;
                DibujarMes();
            }
            else
            {
                PintarResalte();
            }

            return;
        }

        if (e.Key is VirtualKey.Enter or VirtualKey.Space)
        {
            e.Handled = true;
            Elegir(_resaltado);
        }
        else if (e.Key == VirtualKey.Tab)
        {
            _tarjeta?.Hide();
        }
    }

    private void Elegir(DateTime dia)
    {
        if (!EnRango(dia))
        {
            return;
        }

        Date = new DateTimeOffset(dia);
        _tarjeta?.Hide();
        Focus(FocusState.Programmatic);
    }
}
