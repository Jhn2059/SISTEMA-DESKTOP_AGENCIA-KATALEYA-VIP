using Kataleya.Cliente;
using Kataleya.Dominio.Enums;
using Kataleya.Escritorio.Components.Common;
using Kataleya.Escritorio.Servicios;
using Kataleya.Movil.Servicios;
using Microsoft.Maui.Controls.Shapes;

namespace Kataleya.Movil.Components;

/// <summary>
/// Barra superior del celular (IU-P02, Figura 94): el usuario, el rol y la sede, que abren el
/// menú de la cuenta, y el interruptor del tema (claro / oscuro).
/// </summary>
public sealed class BarraSuperiorMovil : ContentView
{
    private readonly Label _nombre = new() { FontFamily = "InterSemiBold", FontSize = 15, LineBreakMode = LineBreakMode.TailTruncation };
    private readonly Label _rol = new() { FontSize = 12 };
    private readonly Label _sede = new() { FontSize = 12 };
    private readonly Border _botonClaro;
    private readonly Border _botonOscuro;

    public BarraSuperiorMovil()
    {
        Loaded += AlCargar;
        Unloaded += AlDescargar;
        _rol.SetDynamicResource(Label.TextColorProperty, "TextoSuave");
        _sede.SetDynamicResource(Label.TextColorProperty, "TextoSuave");
        _nombre.SetDynamicResource(Label.TextColorProperty, "Texto");

        var avatar = new Border
        {
            WidthRequest = 36,
            HeightRequest = 36,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 18 },
            VerticalOptions = LayoutOptions.Center,
            Content = Icono("IconoPersona", "Texto", 20)
        };
        avatar.SetDynamicResource(VisualElement.BackgroundColorProperty, "SuperficieActiva");

        var textos = new VerticalStackLayout { Spacing = 0, VerticalOptions = LayoutOptions.Center };
        textos.Children.Add(_nombre);
        textos.Children.Add(_rol);
        textos.Children.Add(_sede);

        var cuenta = new HorizontalStackLayout
        {
            Spacing = 10,
            VerticalOptions = LayoutOptions.Center,
            Children = { avatar, textos, Icono("IconoChevron", "TextoSuave", 18) }
        };
        SemanticProperties.SetDescription(cuenta, "Menú de la cuenta");
        var tocarCuenta = new TapGestureRecognizer();
        tocarCuenta.Tapped += async (_, _) => await AbrirMenuDeCuentaAsync();
        cuenta.GestureRecognizers.Add(tocarCuenta);

        _botonClaro = BotonDeTema("IconoSol", Tema.Claro, "Tema claro");
        _botonOscuro = BotonDeTema("IconoLuna", Tema.Oscuro, "Tema oscuro");
        var interruptor = new Border
        {
            Padding = 4,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 20 },
            VerticalOptions = LayoutOptions.Center,
            Content = new HorizontalStackLayout { Spacing = 2, Children = { _botonClaro, _botonOscuro } }
        };
        interruptor.SetDynamicResource(VisualElement.BackgroundColorProperty, "SuperficieActiva");

        var fila = new Grid
        {
            Padding = new Thickness(12, 8),
            ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) },
            HeightRequest = 64
        };
        fila.SetDynamicResource(VisualElement.BackgroundColorProperty, "Superficie");
        fila.Add(cuenta, 0);
        fila.Add(interruptor, 1);

        var linea = new BoxView { HeightRequest = 1, VerticalOptions = LayoutOptions.End };
        linea.SetDynamicResource(BoxView.ColorProperty, "Borde");

        Content = new Grid { Children = { fila, linea } };
    }

    protected override void OnParentSet()
    {
        base.OnParentSet();
        if (Parent is null || ServiciosMovil.Proveedor is null)
        {
            return;
        }

        var cliente = ServiciosMovil.Obtener<ClienteApi>();
        var cuenta = cliente.CuentaActual;
        _nombre.Text = cuenta?.NombreUsuario ?? string.Empty;
        _rol.Text = cuenta?.Rol ?? string.Empty;
        _sede.Text = string.IsNullOrWhiteSpace(cuenta?.Sede) ? string.Empty : $"Sede: {cuenta.Sede}";

        PintarInterruptor();
    }

    // Solo escucha el cambio de tema mientras su pantalla está abierta: antes quedaba suscrita
    // para siempre al servicio del tema y cada pantalla cerrada seguía viva en la memoria, por lo
    // que el celular se volvía más lento al cambiar de tema y de pantalla.
    private void AlCargar(object? remitente, EventArgs argumentos)
    {
        if (ServiciosMovil.Proveedor is null)
        {
            return;
        }

        var tema = ServiciosMovil.Obtener<TemaServicio>();
        tema.TemaCambiado -= AlCambiarTema;
        tema.TemaCambiado += AlCambiarTema;
        PintarInterruptor();
    }

    private void AlDescargar(object? remitente, EventArgs argumentos)
    {
        if (ServiciosMovil.Proveedor is not null)
        {
            ServiciosMovil.Obtener<TemaServicio>().TemaCambiado -= AlCambiarTema;
        }
    }

    private void AlCambiarTema(object? remitente, EventArgs argumentos) => PintarInterruptor();

    // El botón activo va en azul; si la cuenta no eligió tema, se marca el de Android.
    private void PintarInterruptor()
    {
        var oscuro = Application.Current?.RequestedTheme == AppTheme.Dark;
        Pintar(_botonClaro, !oscuro);
        Pintar(_botonOscuro, oscuro);
    }

    private static void Pintar(Border boton, bool activo)
    {
        if (activo)
        {
            boton.SetDynamicResource(VisualElement.BackgroundColorProperty, "BotonPrimario");
        }
        else
        {
            boton.BackgroundColor = Colors.Transparent;
        }

        if (boton.Content is Microsoft.Maui.Controls.Shapes.Path icono)
        {
            icono.SetDynamicResource(Shape.StrokeProperty, activo ? "BotonPrimarioTexto" : "TextoSuave");
        }
    }

    private Border BotonDeTema(string icono, Tema tema, string descripcion)
    {
        var boton = new Border
        {
            WidthRequest = 40,
            HeightRequest = 32,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 16 },
            Content = Icono(icono, "TextoSuave", 18)
        };
        SemanticProperties.SetDescription(boton, descripcion);
        var toque = new TapGestureRecognizer();
        toque.Tapped += async (_, _) =>
        {
            if (Pagina() is { } pagina)
            {
                await MenuDeCuenta.CambiarTemaAsync(
                    pagina,
                    ServiciosMovil.Obtener<ClienteApi>(),
                    ServiciosMovil.Obtener<TemaServicio>(),
                    tema);
            }
        };
        boton.GestureRecognizers.Add(toque);
        return boton;
    }

    private async Task AbrirMenuDeCuentaAsync()
    {
        if (Pagina() is not { } pagina)
        {
            return;
        }

        var cuenta = ServiciosMovil.Obtener<ClienteApi>().CuentaActual;
        var nombre = new Label { Text = cuenta?.NombreUsuario, FontFamily = "InterSemiBold", FontSize = 17 };
        nombre.SetDynamicResource(Label.TextColorProperty, "Texto");
        var detalle = new Label { Text = $"{cuenta?.Rol} · Sede: {cuenta?.Sede}", FontSize = 13 };
        detalle.SetDynamicResource(Label.TextColorProperty, "TextoSuave");
        var avatar = new Border
        {
            WidthRequest = 44,
            HeightRequest = 44,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 22 },
            Content = Icono("IconoPersona", "Texto", 22)
        };
        avatar.SetDynamicResource(VisualElement.BackgroundColorProperty, "SuperficieActiva");
        var encabezado = new HorizontalStackLayout
        {
            Spacing = 12,
            Margin = new Thickness(0, 0, 0, 14),
            Children = { avatar, new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center, Children = { nombre, detalle } } }
        };

        var opcion = await HojaInferior.MostrarAsync(
            pagina,
            null,
            [
                new OpcionDeHoja("acerca", "Acerca del sistema", "IconoInfo"),
                new OpcionDeHoja("salir", "Cerrar sesión", "IconoSalir")
            ],
            encabezado);

        if (opcion == "acerca")
        {
            await HojaInferior.MostrarContenidoAsync(pagina, AcercaDelSistema.Crear());
        }
        else if (opcion == "salir")
        {
            await CerrarSesionAsync();
        }
    }

    private static async Task CerrarSesionAsync()
    {
        var confirmar = await Dialogo.ConfirmarAsync(
            "Cerrar sesión",
            "¿Desea cerrar la sesión actual?",
            "Cerrar sesión",
            "Cancelar");

        if (!confirmar)
        {
            return;
        }

        ServiciosMovil.Obtener<ClienteApi>().CerrarSesion();
        ServiciosMovil.Obtener<TemaServicio>().Aplicar(null);
        await ServiciosMovil.Obtener<INavegacion>().IrAlInicioDeSesionAsync();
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
