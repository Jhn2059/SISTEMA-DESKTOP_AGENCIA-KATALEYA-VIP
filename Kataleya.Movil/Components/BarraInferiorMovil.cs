using Kataleya.Cliente;
using Kataleya.Escritorio.Servicios;
using Kataleya.Movil.Servicios;
using Microsoft.Maui.Controls.Shapes;

namespace Kataleya.Movil.Components;

/// <summary>
/// Barra inferior del celular (Figura 94). El Administrador tiene Panel, Registrar, Pasajes,
/// Cuadre y Más (la hoja «Más opciones»: Registro diferido, Bitácora y Configuración); el
/// Encargado de ventas, Registrar, Pasajes y Cuadre.
/// </summary>
public sealed class BarraInferiorMovil : ContentView
{
    public static readonly BindableProperty ActivaProperty = BindableProperty.Create(
        nameof(Activa), typeof(string), typeof(BarraInferiorMovil), string.Empty,
        propertyChanged: (barra, _, _) => ((BarraInferiorMovil)barra).Construir());

    private static readonly (string Clave, string Texto, string Icono, bool SoloAdministrador)[] Opciones =
    [
        ("panel", "Panel", "IconoInicio", true),
        ("registrar", "Registrar", "IconoRegistrar", false),
        ("pasajes", "Pasajes", "IconoBus", false),
        ("cuadre", "Cuadre", "IconoCalculadora", false),
        ("mas", "Más", "IconoMenu", true)
    ];

    /// <summary>panel, registrar, pasajes, cuadre o mas (las pantallas de «Más opciones»).</summary>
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

        var esAdministrador = ServiciosMovil.Obtener<ClienteApi>().EsAdministrador;
        var visibles = Opciones.Where(opcion => esAdministrador || !opcion.SoloAdministrador).ToList();

        var fila = new Grid { HeightRequest = 68, Padding = new Thickness(4, 0) };
        fila.SetDynamicResource(VisualElement.BackgroundColorProperty, "Superficie");
        foreach (var _ in visibles)
        {
            fila.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        }

        for (var indice = 0; indice < visibles.Count; indice++)
        {
            fila.Add(CrearOpcion(visibles[indice]), indice);
        }

        var linea = new BoxView { HeightRequest = 1, VerticalOptions = LayoutOptions.Start };
        linea.SetDynamicResource(BoxView.ColorProperty, "Borde");
        Content = new Grid { Children = { fila, linea } };
    }

    private View CrearOpcion((string Clave, string Texto, string Icono, bool SoloAdministrador) opcion)
    {
        var activa = opcion.Clave == Activa;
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
            case "panel":
                await navegacion.IrAlPanelAsync();
                break;
            case "registrar":
                await navegacion.IrARegistroDePasajeAsync();
                break;
            case "pasajes":
                await navegacion.IrAListaDePasajesAsync();
                break;
            case "cuadre":
                await navegacion.IrACuadreDeVentasAsync();
                break;
            case "mas":
                await AbrirMasOpcionesAsync(navegacion);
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
                new OpcionDeHoja("diferido", "Registro diferido", "IconoDiferido"),
                new OpcionDeHoja("bitacora", "Bitácora", "IconoBitacora"),
                new OpcionDeHoja("configuracion", "Configuración", "IconoConfiguracion")
            ]);

        switch (opcion)
        {
            case "diferido":
                await navegacion.IrARegistroDiferidoAsync();
                break;
            case "bitacora":
                await navegacion.IrABitacoraAsync();
                break;
            case "configuracion":
                await navegacion.IrAConfiguracionAsync();
                break;
        }
    }
}
