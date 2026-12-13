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

    public event EventHandler? CierreDeSesionSolicitado;

    public string OpcionActiva
    {
        get => (string)GetValue(OpcionActivaProperty);
        set => SetValue(OpcionActivaProperty, value);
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

    private void AlTocarCerrarSesion(object? remitente, TappedEventArgs argumentos) =>
        CierreDeSesionSolicitado?.Invoke(this, EventArgs.Empty);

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
