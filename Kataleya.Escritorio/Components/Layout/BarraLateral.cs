using Kataleya.Escritorio.Components.Common;
using Microsoft.Maui.Controls.Shapes;
using Path = Microsoft.Maui.Controls.Shapes.Path;

namespace Kataleya.Escritorio.Components.Layout;

public sealed class OpcionSeleccionadaEventArgs : EventArgs
{
    public OpcionSeleccionadaEventArgs(string opcion) => Opcion = opcion;

    public string Opcion { get; }
}

/// <summary>
/// Menú lateral (MEN-1): «Panel principal» y cuatro grupos para el Administrador; una lista simple,
/// sin grupos, para los demás roles. Desplegado mide 232 px y contraído, solo íconos, 72 px.
/// </summary>
public sealed class BarraLateral : ContentView
{
    private sealed record Opcion(string Id, string Nombre, string Icono);

    private sealed record Grupo(string Nombre, string Icono, IReadOnlyList<Opcion> Opciones);

    private static readonly Opcion Panel = new("panel", "Panel principal", "IconoInicio");
    private static readonly Opcion Registrar = new("registrar-pasaje", "Registrar pasaje", "IconoRegistrar");
    private static readonly Opcion Pasajes = new("pasajes", "Pasajes", "IconoBus");
    private static readonly Opcion Cuadre = new("cuadre-ventas", "Cuadre de ventas", "IconoCuadre");

    private static readonly Opcion Seguridad = new("seguridad", "Seguridad", "IconoEscudo");

    private static readonly IReadOnlyList<Grupo> Grupos =
    [
        new("Pasajes", "IconoPasaje",
        [
            Registrar,
            Pasajes,
            new("registro-diferido", "Registro diferido", "IconoDiferido")
        ]),
        new("Salidas", "IconoRuta",
        [
            new("salidas-del-dia", "Salidas del día", "IconoAuto"),
            new("turnos", "Turnos", "IconoOrden"),
            new("conductores", "Conductores", "IconoUsuarios")
        ]),
        new("Dinero", "IconoBilletera",
        [
            Cuadre,
            new("liquidacion", "Liquidación", "IconoDinero"),
            new("ingresos-egresos", "Ingresos y egresos", "IconoFlechas"),
            new("cochera-sanciones", "Cochera y sanciones", "IconoCochera")
        ]),
        new("Administración", "IconoAjustes",
        [
            new("bitacora", "Bitácora", "IconoBitacora"),
            new("configuracion", "Configuración", "IconoConfiguracion")
        ])
    ];

    // Qué grupos están abiertos: lo mismo en todas las pantallas. Al abrir el programa, «Pasajes» (M-3).
    private static readonly HashSet<string> Abiertos = ["Pasajes"];

    public static readonly BindableProperty OpcionActivaProperty = BindableProperty.Create(
        nameof(OpcionActiva), typeof(string), typeof(BarraLateral), "panel",
        propertyChanged: (barra, _, _) => ((BarraLateral)barra).Armar());

    public static readonly BindableProperty EsAdministradorProperty = BindableProperty.Create(
        nameof(EsAdministrador), typeof(bool), typeof(BarraLateral), false,
        propertyChanged: (barra, _, _) => ((BarraLateral)barra).Armar());

    private readonly VerticalStackLayout _menu = new() { Spacing = 0, Padding = new Thickness(0, 4, 0, 16) };
    private readonly Image _logo = new()
    {
        WidthRequest = 176,
        HeightRequest = 76,
        Aspect = Aspect.AspectFit,
        HorizontalOptions = LayoutOptions.Center,
        VerticalOptions = LayoutOptions.Center
    };
    private readonly Image _estrella = new()
    {
        Source = "icono_estrella.png",
        WidthRequest = 40,
        HeightRequest = 40,
        HorizontalOptions = LayoutOptions.Center,
        VerticalOptions = LayoutOptions.Center
    };
    private readonly ScrollView _desplazable;
    private Grid? _raiz;
    private Border? _globo;

    public BarraLateral()
    {
        _logo.SetAppTheme<ImageSource>(Image.SourceProperty, "logo_kataleya_claro.png", "logo_kataleya_oscuro.png");
        SemanticProperties.SetDescription(_logo, "Empresa Turismo VIP Kataleya S.V. E.I.R.L.");
        SemanticProperties.SetDescription(_estrella, "Kataleya");

        var borde = new BoxView { WidthRequest = 1, HorizontalOptions = LayoutOptions.End };
        borde.SetDynamicResource(BoxView.ColorProperty, "Borde");
        _desplazable = new ScrollView
        {
            Content = _menu,
            VerticalScrollBarVisibility = ScrollBarVisibility.Never
        };
        _desplazable.Scrolled += (_, _) => QuitarGlobo();
        var contenido = new Grid { RowDefinitions = { new(90), new(GridLength.Star) } };
        contenido.SetDynamicResource(BackgroundColorProperty, "Superficie");
        contenido.Add(_logo);
        contenido.Add(_estrella);
        contenido.Add(_desplazable, 0, 1);
        Grid.SetRowSpan(borde, 2);
        contenido.Add(borde);
        Content = contenido;
        Armar();
    }

    public event EventHandler<OpcionSeleccionadaEventArgs>? OpcionSeleccionada;

    // «Cerrar sesión» está en el menú de la cuenta; el evento se conserva porque el XAML lo enlaza.
#pragma warning disable CS0067
    public event EventHandler? CierreDeSesionSolicitado;
#pragma warning restore CS0067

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

    /// <summary>Contraído o desplegado: se conserva al cambiar de pantalla.</summary>
    public static bool MenuContraido { get; private set; }

    /// <summary>Contrae o despliega el menú de <paramref name="raiz"/> (botón ☰ de la barra superior).</summary>
    public void Alternar(Grid raiz)
    {
        MenuContraido = !MenuContraido;
        AplicarAncho(raiz);
    }

    /// <summary>Al entrar a una pantalla: se abre su grupo (regla 3) y el menú toma su ancho.</summary>
    public void AjustarA(Grid raiz)
    {
        if (Grupos.FirstOrDefault(Contiene) is { } grupo)
        {
            Abiertos.Add(grupo.Nombre);
        }

        AplicarAncho(raiz);
    }

    // Se reemplaza la columna entera: cambiar solo su ancho no siempre vuelve a acomodar la pantalla.
    private void AplicarAncho(Grid raiz)
    {
        _raiz = raiz;
        var ancho = MenuContraido ? 72 : 232;
        if (raiz.ColumnDefinitions.Count == 0 || Math.Abs(raiz.ColumnDefinitions[0].Width.Value - ancho) > 0.5)
        {
            var columnas = new ColumnDefinitionCollection { new ColumnDefinition(new GridLength(ancho)) };
            foreach (var columna in raiz.ColumnDefinitions.Skip(1))
            {
                columnas.Add(new ColumnDefinition(columna.Width));
            }

            raiz.ColumnDefinitions = columnas;
            (raiz as IView).InvalidateMeasure();
        }

        WidthRequest = ancho;
        Armar();
    }

    private bool Contiene(Grupo grupo) => grupo.Opciones.Any(opcion => opcion.Id == OpcionActiva);

    private void Armar()
    {
        QuitarGlobo();
        _logo.IsVisible = !MenuContraido;
        _estrella.IsVisible = MenuContraido;
        _menu.Clear();

        // El Soporte ve solo «Seguridad», y nadie más la ve (IU-P11).
        if (OpcionActiva == Seguridad.Id)
        {
            _menu.Add(CrearPrincipal(Seguridad));
            return;
        }

        if (!EsAdministrador)
        {
            foreach (var opcion in new[] { Registrar, Pasajes, Cuadre })
            {
                _menu.Add(CrearPrincipal(opcion));
            }

            return;
        }

        _menu.Add(CrearPrincipal(Panel));
        foreach (var grupo in Grupos)
        {
            var abierto = Abiertos.Contains(grupo.Nombre);
            _menu.Add(CrearCabecera(grupo, abierto));
            if (abierto)
            {
                _menu.Add(CrearOpciones(grupo));
            }
        }
    }

    private View CrearPrincipal(Opcion opcion) =>
        CrearElemento(
            opcion.Nombre,
            opcion.Icono,
            activa: opcion.Id == OpcionActiva,
            negrita: false,
            margen: new Thickness(MenuContraido ? 10 : 12, 0, 0, 6),
            ancho: MenuContraido ? 52 : 208,
            alto: 36,
            alPulsar: () => Elegir(opcion.Id));

    private View CrearCabecera(Grupo grupo, bool abierto)
    {
        var cabecera = CrearElemento(
            grupo.Nombre,
            grupo.Icono,
            activa: !abierto && Contiene(grupo),
            negrita: true,
            margen: new Thickness(MenuContraido ? 10 : 12, 0, 0, abierto ? 2 : 6),
            ancho: MenuContraido ? 52 : 208,
            alto: 36,
            alPulsar: () =>
            {
                if (!Abiertos.Remove(grupo.Nombre))
                {
                    Abiertos.Add(grupo.Nombre);
                }

                Armar();
            },
            conMarca: false);

        var tamano = MenuContraido ? 8 : 10;
        var flecha = new Path
        {
            Data = Iconos.Buscar("IconoChevron"),
            WidthRequest = tamano,
            HeightRequest = tamano,
            Rotation = abierto ? 0 : -90,
            Margin = new Thickness(0, 0, MenuContraido ? 4 : 13, 0),
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.Center,
            InputTransparent = true
        };
        cabecera.Add(flecha);
        SemanticProperties.SetHint(cabecera, abierto ? "Grupo abierto" : "Grupo cerrado");
        return cabecera;
    }

    // Las opciones de un grupo abierto se unen con una línea guía, como en las carpetas (regla 7).
    private View CrearOpciones(Grupo grupo)
    {
        const double paso = 34;
        var guia = MenuContraido ? 30 : 34;
        var caja = new Grid
        {
            HeightRequest = paso * grupo.Opciones.Count,
            Margin = new Thickness(0, 0, 0, 8)
        };
        caja.Add(CrearLinea(new Thickness(guia, 0, 0, 0), 1, paso * (grupo.Opciones.Count - 0.5)));

        for (var i = 0; i < grupo.Opciones.Count; i++)
        {
            var opcion = grupo.Opciones[i];
            caja.Add(CrearLinea(new Thickness(guia, paso * (i + 0.5) - 1, 0, 0), 6, 1));
            var fila = CrearElemento(
                opcion.Nombre,
                opcion.Icono,
                activa: opcion.Id == OpcionActiva,
                negrita: false,
                margen: new Thickness(MenuContraido ? 37 : 40, paso * i + 1, 0, 0),
                ancho: MenuContraido ? 32 : 188,
                alto: 32,
                alPulsar: () => Elegir(opcion.Id));
            fila.VerticalOptions = LayoutOptions.Start;
            caja.Add(fila);
        }

        return caja;
    }

    private static BoxView CrearLinea(Thickness margen, double ancho, double alto)
    {
        var linea = new BoxView
        {
            Margin = margen,
            WidthRequest = ancho,
            HeightRequest = alto,
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Start,
            InputTransparent = true
        };
        linea.SetDynamicResource(BoxView.ColorProperty, "BordeControl");
        linea.Opacity = 0.6;
        return linea;
    }

    private Grid CrearElemento(
        string nombre,
        string icono,
        bool activa,
        bool negrita,
        Thickness margen,
        double ancho,
        double alto,
        Action alPulsar,
        bool conMarca = true)
    {
        var fila = new Grid
        {
            Margin = margen,
            WidthRequest = ancho,
            HeightRequest = alto,
            HorizontalOptions = LayoutOptions.Start
        };

        // Botón de verdad, para que el menú también se use con el teclado.
        var boton = new Button { CornerRadius = 8, BorderWidth = 0, Padding = new Thickness(0), HeightRequest = alto };
        if (activa)
        {
            boton.SetDynamicResource(BackgroundColorProperty, "MenuActivo");
        }
        else
        {
            boton.BackgroundColor = Colors.Transparent;
        }

        SemanticProperties.SetDescription(boton, nombre);
        boton.Clicked += (_, _) => alPulsar();
        fila.Add(boton);

        if (activa && conMarca)
        {
            var marca = new BoxView
            {
                WidthRequest = 4,
                HeightRequest = 24,
                CornerRadius = 2,
                Margin = new Thickness(-2, 0, 0, 0),
                HorizontalOptions = LayoutOptions.Start,
                VerticalOptions = LayoutOptions.Center,
                InputTransparent = true
            };
            marca.SetDynamicResource(BoxView.ColorProperty, "MenuActivoBarra");
            fila.Add(marca);
        }

        var color = activa ? "InfoTexto" : "Texto";
        var dibujo = new Path
        {
            Data = Iconos.Buscar(icono),
            WidthRequest = 18,
            HeightRequest = 18,
            Margin = new Thickness(MenuContraido && ancho <= 32 ? 7 : 13, 0, 0, 0),
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Center,
            InputTransparent = true
        };
        dibujo.SetDynamicResource(Shape.StrokeProperty, color);
        fila.Add(dibujo);

        if (!MenuContraido)
        {
            var texto = new Label
            {
                Text = nombre,
                FontFamily = negrita || activa ? "InterSemiBold" : "InterRegular",
                FontSize = 14,
                Margin = new Thickness(44, 0, 0, 0),
                VerticalOptions = LayoutOptions.Center,
                LineBreakMode = LineBreakMode.NoWrap,
                InputTransparent = true
            };
            texto.SetDynamicResource(Label.TextColorProperty, color);
            fila.Add(texto);
        }

        var puntero = new PointerGestureRecognizer();
        puntero.PointerEntered += (_, _) =>
        {
            if (!activa)
            {
                boton.SetDynamicResource(BackgroundColorProperty, "SuperficieHover");
            }

            MostrarGlobo(fila, nombre);
        };
        puntero.PointerExited += (_, _) =>
        {
            if (!activa)
            {
                boton.RemoveDynamicResource(BackgroundColorProperty);
                boton.BackgroundColor = Colors.Transparent;
            }

            QuitarGlobo();
        };
        fila.GestureRecognizers.Add(puntero);
        return fila;
    }

    private void Elegir(string opcion)
    {
        QuitarGlobo();
        OpcionSeleccionada?.Invoke(this, new OpcionSeleccionadaEventArgs(opcion));
    }

    // Regla 10: contraído, el nombre sale a la derecha del ícono en un globo oscuro.
    private void MostrarGlobo(View ancla, string nombre)
    {
        QuitarGlobo();
        if (!MenuContraido || _raiz is null)
        {
            return;
        }

        var y = -_desplazable.ScrollY;
        for (Element? parte = ancla; parte is VisualElement visual && !ReferenceEquals(parte, _raiz); parte = parte.Parent)
        {
            y += visual.Y;
        }

        _globo = new Border
        {
            BackgroundColor = Color.FromArgb("#16181D"),
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 6 },
            Padding = new Thickness(10, 6),
            Margin = new Thickness(76, y + ancla.Height / 2 - 15, 0, 0),
            HeightRequest = 30,
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Start,
            InputTransparent = true,
            ZIndex = 50,
            Content = new Label { Text = nombre, TextColor = Colors.White, FontFamily = "InterMedium", FontSize = 13 }
        };
        Grid.SetColumnSpan(_globo, Math.Max(1, _raiz.ColumnDefinitions.Count));
        Grid.SetRowSpan(_globo, Math.Max(1, _raiz.RowDefinitions.Count));
        _raiz.Add(_globo);
    }

    private void QuitarGlobo()
    {
        if (_globo is not null)
        {
            _raiz?.Remove(_globo);
            _globo = null;
        }
    }
}
