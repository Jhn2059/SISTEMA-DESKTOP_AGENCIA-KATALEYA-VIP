using System.ComponentModel;
using System.Globalization;
using Kataleya.Cliente;
using Kataleya.Contratos.Seguridad;
using Kataleya.Escritorio.Components.Common;
using Kataleya.Escritorio.Components.Layout;
using Kataleya.Escritorio.Features.Comun;
using Kataleya.Escritorio.Servicios;
using Microsoft.Maui.Controls.Shapes;
using Path = Microsoft.Maui.Controls.Shapes.Path;

namespace Kataleya.Escritorio.Features.Seguridad;

/// <summary>IU-P11 Seguridad: accesos fallidos, bloqueos, intentos frenados y la copia semanal.</summary>
public sealed class SeguridadPage : PaginaDeModulo
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-PE");

    private readonly SeguridadViewModel _modelo;
    private readonly Aviso _ataque = new() { Tono = Tono.Rojo };
    private readonly Grid _tarjetas = new() { ColumnSpacing = 14, HeightRequest = 84 };
    private readonly Grid _paneles = new()
    {
        ColumnDefinitions =
        {
            new(new GridLength(340, GridUnitType.Star)),
            new(new GridLength(340, GridUnitType.Star)),
            new(new GridLength(382, GridUnitType.Star))
        },
        ColumnSpacing = 13
    };

    public SeguridadPage(SeguridadViewModel modelo, ClienteApi cliente, INavegacion navegacion, TemaServicio tema)
        : base(modelo, cliente, navegacion, tema)
    {
        _modelo = modelo;
        Opcion = "seguridad";
        Titulo = "Seguridad";
        Nota = "Solo lectura: intentos de ingreso y copia semanal";

        var periodo = new Segmentos { AnchoDeOpcion = 124, Opciones = "Hoy|Últimos 7 días|Últimos 30 días" };
        periodo.SetBinding(Segmentos.IndiceProperty, nameof(SeguridadViewModel.Periodo));
        AccionDeCabecera = periodo;

        for (var i = 0; i < 4; i++)
        {
            _tarjetas.ColumnDefinitions.Add(new(GridLength.Star));
        }

        var cuerpo = new Grid
        {
            RowDefinitions = { new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) },
            RowSpacing = 12
        };
        cuerpo.Add(_ataque);
        cuerpo.Add(_tarjetas, 0, 1);
        cuerpo.Add(_paneles, 0, 2);
        cuerpo.Add(
            NotaConIcono("Solo lectura: esta pantalla no muestra pasajes, pasajeros ni cobros, y no permite cambiar nada (Ley N.º 29733).", 12),
            0,
            3);
        Cuerpo = cuerpo;

        modelo.PropertyChanged += AlCambiar;
    }

    private void AlCambiar(object? remitente, PropertyChangedEventArgs argumentos)
    {
        if (argumentos.PropertyName == nameof(SeguridadViewModel.Resumen))
        {
            Dibujar(_modelo.Resumen);
        }
    }

    // Sin conexión no se muestran datos (A4): quedan solo el mensaje de error y la nota.
    private void Dibujar(ResumenDeSeguridad? resumen)
    {
        _tarjetas.Clear();
        _paneles.Clear();
        _ataque.Texto = resumen?.PosibleAtaque == true ? resumen.MotivoDelAviso : string.Empty;
        if (resumen is null)
        {
            return;
        }

        var bloqueadas = resumen.CuentasBloqueadas.Count;
        _tarjetas.Add(TarjetaNeutra("IconoPersonaX", "Accesos fallidos", resumen.TotalAccesosFallidos), 0);
        _tarjetas.Add(bloqueadas == 0
            ? TarjetaNeutra("IconoCandado", "Cuentas bloqueadas", 0)
            : TarjetaDeDato("IconoCandado", "Cuentas bloqueadas", Numero(bloqueadas), "AdvertenciaFondo", "AdvertenciaBorde", "AdvertenciaTexto"), 1);
        _tarjetas.Add(TarjetaNeutra("IconoRelojDeArena", "Intentos frenados por el límite", resumen.IntentosFrenadosPorLimite), 2);
        _tarjetas.Add(TarjetaDeLaCopia(resumen.CopiaSemanal), 3);

        _paneles.Add(Panel("Accesos fallidos por día", PorDia(resumen)), 0);

        var centro = new Grid { RowDefinitions = { new(GridLength.Auto), new(GridLength.Star) }, RowSpacing = 13 };
        centro.Add(Panel("Accesos fallidos por cuenta", resumen.PorCuenta.Count == 0
            ? SinAccesos()
            : new ScrollView
            {
                MaximumHeightRequest = 200,
                Content = TablaDe("Cuenta", "Intentos", resumen.PorCuenta.Select(fila => (fila.Cuenta, Numero(fila.Cantidad))))
            }));
        centro.Add(Panel("Cuentas bloqueadas", bloqueadas == 0
            ? NotaConIcono("Ninguna cuenta se bloqueó en el periodo.", 13)
            : new ScrollView
            {
                Content = TablaDe(
                    "Cuenta",
                    "Fecha y hora",
                    resumen.CuentasBloqueadas.Select(fila => (fila.Cuenta, $"{DiaCorto(fila.FechaHora)} {FechaYHora(fila.FechaHora)}")),
                    anchoDeLaPrimera: 98)
            }), 0, 1);
        _paneles.Add(centro, 1);

        _paneles.Add(Panel("Direcciones IP con más intentos", resumen.DireccionesConMasIntentos.Count == 0
            ? SinAccesos()
            : new ScrollView
            {
                Content = new VerticalStackLayout
                {
                    Spacing = 10,
                    Children =
                    {
                        TablaDe("Dirección IP", "Intentos", resumen.DireccionesConMasIntentos.Select(fila => (fila.DireccionIp, Numero(fila.Cantidad)))),
                        Etiqueta("Las 10 con más accesos fallidos del periodo.", 12, "TextoSuave")
                    }
                }
            }), 2);
    }

    private static View PorDia(ResumenDeSeguridad resumen)
    {
        if (resumen.TotalAccesosFallidos == 0)
        {
            return SinAccesos();
        }

        var dias = SeguridadViewModel.DiasDelPeriodo(resumen, DateOnly.FromDateTime(HoraDeLima.Ahora));
        var mayor = Math.Max(1, dias.Max(dia => dia.Cantidad));
        var lista = new VerticalStackLayout();
        foreach (var dia in dias)
        {
            var fila = new Grid
            {
                ColumnDefinitions = { new(82), new(GridLength.Star), new(48) },
                ColumnSpacing = 10,
                HeightRequest = 34
            };
            fila.Add(Etiqueta($"{DiaCorto(dia.Fecha.ToDateTime(TimeOnly.MinValue))} {dia.Fecha.ToString("dd/MM", Cultura)}", 13, "TextoSuave"), 0);

            // La barra se reparte en dos columnas: lo que hubo y lo que falta para el día con más.
            var barra = new Grid
            {
                HeightRequest = 8,
                VerticalOptions = LayoutOptions.Center,
                ColumnDefinitions =
                {
                    new(new GridLength(dia.Cantidad, GridUnitType.Star)),
                    new(new GridLength(mayor - dia.Cantidad, GridUnitType.Star))
                }
            };
            var pista = Franja("BarraOcupacion");
            barra.Add(pista);
            Grid.SetColumnSpan(pista, 2);
            if (dia.Cantidad > 0)
            {
                barra.Add(Franja("BarraOcupacionActiva"));
            }

            fila.Add(barra, 1);
            fila.Add(AlFinal(Etiqueta(Numero(dia.Cantidad), 14, "Texto", "InterSemiBold")), 2);
            lista.Add(fila);
        }

        var total = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
        total.Add(Etiqueta("Total del periodo", 13, "Texto", "InterSemiBold"), 0);
        total.Add(AlFinal(Etiqueta(Numero(resumen.TotalAccesosFallidos), 14, "Texto", "InterSemiBold")), 1);

        return new VerticalStackLayout
        {
            Spacing = 10,
            Children = { new ScrollView { MaximumHeightRequest = 290, Content = lista }, Linea(), total }
        };
    }

    private static Border TarjetaDeLaCopia(EstadoDeCopiaDeSeguridad copia)
    {
        const string icono = "IconoBaseDeDatos";
        const string titulo = "Copia semanal";
        var fecha = copia.FechaHoraUltimaCopia;
        if (copia.FallosSeguidos > 0)
        {
            return TarjetaDeDato(
                icono,
                titulo,
                copia.FallosSeguidos == 1 ? "Falló 1 vez" : $"Falló {copia.FallosSeguidos} veces",
                "AcentoFondo",
                "AcentoBorde",
                "PeligroTexto",
                fecha is null ? "Todavía no hay una copia correcta" : $"Última correcta: {FechaYHora(fecha.Value)}");
        }

        return fecha is null
            ? TarjetaDeDato(icono, titulo, "Sin copias", "AdvertenciaFondo", "AdvertenciaBorde", "AdvertenciaTexto", "Se hace cada domingo")
            : TarjetaDeDato(icono, titulo, "Correcta", "ExitoFondo", "ExitoBorde", "Exito", $"{Formato.DiaDeLaSemana(fecha.Value)} {FechaYHora(fecha.Value)}");
    }

    private static Border TarjetaNeutra(string icono, string titulo, int cantidad) =>
        TarjetaDeDato(icono, titulo, Numero(cantidad), "TarjetaReservas", "InfoBorde", "TarjetaReservasTexto");

    private static Border TarjetaDeDato(
        string icono,
        string titulo,
        string valor,
        string fondo,
        string borde,
        string color,
        string? detalle = null)
    {
        var dibujo = new Path
        {
            Data = Iconos.Buscar(icono),
            WidthRequest = 22,
            HeightRequest = 22,
            StrokeThickness = 1.75,
            VerticalOptions = LayoutOptions.Start
        };
        dibujo.SetDynamicResource(Shape.StrokeProperty, color);
        var textos = new VerticalStackLayout
        {
            Children =
            {
                Etiqueta(titulo, 13, color, "InterMedium"),
                Etiqueta(valor, detalle is null ? 26 : 20, "Texto", "InterSemiBold")
            }
        };
        if (detalle is not null)
        {
            textos.Add(Etiqueta(detalle, 12, "TextoSuave"));
        }

        var fila = new Grid { ColumnDefinitions = { new(22), new(GridLength.Star) }, ColumnSpacing = 14 };
        fila.Add(dibujo, 0);
        fila.Add(textos, 1);
        var tarjeta = new Border
        {
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 12 },
            Padding = new Thickness(16, 10, 8, 6),
            Content = fila
        };
        tarjeta.SetDynamicResource(BackgroundColorProperty, fondo);
        tarjeta.SetDynamicResource(Border.StrokeProperty, borde);
        return tarjeta;
    }

    private static Border Panel(string titulo, View contenido)
    {
        var rejilla = new Grid { RowDefinitions = { new(GridLength.Auto), new(GridLength.Star) }, RowSpacing = 14 };
        rejilla.Add(Etiqueta(titulo, 16, "Texto", "InterSemiBold"));
        contenido.VerticalOptions = LayoutOptions.Start;
        rejilla.Add(contenido, 0, 1);
        var panel = new Border
        {
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 12 },
            Padding = new Thickness(20, 14, 20, 16),
            Content = rejilla
        };
        panel.SetDynamicResource(BackgroundColorProperty, "Superficie");
        panel.SetDynamicResource(Border.StrokeProperty, "Borde");
        return panel;
    }

    /// <summary>Tabla de dos columnas. Sin ancho para la primera, la segunda va alineada a la derecha.</summary>
    private static VerticalStackLayout TablaDe(
        string primera,
        string segunda,
        IEnumerable<(string Texto, string Valor)> filas,
        double? anchoDeLaPrimera = null)
    {
        Grid Fila(string texto, string valor, bool esCabecera)
        {
            var fila = new Grid
            {
                ColumnDefinitions =
                {
                    new(anchoDeLaPrimera is { } ancho ? new GridLength(ancho) : GridLength.Star),
                    new(anchoDeLaPrimera is null ? GridLength.Auto : GridLength.Star)
                },
                HeightRequest = esCabecera ? 32 : 36,
                Padding = new Thickness(12, 0)
            };
            var tamano = esCabecera ? 13 : 14;
            var letra = esCabecera ? "InterSemiBold" : "InterRegular";
            var izquierda = Etiqueta(texto, tamano, texto == "Cuenta que no existe" ? "TextoSuave" : "Texto", letra);
            izquierda.LineBreakMode = LineBreakMode.TailTruncation;
            var derecha = Etiqueta(valor, tamano, "Texto", letra);
            fila.Add(izquierda, 0);
            fila.Add(anchoDeLaPrimera is null ? AlFinal(derecha) : derecha, 1);
            return fila;
        }

        var cabecera = new Border
        {
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 6 },
            Content = Fila(primera, segunda, esCabecera: true)
        };
        cabecera.SetDynamicResource(BackgroundColorProperty, "SuperficieActiva");
        var tabla = new VerticalStackLayout { Children = { cabecera } };
        foreach (var (texto, valor) in filas)
        {
            tabla.Add(Fila(texto, valor, esCabecera: false));
            tabla.Add(Linea());
        }

        return tabla;
    }

    private static HorizontalStackLayout SinAccesos() => NotaConIcono("No hubo accesos fallidos en el periodo.", 13);

    private static HorizontalStackLayout NotaConIcono(string texto, double tamano)
    {
        var icono = new Path
        {
            Data = Iconos.Buscar("IconoInfo"),
            WidthRequest = 14,
            HeightRequest = 14,
            VerticalOptions = LayoutOptions.Center
        };
        icono.SetDynamicResource(Shape.StrokeProperty, "TextoSuave");
        return new HorizontalStackLayout { Spacing = 8, Children = { icono, Etiqueta(texto, tamano, "TextoSuave") } };
    }

    private static Label Etiqueta(string texto, double tamano, string color, string letra = "InterRegular")
    {
        var etiqueta = new Label { Text = texto, FontSize = tamano, FontFamily = letra, VerticalOptions = LayoutOptions.Center };
        etiqueta.SetDynamicResource(Label.TextColorProperty, color);
        return etiqueta;
    }

    private static Label AlFinal(Label etiqueta)
    {
        etiqueta.HorizontalOptions = LayoutOptions.End;
        return etiqueta;
    }

    private static Border Franja(string color)
    {
        var franja = new Border { StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 4 }, HeightRequest = 8 };
        franja.SetDynamicResource(BackgroundColorProperty, color);
        return franja;
    }

    private static BoxView Linea()
    {
        var linea = new BoxView { HeightRequest = 1 };
        linea.SetDynamicResource(BoxView.ColorProperty, "Borde");
        return linea;
    }

    private static string Numero(int cantidad) => cantidad.ToString(CultureInfo.InvariantCulture);

    private static string FechaYHora(DateTime fecha) => fecha.ToString("dd/MM/yyyy, HH:mm", CultureInfo.InvariantCulture);

    // «Jue», «Mié»: sin el punto que pone la cultura.
    private static string DiaCorto(DateTime fecha)
    {
        var dia = fecha.ToString("ddd", Cultura).TrimEnd('.');
        return char.ToUpper(dia[0], Cultura) + dia[1..];
    }
}
