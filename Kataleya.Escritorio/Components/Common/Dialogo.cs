using Kataleya.Escritorio.Components.Layout;
using Microsoft.Maui.Controls.Shapes;

namespace Kataleya.Escritorio.Components.Common;

/// <summary>
/// Diálogos del diseño (Penpot, «Componentes · Diálogos»): velo oscuro, tarjeta de 460 px,
/// ícono en un círculo de 44 px, título de 16 px y botones de 36 px alineados a la derecha.
/// Se dibujan dentro de la página (sobre su lienzo escalado) para que respeten el tema y la escala.
/// </summary>
public static class Dialogo
{
    /// <summary>Diálogo de error con un solo botón («Entendido»), como IU-P03 asiento ocupado.</summary>
    public static async Task MostrarErrorAsync(string titulo, string mensaje, string boton = "Entendido") =>
        await MostrarAsync(TipoDeDialogo.Error, titulo, mensaje, boton, null);

    /// <summary>Error con dos botones (p. ej. CON-03: «Cancelar» y «Reintentar»). Devuelve true con el botón principal.</summary>
    public static Task<bool> MostrarErrorConOpcionAsync(string titulo, string mensaje, string botonPrincipal, string botonSecundario) =>
        MostrarAsync(TipoDeDialogo.Error, titulo, mensaje, botonPrincipal, botonSecundario);

    /// <summary>Confirmación Sí/No, como IU-P10 desactivar: «No, volver» y «Sí, …» en rojo.</summary>
    public static Task<bool> ConfirmarAsync(string titulo, string mensaje, string textoSi, string textoNo = "No, volver") =>
        MostrarAsync(TipoDeDialogo.Confirmacion, titulo, mensaje, textoSi, textoNo);

    /// <summary>
    /// Confirmación con un campo obligatorio, como IU-P05 anular: «Motivo de la anulación *».
    /// Devuelve el texto escrito o null si se pulsa «No, volver».
    /// </summary>
    public static async Task<string?> ConfirmarConMotivoAsync(
        string titulo,
        string mensaje,
        string etiquetaDelCampo,
        string textoSi,
        string errorSiFalta,
        string? aviso = null,
        string textoNo = "No, volver")
    {
        var campo = new CampoDeDialogo(etiquetaDelCampo, errorSiFalta, aviso);
        var aceptado = await MostrarAsync(TipoDeDialogo.Confirmacion, titulo, mensaje, textoSi, textoNo, campo);
        return aceptado ? campo.Texto : null;
    }

    private static async Task<bool> MostrarAsync(
        TipoDeDialogo tipo,
        string titulo,
        string mensaje,
        string botonPrincipal,
        string? botonSecundario,
        CampoDeDialogo? campo = null)
    {
        var pagina = Shell.Current?.CurrentPage ?? Application.Current?.Windows.FirstOrDefault()?.Page;
        var contenedor = ObtenerContenedor(pagina);

        if (contenedor is null)
        {
            // Sin un lienzo donde dibujar, se usa el diálogo del sistema.
            if (pagina is null)
            {
                return false;
            }

            return botonSecundario is null
                ? await pagina.DisplayAlertAsync(titulo, mensaje, botonPrincipal).ContinueWith(_ => true)
                : await pagina.DisplayAlertAsync(titulo, mensaje, botonPrincipal, botonSecundario);
        }

        var capa = new CapaDeDialogo(tipo, titulo, mensaje, botonPrincipal, botonSecundario, campo);
        if (contenedor.RowDefinitions.Count > 1)
        {
            Grid.SetRowSpan(capa, contenedor.RowDefinitions.Count);
        }

        if (contenedor.ColumnDefinitions.Count > 1)
        {
            Grid.SetColumnSpan(capa, contenedor.ColumnDefinitions.Count);
        }

        contenedor.Children.Add(capa);

        try
        {
            return await capa.Resultado;
        }
        finally
        {
            contenedor.Children.Remove(capa);
        }
    }

    private static Grid? ObtenerContenedor(Page? pagina)
    {
        if (pagina is not ContentPage contenido)
        {
            return null;
        }

        return contenido.Content switch
        {
            LienzoEscalado lienzo when lienzo.Children.FirstOrDefault() is Grid raiz => raiz,
            Grid raiz => raiz,
            _ => null
        };
    }
}

internal enum TipoDeDialogo
{
    Error,
    Confirmacion
}

/// <summary>Campo opcional del diálogo (motivo) y su recuadro ámbar de aviso.</summary>
internal sealed class CampoDeDialogo
{
    public CampoDeDialogo(string etiqueta, string errorSiFalta, string? aviso)
    {
        Etiqueta = etiqueta;
        ErrorSiFalta = errorSiFalta;
        Aviso = aviso;
    }

    public string Etiqueta { get; }

    public string ErrorSiFalta { get; }

    public string? Aviso { get; }

    public string Texto { get; set; } = string.Empty;
}

internal sealed class CapaDeDialogo : Grid
{
    private readonly TaskCompletionSource<bool> _resultado = new();

    public CapaDeDialogo(
        TipoDeDialogo tipo,
        string titulo,
        string mensaje,
        string botonPrincipal,
        string? botonSecundario,
        CampoDeDialogo? campo = null)
    {
        ZIndex = 100;
        var oscuro = Application.Current?.RequestedTheme == AppTheme.Dark;

        Children.Add(new BoxView
        {
            Color = Colors.Black,
            Opacity = oscuro ? 0.6 : 0.38
        });

        var icono = new Border
        {
            WidthRequest = 44,
            HeightRequest = 44,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 22 },
            Content = new Microsoft.Maui.Controls.Shapes.Path
            {
                Data = Recurso<Geometry>(tipo == TipoDeDialogo.Error ? "IconoAlerta" : "IconoAlertaTriangulo"),
                WidthRequest = 22,
                HeightRequest = 22,
                StrokeThickness = 2,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center
            }
        };
        icono.SetDynamicResource(BackgroundColorProperty, tipo == TipoDeDialogo.Error ? "AcentoFondo" : "AdvertenciaFondo");
        ((Microsoft.Maui.Controls.Shapes.Path)icono.Content).SetDynamicResource(
            Shape.StrokeProperty,
            tipo == TipoDeDialogo.Error ? "Peligro" : "Advertencia");

        var etiquetaTitulo = new Label
        {
            Text = titulo,
            FontFamily = "InterSemiBold",
            FontSize = 16,
            VerticalOptions = LayoutOptions.Center,
            LineBreakMode = LineBreakMode.WordWrap
        };
        etiquetaTitulo.SetDynamicResource(Label.TextColorProperty, "Texto");

        var encabezado = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(44), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 14
        };
        encabezado.Add(icono, 0);
        encabezado.Add(etiquetaTitulo, 1);

        var etiquetaMensaje = new Label
        {
            Text = mensaje,
            FontSize = 14,
            LineHeight = 1.2,
            Margin = new Thickness(0, 16, 0, 0)
        };
        etiquetaMensaje.SetDynamicResource(Label.TextColorProperty, "TextoSuave");

        var botones = new HorizontalStackLayout
        {
            Spacing = 12,
            HorizontalOptions = LayoutOptions.End,
            Margin = new Thickness(0, 20, 0, 0)
        };

        if (botonSecundario is not null)
        {
            var secundario = CrearBoton(botonSecundario, esPrincipal: false, esPeligro: false);
            secundario.Clicked += (_, _) => _resultado.TrySetResult(false);
            if (tipo == TipoDeDialogo.Confirmacion)
            {
                // «No, volver» es la opción enfocada por defecto (borde azul de 2 px).
                secundario.BorderWidth = 2;
                secundario.SetDynamicResource(Button.BorderColorProperty, "BordeControlHover");

                // IU-C01: además de verse enfocado, «No» recibe el foco del teclado al abrirse.
                secundario.Loaded += (_, _) => secundario.Focus();
            }

            botones.Add(secundario);
        }

        var principal = CrearBoton(
            botonPrincipal,
            esPrincipal: tipo == TipoDeDialogo.Error,
            esPeligro: tipo == TipoDeDialogo.Confirmacion);
        var contenido = new VerticalStackLayout { Spacing = 0 };
        contenido.Add(encabezado);
        contenido.Add(etiquetaMensaje);

        if (campo is not null)
        {
            if (!string.IsNullOrWhiteSpace(campo.Aviso))
            {
                var aviso = new Border
                {
                    Margin = new Thickness(0, 12, 0, 0),
                    Padding = new Thickness(12, 10),
                    StrokeThickness = 1,
                    StrokeShape = new RoundRectangle { CornerRadius = 8 },
                    Content = new Label { Text = campo.Aviso, FontSize = 13, LineBreakMode = LineBreakMode.WordWrap }
                };
                aviso.SetDynamicResource(BackgroundColorProperty, "AdvertenciaFondo");
                aviso.SetDynamicResource(Border.StrokeProperty, "AdvertenciaBorde");
                ((Label)aviso.Content).SetDynamicResource(Label.TextColorProperty, "AdvertenciaTexto");
                contenido.Add(aviso);
            }

            var etiqueta = new Label { FontFamily = "InterMedium", FontSize = 13, Margin = new Thickness(0, 14, 0, 6) };
            var obligatorio = new Span { Text = "*" };
            obligatorio.SetDynamicResource(Span.TextColorProperty, "Peligro");
            etiqueta.FormattedText = new FormattedString { Spans = { new Span { Text = campo.Etiqueta + " " }, obligatorio } };
            etiqueta.SetDynamicResource(Label.TextColorProperty, "TextoSuave");

            var entrada = new Entry { MaxLength = 200, HeightRequest = 36 };
            entrada.SetDynamicResource(Entry.TextColorProperty, "Texto");
            entrada.TextChanged += (_, e) => campo.Texto = e.NewTextValue ?? string.Empty;

            var marco = new Border
            {
                HeightRequest = 36,
                Padding = new Thickness(10, 0),
                StrokeThickness = 1,
                StrokeShape = new RoundRectangle { CornerRadius = 6 },
                Content = entrada
            };
            marco.SetDynamicResource(BackgroundColorProperty, "Superficie");
            marco.SetDynamicResource(Border.StrokeProperty, "BordeControl");

            var error = new Label { FontSize = 12, IsVisible = false, Margin = new Thickness(0, 6, 0, 0), Text = campo.ErrorSiFalta };
            error.SetDynamicResource(Label.TextColorProperty, "PeligroTexto");

            contenido.Add(etiqueta);
            contenido.Add(marco);
            contenido.Add(error);

            principal.Clicked += (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(campo.Texto))
                {
                    // «Escriba el motivo de la anulación.» debajo del campo; no cierra.
                    error.IsVisible = true;
                    marco.SetDynamicResource(Border.StrokeProperty, "Peligro");
                    entrada.Focus();
                    return;
                }

                campo.Texto = campo.Texto.Trim();
                _resultado.TrySetResult(true);
            };
        }
        else
        {
            principal.Clicked += (_, _) => _resultado.TrySetResult(true);
        }

        botones.Add(principal);
        contenido.Add(botones);

        var tarjeta = new Border
        {
#if ANDROID
            // Celular (360 de ancho): la tarjeta deja 16 a cada lado.
            WidthRequest = 328,
            Padding = new Thickness(20, 20, 20, 20),
#else
            WidthRequest = 460,
            Padding = new Thickness(24, 24, 24, 24),
#endif
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 14 },
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            Content = contenido
        };
        tarjeta.SetDynamicResource(BackgroundColorProperty, "Superficie");
        tarjeta.SetDynamicResource(Border.StrokeProperty, "Borde");
        tarjeta.Shadow = new Shadow { Brush = Brush.Black, Opacity = 0.18f, Radius = 24, Offset = new Point(0, 8) };

        Children.Add(tarjeta);
        SemanticProperties.SetDescription(tarjeta, $"{titulo}. {mensaje}");
    }

    public Task<bool> Resultado => _resultado.Task;

    private static Button CrearBoton(string texto, bool esPrincipal, bool esPeligro)
    {
        var boton = new Button
        {
            Text = texto,
            HeightRequest = 36,
            MinimumWidthRequest = 101,
            Padding = new Thickness(16, 0),
            CornerRadius = 6,
            FontFamily = "InterSemiBold",
            FontSize = 14,
            BorderWidth = esPrincipal ? 0 : 1
        };

        if (esPrincipal)
        {
            boton.SetDynamicResource(BackgroundColorProperty, "BotonPrimario");
            boton.SetDynamicResource(Button.TextColorProperty, "BotonPrimarioTexto");
        }
        else if (esPeligro)
        {
            boton.SetDynamicResource(BackgroundColorProperty, "Superficie");
            boton.SetDynamicResource(Button.TextColorProperty, "PeligroTexto");
            boton.SetDynamicResource(Button.BorderColorProperty, "Peligro");
        }
        else
        {
            boton.SetDynamicResource(BackgroundColorProperty, "Superficie");
            boton.SetDynamicResource(Button.TextColorProperty, "Texto");
            boton.SetDynamicResource(Button.BorderColorProperty, "BordeControl");
        }

        return boton;
    }

    private static T? Recurso<T>(string clave) where T : class =>
        Application.Current?.Resources.TryGetValue(clave, out var valor) == true ? valor as T : null;
}
