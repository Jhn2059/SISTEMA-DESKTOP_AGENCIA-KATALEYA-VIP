using System.Collections;
using System.Globalization;
using Kataleya.Escritorio.Features.Comun;
using Microsoft.Maui.Controls.Shapes;

namespace Kataleya.Movil.Components;

/// <summary>
/// Base de los campos propios del celular (MOV-1): muestran su valor y un ícono a la derecha, y al
/// tocarlos abren una hoja inferior en lugar del diálogo de Android. Van dentro del recuadro
/// «CampoMovil»; el título de la hoja es la etiqueta que está encima del recuadro.
/// </summary>
public abstract class CampoDelCelular : ContentView
{
    private readonly Label _texto = new() { FontSize = 14, VerticalOptions = LayoutOptions.Center, LineBreakMode = LineBreakMode.TailTruncation };
    private bool _abierta;

    protected CampoDelCelular(string icono, double tamano)
    {
        var fila = new Grid
        {
            ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) },
            ColumnSpacing = 6,
            BackgroundColor = Colors.Transparent
        };
        fila.Add(_texto, 0);
        fila.Add(BarraSuperiorMovil.Icono(icono, "TextoSuave", tamano), 1);
        Content = fila;
        var tocar = new TapGestureRecognizer();
        tocar.Tapped += async (_, _) => await AlTocarAsync();
        fila.GestureRecognizers.Add(tocar);
    }

    /// <summary>Título de la hoja; si falta, se toma de la etiqueta del campo.</summary>
    public string? Titulo { get; set; }

    /// <summary>Línea de ayuda debajo del título de la hoja.</summary>
    public string? Ayuda { get; set; }

    protected void Pintar(string texto, bool esAyuda = false)
    {
        _texto.Text = texto;
        _texto.SetDynamicResource(Label.TextColorProperty, esAyuda ? "TextoSuave" : "Texto");
        SemanticProperties.SetDescription(this, $"{TituloDeLaHoja()}: {texto}");
    }

    protected abstract View CrearHoja(Action cerrar);

    private async Task AlTocarAsync()
    {
        Element? actual = this;
        while (actual is not null and not ContentPage)
        {
            actual = actual.Parent;
        }

        if (_abierta || !IsEnabled || actual is not ContentPage pagina)
        {
            return;
        }

        _abierta = true;
        try
        {
            await HojaInferior.AbrirAsync(pagina, TituloDeLaHoja(), Ayuda, CrearHoja);
        }
        finally
        {
            _abierta = false;
        }
    }

    private string TituloDeLaHoja()
    {
        if (Titulo is not null)
        {
            return Titulo;
        }

        // El campo está en su recuadro (Border), y su etiqueta es la anterior en la misma columna.
        View recuadro = this;
        while (recuadro.Parent is View padre and not Microsoft.Maui.Controls.Layout)
        {
            recuadro = padre;
        }

        if (recuadro.Parent is not Microsoft.Maui.Controls.Layout columna)
        {
            return string.Empty;
        }

        for (var indice = columna.IndexOf(recuadro) - 1; indice >= 0; indice--)
        {
            if (columna[indice] is Label etiqueta)
            {
                var texto = etiqueta.FormattedText is { } partes
                    ? string.Concat(partes.Spans.Select(parte => parte.Text))
                    : etiqueta.Text;
                return (texto ?? string.Empty).Replace("*", string.Empty).Trim();
            }
        }

        return string.Empty;
    }

    protected static Label Etiqueta(string texto, string color, double tamano = 14, bool negrita = false)
    {
        var etiqueta = new Label
        {
            Text = texto,
            FontSize = tamano,
            FontFamily = negrita ? "InterSemiBold" : "InterRegular",
            VerticalOptions = LayoutOptions.Center
        };
        etiqueta.SetDynamicResource(Label.TextColorProperty, color);
        return etiqueta;
    }

    protected static void AlTocar(View vista, Action accion)
    {
        var tocar = new TapGestureRecognizer();
        tocar.Tapped += (_, _) => accion();
        vista.GestureRecognizers.Add(tocar);
    }
}

/// <summary>
/// Lista de opciones (MOV-2). Tiene los mismos nombres que Picker: ItemsSource, SelectedItem, Title
/// y SelectedIndexChanged. <see cref="Campo"/> es la propiedad que se muestra de cada opción.
/// </summary>
public sealed class ListaMovil : CampoDelCelular
{
    private const int OpcionesSinBuscador = 8;

    public static readonly BindableProperty ItemsSourceProperty = BindableProperty.Create(
        nameof(ItemsSource), typeof(IEnumerable), typeof(ListaMovil), null,
        propertyChanged: (lista, _, _) => ((ListaMovil)lista).Actualizar());

    public static readonly BindableProperty SelectedItemProperty = BindableProperty.Create(
        nameof(SelectedItem), typeof(object), typeof(ListaMovil), null, BindingMode.TwoWay,
        propertyChanged: (lista, _, _) =>
        {
            var campo = (ListaMovil)lista;
            campo.Actualizar();
            campo.SelectedIndexChanged?.Invoke(campo, EventArgs.Empty);
        });

    public ListaMovil()
        : base("IconoChevron", 14) => Actualizar();

    public event EventHandler? SelectedIndexChanged;

    public IEnumerable? ItemsSource
    {
        get => (IEnumerable?)GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    public object? SelectedItem
    {
        get => GetValue(SelectedItemProperty);
        set => SetValue(SelectedItemProperty, value);
    }

    public string? Campo { get; set; }

    /// <summary>Lo que dice el campo sin nada elegido.</summary>
    public string Title { get; set; } = "Seleccione";

    /// <summary>Lo que dice la hoja cuando no hay ninguna opción (LD-3).</summary>
    public string SinOpciones { get; set; } = "No hay opciones.";

    /// <summary>Origen y destino del grupo: deja usar un lugar que no está en la lista (RF-31).</summary>
    public Func<string, object>? CrearDesdeTexto { get; set; }

    protected override void OnParentSet()
    {
        base.OnParentSet();
        Actualizar();
    }

    private string TextoDe(object? opcion) =>
        opcion is null
            ? Title
            : (Campo is null ? opcion : opcion.GetType().GetProperty(Campo)?.GetValue(opcion))?.ToString() ?? string.Empty;

    private void Actualizar() => Pintar(TextoDe(SelectedItem), SelectedItem is null);

    protected override View CrearHoja(Action cerrar)
    {
        var opciones = (ItemsSource ?? Array.Empty<object>()).Cast<object>().ToList();
        var cuerpo = new VerticalStackLayout();
        var lista = new VerticalStackLayout();

        void Elegir(object opcion)
        {
            SelectedItem = opcion;
            cerrar();
        }

        void Mostrar(string? buscado)
        {
            lista.Clear();
            buscado = buscado?.Trim() ?? string.Empty;
            var visibles = opciones
                .Where(opcion => buscado.Length == 0 || Contiene(TextoDe(opcion), buscado))
                .ToList();
            foreach (var opcion in visibles)
            {
                lista.Add(CrearFila(opcion, () => Elegir(opcion)));
                // En los filtros, «Todos» va primero y separado: quita el filtro.
                if (buscado.Length == 0 && ReferenceEquals(opcion, opciones[0]) && TextoDe(opcion).StartsWith("Todo", StringComparison.Ordinal))
                {
                    var linea = new BoxView { HeightRequest = 1 };
                    linea.SetDynamicResource(BoxView.ColorProperty, "Borde");
                    lista.Add(linea);
                }
            }

            if (visibles.Count > 0)
            {
                return;
            }

            if (buscado.Length > 0 && CrearDesdeTexto is not null)
            {
                lista.Add(Etiqueta("Ningún lugar de la lista coincide.", "TextoSuave", 12));
                var usar = Etiqueta($"+  Usar «{buscado}»: no está en la lista", "Info", 14, negrita: true);
                usar.HeightRequest = 56;
                usar.VerticalTextAlignment = TextAlignment.Center;
                AlTocar(usar, () => Elegir(CrearDesdeTexto(buscado)));
                lista.Add(usar);
                return;
            }

            var vacio = Etiqueta(buscado.Length > 0 ? "Ninguna opción coincide." : SinOpciones, "Texto", 14, negrita: true);
            vacio.HorizontalTextAlignment = TextAlignment.Center;
            vacio.Margin = new Thickness(0, 28);
            lista.Add(vacio);
        }

        if (opciones.Count > OpcionesSinBuscador || CrearDesdeTexto is not null)
        {
            var buscador = new Entry { Placeholder = "Buscar", FontSize = 14 };
            buscador.TextChanged += (_, e) => Mostrar(e.NewTextValue);
            var fila = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) }, ColumnSpacing = 8 };
            fila.Add(BarraSuperiorMovil.Icono("IconoBuscar", "TextoSuave", 18), 0);
            fila.Add(buscador, 1);
            cuerpo.Add(new Border { Style = HojaInferior.Estilo("CampoMovil"), Margin = new Thickness(0, 0, 0, 8), Content = fila });
        }

        Mostrar(null);
        cuerpo.Add(lista);
        return cuerpo;
    }

    private View CrearFila(object opcion, Action elegir)
    {
        var estado = opcion as IOpcionDeLista;
        var sePuede = estado?.SePuedeElegir ?? true;
        var elegida = Equals(opcion, SelectedItem);
        var textos = new VerticalStackLayout { VerticalOptions = LayoutOptions.Center };
        textos.Add(Etiqueta(TextoDe(opcion), sePuede ? "Texto" : "TextoTenue", 14, elegida));
        if (!string.IsNullOrEmpty(estado?.Detalle))
        {
            textos.Add(Etiqueta(estado.Detalle, "TextoSuave", 12));
        }

        var fila = new Grid
        {
            MinimumHeightRequest = string.IsNullOrEmpty(estado?.Detalle) ? 48 : 56,
            Padding = new Thickness(4, 0),
            ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) },
            BackgroundColor = Colors.Transparent
        };
        fila.Add(textos, 0);
        if (elegida)
        {
            fila.Add(BarraSuperiorMovil.Icono("IconoCheck", "Info", 16), 1);
        }

        SemanticProperties.SetDescription(fila, TextoDe(opcion));
        if (sePuede)
        {
            AlTocar(fila, elegir);
        }

        return fila;
    }

    private static bool Contiene(string texto, string buscado) =>
        CultureInfo.GetCultureInfo("es-PE").CompareInfo.IndexOf(
            texto, buscado, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
}

/// <summary>Fecha con calendario propio, desde el lunes, con los días fuera de rango en gris.</summary>
public sealed class FechaMovil : CampoDelCelular
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-PE");
    private static readonly string[] DiasDeLaSemana = ["lu", "ma", "mi", "ju", "vi", "sá", "do"];

    public static readonly BindableProperty DateProperty = BindableProperty.Create(
        nameof(Date), typeof(DateTime), typeof(FechaMovil), DateTime.Today, BindingMode.TwoWay,
        propertyChanged: (campo, anterior, nueva) =>
        {
            var fecha = (FechaMovil)campo;
            fecha.Actualizar();
            fecha.DateSelected?.Invoke(fecha, new DateChangedEventArgs((DateTime)anterior, (DateTime)nueva));
        });

    public static readonly BindableProperty MinimumDateProperty = BindableProperty.Create(
        nameof(MinimumDate), typeof(DateTime), typeof(FechaMovil), DateTime.MinValue);

    public static readonly BindableProperty MaximumDateProperty = BindableProperty.Create(
        nameof(MaximumDate), typeof(DateTime), typeof(FechaMovil), DateTime.MaxValue);

    public FechaMovil()
        : base("IconoCalendario", 20) => Actualizar();

    public event EventHandler<DateChangedEventArgs>? DateSelected;

    public DateTime Date
    {
        get => (DateTime)GetValue(DateProperty);
        set => SetValue(DateProperty, value);
    }

    public DateTime MinimumDate
    {
        get => (DateTime)GetValue(MinimumDateProperty);
        set => SetValue(MinimumDateProperty, value);
    }

    public DateTime MaximumDate
    {
        get => (DateTime)GetValue(MaximumDateProperty);
        set => SetValue(MaximumDateProperty, value);
    }

    protected override void OnParentSet()
    {
        base.OnParentSet();
        Actualizar();
    }

    private void Actualizar() => Pintar(Date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture));

    private bool EnRango(DateTime dia) => dia >= MinimumDate.Date && dia <= MaximumDate.Date;

    protected override View CrearHoja(Action cerrar)
    {
        var mes = new DateTime(Date.Year, Date.Month, 1);
        var titulo = Etiqueta(string.Empty, "Texto", 15, negrita: true);
        titulo.HorizontalOptions = LayoutOptions.Center;
        var dias = new Grid { RowSpacing = 2, ColumnSpacing = 2 };
        for (var i = 0; i < 7; i++)
        {
            dias.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        }

        void Dibujar()
        {
            var nombre = mes.ToString("MMMM yyyy", Cultura);
            titulo.Text = char.ToUpper(nombre[0], Cultura) + nombre[1..];
            dias.Clear();
            for (var i = 0; i < 7; i++)
            {
                var texto = Etiqueta(DiasDeLaSemana[i], "TextoSuave", 12);
                texto.HorizontalOptions = LayoutOptions.Center;
                dias.Add(texto, i, 0);
            }

            var primero = mes.AddDays(-(((int)mes.DayOfWeek + 6) % 7));
            for (var i = 0; i < 42; i++)
            {
                var dia = primero.AddDays(i);
                dias.Add(CrearDia(dia, dia.Month == mes.Month, () =>
                {
                    Date = dia;
                    cerrar();
                }), i % 7, i / 7 + 1);
            }
        }

        var anterior = Flecha(90, "Mes anterior", () => { mes = mes.AddMonths(-1); Dibujar(); });
        var siguiente = Flecha(-90, "Mes siguiente", () => { mes = mes.AddMonths(1); Dibujar(); });
        var cabecera = new Grid { ColumnDefinitions = { new(44), new(GridLength.Star), new(44) }, HeightRequest = 44 };
        cabecera.Add(anterior, 0);
        cabecera.Add(titulo, 1);
        cabecera.Add(siguiente, 2);
        Dibujar();

        var cuerpo = new VerticalStackLayout { Children = { cabecera, dias } };
        if (EnRango(DateTime.Today))
        {
            var hoy = Etiqueta("Hoy", "Info", 14, negrita: true);
            hoy.HeightRequest = 44;
            hoy.WidthRequest = 64;
            hoy.HorizontalOptions = LayoutOptions.Start;
            hoy.VerticalTextAlignment = TextAlignment.Center;
            hoy.HorizontalTextAlignment = TextAlignment.Center;
            AlTocar(hoy, () =>
            {
                Date = DateTime.Today;
                cerrar();
            });
            cuerpo.Add(hoy);
        }

        return cuerpo;
    }

    private static View Flecha(double giro, string nombre, Action accion)
    {
        var icono = BarraSuperiorMovil.Icono("IconoChevron", "Texto", 14);
        icono.Rotation = giro;
        var boton = new Grid { BackgroundColor = Colors.Transparent, Children = { icono } };
        SemanticProperties.SetDescription(boton, nombre);
        AlTocar(boton, accion);
        return boton;
    }

    private View CrearDia(DateTime dia, bool delMes, Action elegir)
    {
        var elegido = dia == Date.Date;
        var hoy = dia == DateTime.Today;
        var sePuede = EnRango(dia);
        var numero = Etiqueta(
            dia.Day.ToString(CultureInfo.InvariantCulture),
            elegido ? "BotonPrimarioTexto" : sePuede && delMes ? "Texto" : "TextoTenue",
            14,
            elegido || hoy);
        numero.HorizontalOptions = LayoutOptions.Center;
        var celda = new Border
        {
            HeightRequest = 40,
            WidthRequest = 40,
            HorizontalOptions = LayoutOptions.Center,
            StrokeShape = new RoundRectangle { CornerRadius = 20 },
            StrokeThickness = hoy && !elegido ? 1 : 0,
            Content = numero
        };
        celda.SetDynamicResource(Border.StrokeProperty, "SeleccionBorde");
        if (elegido)
        {
            celda.SetDynamicResource(BackgroundColorProperty, "BotonPrimario");
        }
        else
        {
            celda.BackgroundColor = Colors.Transparent;
        }

        SemanticProperties.SetDescription(celda, dia.ToString("dddd d 'de' MMMM", Cultura));
        if (sePuede)
        {
            AlTocar(celda, elegir);
        }

        return celda;
    }
}

/// <summary>Hora de 24 horas con selector propio: la hora, los minutos de 5 en 5 y ajuste de uno en uno.</summary>
public sealed class HoraMovil : CampoDelCelular
{
    public static readonly BindableProperty TimeProperty = BindableProperty.Create(
        nameof(Time), typeof(TimeSpan), typeof(HoraMovil), TimeSpan.Zero, BindingMode.TwoWay,
        propertyChanged: (campo, _, _) => ((HoraMovil)campo).Actualizar());

    public HoraMovil()
        : base("IconoReloj", 20) => Actualizar();

    public TimeSpan Time
    {
        get => (TimeSpan)GetValue(TimeProperty);
        set => SetValue(TimeProperty, value);
    }

    protected override void OnParentSet()
    {
        base.OnParentSet();
        Actualizar();
    }

    private void Actualizar() => Pintar(Texto(Time));

    private static string Texto(TimeSpan hora) => hora.ToString(@"hh\:mm", CultureInfo.InvariantCulture);

    protected override View CrearHoja(Action cerrar)
    {
        var elegida = new TimeSpan(Time.Hours, Time.Minutes, 0);
        var grande = Etiqueta(string.Empty, "Texto", 30, negrita: true);
        grande.HorizontalTextAlignment = TextAlignment.Center;
        var horas = new Grid { ColumnSpacing = 6, RowSpacing = 6 };
        var minutos = new Grid { ColumnSpacing = 6, RowSpacing = 6 };
        for (var i = 0; i < 6; i++)
        {
            horas.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            minutos.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        }

        void Poner(int hora, int minuto)
        {
            elegida = new TimeSpan((hora + 24) % 24, (minuto + 60) % 60, 0);
            grande.Text = Texto(elegida);
            horas.Clear();
            minutos.Clear();
            for (var i = 0; i < 24; i++)
            {
                var h = i;
                horas.Add(CrearCasilla(h, h == elegida.Hours, () => Poner(h, elegida.Minutes)), i % 6, i / 6);
            }

            for (var i = 0; i < 12; i++)
            {
                var m = i * 5;
                minutos.Add(CrearCasilla(m, m == elegida.Minutes, () => Poner(elegida.Hours, m)), i % 6, i / 6);
            }
        }

        Poner(elegida.Hours, elegida.Minutes);
        var ajuste = new Grid { ColumnDefinitions = { new(GridLength.Star), new(120), new(GridLength.Star) }, HeightRequest = 52 };
        ajuste.Add(Paso("− 1 min", LayoutOptions.End, () => Poner(elegida.Hours, elegida.Minutes - 1)), 0);
        ajuste.Add(grande, 1);
        ajuste.Add(Paso("+ 1 min", LayoutOptions.Start, () => Poner(elegida.Hours, elegida.Minutes + 1)), 2);

        var listo = new Button { Text = "Usar esta hora", Margin = new Thickness(0, 16, 0, 0), Style = HojaInferior.Estilo("BotonPrimarioMovil") };
        listo.Clicked += (_, _) =>
        {
            Time = elegida;
            cerrar();
        };
        return new VerticalStackLayout
        {
            Spacing = 8,
            Children = { ajuste, Etiqueta("Hora", "TextoSuave", 12), horas, Etiqueta("Minutos", "TextoSuave", 12), minutos, listo }
        };
    }

    private static Label Paso(string texto, LayoutOptions lado, Action accion)
    {
        var paso = Etiqueta(texto, "Info", 14, negrita: true);
        paso.HorizontalOptions = lado;
        paso.Padding = new Thickness(8, 14);
        AlTocar(paso, accion);
        return paso;
    }

    private static View CrearCasilla(int valor, bool elegida, Action accion)
    {
        var texto = Etiqueta(valor.ToString("00", CultureInfo.InvariantCulture), elegida ? "BotonPrimarioTexto" : "Texto", 14, elegida);
        texto.HorizontalOptions = LayoutOptions.Center;
        var casilla = new Border
        {
            HeightRequest = 40,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 8 },
            Content = texto
        };
        casilla.SetDynamicResource(BackgroundColorProperty, elegida ? "BotonPrimario" : "SuperficieActiva");
        AlTocar(casilla, accion);
        return casilla;
    }
}

/// <summary>El mes, en la hoja de opciones: los últimos 24.</summary>
public sealed class MesMovil : ContentView
{
    private sealed record Opcion(DateOnly Mes)
    {
        public string Texto => Con(Formato.Mes(Mes).Replace(" ", " de "));

        private static string Con(string texto) => char.ToUpper(texto[0]) + texto[1..];
    }

    public static readonly BindableProperty MesProperty = BindableProperty.Create(
        nameof(Mes), typeof(DateOnly), typeof(MesMovil), DateOnly.MinValue, BindingMode.TwoWay,
        propertyChanged: (campo, _, nuevo) => ((MesMovil)campo).Mostrar((DateOnly)nuevo));

    private readonly ListaMovil _lista = new() { Campo = nameof(Opcion.Texto), Titulo = "Mes" };
    private readonly List<Opcion> _meses;

    public MesMovil()
    {
        var actual = new DateOnly(DateTime.Today.Year, DateTime.Today.Month, 1);
        _meses = Enumerable.Range(0, 24).Select(i => new Opcion(actual.AddMonths(-i))).ToList();
        _lista.ItemsSource = _meses;
        _lista.SelectedIndexChanged += (_, _) =>
        {
            if (_lista.SelectedItem is Opcion opcion)
            {
                Mes = opcion.Mes;
            }
        };
        var fila = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) }, ColumnSpacing = 8 };
        fila.Add(BarraSuperiorMovil.Icono("IconoCalendario", "TextoSuave", 18), 0);
        fila.Add(_lista, 1);
        Content = new Border { Style = HojaInferior.Estilo("CampoMovil"), Content = fila };
    }

    public DateOnly Mes
    {
        get => (DateOnly)GetValue(MesProperty);
        set => SetValue(MesProperty, value);
    }

    private void Mostrar(DateOnly mes) =>
        _lista.SelectedItem = _meses.FirstOrDefault(opcion => opcion.Mes == mes) ?? new Opcion(mes);
}

/// <summary>Las listas y fechas de los formularios compartidos, con los controles del celular.</summary>
internal static class CamposDeFormulario
{
    // Con su número: dos opciones con el mismo texto siguen siendo distintas.
    private sealed record Opcion(int Indice, string Texto);

    public static View? Crear(Campo campo, Action alCambiar)
    {
        switch (campo.Tipo)
        {
            case TipoDeCampo.Lista:
                var opciones = campo.Opciones.Select((texto, i) => new Opcion(i, texto)).ToList();
                var lista = new ListaMovil
                {
                    Titulo = campo.Etiqueta,
                    Campo = nameof(Opcion.Texto),
                    ItemsSource = opciones,
                    SelectedItem = opciones.ElementAtOrDefault(campo.Indice)
                };
                lista.SelectedIndexChanged += (_, _) =>
                {
                    campo.Indice = (lista.SelectedItem as Opcion)?.Indice ?? -1;
                    alCambiar();
                };
                return lista;
            case TipoDeCampo.Fecha:
                var fecha = new FechaMovil { Titulo = campo.Etiqueta, Date = campo.Fecha };
                if (campo.FechaMaxima is { } maxima)
                {
                    fecha.MaximumDate = maxima;
                }

                fecha.DateSelected += (_, e) => campo.Fecha = e.NewDate ?? campo.Fecha;
                return fecha;
            default:
                return null;
        }
    }
}