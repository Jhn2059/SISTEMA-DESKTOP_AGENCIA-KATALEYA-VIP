using System.Collections;
using System.Collections.Specialized;
using System.Windows.Input;
using Kataleya.Escritorio.Features.RegistroDePasaje;
using Microsoft.Maui.Controls.Shapes;

namespace Kataleya.Movil.Components;

/// <summary>«Individual | Grupo o familia»: el tipo de registro, arriba del primer paso.</summary>
public sealed class TipoDeRegistroMovil : ContentView
{
    public static readonly BindableProperty CambiarCommandProperty = BindableProperty.Create(
        nameof(CambiarCommand), typeof(ICommand), typeof(TipoDeRegistroMovil));

    /// <summary>Abre el otro tipo de registro.</summary>
    public ICommand? CambiarCommand
    {
        get => (ICommand?)GetValue(CambiarCommandProperty);
        set => SetValue(CambiarCommandProperty, value);
    }

    public bool EsGrupo { get; set; }

    protected override void OnParentSet()
    {
        base.OnParentSet();
        var fila = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) }, HeightRequest = 40, ColumnSpacing = 4 };
        fila.Add(Crear("Individual", "IconoPersona", !EsGrupo), 0);
        fila.Add(Crear("Grupo o familia", "IconoUsuarios", EsGrupo), 1);
        var marco = new Border { Padding = 4, StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 10 }, Content = fila };
        marco.SetDynamicResource(BackgroundColorProperty, "SuperficieActiva");
        Content = marco;
    }

    private Border Crear(string texto, string icono, bool elegido)
    {
        var color = elegido ? "BotonPrimarioTexto" : "TextoSuave";
        var etiqueta = PiezasMovil.Texto(texto, color, 13, negrita: true);
        etiqueta.VerticalOptions = LayoutOptions.Center;
        var opcion = new Border
        {
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 8 },
            Content = new HorizontalStackLayout
            {
                Spacing = 8,
                HorizontalOptions = LayoutOptions.Center,
                Children = { BarraSuperiorMovil.Icono(icono, color, 16), etiqueta }
            }
        };
        if (elegido)
        {
            opcion.SetDynamicResource(BackgroundColorProperty, "BotonPrimario");
        }
        else
        {
            opcion.BackgroundColor = Colors.Transparent;
            PiezasMovil.AlTocar(opcion, () => CambiarCommand?.Execute(null));
        }

        SemanticProperties.SetDescription(opcion, texto);
        return opcion;
    }
}

/// <summary>El nombre del paso, «Paso 1 de 2» y las dos barras de avance.</summary>
public sealed class PasosMovil : ContentView
{
    public static readonly BindableProperty PasoProperty = BindableProperty.Create(
        nameof(Paso), typeof(int), typeof(PasosMovil), 1,
        propertyChanged: (pasos, _, _) => ((PasosMovil)pasos).Pintar());

    private readonly Label _nombre = PiezasMovil.Texto(string.Empty, tamano: 13, negrita: true);
    private readonly Label _numero = PiezasMovil.Nota(string.Empty);
    private readonly BoxView _segunda = new() { HeightRequest = 4, CornerRadius = 2 };
    private string[] _nombres = [string.Empty, string.Empty];

    public PasosMovil()
    {
        var primera = new BoxView { HeightRequest = 4, CornerRadius = 2 };
        primera.SetDynamicResource(BoxView.ColorProperty, "BotonPrimario");
        var filas = new Grid
        {
            ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) },
            RowDefinitions = { new(GridLength.Auto), new(GridLength.Auto) },
            ColumnSpacing = 6,
            RowSpacing = 6
        };
        _numero.HorizontalOptions = LayoutOptions.End;
        filas.Add(_nombre, 0, 0);
        filas.Add(_numero, 1, 0);
        filas.Add(primera, 0, 1);
        filas.Add(_segunda, 1, 1);
        Content = filas;
    }

    public int Paso
    {
        get => (int)GetValue(PasoProperty);
        set => SetValue(PasoProperty, value);
    }

    /// <summary>Los dos nombres, separados por «|».</summary>
    public string Nombres
    {
        set
        {
            _nombres = value.Split('|');
            Pintar();
        }
    }

    private void Pintar()
    {
        _nombre.Text = _nombres[Paso - 1];
        _numero.Text = $"Paso {Paso} de 2";
        _segunda.SetDynamicResource(BoxView.ColorProperty, Paso == 2 ? "BotonPrimario" : "Borde");
    }
}

/// <summary>Los horarios del día en tarjetas de dos columnas, con los asientos libres (RP-4 y RP-5).</summary>
public sealed class HorariosMovil : ContentView
{
    public static readonly BindableProperty ItemsSourceProperty = BindableProperty.Create(
        nameof(ItemsSource), typeof(IEnumerable), typeof(HorariosMovil), null,
        propertyChanged: (horarios, anterior, nueva) => ((HorariosMovil)horarios).Escuchar(anterior, nueva));

    public static readonly BindableProperty SelectedItemProperty = BindableProperty.Create(
        nameof(SelectedItem), typeof(object), typeof(HorariosMovil), null, BindingMode.TwoWay,
        propertyChanged: (horarios, _, _) =>
        {
            var campo = (HorariosMovil)horarios;
            campo.Pedir();
            campo.SelectedIndexChanged?.Invoke(campo, EventArgs.Empty);
        });

    private readonly Grid _tarjetas = new()
    {
        ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) },
        ColumnSpacing = 12,
        RowSpacing = 12
    };

    private bool _pedido;

    public HorariosMovil() => Content = _tarjetas;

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

    private void Escuchar(object? anterior, object? nueva)
    {
        if (anterior is INotifyCollectionChanged vieja)
        {
            vieja.CollectionChanged -= AlCambiarLaLista;
        }

        if (nueva is INotifyCollectionChanged lista)
        {
            lista.CollectionChanged += AlCambiarLaLista;
        }

        Pedir();
    }

    private void AlCambiarLaLista(object? remitente, NotifyCollectionChangedEventArgs cambio) => Pedir();

    // La lista cambia horario por horario: se dibuja una sola vez, al final.
    private void Pedir()
    {
        if (!_pedido)
        {
            _pedido = true;
            Dispatcher.Dispatch(Dibujar);
        }
    }

    private void Dibujar()
    {
        _pedido = false;
        _tarjetas.Clear();
        _tarjetas.RowDefinitions.Clear();
        var horas = (ItemsSource ?? Array.Empty<OpcionDeHora>()).OfType<OpcionDeHora>().ToList();
        for (var i = 0; i < horas.Count; i++)
        {
            if (i % 2 == 0)
            {
                _tarjetas.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            }

            _tarjetas.Add(CrearTarjeta(horas[i]), i % 2, i / 2);
        }
    }

    private Border CrearTarjeta(OpcionDeHora opcion)
    {
        var elegida = Equals(opcion, SelectedItem);
        var color = opcion.SePuedeElegir ? elegida ? "Info" : "Texto" : "TextoTenue";
        var suave = opcion.SePuedeElegir ? "TextoSuave" : "TextoTenue";
        var textos = new VerticalStackLayout
        {
            VerticalOptions = LayoutOptions.Center,
            Children = { PiezasMovil.Texto(opcion.Texto, opcion.SePuedeElegir ? "Texto" : "TextoTenue", 14, negrita: true), PiezasMovil.Texto(opcion.Periodo, suave, 12) }
        };
        var estado = opcion.YaSalio
            ? "Ya salió"
            : opcion.AsientosLibres is int libres ? $"{libres} {(libres == 1 ? "libre" : "libres")}" : null;
        if (estado is not null)
        {
            textos.Add(PiezasMovil.Texto(estado, suave, 12));
        }

        var fila = new Grid { ColumnDefinitions = { new(20), new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 10 };
        fila.Add(BarraSuperiorMovil.Icono(IconoDe(opcion.Periodo), color, 18), 0);
        fila.Add(textos, 1);
        if (elegida)
        {
            fila.Add(BarraSuperiorMovil.Icono("IconoCheckCirculo", "Info", 18), 2);
        }

        var tarjeta = new Border
        {
            Padding = new Thickness(10, 6),
            MinimumHeightRequest = 56,
            StrokeThickness = elegida ? 2 : 1,
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            Content = fila
        };
        tarjeta.SetDynamicResource(BackgroundColorProperty, elegida ? "InfoFondo" : "Superficie");
        tarjeta.SetDynamicResource(Border.StrokeProperty, elegida ? "BotonPrimario" : "Borde");
        SemanticProperties.SetDescription(tarjeta, $"Horario {opcion.TextoDeLaLista}");
        if (opcion.SePuedeElegir)
        {
            PiezasMovil.AlTocar(tarjeta, () => SelectedItem = opcion);
        }

        return tarjeta;
    }

    internal static string IconoDe(string periodo) => periodo switch
    {
        "Madrugada" or "Noche" => "IconoLuna",
        "Temprano" => "IconoAmanecer",
        "Mañana" => "IconoSolMedio",
        "Tarde" => "IconoAtardecer",
        _ => "IconoSol"
    };
}
