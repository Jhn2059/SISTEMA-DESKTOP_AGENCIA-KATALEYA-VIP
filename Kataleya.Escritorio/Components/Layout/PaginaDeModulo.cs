using Kataleya.Cliente;
using Kataleya.Escritorio.Components.Common;
using Kataleya.Escritorio.Features.Comun;
using Kataleya.Escritorio.Servicios;
using Kataleya.Escritorio.UIHelpers;
using Microsoft.Maui.Controls.Shapes;
using Path = Microsoft.Maui.Controls.Shapes.Path;

namespace Kataleya.Escritorio.Components.Layout;

/// <summary>
/// Marco común de las pantallas IU-P12 a IU-P17: menú lateral, barra superior, fondo, pie y el
/// encabezado con título, nota y la fecha o la acción principal. Cada pantalla pone su
/// <see cref="Cuerpo"/>.
/// </summary>
[ContentProperty(nameof(Cuerpo))]
public class PaginaDeModulo : ContentPage
{
    private readonly ClienteApi _cliente;
    private readonly INavegacion _navegacion;
    private readonly TemaServicio _tema;
    private readonly ModuloViewModel _modelo;
    private readonly BarraLateral _lateral = new();
    private readonly BarraSuperior _superior = new();
    private readonly Grid _raiz;
    private readonly Grid _area;
    private readonly Label _titulo = new() { FontFamily = "InterSemiBold", FontSize = 22, VerticalOptions = LayoutOptions.Center };
    private readonly Label _nota = new() { FontSize = 14, VerticalOptions = LayoutOptions.Center };
    private readonly Label _dia = new() { FontSize = 13 };
    private readonly Label _fecha = new() { FontFamily = "InterSemiBold", FontSize = 14 };
    private readonly Border _tarjetaDeFecha;
    private readonly VerticalStackLayout _avisos;

    protected PaginaDeModulo(ModuloViewModel modelo, ClienteApi cliente, INavegacion navegacion, TemaServicio tema)
    {
        _modelo = modelo;
        _cliente = cliente;
        _navegacion = navegacion;
        _tema = tema;
        BindingContext = modelo;
        Shell.SetNavBarIsVisible(this, false);

        _raiz = new Grid
        {
            ColumnDefinitions = { new(232), new(GridLength.Star) },
            RowDefinitions = { new(64), new(GridLength.Star), new(32) }
        };
        _raiz.SetDynamicResource(BackgroundColorProperty, "Fondo");

        var fondo = new Image { Aspect = Aspect.AspectFill, InputTransparent = true };
        fondo.SetAppTheme<ImageSource>(Image.SourceProperty, "fondo_claro.png", "fondo_oscuro.png");
        Poner(fondo, 1, 1, filas: 2);
        Poner(new Image
        {
            Source = "camioneta.png",
            WidthRequest = 430,
            HeightRequest = 322.5,
            Margin = new Thickness(0, 0, 12, 8),
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.End,
            InputTransparent = true
        }, 1, 1, filas: 2);

        var pie = new Label
        {
            Text = "Empresa Turismo VIP Kataleya SV E.I.R.L.   |   Uniendo a las familias peruanas   |   Ica – Hyo. – viceversa",
            FontSize = 12,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center
        };
        pie.SetDynamicResource(Label.TextColorProperty, "TextoSuave");
        Poner(pie, 2, 1);
        Poner(new BarraSinConexion(), 2, 1);
        Poner(_superior, 0, 1);
        Poner(_lateral, 0, 0, filas: 3);

        _titulo.SetDynamicResource(Label.TextColorProperty, "Texto");
        _nota.SetDynamicResource(Label.TextColorProperty, "TextoSuave");
        _dia.SetDynamicResource(Label.TextColorProperty, "TextoSuave");
        _fecha.SetDynamicResource(Label.TextColorProperty, "Texto");
        var calendario = new Path { Data = Iconos.Buscar("IconoCalendario"), WidthRequest = 24, HeightRequest = 24, VerticalOptions = LayoutOptions.Center };
        calendario.SetDynamicResource(Shape.StrokeProperty, "Acento");
        _tarjetaDeFecha = new Border
        {
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            Padding = new Thickness(16, 0),
            HeightRequest = 60,
            WidthRequest = 256,
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.Start,
            IsVisible = false,
            Content = new HorizontalStackLayout
            {
                Spacing = 16,
                Children = { calendario, new VerticalStackLayout { VerticalOptions = LayoutOptions.Center, Children = { _dia, _fecha } } }
            }
        };
        _tarjetaDeFecha.SetDynamicResource(BackgroundColorProperty, "Superficie");
        _tarjetaDeFecha.SetDynamicResource(Border.StrokeProperty, "Borde");

        var error = new Aviso { Tono = Tono.Rojo };
        error.SetBinding(Aviso.TextoProperty, nameof(ModuloViewModel.MensajeDeError));
        var exito = new Aviso { Tono = Tono.Verde };
        exito.SetBinding(Aviso.TextoProperty, nameof(ModuloViewModel.MensajeDeExito));

        _area = new Grid
        {
            Padding = new Thickness(24, 20, 24, 8),
            RowDefinitions = { new(38), new(GridLength.Auto), new(GridLength.Star) },
            RowSpacing = 10
        };
        _area.Add(new HorizontalStackLayout { Spacing = 14, Children = { _titulo, _nota } });
        _avisos = new VerticalStackLayout { Spacing = 8, Children = { error, exito } };
        _area.Add(_avisos, 0, 1);
        Grid.SetRowSpan(_tarjetaDeFecha, 3);
        _area.Add(_tarjetaDeFecha);
        Poner(_area, 1, 1);

        var cargando = new ActivityIndicator
        {
            WidthRequest = 28,
            HeightRequest = 28,
            Margin = new Thickness(0, 12, 0, 0),
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Start,
            InputTransparent = true
        };
        cargando.SetBinding(ActivityIndicator.IsRunningProperty, nameof(ModuloViewModel.EstaCargando));
        Poner(cargando, 1, 1);

        _lateral.OpcionSeleccionada += async (_, e) =>
        {
            if (e.Opcion != Opcion)
            {
                await _navegacion.IrAOpcionAsync(e.Opcion);
            }
        };
        _superior.MenuSolicitado += (_, _) => _lateral.Alternar(_raiz);
        _superior.CuentaSolicitada += (_, _) => _ = AbrirMenuDeCuentaAsync();
        Content = _raiz;
    }

    /// <summary>La opción del menú lateral que se marca como abierta.</summary>
    public string Opcion
    {
        get => _lateral.OpcionActiva;
        set => _lateral.OpcionActiva = value;
    }

    public string Titulo
    {
        set => _titulo.Text = Title = value;
    }

    public string Nota
    {
        set => _nota.Text = value;
    }

    public bool ConFecha
    {
        set
        {
            _tarjetaDeFecha.IsVisible = value;
            // El aviso termina antes de la tarjeta, que baja hasta su fila.
            _avisos.Margin = new Thickness(0, 0, value ? 268 : 0, 0);
        }
    }

    /// <summary>Un control a la derecha del título, p. ej. el periodo de «Seguridad».</summary>
    public View AccionDeCabecera
    {
        set
        {
            value.HorizontalOptions = LayoutOptions.End;
            value.VerticalOptions = LayoutOptions.Center;
            _area.Add(value);
        }
    }

    public View Cuerpo
    {
        set
        {
            Grid.SetRow(value, 2);
            // La tarjeta de la fecha queda encima: ocupa la esquina que el cuerpo deja libre.
            _area.Children.Insert(0, value);
        }
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _lateral.EsAdministrador = _cliente.EsAdministrador;
        _lateral.AjustarA(_raiz);

        var hoy = HoraDeLima.Ahora;
        _dia.Text = Formato.DiaDeLaSemana(hoy);
        _fecha.Text = Formato.FechaLarga(hoy);

        var cuenta = _cliente.CuentaActual;
        _superior.Nombre = cuenta?.NombreUsuario ?? string.Empty;
        _superior.Rol = cuenta?.Rol ?? string.Empty;
        _superior.Sede = cuenta?.Sede ?? string.Empty;
        BarraDeTitulo.ModoAplicacion(
            _superior.Nombre,
            _superior.Rol,
            _superior.Sede,
            () => _lateral.Alternar(_raiz),
            AbrirMenuDeCuentaAsync);

        _modelo.MensajeDeExito = string.Empty;
        _modelo.CargarCommand.Execute(null);
    }

    private void Poner(View vista, int fila, int columna, int filas = 1)
    {
        // Primero se agrega: agregar con columna y fila deja el alto en una sola fila.
        _raiz.Add(vista, columna, fila);
        Grid.SetRowSpan(vista, filas);
    }

    private Task AbrirMenuDeCuentaAsync() =>
        MenuDeCuenta.MostrarAsync(this, _cliente, _tema, async () =>
        {
            if (await Dialogo.ConfirmarCierreDeSesionAsync())
            {
                await _modelo.CerrarSesionAsync();
            }
        });
}
