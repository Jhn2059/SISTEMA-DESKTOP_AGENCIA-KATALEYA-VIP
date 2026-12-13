using Microsoft.Maui.Layouts;

namespace Kataleya.Escritorio.Components.Layout;

/// <summary>
/// Escala la pantalla tomando como referencia el diseño de 1366x768. La escala sale
/// del lado más justo y el otro lado se estira, así la pantalla llena toda la ventana
/// (laptops y monitores 1080p con cualquier proporción) sin franjas vacías.
/// </summary>
public sealed class LienzoEscalado : Grid
{
    public static readonly BindableProperty AnchoDisenoProperty = BindableProperty.Create(
        nameof(AnchoDiseno),
        typeof(double),
        typeof(LienzoEscalado),
        1366d,
        propertyChanged: (bindable, _, _) => ((LienzoEscalado)bindable).InvalidateMeasure());

    public static readonly BindableProperty AltoDisenoProperty = BindableProperty.Create(
        nameof(AltoDiseno),
        typeof(double),
        typeof(LienzoEscalado),
        768d,
        propertyChanged: (bindable, _, _) => ((LienzoEscalado)bindable).InvalidateMeasure());

    public LienzoEscalado()
    {
        IsClippedToBounds = true;
    }

    public double AnchoDiseno
    {
        get => (double)GetValue(AnchoDisenoProperty);
        set => SetValue(AnchoDisenoProperty, value);
    }

    public double AltoDiseno
    {
        get => (double)GetValue(AltoDisenoProperty);
        set => SetValue(AltoDisenoProperty, value);
    }

    public static void Adaptar(ContentPage pagina)
    {
        if (pagina.Content is LienzoEscalado || pagina.Content is not View vista)
        {
            return;
        }

        pagina.Content = null;
        var lienzo = new LienzoEscalado();
        lienzo.Children.Add(vista);
        pagina.Content = lienzo;
    }

    protected override ILayoutManager CreateLayoutManager() => new Gestor(this);

    private double EscalaPara(double ancho, double alto)
    {
        if (ancho <= 0 || alto <= 0 || AnchoDiseno <= 0 || AltoDiseno <= 0 ||
            double.IsInfinity(ancho) || double.IsInfinity(alto))
        {
            return 1;
        }

        return Math.Min(ancho / AnchoDiseno, alto / AltoDiseno);
    }

    private sealed class Gestor(LienzoEscalado lienzo) : ILayoutManager
    {
        public Size Measure(double widthConstraint, double heightConstraint)
        {
            var ancho = double.IsInfinity(widthConstraint) ? lienzo.AnchoDiseno : widthConstraint;
            var alto = double.IsInfinity(heightConstraint) ? lienzo.AltoDiseno : heightConstraint;
            var escala = lienzo.EscalaPara(ancho, alto);

            foreach (var hijo in lienzo.Children)
            {
                hijo.Measure(ancho / escala, alto / escala);
            }

            return new Size(ancho, alto);
        }

        public Size ArrangeChildren(Rect bounds)
        {
            var escala = lienzo.EscalaPara(bounds.Width, bounds.Height);
            var ancho = bounds.Width / escala;
            var alto = bounds.Height / escala;

            foreach (var hijo in lienzo.Children)
            {
                if (hijo is VisualElement visual)
                {
                    visual.AnchorX = 0;
                    visual.AnchorY = 0;
                    if (Math.Abs(visual.Scale - escala) > 0.0001)
                    {
                        visual.Scale = escala;
                    }
                }

                hijo.Measure(ancho, alto);
                hijo.Arrange(new Rect(bounds.X, bounds.Y, ancho, alto));
            }

            return bounds.Size;
        }
    }
}
