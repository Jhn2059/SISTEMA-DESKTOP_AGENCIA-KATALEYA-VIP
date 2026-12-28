using System.ComponentModel;
using System.Windows.Input;
using Kataleya.Escritorio.Components.Common;
using Kataleya.Escritorio.Features.Comun;
using Kataleya.Movil.Servicios;
using Kataleya.Escritorio.Servicios;
using Microsoft.Maui.Controls.Shapes;

namespace Kataleya.Movil.Components;

/// <summary>
/// Base de las pantallas del celular: sin la barra de navegación de Shell. En las pantallas
/// principales (las de la barra inferior), «atrás» de Android deja la aplicación en segundo
/// plano en lugar de volver al inicio de sesión sin cerrarla.
/// </summary>
public class PaginaMovil : ContentPage
{
    public PaginaMovil()
    {
        Shell.SetNavBarIsVisible(this, false);
        Shell.SetTabBarIsVisible(this, false);
        SetDynamicResource(BackgroundColorProperty, "Fondo");
    }

    public bool EsPrincipal { get; set; } = true;

    private bool _buscandoError;

    /// <summary>
    /// Los botones de guardar están siempre a la vista, así que el error puede quedar fuera de la
    /// pantalla: al aparecer uno, se desplaza hasta el primero (el aviso de arriba o el de un campo).
    /// </summary>
    protected void MostrarElPrimerError(INotifyPropertyChanged modelo, ScrollView desplazamiento) =>
        modelo.PropertyChanged += (_, cambio) =>
        {
            if (cambio.PropertyName is not { } nombre || _buscandoError ||
                !(nombre == "MensajeDeError" || nombre.StartsWith("Error", StringComparison.Ordinal)) ||
                modelo.GetType().GetProperty(nombre)?.GetValue(modelo) is not string { Length: > 0 })
            {
                return;
            }

            _buscandoError = true;
            Dispatcher.Dispatch(async () =>
            {
                _buscandoError = false;
                var arriba = modelo.GetType().GetProperty("MensajeDeError")?.GetValue(modelo) is string { Length: > 0 };
                if (arriba)
                {
                    await desplazamiento.ScrollToAsync(0, 0, true);
                }
                else if (PrimerError(desplazamiento) is { } texto)
                {
                    await desplazamiento.ScrollToAsync(texto, ScrollToPosition.Center, true);
                }
            });
        };

    private static Label? PrimerError(IVisualTreeElement elemento)
    {
        if (elemento is VisualElement { IsVisible: false })
        {
            return null;
        }

        return elemento is Label { Text.Length: > 0 } texto && ReferenceEquals(texto.Style, HojaInferior.Estilo("TextoDeError"))
            ? texto
            : elemento.GetVisualChildren().Select(PrimerError).FirstOrDefault(hallado => hallado is not null);
    }

    /// <summary>«Atrás» en el segundo paso vuelve al primero, sin salir de la pantalla.</summary>
    protected virtual bool VolverDentroDeLaPagina() => false;

    protected override bool OnBackButtonPressed()
    {
        if (HojaInferior.CerrarSiEstaAbierta() || VolverDentroDeLaPagina())
        {
            return true;
        }

        if (!EsPrincipal)
        {
            return base.OnBackButtonPressed();
        }

#if ANDROID
        Platform.CurrentActivity?.MoveTaskToBack(true);
#endif
        return true;
    }
}

/// <summary>
/// Pantalla armada con tarjetas: título, contenido que se desplaza, avisos arriba, la acción
/// principal fija abajo y la barra inferior. Se vuelve a leer al mostrarse y al arrastrar.
/// </summary>
public abstract class PaginaDeTarjetas : PaginaMovil
{
    private readonly ContentView _acciones = new() { IsVisible = false };
    private readonly RefreshView _refresco;

    protected PaginaDeTarjetas(string titulo, string activa, bool conVolver)
    {
        Barra = new BarraSuperiorMovil { Titulo = titulo, ConVolver = conVolver };
        _refresco = new RefreshView { Content = new ScrollView { Content = Cuerpo } };
        _refresco.Refreshing += async (_, _) =>
        {
            await RecargarAsync();
            _refresco.IsRefreshing = false;
        };
        var filas = new Grid { RowDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto) } };
        filas.Add(Barra, 0, 0);
        filas.Add(_refresco, 0, 1);
        filas.Add(_acciones, 0, 2);
        filas.Add(new BarraInferiorMovil { Activa = activa }, 0, 3);
        Content = filas;
    }

    protected BarraSuperiorMovil Barra { get; }

    protected VerticalStackLayout Cuerpo { get; } = new() { Padding = new Thickness(16), Spacing = 16 };

    protected abstract Task RecargarAsync();

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await RecargarAsync();
    }

    /// <summary>Uno o dos botones fijos sobre la barra inferior; sin ninguno, no se ve.</summary>
    protected void PonerAcciones(params View[] botones)
    {
        _acciones.IsVisible = botones.Length > 0;
        if (botones.Length == 0)
        {
            _acciones.Content = null;
            return;
        }

        var fila = new Grid { ColumnSpacing = 12, Padding = new Thickness(16, 12) };
        fila.SetDynamicResource(BackgroundColorProperty, "Superficie");
        for (var i = 0; i < botones.Length; i++)
        {
            fila.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            fila.Add(botones[i], i);
        }

        var linea = new BoxView { HeightRequest = 1, VerticalOptions = LayoutOptions.Start };
        linea.SetDynamicResource(BoxView.ColorProperty, "Borde");
        _acciones.Content = new Grid { Children = { fila, linea } };
    }
}

/// <summary>Las pantallas de salidas y dinero, con los mismos modelos de vista que la laptop.</summary>
public abstract class PaginaDeModuloMovil<TModelo> : PaginaDeTarjetas
    where TModelo : ModuloViewModel
{
    protected PaginaDeModuloMovil(TModelo modelo, string titulo, string activa, bool conVolver)
        : base(titulo, activa, conVolver)
    {
        Modelo = modelo;
        BindingContext = modelo;
        var error = new Aviso { Tono = Tono.Rojo };
        error.SetBinding(Aviso.TextoProperty, static (ModuloViewModel m) => m.MensajeDeError);
        error.SetBinding(IsVisibleProperty, static (ModuloViewModel m) => m.MensajeDeError, converter: ConTexto);
        var exito = new Aviso { Tono = Tono.Verde };
        exito.SetBinding(Aviso.TextoProperty, static (ModuloViewModel m) => m.MensajeDeExito);
        exito.SetBinding(IsVisibleProperty, static (ModuloViewModel m) => m.MensajeDeExito, converter: ConTexto);
        Cuerpo.Add(error);
        Cuerpo.Add(exito);
        modelo.PropertyChanged += (_, e) => AlCambiar(e.PropertyName);
    }

    protected static IValueConverter ConTexto { get; } = new Escritorio.UIHelpers.Converters.TextoNoVacioABoolConverter();

    protected TModelo Modelo { get; }

    protected override Task RecargarAsync() => Modelo.CargarCommand.ExecuteAsync(null);

    protected virtual void AlCambiar(string? propiedad)
    {
    }

    /// <summary>Hoja con las acciones que se pueden hacer ahora con la fila tocada.</summary>
    protected async Task ElegirAccionAsync(string titulo, string? ayuda, params (string Texto, string Icono, bool SePuede, ICommand Accion)[] acciones)
    {
        var posibles = acciones.Where(accion => accion.SePuede).ToList();
        var clave = await HojaInferior.MostrarAsync(
            this,
            titulo,
            posibles.Select((accion, i) => new OpcionDeHoja(i.ToString(), accion.Texto, accion.Icono)).ToList(),
            ayuda: ayuda);
        if (clave is not null)
        {
            posibles[int.Parse(clave)].Accion.Execute(null);
        }
    }
}

/// <summary>Las piezas con las que se arman las pantallas del celular.</summary>
internal static class PiezasMovil
{
    public static Border Tarjeta(params View[] hijos)
    {
        var columna = new VerticalStackLayout { Spacing = 4 };
        foreach (var hijo in hijos)
        {
            columna.Add(hijo);
        }

        return new Border { Style = HojaInferior.Estilo("TarjetaMovil"), Content = columna };
    }

    public static Grid Cabecera(string titulo, View? derecha = null, double tamano = 16)
    {
        var fila = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 8, Margin = new Thickness(0, 0, 0, 4) };
        fila.Add(Texto(titulo, tamano: tamano, negrita: true), 0);
        if (derecha is not null)
        {
            derecha.VerticalOptions = LayoutOptions.Center;
            fila.Add(derecha, 1);
        }

        return fila;
    }

    public static Label Texto(string texto, string color = "Texto", double tamano = 14, bool negrita = false) =>
        ListaDeFilas.Texto(texto, color, tamano, negrita);

    public static Label Nota(string texto) => ListaDeFilas.Texto(texto, "TextoSuave", 12);

    public static Grid ConIcono(string icono, Label texto, string color = "TextoSuave")
    {
        var fila = new Grid { ColumnDefinitions = { new(16), new(GridLength.Star) }, ColumnSpacing = 8 };
        var dibujo = BarraSuperiorMovil.Icono(icono, color, 15);
        dibujo.VerticalOptions = LayoutOptions.Start;
        dibujo.Margin = new Thickness(0, 1, 0, 0);
        fila.Add(dibujo, 0);
        fila.Add(texto, 1);
        return fila;
    }

    public static Grid Renglon(string etiqueta, View valor)
    {
        var fila = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 8, Margin = new Thickness(0, 4) };
        fila.Add(Texto(etiqueta, "TextoSuave"), 0);
        fila.Add(valor, 1);
        return fila;
    }

    /// <summary>«Hoy · jueves 24/09/2026 · Sede Huancayo».</summary>
    public static Grid Hoy(string final)
    {
        var hoy = Kataleya.Cliente.HoraDeLima.Ahora;
        return ConIcono(
            "IconoCalendario",
            Nota($"Hoy · {Formato.DiaDeLaSemana(hoy).ToLowerInvariant()} {Formato.Dia(DateOnly.FromDateTime(hoy))} · {final}"));
    }

    /// <summary>Sede de la cuenta que inició sesión.</summary>
    public static string Sede => $"Sede {ServiciosMovil.Obtener<Kataleya.Cliente.ClienteApi>().CuentaActual?.Sede}";

    public static BoxView Linea()
    {
        var linea = new BoxView { HeightRequest = 1, Margin = new Thickness(0, 4) };
        linea.SetDynamicResource(BoxView.ColorProperty, "Borde");
        return linea;
    }

    /// <summary>Botón de 48 con su ícono delante del texto.</summary>
    public static Border Boton(string texto, string? icono, bool principal, Func<Task> alTocar)
    {
        var color = principal ? "BotonPrimarioTexto" : "Texto";
        var contenido = new HorizontalStackLayout { Spacing = 8, HorizontalOptions = LayoutOptions.Center };
        if (icono is not null)
        {
            contenido.Add(BarraSuperiorMovil.Icono(icono, color, 18));
        }

        var etiqueta = Texto(texto, color, 14, negrita: true);
        etiqueta.VerticalOptions = LayoutOptions.Center;
        contenido.Add(etiqueta);
        var boton = new Border
        {
            HeightRequest = 48,
            StrokeThickness = principal ? 0 : 1,
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            Content = contenido
        };
        boton.SetDynamicResource(VisualElement.BackgroundColorProperty, principal ? "BotonPrimario" : "Superficie");
        boton.SetDynamicResource(Border.StrokeProperty, "BordeControl");
        SemanticProperties.SetDescription(boton, texto);
        var ocupado = false;
        AlTocar(boton, async () =>
        {
            // Dos toques seguidos no repiten la operación.
            if (ocupado)
            {
                return;
            }

            ocupado = true;
            boton.Opacity = 0.6;
            try
            {
                await alTocar();
            }
            finally
            {
                ocupado = false;
                boton.Opacity = 1;
            }
        });
        return boton;
    }

    public static Border Boton(string texto, string? icono, bool principal, ICommand comando) =>
        Boton(texto, icono, principal, async () =>
        {
            if (comando is CommunityToolkit.Mvvm.Input.IAsyncRelayCommand asincrono)
            {
                await asincrono.ExecuteAsync(null);
            }
            else
            {
                comando.Execute(null);
            }
        });

    public static View Enlace(string texto, string? icono, Func<Task> alTocar)
    {
        var fila = new HorizontalStackLayout { Spacing = 6, HeightRequest = 32, BackgroundColor = Colors.Transparent };
        if (icono is not null)
        {
            fila.Add(BarraSuperiorMovil.Icono(icono, "Info", 16));
        }

        var etiqueta = Texto(texto, "Info", 13, negrita: true);
        etiqueta.VerticalOptions = LayoutOptions.Center;
        fila.Add(etiqueta);
        var flecha = BarraSuperiorMovil.Icono("IconoChevron", "Info", 11);
        flecha.Rotation = -90;
        fila.Add(flecha);
        SemanticProperties.SetDescription(fila, texto);
        AlTocar(fila, async () => await alTocar());
        return fila;
    }

    /// <summary>«Anterior» y «Siguiente» de las listas de 50 en 50 (punto 85 e).</summary>
    public static Grid Paginas(ICommand anterior, ICommand siguiente)
    {
        var fila = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) }, ColumnSpacing = 12 };
        var a = new Button { Text = "Anterior", Command = anterior, Style = HojaInferior.Estilo("BotonContornoMovil") };
        a.SetBinding(VisualElement.IsEnabledProperty, "HayAnterior");
        var s = new Button { Text = "Siguiente", Command = siguiente, Style = HojaInferior.Estilo("BotonContornoMovil") };
        s.SetBinding(VisualElement.IsEnabledProperty, "HaySiguiente");
        fila.Add(a, 0);
        fila.Add(s, 1);
        return fila;
    }

    /// <summary>Campo de búsqueda con su lupa.</summary>
    public static Border Buscador(string ayuda, Action<string> alEscribir)
    {
        var entrada = new Entry { Placeholder = ayuda, FontSize = 14 };
        entrada.TextChanged += (_, e) => alEscribir(e.NewTextValue ?? string.Empty);
        var fila = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) }, ColumnSpacing = 8 };
        fila.Add(BarraSuperiorMovil.Icono("IconoBuscar", "TextoSuave", 18), 0);
        fila.Add(entrada, 1);
        return new Border { Style = HojaInferior.Estilo("CampoMovil"), Content = fila };
    }

    public static void AlTocar(View vista, Action accion)
    {
        var tocar = new TapGestureRecognizer();
        tocar.Tapped += (_, _) => accion();
        vista.GestureRecognizers.Add(tocar);
    }
}