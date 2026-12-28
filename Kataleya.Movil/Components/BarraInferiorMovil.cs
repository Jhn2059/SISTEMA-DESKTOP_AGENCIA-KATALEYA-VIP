using Kataleya.Cliente;
using Kataleya.Escritorio.Servicios;
using Kataleya.Movil.Servicios;
using Microsoft.Maui.Controls.Shapes;

namespace Kataleya.Movil.Components;

/// <summary>
/// Barra inferior del celular (punto 85). El Administrador tiene Inicio, Registrar, Pasajes, Salidas y
/// Más (la hoja con las demás pantallas, por grupos); el Encargado de ventas, Registrar, Pasajes y
/// Cuadre; el Conductor, Inicio y Mis salidas.
/// </summary>
public sealed class BarraInferiorMovil : ContentView
{
    public static readonly BindableProperty ActivaProperty = BindableProperty.Create(
        nameof(Activa), typeof(string), typeof(BarraInferiorMovil), string.Empty,
        propertyChanged: (barra, _, _) => ((BarraInferiorMovil)barra).Construir());

    private static readonly (string Clave, string Texto, string Icono)[] DelAdministrador =
    [
        ("panel", "Inicio", "IconoInicio"),
        ("registrar", "Registrar", "IconoRegistrar"),
        ("pasajes", "Pasajes", "IconoPasaje"),
        ("salidas", "Salidas", "IconoAuto"),
        ("mas", "Más", "IconoMenu")
    ];

    private static readonly (string Clave, string Texto, string Icono)[] DelEncargado =
    [
        ("registrar", "Registrar", "IconoRegistrar"),
        ("pasajes", "Pasajes", "IconoPasaje"),
        ("cuadre", "Cuadre", "IconoCalculadora")
    ];

    private static readonly (string Clave, string Texto, string Icono)[] DelConductor =
    [
        ("inicio-conductor", "Inicio", "IconoInicio"),
        ("mis-salidas", "Mis salidas", "IconoCalendario")
    ];

    /// <summary>La clave de la opción encendida; «mas» en las pantallas de «Más opciones».</summary>
    public string Activa
    {
        get => (string)GetValue(ActivaProperty);
        set => SetValue(ActivaProperty, value);
    }

    protected override void OnParentSet()
    {
        base.OnParentSet();
        Construir();
    }

    private void Construir()
    {
        if (ServiciosMovil.Proveedor is null)
        {
            return;
        }

        var cliente = ServiciosMovil.Obtener<ClienteApi>();
        var visibles = cliente.EsAdministrador ? DelAdministrador : cliente.EsConductor ? DelConductor : DelEncargado;
        // El Cuadre está en «Más opciones» para el Administrador y es una pestaña para el Encargado.
        var encendida = Activa == "cuadre" && cliente.EsAdministrador ? "mas" : Activa;

        var fila = new Grid { HeightRequest = 68, Padding = new Thickness(4, 0) };
        fila.SetDynamicResource(VisualElement.BackgroundColorProperty, "Superficie");
        foreach (var _ in visibles)
        {
            fila.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        }

        for (var indice = 0; indice < visibles.Length; indice++)
        {
            fila.Add(CrearOpcion(visibles[indice], visibles[indice].Clave == encendida), indice);
        }

        var linea = new BoxView { HeightRequest = 1, VerticalOptions = LayoutOptions.Start };
        linea.SetDynamicResource(BoxView.ColorProperty, "Borde");
        Content = new Grid { Children = { fila, linea } };
    }

    private View CrearOpcion((string Clave, string Texto, string Icono) opcion, bool activa)
    {
        var color = activa ? "Info" : "TextoSuave";

        var pastilla = new Border
        {
            WidthRequest = 56,
            HeightRequest = 32,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 16 },
            HorizontalOptions = LayoutOptions.Center,
            Content = BarraSuperiorMovil.Icono(opcion.Icono, color, 22)
        };
        if (activa)
        {
            pastilla.SetDynamicResource(VisualElement.BackgroundColorProperty, "MenuActivo");
        }

        var texto = new Label
        {
            Text = opcion.Texto,
            FontSize = 12,
            FontFamily = activa ? "InterSemiBold" : "InterMedium",
            HorizontalOptions = LayoutOptions.Center
        };
        texto.SetDynamicResource(Label.TextColorProperty, color);

        var indicador = new BoxView
        {
            HeightRequest = 3,
            WidthRequest = 32,
            CornerRadius = 2,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Start,
            IsVisible = activa
        };
        indicador.SetDynamicResource(BoxView.ColorProperty, "MenuActivoBarra");

        var celda = new Grid
        {
            BackgroundColor = Colors.Transparent,
            Children =
            {
                indicador,
                new VerticalStackLayout
                {
                    Spacing = 4,
                    VerticalOptions = LayoutOptions.Center,
                    Children = { pastilla, texto }
                }
            }
        };
        SemanticProperties.SetDescription(celda, opcion.Texto);
        var toque = new TapGestureRecognizer();
        toque.Tapped += async (_, _) => await AlTocarAsync(opcion.Clave);
        celda.GestureRecognizers.Add(toque);
        return celda;
    }

    private async Task AlTocarAsync(string clave)
    {
        var navegacion = ServiciosMovil.Obtener<INavegacion>();
        switch (clave)
        {
            case "registrar":
                await navegacion.IrARegistroDePasajeAsync();
                break;
            case "salidas":
                await navegacion.IrAOpcionAsync("salidas-del-dia");
                break;
            case "cuadre":
                await navegacion.IrACuadreDeVentasAsync();
                break;
            case "mas":
                await AbrirMasOpcionesAsync(navegacion);
                break;
            default:
                await navegacion.IrAOpcionAsync(clave);
                break;
        }
    }

    private async Task AbrirMasOpcionesAsync(INavegacion navegacion)
    {
        Element? actual = this;
        while (actual is not null and not ContentPage)
        {
            actual = actual.Parent;
        }

        if (actual is not ContentPage pagina)
        {
            return;
        }

        var opcion = await HojaInferior.MostrarAsync(
            pagina,
            "Más opciones",
            [
                new OpcionDeHoja("turnos", "Turnos", "IconoOrden", "Salidas"),
                new OpcionDeHoja("conductores", "Conductores", "IconoUsuarios", "Salidas"),
                new OpcionDeHoja("cuadre-ventas", "Cuadre de ventas", "IconoCalculadora", "Dinero"),
                new OpcionDeHoja("liquidacion", "Liquidación", "IconoBilletera", "Dinero"),
                new OpcionDeHoja("ingresos-egresos", "Ingresos y egresos", "IconoFlechas", "Dinero"),
                new OpcionDeHoja("cochera-sanciones", "Cochera y sanciones", "IconoCochera", "Dinero"),
                new OpcionDeHoja("registro-diferido", "Registro diferido", "IconoDiferido", "Administración"),
                new OpcionDeHoja("bitacora", "Bitácora", "IconoBitacora", "Administración"),
                new OpcionDeHoja("configuracion", "Configuración", "IconoConfiguracion", "Administración")
            ]);

        if (opcion is not null)
        {
            await navegacion.IrAOpcionAsync(opcion);
        }
    }
}
