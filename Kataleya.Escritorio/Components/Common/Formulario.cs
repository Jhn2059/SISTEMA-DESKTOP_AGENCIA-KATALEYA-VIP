using Kataleya.Escritorio.Features.Comun;
using Microsoft.Maui.Controls.Shapes;

namespace Kataleya.Escritorio.Components.Common;

/// <summary>
/// Diálogo con campos, con el aspecto de «Editar cuenta»: velo, tarjeta de 560 px y botones a la
/// derecha. Si guardar devuelve un mensaje, lo muestra y no se cierra, para no perder lo escrito.
/// </summary>
public static class Formulario
{
    /// <summary>
    /// Controles con los que el celular reemplaza las listas y las fechas (MOV-1). En la laptop, nulo.
    /// </summary>
    internal static Func<Campo, Action, View?>? ControlDelCelular { get; set; }

    public static async Task<bool> MostrarAsync(
        string titulo,
        string textoGuardar,
        IReadOnlyList<Campo> campos,
        Func<Task<string?>> guardar,
        string? nota = null)
    {
        var pagina = Shell.Current?.CurrentPage;
        if (Dialogo.ObtenerContenedor(pagina) is not Grid contenedor)
        {
            return false;
        }

        var resultado = new TaskCompletionSource<bool>();
        var ancho = AnchoPara(contenedor);
        var visibles = new List<(Campo Campo, View Vista)>();
        var error = new Label { FontSize = 13, IsVisible = false, Margin = new Thickness(0, 12, 0, 0) };
        error.SetDynamicResource(Label.TextColorProperty, "PeligroTexto");

        void ActualizarVisibles()
        {
            foreach (var (campo, vista) in visibles)
            {
                vista.IsVisible = campo.SeVe;
            }
        }

        var rejilla = new FlexLayout
        {
            Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap,
            JustifyContent = Microsoft.Maui.Layouts.FlexJustify.SpaceBetween,
            Margin = new Thickness(0, 8, 0, 0)
        };
        foreach (var campo in campos)
        {
            var vista = CrearCampo(campo, ActualizarVisibles);
            vista.WidthRequest = campo.Ancho || ancho < 480 ? ancho - 50 : (ancho - 62) / 2;
            visibles.Add((campo, vista));
            rejilla.Add(vista);
        }

        ActualizarVisibles();

        var tituloDelDialogo = new Label { Text = titulo, FontFamily = "InterSemiBold", FontSize = 16 };
        tituloDelDialogo.SetDynamicResource(Label.TextColorProperty, "Texto");
        var cancelar = CapaDeDialogo.CrearBotonDeDialogo("Cancelar", principal: false);
        var aceptar = CapaDeDialogo.CrearBotonDeDialogo(textoGuardar, principal: true);
        cancelar.Clicked += (_, _) => resultado.TrySetResult(false);
        aceptar.Clicked += async (_, _) =>
        {
            var falta = campos.FirstOrDefault(campo => campo.Obligatorio && campo.SeVe && campo.Tipo switch
            {
                TipoDeCampo.Texto => string.IsNullOrWhiteSpace(campo.Texto),
                TipoDeCampo.Lista => campo.Indice < 0,
                _ => false
            });
            if (falta is not null)
            {
                error.Text = $"Complete «{falta.Etiqueta}».";
                error.IsVisible = true;
                return;
            }

            aceptar.IsEnabled = cancelar.IsEnabled = false;
            try
            {
                var mensaje = await guardar();
                if (mensaje is null)
                {
                    resultado.TrySetResult(true);
                    return;
                }

                error.Text = mensaje;
                error.IsVisible = true;
            }
            finally
            {
                aceptar.IsEnabled = cancelar.IsEnabled = true;
            }
        };

        var cuerpo = new VerticalStackLayout();
        if (!string.IsNullOrWhiteSpace(nota))
        {
            cuerpo.Add(new Aviso { Texto = nota, Margin = new Thickness(0, 14, 0, 0) });
        }

        cuerpo.Add(rejilla);

        // Solo se desplazan los campos: el título, el error y los botones quedan siempre a la vista.
        var desplazamiento = new ScrollView { Content = cuerpo };
        void AjustarAlto(object? remitente, EventArgs argumentos) =>
            desplazamiento.MaximumHeightRequest = contenedor.Height > 0 ? Math.Max(120, contenedor.Height - 220) : 560;

        AjustarAlto(null, EventArgs.Empty);
        contenedor.SizeChanged += AjustarAlto;
        var contenido = new VerticalStackLayout { tituloDelDialogo, desplazamiento };
        contenido.Add(error);
        // En el celular ocupan todo el ancho: así un texto largo no se corta.
        var estrecho = ancho < 480;
        var botones = new Grid
        {
            ColumnDefinitions = { new(GridLength.Auto), new(estrecho ? GridLength.Star : GridLength.Auto) },
            ColumnSpacing = 12,
            HorizontalOptions = estrecho ? LayoutOptions.Fill : LayoutOptions.End,
            Margin = new Thickness(0, 20, 0, 0)
        };
        if (estrecho)
        {
            aceptar.Padding = new Thickness(8, 0);
        }

        botones.Add(cancelar, 0);
        botones.Add(aceptar, 1);
        contenido.Add(botones);

        var capa = CrearCapa(contenedor, contenido, ancho);
        try
        {
            return await resultado.Task;
        }
        finally
        {
            contenedor.SizeChanged -= AjustarAlto;
            contenedor.Children.Remove(capa);
        }
    }

    public static async Task MostrarFotosAsync(string titulo, IReadOnlyList<FotoParaVer> fotos, string? nota)
    {
        if (Dialogo.ObtenerContenedor(Shell.Current?.CurrentPage) is not Grid contenedor)
        {
            return;
        }

        var ancho = AnchoPara(contenedor);
        var cerrado = new TaskCompletionSource();
        var fila = new HorizontalStackLayout { Spacing = 16, Margin = new Thickness(0, 16, 0, 0) };
        foreach (var foto in fotos)
        {
            var tituloDeLaFoto = new Label { Text = foto.Titulo, FontFamily = "InterMedium", FontSize = 13 };
            View vista = foto.Enlace is string enlace
                ? new Image { Source = CrearOrigen(enlace), Aspect = Aspect.AspectFit }
                : new Label
                {
                    Text = "Sin foto. Las fotos se borran a los 7 días.",
                    FontSize = 13,
                    Padding = new Thickness(16),
                    HorizontalTextAlignment = TextAlignment.Center,
                    VerticalTextAlignment = TextAlignment.Center
                };
            SemanticProperties.SetDescription(vista, foto.Titulo);
            var marco = new Border
            {
                WidthRequest = (ancho - 50 - 16 * (fotos.Count - 1)) / fotos.Count,
                HeightRequest = 300,
                StrokeThickness = 1,
                StrokeShape = new RoundRectangle { CornerRadius = 8 },
                Content = vista
            };
            marco.SetDynamicResource(VisualElement.BackgroundColorProperty, "SuperficieActiva");
            marco.SetDynamicResource(Border.StrokeProperty, "Borde");
            fila.Add(new VerticalStackLayout { Spacing = 6, Children = { tituloDeLaFoto, marco } });
        }

        var contenido = new VerticalStackLayout
        {
            new Label { Text = titulo, FontFamily = "InterSemiBold", FontSize = 16 },
            fila
        };
        if (!string.IsNullOrWhiteSpace(nota))
        {
            contenido.Add(new Label { Text = nota, FontSize = 13, Margin = new Thickness(0, 12, 0, 0) });
        }

        var cerrar = CapaDeDialogo.CrearBotonDeDialogo("Cerrar", principal: true);
        cerrar.HorizontalOptions = LayoutOptions.End;
        cerrar.Margin = new Thickness(0, 20, 0, 0);
        cerrar.Clicked += (_, _) => cerrado.TrySetResult();
        contenido.Add(cerrar);

        var capa = CrearCapa(contenedor, contenido, ancho);
        try
        {
            await cerrado.Task;
        }
        finally
        {
            contenedor.Children.Remove(capa);
        }
    }

    // El celular del conductor muestra la foto de su turno desde un archivo suyo.
    private static ImageSource CrearOrigen(string enlace) =>
        Uri.TryCreate(enlace, UriKind.Absolute, out var direccion) && direccion.Scheme.StartsWith("http", StringComparison.Ordinal)
            ? new UriImageSource { Uri = direccion, CachingEnabled = false }
            : ImageSource.FromFile(enlace);

    // En el celular la pantalla es más angosta que los 560 px del diseño de la laptop.
    private static double AnchoPara(Grid contenedor) =>
        contenedor.Width > 0 ? Math.Min(560, contenedor.Width - 32) : 560;

    private static Grid CrearCapa(Grid contenedor, View contenido, double ancho)
    {
        var tarjeta = new Border
        {
            WidthRequest = ancho,
            Padding = new Thickness(24),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 12 },
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            Content = new ScrollView { Content = contenido }
        };
        tarjeta.SetDynamicResource(VisualElement.BackgroundColorProperty, "Superficie");
        tarjeta.SetDynamicResource(Border.StrokeProperty, "Borde");

        var capa = new Grid { ZIndex = 100 };
        capa.Add(new BoxView
        {
            Color = Colors.Black,
            Opacity = Application.Current?.RequestedTheme == AppTheme.Dark ? 0.6 : 0.38
        });
        capa.Add(tarjeta);
        Dialogo.AjustarAlContenedor(contenedor, capa);
        contenedor.Children.Add(capa);
        return capa;
    }

    private static View CrearCampo(Campo campo, Action alCambiar)
    {
        var etiqueta = new Label { FontFamily = "InterMedium", FontSize = 13, Margin = new Thickness(0, 12, 0, 6) };
        etiqueta.SetDynamicResource(Label.TextColorProperty, "TextoSuave");
        var asterisco = new Span { Text = campo.Obligatorio ? " *" : string.Empty };
        asterisco.SetDynamicResource(Span.TextColorProperty, "Peligro");
        etiqueta.FormattedText = new FormattedString { Spans = { new Span { Text = campo.Etiqueta }, asterisco } };

        View control;
        switch (campo.Tipo)
        {
            case not TipoDeCampo.Texto when ControlDelCelular?.Invoke(campo, alCambiar) is { } propio:
                control = propio;
                break;
            case TipoDeCampo.Lista:
                var lista = new Picker { ItemsSource = campo.Opciones.ToList(), SelectedIndex = campo.Indice, HeightRequest = 34 };
                lista.SelectedIndexChanged += (_, _) =>
                {
                    campo.Indice = lista.SelectedIndex;
                    alCambiar();
                };
                control = lista;
                break;
            case TipoDeCampo.Fecha:
                var fecha = new DatePicker { Date = campo.Fecha, Format = "dd/MM/yyyy", HeightRequest = 34 };
                if (campo.FechaMaxima is DateTime maxima)
                {
                    fecha.MaximumDate = maxima;
                }

                fecha.DateSelected += (_, e) => campo.Fecha = e.NewDate ?? campo.Fecha;
                control = fecha;
                break;
            default:
                var entrada = new Entry
                {
                    Text = campo.Texto,
                    MaxLength = campo.LongitudMaxima,
                    Placeholder = campo.Ayuda,
                    Keyboard = campo.Numerico ? Keyboard.Numeric : Keyboard.Default
                };
                entrada.TextChanged += (_, e) => campo.Texto = e.NewTextValue ?? string.Empty;
                control = entrada;
                break;
        }

        SemanticProperties.SetDescription(control, campo.Etiqueta);
        var marco = new Border
        {
            HeightRequest = ControlDelCelular is null ? 36 : 48,
            Padding = new Thickness(campo.Tipo == TipoDeCampo.Texto || ControlDelCelular is not null ? 10 : 4, 0),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 6 },
            Content = control
        };
        marco.SetDynamicResource(VisualElement.BackgroundColorProperty, "Superficie");
        marco.SetDynamicResource(Border.StrokeProperty, "BordeControl");
        return new VerticalStackLayout { etiqueta, marco };
    }
}
