using Kataleya.Escritorio.Servicios;
using Microsoft.Maui.Graphics;

namespace Kataleya.Escritorio.Components.Layout;

public sealed partial class OpcionSeleccionadaEventArgs : EventArgs
{
    public OpcionSeleccionadaEventArgs(string opcion) => Opcion = opcion;

    public string Opcion { get; }
}

public partial class BarraLateral : ContentView
{
    public static readonly BindableProperty OpcionActivaProperty = BindableProperty.Create(
        nameof(OpcionActiva),
        typeof(string),
        typeof(BarraLateral),
        "panel",
        propertyChanged: (bindable, _, _) => ((BarraLateral)bindable).ActualizarOpcionActiva());

    /// <summary>IU-P02 menú contraído: 72 px de ancho y solo los íconos (el nombre sale al pasar el puntero).</summary>
    public static readonly BindableProperty ContraidaProperty = BindableProperty.Create(
        nameof(Contraida),
        typeof(bool),
        typeof(BarraLateral),
        false,
        propertyChanged: (bindable, _, _) => ((BarraLateral)bindable).AplicarContraccion());

    public static readonly BindableProperty EsAdministradorProperty = BindableProperty.Create(
        nameof(EsAdministrador),
        typeof(bool),
        typeof(BarraLateral),
        true);

    private readonly List<(Border Opcion, BoxView Acento)> _opciones;

    public BarraLateral()
    {
        InitializeComponent();

        _opciones =
        [
            (OpcionPanel, AcentoPanel),
            (OpcionRegistrar, AcentoRegistrar),
            (OpcionPasajes, AcentoPasajes),
            (OpcionCuadre, AcentoCuadre),
            (OpcionDiferido, AcentoDiferido),
            (OpcionBitacora, AcentoBitacora),
            (OpcionConfiguracion, AcentoConfiguracion)
        ];

        ActualizarOpcionActiva();

        // El fondo de la opción activa se calcula en código: hay que recalcularlo al cambiar de tema.
        Loaded += (_, _) =>
        {
            if (TemaServicio.Actual is { } tema)
            {
                tema.TemaCambiado -= AlCambiarTema;
                tema.TemaCambiado += AlCambiarTema;
            }
        };
        Unloaded += (_, _) =>
        {
            if (TemaServicio.Actual is { } tema)
            {
                tema.TemaCambiado -= AlCambiarTema;
            }
        };
    }

    private void AlCambiarTema(object? remitente, EventArgs argumentos) =>
        ActualizarOpcionActiva();

    public event EventHandler<OpcionSeleccionadaEventArgs>? OpcionSeleccionada;

    // «Cerrar sesión» ya no está en el menú lateral: está en el menú de la cuenta (barra superior).
    // El evento se conserva porque las pantallas lo enlazan en su XAML.
#pragma warning disable CS0067
    public event EventHandler? CierreDeSesionSolicitado;
#pragma warning restore CS0067

    public string OpcionActiva
    {
        get => (string)GetValue(OpcionActivaProperty);
        set => SetValue(OpcionActivaProperty, value);
    }

    public bool Contraida
    {
        get => (bool)GetValue(ContraidaProperty);
        set => SetValue(ContraidaProperty, value);
    }

    /// <summary>
    /// Menú contraído o desplegado: es el mismo en todas las pantallas, así que al cambiar de
    /// pantalla se conserva lo que eligió el usuario.
    /// </summary>
    public static bool MenuContraido { get; private set; }

    /// <summary>Contrae o despliega el menú de <paramref name="raiz"/> (botón ☰ de la barra superior).</summary>
    public void Alternar(Grid raiz)
    {
        MenuContraido = !MenuContraido;
        AjustarA(raiz);
    }

    /// <summary>
    /// Deja la columna del menú en 232 px (desplegado) o 72 px (IU-P02 contraído). Se reemplaza la
    /// columna entera: cambiar solo su ancho no siempre vuelve a acomodar la pantalla en Windows.
    /// </summary>
    public void AjustarA(Grid raiz)
    {
        var ancho = MenuContraido ? 72 : 232;
        Contraida = MenuContraido;

        if (raiz.ColumnDefinitions.Count > 0 &&
            raiz.ColumnDefinitions[0].Width.IsAbsolute &&
            Math.Abs(raiz.ColumnDefinitions[0].Width.Value - ancho) < 0.5)
        {
            return;
        }

        var columnas = new ColumnDefinitionCollection { new ColumnDefinition(new GridLength(ancho)) };
        foreach (var columna in raiz.ColumnDefinitions.Skip(1))
        {
            columnas.Add(new ColumnDefinition(columna.Width));
        }

        raiz.ColumnDefinitions = columnas;
        WidthRequest = ancho;
        (raiz as IView).InvalidateMeasure();
    }

    private void AplicarContraccion()
    {
        var contraida = Contraida;
        LogoCompleto.IsVisible = !contraida;
        EstrellaDelIcono.IsVisible = contraida;

        foreach (var opcion in _opciones.Select(par => par.Opcion))
        {
            if (opcion.Content is not Grid contenido)
            {
                continue;
            }

            // Opción de 48 × 40 con el ícono de 18 px al centro; el texto se oculta.
            contenido.Padding = contraida ? new Thickness(15, 0) : new Thickness(12, 0);
            contenido.ColumnSpacing = contraida ? 0 : 14;
            foreach (var etiqueta in contenido.Children.OfType<Label>())
            {
                etiqueta.IsVisible = !contraida;
                ToolTipProperties.SetText(opcion, contraida ? etiqueta.Text : null);
                SemanticProperties.SetDescription(opcion, etiqueta.Text);
            }
        }
    }

    public bool EsAdministrador
    {
        get => (bool)GetValue(EsAdministradorProperty);
        set => SetValue(EsAdministradorProperty, value);
    }

    private void ActualizarOpcionActiva()
    {
        foreach (var (opcion, acento) in _opciones)
        {
            var activa = opcion.ClassId == OpcionActiva;
            opcion.BackgroundColor = activa ? FondoActivo() : Colors.Transparent;
            acento.IsVisible = activa;
        }
    }

    private void AlTocarOpcion(object? remitente, TappedEventArgs argumentos)
    {
        var opcion = argumentos.Parameter?.ToString();

        if (string.IsNullOrWhiteSpace(opcion))
        {
            return;
        }

        OpcionSeleccionada?.Invoke(this, new OpcionSeleccionadaEventArgs(opcion));
    }

    private void AlEntrarOpcion(object? remitente, PointerEventArgs argumentos)
    {
        if (remitente is Border borde && borde.ClassId != OpcionActiva)
        {
            borde.BackgroundColor = FondoHover();
        }
    }

    private void AlSalirOpcion(object? remitente, PointerEventArgs argumentos)
    {
        if (remitente is Border borde)
        {
            borde.BackgroundColor = borde.ClassId == OpcionActiva
                ? FondoActivo()
                : Colors.Transparent;
        }
    }

    private static Color FondoActivo() => ColorDe("MenuActivo", "#172554");

    private static Color FondoHover() => ColorDe("SuperficieHover", "#1C2028");

    private static Color ColorDe(string clave, string respaldo) =>
        TemaServicio.Actual?.ColorDe(clave) ?? Color.FromArgb(respaldo);
}
