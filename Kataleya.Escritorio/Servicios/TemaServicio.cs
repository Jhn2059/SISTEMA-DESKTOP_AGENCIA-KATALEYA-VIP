using Kataleya.Dominio.Enums;
using Kataleya.Escritorio.UIHelpers;
using Microsoft.Maui.Graphics;

namespace Kataleya.Escritorio.Servicios;

public sealed class TemaServicio
{
    private static readonly IReadOnlyDictionary<string, Color> PaletaClara =
        new Dictionary<string, Color>
        {
            ["Fondo"] = Color.FromArgb("#F3F4F6"),
            ["Superficie"] = Color.FromArgb("#FFFFFF"),
            ["SuperficieElevada"] = Color.FromArgb("#FFFFFF"),
            ["SuperficieActiva"] = Color.FromArgb("#EEF0F3"),
            ["SuperficieHover"] = Color.FromArgb("#F1F2F4"),
            ["SuperficieAlterna"] = Color.FromArgb("#FAFAFB"),
            ["Borde"] = Color.FromArgb("#DDE0E5"),
            ["BordeControl"] = Color.FromArgb("#6F7F9B"),
            ["BordeControlHover"] = Color.FromArgb("#1F6FEB"),
            ["Campo"] = Color.FromArgb("#EDF2FB"),
            ["CampoCompleto"] = Color.FromArgb("#FFFFFF"),
            ["CampoCompletoBorde"] = Color.FromArgb("#5F8F72"),
            ["Texto"] = Color.FromArgb("#16181D"),
            ["TextoSuave"] = Color.FromArgb("#555B65"),
            ["TextoTenue"] = Color.FromArgb("#9AA0A8"),
            ["Acento"] = Color.FromArgb("#ED1C24"),
            ["AcentoFondo"] = Color.FromArgb("#FDECEC"),
            ["AcentoBorde"] = Color.FromArgb("#F5C2C4"),
            ["Peligro"] = Color.FromArgb("#DC2626"),
            ["PeligroTexto"] = Color.FromArgb("#B4141A"),
            ["Error"] = Color.FromArgb("#B4141A"),
            ["Exito"] = Color.FromArgb("#166534"),
            ["ExitoFondo"] = Color.FromArgb("#E8F5EC"),
            ["ExitoBorde"] = Color.FromArgb("#B7DFC3"),
            ["Advertencia"] = Color.FromArgb("#D97706"),
            ["AdvertenciaTexto"] = Color.FromArgb("#92400E"),
            ["AdvertenciaFondo"] = Color.FromArgb("#FEF4E2"),
            ["AdvertenciaBorde"] = Color.FromArgb("#F6D7A4"),
            ["Info"] = Color.FromArgb("#2563EB"),
            ["InfoTexto"] = Color.FromArgb("#1E40AF"),
            ["InfoFondo"] = Color.FromArgb("#EAF1FE"),
            ["InfoBorde"] = Color.FromArgb("#C3D5FB"),
            ["BotonClaro"] = Color.FromArgb("#2563EB"),
            ["BotonClaroHover"] = Color.FromArgb("#1D4ED8"),
            ["BotonClaroTexto"] = Color.FromArgb("#FFFFFF"),
            ["BotonPrimario"] = Color.FromArgb("#2563EB"),
            ["BotonPrimarioHover"] = Color.FromArgb("#1D4ED8"),
            ["BotonPrimarioTexto"] = Color.FromArgb("#FFFFFF"),
            ["MenuActivo"] = Color.FromArgb("#EAF1FE"),
            ["MenuActivoBarra"] = Color.FromArgb("#2563EB"),
            ["TarjetaReservas"] = Color.FromArgb("#E1E8F2"),
            ["TarjetaReservasTexto"] = Color.FromArgb("#34465E"),
            ["TarjetaVentas"] = Color.FromArgb("#E8F5EC"),
            ["TarjetaVentasTexto"] = Color.FromArgb("#166534"),
            ["TarjetaEfectivo"] = Color.FromArgb("#15803D"),
            ["TarjetaEfectivoTexto"] = Color.FromArgb("#FFFFFF"),
            ["TarjetaYape"] = Color.FromArgb("#9117A0"),
            ["TarjetaYapeTexto"] = Color.FromArgb("#FFFFFF"),
            ["TarjetaPlin"] = Color.FromArgb("#E6F6F4"),
            ["TarjetaPlinTexto"] = Color.FromArgb("#0F766E"),
            ["TarjetaAdelantos"] = Color.FromArgb("#FEF4E2"),
            ["TarjetaAdelantosTexto"] = Color.FromArgb("#92400E"),
            ["BarraOcupacion"] = Color.FromArgb("#E4E6EA"),
            ["BarraOcupacionActiva"] = Color.FromArgb("#5A6F8C"),
            ["BotonOscuro"] = Color.FromArgb("#FFFFFF"),
            ["BotonOscuroHover"] = Color.FromArgb("#F1F2F4"),
            ["Seleccion"] = Color.FromArgb("#EAF1FE"),
            ["SeleccionBorde"] = Color.FromArgb("#2563EB")
        };

    private static readonly IReadOnlyDictionary<string, Color> PaletaOscura =
        new Dictionary<string, Color>
        {
            ["Fondo"] = Color.FromArgb("#0D0F13"),
            ["Superficie"] = Color.FromArgb("#161A21"),
            ["SuperficieElevada"] = Color.FromArgb("#1A1E25"),
            ["SuperficieActiva"] = Color.FromArgb("#22262E"),
            ["SuperficieHover"] = Color.FromArgb("#1E232B"),
            ["SuperficieAlterna"] = Color.FromArgb("#191D24"),
            ["Borde"] = Color.FromArgb("#2A2F38"),
            ["BordeControl"] = Color.FromArgb("#6C8CC4"),
            ["BordeControlHover"] = Color.FromArgb("#4C8DFF"),
            ["Campo"] = Color.FromArgb("#1B2B47"),
            ["CampoCompleto"] = Color.FromArgb("#0D0F13"),
            ["CampoCompletoBorde"] = Color.FromArgb("#4CA874"),
            ["Texto"] = Color.FromArgb("#F1F2F4"),
            ["TextoSuave"] = Color.FromArgb("#A9AFB9"),
            ["TextoTenue"] = Color.FromArgb("#646B76"),
            ["Acento"] = Color.FromArgb("#ED1C24"),
            ["AcentoFondo"] = Color.FromArgb("#2E0F11"),
            ["AcentoBorde"] = Color.FromArgb("#7F1D22"),
            ["Peligro"] = Color.FromArgb("#EF4444"),
            ["PeligroTexto"] = Color.FromArgb("#FCA5A5"),
            ["Error"] = Color.FromArgb("#FCA5A5"),
            ["Exito"] = Color.FromArgb("#86EFAC"),
            ["ExitoFondo"] = Color.FromArgb("#0F2A1A"),
            ["ExitoBorde"] = Color.FromArgb("#1F6B3D"),
            ["Advertencia"] = Color.FromArgb("#F59E0B"),
            ["AdvertenciaTexto"] = Color.FromArgb("#FCD38D"),
            ["AdvertenciaFondo"] = Color.FromArgb("#2D1F08"),
            ["AdvertenciaBorde"] = Color.FromArgb("#7A5312"),
            ["Info"] = Color.FromArgb("#3B82F6"),
            ["InfoTexto"] = Color.FromArgb("#93C5FD"),
            ["InfoFondo"] = Color.FromArgb("#0E1D36"),
            ["InfoBorde"] = Color.FromArgb("#1E4A8C"),
            ["BotonClaro"] = Color.FromArgb("#F1F2F4"),
            ["BotonClaroHover"] = Color.FromArgb("#FFFFFF"),
            ["BotonClaroTexto"] = Color.FromArgb("#16181D"),
            ["BotonPrimario"] = Color.FromArgb("#2563EB"),
            ["BotonPrimarioHover"] = Color.FromArgb("#1D4ED8"),
            ["BotonPrimarioTexto"] = Color.FromArgb("#FFFFFF"),
            ["MenuActivo"] = Color.FromArgb("#172554"),
            ["MenuActivoBarra"] = Color.FromArgb("#4C8DFF"),
            ["TarjetaReservas"] = Color.FromArgb("#1A2230"),
            ["TarjetaReservasTexto"] = Color.FromArgb("#B6C6DC"),
            ["TarjetaVentas"] = Color.FromArgb("#0F2A1A"),
            ["TarjetaVentasTexto"] = Color.FromArgb("#86EFAC"),
            ["TarjetaEfectivo"] = Color.FromArgb("#15803D"),
            ["TarjetaEfectivoTexto"] = Color.FromArgb("#FFFFFF"),
            ["TarjetaYape"] = Color.FromArgb("#9117A0"),
            ["TarjetaYapeTexto"] = Color.FromArgb("#FFFFFF"),
            ["TarjetaPlin"] = Color.FromArgb("#0B2A28"),
            ["TarjetaPlinTexto"] = Color.FromArgb("#2DD4BF"),
            ["TarjetaAdelantos"] = Color.FromArgb("#2D1F08"),
            ["TarjetaAdelantosTexto"] = Color.FromArgb("#FCD38D"),
            ["BarraOcupacion"] = Color.FromArgb("#262B33"),
            ["BarraOcupacionActiva"] = Color.FromArgb("#8AA0BE"),
            ["BotonOscuro"] = Color.FromArgb("#1A1E25"),
            ["BotonOscuroHover"] = Color.FromArgb("#1E232B"),
            ["Seleccion"] = Color.FromArgb("#172554"),
            ["SeleccionBorde"] = Color.FromArgb("#4C8DFF")
        };

    private Application? _aplicacion;

    public TemaServicio() => Actual = this;

    public static TemaServicio? Actual { get; private set; }

    public Tema? TemaElegido { get; private set; }

    public IReadOnlyDictionary<string, Color> PaletaActual { get; private set; } = PaletaOscura;

    public event EventHandler? TemaCambiado;

    public void Iniciar(Application aplicacion)
    {
        _aplicacion = aplicacion ?? throw new ArgumentNullException(nameof(aplicacion));
        _aplicacion.RequestedThemeChanged += AlCambiarTemaDelSistema;
        Aplicar(null);
    }

    public void Aplicar(Tema? tema)
    {
        TemaElegido = tema;

        if (_aplicacion is not null)
        {
            _aplicacion.UserAppTheme = tema switch
            {
                Tema.Claro => AppTheme.Light,
                Tema.Oscuro => AppTheme.Dark,
                _ => AppTheme.Unspecified
            };
        }

        AplicarPaleta();
    }

    public Color ColorDe(string clave) =>
        PaletaActual.TryGetValue(clave, out var color) ? color : Colors.Transparent;

    private void AlCambiarTemaDelSistema(
        object? remitente,
        AppThemeChangedEventArgs argumentos)
    {
        if (TemaElegido is null)
        {
            AplicarPaleta();
        }
    }

    private void AplicarPaleta()
    {
        if (_aplicacion is null)
        {
            return;
        }

        PaletaActual = _aplicacion.RequestedTheme == AppTheme.Dark
            ? PaletaOscura
            : PaletaClara;

        foreach (var color in PaletaActual)
        {
            _aplicacion.Resources[color.Key] = color.Value;
            ActualizarDiccionario(_aplicacion.Resources, color.Key, color.Value);
        }

        BarraDeTitulo.ActualizarTema();
        TemaCambiado?.Invoke(this, EventArgs.Empty);
    }

    private static void ActualizarDiccionario(
        ResourceDictionary diccionario,
        string clave,
        Color color)
    {
        if (diccionario.ContainsKey(clave))
        {
            diccionario[clave] = color;
        }

        foreach (var hijo in diccionario.MergedDictionaries)
        {
            ActualizarDiccionario(hijo, clave, color);
        }
    }
}
