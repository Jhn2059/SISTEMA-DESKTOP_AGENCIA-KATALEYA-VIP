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
    /// Confirmación de una acción que no destruye nada (IU-P02 cerrar sesión, IU-P05 confirmar
    /// asiento, IU-P10 confirmar rol): ícono azul en el círculo, el botón secundario enfocado y
    /// el principal en azul. Devuelve true con el botón principal.
    /// </summary>
    public static Task<bool> ConfirmarAccionAsync(
        string titulo,
        string mensaje,
        string textoSi,
        string textoNo,
        string icono) =>
        MostrarAsync(TipoDeDialogo.Accion, titulo, mensaje, textoSi, textoNo, icono: icono);

    /// <summary>Confirmación del cierre de sesión con el usuario de la sesión abierta.</summary>
    public static Task<bool> ConfirmarCierreDeSesionAsync() =>
        ConfirmarCierreDeSesionAsync(
            (IPlatformApplication.Current?.Services.GetService(typeof(Kataleya.Cliente.ClienteApi)) as Kataleya.Cliente.ClienteApi)
                ?.CuentaActual?.NombreUsuario);

    /// <summary>«¿Cerrar la sesión de admin01?» (Mensajes comunes a todas las pantallas).</summary>
    public static Task<bool> ConfirmarCierreDeSesionAsync(string? nombreUsuario) =>
        ConfirmarAccionAsync(
            string.IsNullOrWhiteSpace(nombreUsuario) ? "¿Cerrar la sesión?" : $"¿Cerrar la sesión de {nombreUsuario}?",
            "Lo que no haya guardado se perderá.",
            "Cerrar sesión",
            "Cancelar",
            "IconoSalir");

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
        string textoNo = "No, volver",
        string? casilla = null,
        Action<bool>? alMarcar = null)
    {
        var campo = new CampoDeDialogo(etiquetaDelCampo, errorSiFalta, aviso) { Casilla = casilla, AlMarcar = alMarcar };
        var aceptado = await MostrarAsync(TipoDeDialogo.Confirmacion, titulo, mensaje, textoSi, textoNo, campo);
        return aceptado ? campo.Texto : null;
    }

    /// <summary>Como <see cref="ConfirmarConMotivoAsync"/>, con un monto que se escribe en el mismo diálogo.</summary>
    public static async Task<string?> ConfirmarConMotivoYMontoAsync(
        string titulo,
        string mensaje,
        string etiquetaDelCampo,
        string textoSi,
        string errorSiFalta,
        string? aviso,
        MontoDeDialogo? monto)
    {
        var campo = new CampoDeDialogo(etiquetaDelCampo, errorSiFalta, aviso) { Monto = monto };
        var aceptado = await MostrarAsync(TipoDeDialogo.Confirmacion, titulo, mensaje, textoSi, "No, volver", campo);
        return aceptado ? campo.Texto : null;
    }

    /// <summary>
    /// Aviso mientras corre una tarea larga, con un botón para no esperar más. Devuelve true si la
    /// tarea terminó y false si se pulsó el botón.
    /// </summary>
    public static async Task<bool> EsperarAsync(string titulo, string mensaje, string botonCancelar, Task tarea)
    {
        var contenedor = ObtenerContenedor(Shell.Current?.CurrentPage ?? Application.Current?.Windows.FirstOrDefault()?.Page);
        if (contenedor is null)
        {
            await Task.WhenAny(tarea);
            return true;
        }

        var capa = new CapaDeDialogo(TipoDeDialogo.Accion, titulo, mensaje, botonCancelar, null);
        Grid.SetRowSpan(capa, Math.Max(1, contenedor.RowDefinitions.Count));
        Grid.SetColumnSpan(capa, Math.Max(1, contenedor.ColumnDefinitions.Count));
        contenedor.Children.Add(capa);
        try
        {
            await Task.WhenAny(tarea, capa.Resultado);
            return tarea.IsCompleted;
        }
        finally
        {
            contenedor.Children.Remove(capa);
        }
    }

    /// <summary>CDU-15 A11: aviso ámbar con un solo botón, 30 minutos antes de cerrar la sesión.</summary>
    public static Task<bool> AvisarFaltaDeUsoAsync() =>
        MostrarAsync(
            TipoDeDialogo.Aviso,
            "La sesión se cerrará en 30 minutos por falta de uso",
            string.Empty,
            "Seguir conectado",
            null,
            icono: "IconoReloj");

    private static async Task<bool> MostrarAsync(
        TipoDeDialogo tipo,
        string titulo,
        string mensaje,
        string botonPrincipal,
        string? botonSecundario,
        CampoDeDialogo? campo = null,
        string? icono = null)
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

        var capa = new CapaDeDialogo(tipo, titulo, mensaje, botonPrincipal, botonSecundario, campo, icono);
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

    /// <summary>
    /// IU-P10 editar cuenta: el usuario y la sede se ven pero no cambian; se corrigen el nombre
    /// de la persona y el rol. Si el rol cambia, pide «¿Cambiar el rol de …?» antes de guardar
    /// (si solo cambió el nombre, no la pide). <paramref name="guardar"/> devuelve null si se
    /// guardó, vacío si el error ya se muestra en la pantalla o el mensaje para el diálogo.
    /// Devuelve true si la cuenta se guardó.
    /// </summary>
    public static async Task<bool> EditarCuentaAsync(
        string usuario,
        string sede,
        string nombre,
        IReadOnlyList<string> roles,
        int indiceDelRol,
        bool rolFijo,
        Func<string, int, Task<string?>> guardar)
    {
        var pagina = Shell.Current?.CurrentPage ?? Application.Current?.Windows.FirstOrDefault()?.Page;
        if (ObtenerContenedor(pagina) is not Grid contenedor)
        {
            return false;
        }

        var resultado = new TaskCompletionSource<bool>();
        var capa = new Grid { ZIndex = 130 }; // encima de los formularios (100) y las hojas del celular (120)
        capa.Children.Add(new BoxView
        {
            Color = Colors.Black,
            Opacity = Application.Current?.RequestedTheme == AppTheme.Dark ? 0.6 : 0.38
        });

        Label Etiqueta(string texto, bool obligatorio = false)
        {
            var etiqueta = new Label { FontFamily = "InterMedium", FontSize = 13, Margin = new Thickness(0, 0, 0, 6) };
            var spans = new FormattedString { Spans = { new Span { Text = texto } } };
            if (obligatorio)
            {
                var asterisco = new Span { Text = " *" };
                asterisco.SetDynamicResource(Span.TextColorProperty, "Peligro");
                spans.Spans.Add(asterisco);
            }

            etiqueta.FormattedText = spans;
            etiqueta.SetDynamicResource(Label.TextColorProperty, "TextoSuave");
            return etiqueta;
        }

        Border CajaDeSoloLectura(string valor)
        {
            var caja = new Border
            {
                HeightRequest = 36,
                Padding = new Thickness(12, 0),
                StrokeThickness = 0,
                StrokeShape = new RoundRectangle { CornerRadius = 6 },
                Content = new Label { Text = valor, FontSize = 14, VerticalOptions = LayoutOptions.Center }
            };
            caja.SetDynamicResource(VisualElement.BackgroundColorProperty, "SuperficieActiva");
            ((Label)caja.Content).SetDynamicResource(Label.TextColorProperty, "Texto");
            return caja;
        }

        var icono = new Border
        {
            WidthRequest = 44,
            HeightRequest = 44,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 22 },
            Content = new Microsoft.Maui.Controls.Shapes.Path
            {
                Data = Recurso<Geometry>("IconoEditar"),
                WidthRequest = 22,
                HeightRequest = 22,
                StrokeThickness = 2,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center
            }
        };
        icono.SetDynamicResource(VisualElement.BackgroundColorProperty, "Seleccion");
        ((Microsoft.Maui.Controls.Shapes.Path)icono.Content).SetDynamicResource(Shape.StrokeProperty, "SeleccionBorde");

        var titulo = new Label { Text = "Editar cuenta", FontFamily = "InterSemiBold", FontSize = 16, VerticalOptions = LayoutOptions.Center };
        titulo.SetDynamicResource(Label.TextColorProperty, "Texto");
        var encabezado = new Grid { ColumnDefinitions = { new ColumnDefinition(44), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 14 };
        encabezado.Add(icono, 0);
        encabezado.Add(titulo, 1);

        var fijos = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 12,
            Margin = new Thickness(0, 20, 0, 0)
        };
        var columnaUsuario = new VerticalStackLayout { Etiqueta("Nombre de usuario"), CajaDeSoloLectura(usuario) };
        var columnaSede = new VerticalStackLayout { Etiqueta("Sede"), CajaDeSoloLectura(sede) };
        fijos.Add(columnaUsuario, 0);
        fijos.Add(columnaSede, 1);

        var nota = new Label
        {
            Text = "El usuario no se cambia: identifica quién hizo cada venta en la bitácora y en el cuadre.",
            FontSize = 12,
            Margin = new Thickness(0, 8, 0, 0)
        };
        nota.SetDynamicResource(Label.TextColorProperty, "TextoSuave");

        var entrada = new Entry { Text = nombre, MaxLength = 100, HeightRequest = 36 };
        entrada.SetDynamicResource(Entry.TextColorProperty, "Texto");
        var marcoNombre = new Border
        {
            HeightRequest = 36,
            Padding = new Thickness(10, 0),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 6 },
            Content = entrada
        };
        marcoNombre.SetDynamicResource(VisualElement.BackgroundColorProperty, "Superficie");
        marcoNombre.SetDynamicResource(Border.StrokeProperty, "BordeControl");

        View campoRol;
        Picker? listaDeRoles = null;
        if (rolFijo)
        {
            // La cuenta de la administradora conserva su rol: caja gris de solo lectura.
            campoRol = CajaDeSoloLectura(indiceDelRol >= 0 && indiceDelRol < roles.Count ? roles[indiceDelRol] : string.Empty);
        }
        else
        {
            listaDeRoles = new Picker { ItemsSource = roles.ToList(), SelectedIndex = indiceDelRol, HeightRequest = 34 };
            var marcoRol = new Border
            {
                HeightRequest = 36,
                Padding = new Thickness(4, 0),
                StrokeThickness = 1,
                StrokeShape = new RoundRectangle { CornerRadius = 6 },
                Content = listaDeRoles
            };
            marcoRol.SetDynamicResource(VisualElement.BackgroundColorProperty, "SuperficieElevada");
            marcoRol.SetDynamicResource(Border.StrokeProperty, "BordeControl");
            campoRol = marcoRol;
        }

        var filaRol = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 12 };
        filaRol.Add(campoRol, 0);

        var error = new Label { FontSize = 12, IsVisible = false, Margin = new Thickness(0, 8, 0, 0), LineBreakMode = LineBreakMode.WordWrap };
        error.SetDynamicResource(Label.TextColorProperty, "PeligroTexto");

        var cancelar = CapaDeDialogo.CrearBotonDeDialogo("Cancelar", principal: false);
        cancelar.HeightRequest = 40;
        cancelar.CornerRadius = 8;
        var guardarCambios = CapaDeDialogo.CrearBotonDeDialogo("Guardar cambios", principal: true);
        guardarCambios.HeightRequest = 40;
        guardarCambios.CornerRadius = 8;
        var botones = new HorizontalStackLayout { Spacing = 12, HorizontalOptions = LayoutOptions.End, Margin = new Thickness(0, 24, 0, 0), Children = { cancelar, guardarCambios } };

        cancelar.Clicked += (_, _) => resultado.TrySetResult(false);
        guardarCambios.Clicked += async (_, _) =>
        {
            var texto = entrada.Text?.Trim() ?? string.Empty;
            if (texto.Length == 0)
            {
                error.Text = "Escriba el nombre.";
                error.IsVisible = true;
                marcoNombre.SetDynamicResource(Border.StrokeProperty, "Peligro");
                entrada.Focus();
                return;
            }

            var indice = listaDeRoles?.SelectedIndex ?? indiceDelRol;
            if (indice < 0)
            {
                error.Text = "Elija un rol.";
                error.IsVisible = true;
                return;
            }

            if (indice != indiceDelRol &&
                !await ConfirmarAccionAsync(
                    $"¿Cambiar el rol de {usuario} de {roles[indiceDelRol]} a {roles[indice]}?",
                    string.Empty,
                    "Sí, cambiar el rol",
                    "No, volver",
                    "IconoCambiar"))
            {
                return;
            }

            guardarCambios.IsEnabled = false;
            try
            {
                var mensaje = await guardar(texto, indice);
                if (mensaje is null)
                {
                    resultado.TrySetResult(true);
                }
                else if (mensaje.Length == 0)
                {
                    resultado.TrySetResult(false);
                }
                else
                {
                    error.Text = mensaje;
                    error.IsVisible = true;
                }
            }
            finally
            {
                guardarCambios.IsEnabled = true;
            }
        };

        var contenido = new VerticalStackLayout
        {
            encabezado,
            fijos,
            nota,
            Etiqueta("Nombre de la persona", obligatorio: true).Margin(new Thickness(0, 16, 0, 6)),
            marcoNombre,
            Etiqueta("Rol", obligatorio: true).Margin(new Thickness(0, 14, 0, 6)),
            filaRol,
            error,
            botones
        };

        var tarjeta = new Border
        {
            WidthRequest = 560,
            Padding = new Thickness(24),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 12 },
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            Content = contenido,
            Shadow = new Shadow { Brush = Brush.Black, Opacity = 0.18f, Radius = 24, Offset = new Point(0, 8) }
        };
        tarjeta.SetDynamicResource(VisualElement.BackgroundColorProperty, "Superficie");
        tarjeta.SetDynamicResource(Border.StrokeProperty, "Borde");
        capa.Children.Add(tarjeta);

        AjustarAlContenedor(contenedor, capa);
        contenedor.Children.Add(capa);

        try
        {
            return await resultado.Task;
        }
        finally
        {
            contenedor.Children.Remove(capa);
        }
    }

    internal static void AjustarAlContenedor(Grid contenedor, View capa)
    {
        if (contenedor.RowDefinitions.Count > 1)
        {
            Grid.SetRowSpan(capa, contenedor.RowDefinitions.Count);
        }

        if (contenedor.ColumnDefinitions.Count > 1)
        {
            Grid.SetColumnSpan(capa, contenedor.ColumnDefinitions.Count);
        }
    }

    /// <summary>
    /// «Acerca del sistema» (menú de la cuenta): el mismo diálogo de las alertas, con el ícono de
    /// información. La versión sale del programa (KataleyaVersion), así que cambia en cada entrega.
    /// </summary>
    public static Task MostrarAcercaDelSistemaAsync() =>
        MostrarAsync(
            TipoDeDialogo.Accion,
            "Acerca del sistema",
            $"Sistema de la Agencia Kataleya VIP{Environment.NewLine}" +
            $"Versión {VersionDelSistema}{Environment.NewLine}{Environment.NewLine}" +
            "Empresa Turismo VIP Kataleya S.V. E.I.R.L.",
            "Aceptar",
            null,
            icono: "IconoInfo");

    /// <summary>Versión del programa en formato 1.0.7.</summary>
    public static string VersionDelSistema
    {
        get
        {
            var version = System.Reflection.Assembly.GetEntryAssembly()?.GetName().Version;
            return version is null
                ? AppInfo.Current.VersionString
                : $"{version.Major}.{version.Minor}.{Math.Max(0, version.Build)}";
        }
    }

    private static T? Recurso<T>(string clave) where T : class =>
        Application.Current?.Resources.TryGetValue(clave, out var valor) == true ? valor as T : null;

    private static Label Margin(this Label etiqueta, Thickness margen)
    {
        etiqueta.Margin = margen;
        return etiqueta;
    }

    internal static Grid? ObtenerContenedor(Page? pagina)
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
    Confirmacion,
    Accion,
    Aviso
}

/// <summary>Campo opcional del diálogo (motivo) y su recuadro ámbar de aviso.</summary>
/// <summary>Un monto entre cero y <paramref name="maximo"/>, con una nota que cambia al escribirlo.</summary>
public sealed class MontoDeDialogo(string etiqueta, decimal maximo, string error, Func<decimal, string> nota)
{
    public string Etiqueta { get; } = etiqueta;

    public string Error { get; } = error;

    /// <summary>El monto escrito; nulo si no es válido.</summary>
    public decimal? Valor { get; private set; }

    public string Nota => Valor is decimal valor ? nota(valor) : string.Empty;

    public void Escribir(string? texto) =>
        Valor = decimal.TryParse(
                    texto?.Trim().Replace(',', '.'),
                    System.Globalization.NumberStyles.AllowDecimalPoint,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out var valor) &&
                valor <= maximo &&
                decimal.Round(valor, 2) == valor
            ? valor
            : null;
}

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

    /// <summary>Texto de una casilla opcional debajo del campo.</summary>
    public string? Casilla { get; init; }

    public Action<bool>? AlMarcar { get; init; }

    /// <summary>Monto obligatorio debajo del campo.</summary>
    public MontoDeDialogo? Monto { get; init; }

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
        CampoDeDialogo? campo = null,
        string? clavedeIcono = null)
    {
        ZIndex = 130;
        // Celular (360 de ancho): la tarjeta deja 16 a cada lado.
        var anchoDeLaPagina = Shell.Current?.CurrentPage?.Width ?? 0;
        var enCelular = anchoDeLaPagina is > 0 and < 480;
        var esAccion = tipo == TipoDeDialogo.Accion;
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
                Data = Recurso<Geometry>(clavedeIcono ?? tipo switch
                {
                    TipoDeDialogo.Accion => "IconoInfo",
                    TipoDeDialogo.Error => "IconoAlerta",
                    _ => "IconoAlertaTriangulo"
                }),
                WidthRequest = 22,
                HeightRequest = 22,
                StrokeThickness = 2,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center
            }
        };
        icono.SetDynamicResource(BackgroundColorProperty, esAccion ? "Seleccion" : tipo == TipoDeDialogo.Error ? "AcentoFondo" : "AdvertenciaFondo");
        ((Microsoft.Maui.Controls.Shapes.Path)icono.Content).SetDynamicResource(
            Shape.StrokeProperty,
            esAccion ? "SeleccionBorde" : tipo == TipoDeDialogo.Error ? "Peligro" : "Advertencia");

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
            Margin = new Thickness(0, 16, 0, 0),
            IsVisible = !string.IsNullOrWhiteSpace(mensaje)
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
            if (tipo != TipoDeDialogo.Error)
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
            esPrincipal: tipo != TipoDeDialogo.Confirmacion,
            esPeligro: tipo == TipoDeDialogo.Confirmacion);
        if (esAccion)
        {
            // Diseño: el botón principal de la confirmación mide 40 px y tiene esquinas de 8.
            principal.HeightRequest = 40;
            principal.CornerRadius = 8;
        }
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

            if (campo.Casilla is not null)
            {
                var casilla = new CheckBox { VerticalOptions = LayoutOptions.Center };
                casilla.SetDynamicResource(CheckBox.ColorProperty, "BotonPrimario");
                casilla.CheckedChanged += (_, e) => campo.AlMarcar?.Invoke(e.Value);
                SemanticProperties.SetDescription(casilla, campo.Casilla);
                var texto = new Label { Text = campo.Casilla, FontSize = 14, VerticalOptions = LayoutOptions.Center };
                texto.SetDynamicResource(Label.TextColorProperty, "Texto");
                var tocar = new TapGestureRecognizer();
                tocar.Tapped += (_, _) => casilla.IsChecked = !casilla.IsChecked;
                texto.GestureRecognizers.Add(tocar);
                var fila = new Grid { ColumnDefinitions = { new(32), new(GridLength.Star) }, Margin = new Thickness(0, 10, 0, 0) };
                fila.Add(casilla, 0);
                fila.Add(texto, 1);
                contenido.Add(fila);
            }

            Action? marcarMonto = null;
            if (campo.Monto is { } monto)
            {
                marcarMonto = AgregarMonto(contenido, monto);
            }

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

                if (campo.Monto is { Valor: null })
                {
                    marcarMonto?.Invoke();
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
        contenido.Add(enCelular ? ATodoElAncho(botones) : botones);

        var tarjeta = new Border
        {
            WidthRequest = enCelular ? anchoDeLaPagina - 32 : 460,
            Padding = new Thickness(enCelular ? 20 : 24),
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

    // El campo del monto, su nota y su error; devuelve cómo señalarlo si falta o no es válido.
    private static Action AgregarMonto(VerticalStackLayout contenido, MontoDeDialogo monto)
    {
        var etiqueta = new Label { FontFamily = "InterMedium", FontSize = 13, Margin = new Thickness(0, 14, 0, 6) };
        var obligatorio = new Span { Text = "*" };
        obligatorio.SetDynamicResource(Span.TextColorProperty, "Peligro");
        etiqueta.FormattedText = new FormattedString { Spans = { new Span { Text = monto.Etiqueta + " " }, obligatorio } };
        etiqueta.SetDynamicResource(Label.TextColorProperty, "TextoSuave");

        var entrada = new Entry { MaxLength = 10, HeightRequest = 36, Keyboard = Keyboard.Numeric, Placeholder = "0.00" };
        entrada.SetDynamicResource(Entry.TextColorProperty, "Texto");
        SemanticProperties.SetDescription(entrada, monto.Etiqueta);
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

        var nota = new Label { FontSize = 13, IsVisible = false, Margin = new Thickness(0, 6, 0, 0) };
        nota.SetDynamicResource(Label.TextColorProperty, "TextoSuave");
        var error = new Label { FontSize = 12, IsVisible = false, Margin = new Thickness(0, 6, 0, 0), Text = monto.Error };
        error.SetDynamicResource(Label.TextColorProperty, "PeligroTexto");

        entrada.TextChanged += (_, e) =>
        {
            monto.Escribir(e.NewTextValue);
            nota.Text = monto.Nota;
            nota.IsVisible = nota.Text.Length > 0;
            error.IsVisible = false;
            marco.SetDynamicResource(Border.StrokeProperty, "BordeControl");
        };

        contenido.Add(etiqueta);
        contenido.Add(marco);
        contenido.Add(nota);
        contenido.Add(error);
        return () =>
        {
            error.IsVisible = true;
            marco.SetDynamicResource(Border.StrokeProperty, "Peligro");
            entrada.Focus();
        };
    }

    // En el celular los botones miden 48 y se reparten el ancho; con un texto largo, van uno sobre otro.
    private static Grid ATodoElAncho(HorizontalStackLayout botones)
    {
        var fila = new Grid { ColumnSpacing = 12, RowSpacing = 8, Margin = botones.Margin };
        var lista = botones.Children.OfType<Button>().ToList();
        var apilados = lista.Any(boton => boton.Text.Length > 15);
        botones.Clear();
        foreach (var boton in lista)
        {
            boton.HeightRequest = 48;
            boton.CornerRadius = 10;
            boton.Padding = new Thickness(8, 0);
            if (apilados)
            {
                // La acción arriba y «No, volver» debajo. Add no acepta una fila que aún no existe.
                fila.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                Grid.SetRow(boton, lista.Count - fila.RowDefinitions.Count);
                fila.Children.Add(boton);
                continue;
            }

            fila.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            fila.Add(boton, fila.ColumnDefinitions.Count - 1);
        }

        return fila;
    }

    internal static Button CrearBotonDeDialogo(string texto, bool principal) =>
        CrearBoton(texto, esPrincipal: principal, esPeligro: false);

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
