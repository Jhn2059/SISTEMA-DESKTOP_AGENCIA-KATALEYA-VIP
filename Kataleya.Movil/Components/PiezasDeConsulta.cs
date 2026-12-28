using System.ComponentModel;
using Kataleya.Escritorio.Components.Common;
using Kataleya.Escritorio.Features.Comun;
using Microsoft.Maui.Controls.Shapes;

namespace Kataleya.Movil.Components;

/// <summary>Piezas de las pantallas que consultan: Pasajes, Detalle, Cuadre y Bitácora.</summary>
internal static class PiezasDeConsulta
{
    /// <summary>El estado del pasaje con su ícono y su color, igual en la lista y en el detalle.</summary>
    public static Border Estado(string clave, string texto)
    {
        var (icono, tono) = clave switch
        {
            "Pagado" => ("IconoCheckCirculo", Tono.Verde),
            "ReservadoConAdelanto" => ("IconoBilletera", Tono.Ambar),
            "NoSePresento" => ("IconoPersonaX", Tono.Rojo),
            "Anulado" => ("IconoProhibido", Tono.Neutro),
            _ => ("IconoReloj", Tono.Azul)
        };
        return Etiqueta(texto, icono, tono);
    }

    public static Border Etiqueta(string texto, string icono, Tono tono)
    {
        var (fondo, borde, color) = Tonos.Claves(tono);
        var etiqueta = PiezasMovil.Texto(texto, color, 12, negrita: true);
        etiqueta.VerticalOptions = LayoutOptions.Center;
        var marco = new Border
        {
            HeightRequest = 24,
            Padding = new Thickness(8, 0),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 12 },
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.Start,
            Content = new HorizontalStackLayout { Spacing = 4, Children = { BarraSuperiorMovil.Icono(icono, color, 13), etiqueta } }
        };
        marco.SetDynamicResource(VisualElement.BackgroundColorProperty, fondo);
        marco.SetDynamicResource(Border.StrokeProperty, borde);
        return marco;
    }

    /// <summary>Etiqueta con el campo debajo, en su recuadro.</summary>
    public static VerticalStackLayout Campo(string etiqueta, View control, bool soloLectura = false) => new()
    {
        Children =
        {
            Rotulo(etiqueta),
            new Border { Style = HojaInferior.Estilo(soloLectura ? "CampoDeSoloLecturaMovil" : "CampoMovil"), Content = control }
        }
    };

    // El asterisco de los campos obligatorios va en rojo.
    private static Label Rotulo(string etiqueta)
    {
        var rotulo = new Label { Style = HojaInferior.Estilo("EtiquetaMovil"), Margin = new Thickness(0, 0, 0, 6) };
        if (!etiqueta.EndsWith(" *", StringComparison.Ordinal))
        {
            rotulo.Text = etiqueta;
            return rotulo;
        }

        var asterisco = new Span { Text = "*" };
        asterisco.SetDynamicResource(Span.TextColorProperty, "Peligro");
        rotulo.FormattedText = new FormattedString { Spans = { new Span { Text = etiqueta[..^1] }, asterisco } };
        return rotulo;
    }

    public static Grid DosColumnas(View izquierda, View derecha)
    {
        var fila = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) }, ColumnSpacing = 12 };
        fila.Add(izquierda, 0);
        fila.Add(derecha, 1);
        return fila;
    }

    /// <summary>Un campo unido a la propiedad del mismo nombre del modelo de vista.</summary>
    public static T Unir<T>(this T control, BindableProperty propiedad, string ruta) where T : BindableObject
    {
        control.SetBinding(propiedad, ruta);
        return control;
    }

    /// <summary>Muestra la vista solo si la propiedad del modelo tiene texto o es verdadera.</summary>
    public static T VisibleSi<T>(this T vista, string ruta) where T : VisualElement
    {
        vista.SetBinding(VisualElement.IsVisibleProperty, ruta);
        return vista;
    }

    /// <summary>Ficha redonda con ícono, como «23/09 – 26/09» o «Filtros · Todos».</summary>
    public static (Border Ficha, Label Texto) Ficha(string icono, Func<Task> alTocar)
    {
        var texto = PiezasMovil.Texto(string.Empty, "Texto", 13, negrita: true);
        texto.VerticalOptions = LayoutOptions.Center;
        var ficha = new Border
        {
            HeightRequest = 36,
            Padding = new Thickness(12, 0),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 18 },
            HorizontalOptions = LayoutOptions.Start,
            Content = new HorizontalStackLayout { Spacing = 6, Children = { BarraSuperiorMovil.Icono(icono, "Texto", 15), texto } }
        };
        ficha.SetDynamicResource(VisualElement.BackgroundColorProperty, "Superficie");
        ficha.SetDynamicResource(Border.StrokeProperty, "BordeControl");
        PiezasMovil.AlTocar(ficha, async () => await alTocar());
        return (ficha, texto);
    }

    public static Border Circulo(string icono, double lado = 36, string color = "TextoSuave", string fondo = "SuperficieActiva")
    {
        var circulo = new Border
        {
            WidthRequest = lado,
            HeightRequest = lado,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = lado / 2 },
            VerticalOptions = LayoutOptions.Start,
            Content = BarraSuperiorMovil.Icono(icono, color, lado / 2)
        };
        circulo.SetDynamicResource(VisualElement.BackgroundColorProperty, fondo);
        return circulo;
    }

    /// <summary>Los avisos rojo y verde de MensajeDeError y MensajeDeExito, arriba de la pantalla.</summary>
    public static void PonerAvisos(VerticalStackLayout cuerpo, INotifyPropertyChanged modelo)
    {
        foreach (var (propiedad, tono) in new[] { ("MensajeDeError", Tono.Rojo), ("MensajeDeExito", Tono.Verde) })
        {
            if (modelo.GetType().GetProperty(propiedad) is null)
            {
                continue;
            }

            var aviso = new Aviso { Tono = tono, IsVisible = false };
            aviso.Texto = modelo.GetType().GetProperty(propiedad)!.GetValue(modelo) as string;
            modelo.PropertyChanged += (_, cambio) =>
            {
                if (cambio.PropertyName == propiedad)
                {
                    aviso.Texto = modelo.GetType().GetProperty(propiedad)!.GetValue(modelo) as string;
                }
            };
            cuerpo.Add(aviso);
        }
    }

    public static Label Vacio(string texto)
    {
        var etiqueta = PiezasMovil.Texto(texto, "TextoSuave", 14);
        etiqueta.HorizontalTextAlignment = TextAlignment.Center;
        etiqueta.Margin = new Thickness(0, 16);
        return etiqueta;
    }
}