using Kataleya.Movil.Features.Bitacora;
using Kataleya.Movil.Features.Conductor;
using Kataleya.Movil.Features.Configuracion;
using Kataleya.Movil.Features.CuadreDeVentas;
using Kataleya.Movil.Features.InicioDeSesion;
using Kataleya.Movil.Features.ListaDePasajes;
using Kataleya.Movil.Features.PanelPrincipal;
using Kataleya.Movil.Features.RegistroDePasaje;
using Kataleya.Movil.Features.RegistroDiferido;
using Kataleya.Movil.Features.Salidas;
using Microsoft.Extensions.DependencyInjection;

namespace Kataleya.Movil;

/// <summary>
/// El inicio de sesión y, después de ingresar, los módulos de la barra inferior. Cada módulo es
/// una sección de Shell que se crea la primera vez que se abre y luego solo se muestra u oculta:
/// antes cada cambio creaba la pantalla de nuevo y, mientras Android la armaba, se veía la
/// pantalla vacía (blanca en el tema claro, oscura en el oscuro).
/// </summary>
public partial class AppShell : Shell
{
    // Los módulos de la barra inferior y de «Más opciones», en el orden de la barra.
    private static readonly Type[] Modulos =
    [
        typeof(PanelPrincipalPage),
        typeof(RegistroDePasajePage),
        typeof(RegistroDeGrupoPage),
        typeof(ListaDePasajesPage),
        typeof(CuadreDeVentasPage),
        typeof(RegistroDiferidoPage),
        typeof(BitacoraPage),
        typeof(ConfiguracionPage),
        typeof(SalidasDelDiaPage),
        typeof(TurnosPage),
        typeof(ConductoresPage),
        typeof(LiquidacionPage),
        typeof(IngresosYEgresosPage),
        typeof(CocheraYSancionesPage),
        typeof(InicioDelConductorPage),
        typeof(MisSalidasPage)
    ];

    private readonly IServiceProvider _servicios;
    private readonly ShellItem _inicioDeSesion;
    private TabBar? _modulos;
    private readonly Dictionary<Type, Tab> _secciones = [];

    public AppShell(InicioDeSesionPage inicio, IServiceProvider servicios)
    {
        InitializeComponent();
        _servicios = servicios;
        ContenidoInicial.Content = inicio;
        _inicioDeSesion = Items[0];
    }

    /// <summary>
    /// Muestra un módulo sin animación. Si el módulo de donde se sale tenía algo abierto encima
    /// (p. ej., el detalle de un pasaje), se cierra después, ya sin verse.
    /// </summary>
    public async Task MostrarModuloAsync(Type pagina)
    {
        _modulos ??= CrearModulos();

        if (!Items.Contains(_modulos))
        {
            Items.Add(_modulos);
        }

        var destino = _secciones[pagina];
        var anterior = CurrentItem == _modulos ? _modulos.CurrentItem : null;

        if (CurrentItem != _modulos)
        {
            CurrentItem = _modulos;
        }

        if (_modulos.CurrentItem != destino)
        {
            _modulos.CurrentItem = destino;
        }

        var cerrar = ReferenceEquals(anterior, destino) ? destino : anterior;
        if (cerrar is not null && cerrar.Navigation.NavigationStack.Count > 1)
        {
            await cerrar.Navigation.PopToRootAsync(false);
        }
    }

    /// <summary>
    /// Vuelve al inicio de sesión y descarta los módulos: quien ingrese después empieza con
    /// pantallas nuevas, sin datos de la cuenta anterior.
    /// </summary>
    public Task VolverAlInicioDeSesionAsync()
    {
        CurrentItem = _inicioDeSesion;

        if (_modulos is { } modulos)
        {
            _modulos = null;
            _secciones.Clear();
            Items.Remove(modulos);
        }

        return Task.CompletedTask;
    }

    private TabBar CrearModulos()
    {
        // La barra de pestañas de Shell no se ve: cada pantalla tiene su propia barra inferior.
        var modulos = new TabBar { Route = "modulos" };
        SetTabBarIsVisible(modulos, false);

        foreach (var tipo in Modulos)
        {
            var contenido = new ShellContent
            {
                Route = tipo.Name,
                ContentTemplate = new DataTemplate(() => _servicios.GetRequiredService(tipo))
            };

            var seccion = new Tab { Route = "seccion" + tipo.Name };
            seccion.Items.Add(contenido);
            SetTabBarIsVisible(seccion, false);
            modulos.Items.Add(seccion);
            _secciones[tipo] = seccion;
        }

        return modulos;
    }
}
