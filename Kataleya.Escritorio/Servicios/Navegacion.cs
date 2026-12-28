using Kataleya.Contratos;
using Kataleya.Escritorio.Components.Layout;
using Kataleya.Escritorio.Features.Bitacora;
using Kataleya.Escritorio.Features.Configuracion;
using Kataleya.Escritorio.Features.CocheraYSanciones;
using Kataleya.Escritorio.Features.Conductores;
using Kataleya.Escritorio.Features.CuadreDeVentas;
using Kataleya.Escritorio.Features.DetalleDePasaje;
using Kataleya.Escritorio.Features.GestionDeUsuarios;
using Kataleya.Escritorio.Features.IngresosYEgresos;
using Kataleya.Escritorio.Features.Liquidacion;
using Kataleya.Escritorio.Features.ListaDePasajes;
using Kataleya.Escritorio.Features.PanelPrincipal;
using Kataleya.Escritorio.Features.RegistroDePasaje;
using Kataleya.Escritorio.Features.RegistroDiferido;
using Kataleya.Escritorio.Features.SalidasDelDia;
using Kataleya.Escritorio.Features.Seguridad;
using Kataleya.Escritorio.Features.Turnos;
using Microsoft.Extensions.DependencyInjection;

namespace Kataleya.Escritorio.Servicios;

public sealed class Navegacion : INavegacion
{
    private readonly IServiceProvider _servicios;

    public bool AdmiteConductor => false;

    public bool AdmiteSoporte => true;

    // Una sola navegación a la vez: con varios clics seguidos en el menú se encimaban las
    // animaciones de varias pantallas y el programa podía cerrarse.
    private static readonly SemaphoreSlim Ocupada = new(1, 1);

    // Si se elige otra pantalla mientras corre una transición, se va a la última elegida al terminar.
    private static Func<Task>? _pendiente;

    private static async Task EnTurnoAsync(Func<Task> ir)
    {
        if (!await Ocupada.WaitAsync(0))
        {
            _pendiente = ir;
            return;
        }

        try
        {
            await ir();

            while (Interlocked.Exchange(ref _pendiente, null) is { } siguiente)
            {
                await siguiente();
            }
        }
        finally
        {
            Ocupada.Release();
        }
    }

    public Navegacion(IServiceProvider servicios) =>
        _servicios = servicios ?? throw new ArgumentNullException(nameof(servicios));

    public Task IrAlPanelAsync() =>
        EnTurnoAsync(IrAlPanelSinTurnoAsync);

    private async Task IrAlPanelSinTurnoAsync()
    {
        var existente = Shell.Current.Navigation.NavigationStack
            .OfType<PanelPrincipalPage>()
            .LastOrDefault();

        if (existente is not null)
        {
            await LlevarAlTopeAsync(existente);
            return;
        }

        var pagina = _servicios.GetRequiredService<PanelPrincipalPage>();
        Preparar(pagina);

        await EntrarAsync(pagina);
    }

    public Task IrAOpcionAsync(string opcion) => opcion switch
    {
        "panel" => IrAlPanelAsync(),
        "registrar-pasaje" => IrARegistroDePasajeAsync(),
        "pasajes" => IrAListaDePasajesAsync(),
        "registro-diferido" => IrARegistroDiferidoAsync(),
        "salidas-del-dia" => NavegarAsync<SalidasDelDiaPage>(),
        "turnos" => NavegarAsync<TurnosPage>(),
        "conductores" => NavegarAsync<ConductoresPage>(),
        "cuadre-ventas" => IrACuadreDeVentasAsync(),
        "liquidacion" => NavegarAsync<LiquidacionPage>(),
        "ingresos-egresos" => NavegarAsync<IngresosYEgresosPage>(),
        "cochera-sanciones" => NavegarAsync<CocheraYSancionesPage>(),
        "bitacora" => IrABitacoraAsync(),
        "configuracion" => IrAConfiguracionAsync(),
        "seguridad" => NavegarAsync<SeguridadPage>(),
        _ => throw new ArgumentOutOfRangeException(nameof(opcion), opcion, "Opción del menú desconocida.")
    };
    public Task IrAlInicioDeSesionAsync() =>
        Shell.Current.Navigation.PopToRootAsync();

    public async Task IrAGestionDeUsuariosAsync()
    {
        var pagina = _servicios.GetRequiredService<GestionDeUsuariosPage>();
        Preparar(pagina);
        await Shell.Current.Navigation.PushAsync(pagina);
    }

    public Task IrARegistroDePasajeAsync() =>
        NavegarAsync<RegistroDePasajePage>();

    public Task IrARegistroDeGrupoAsync() =>
        NavegarAsync<RegistroDeGrupoPage>();

    public Task IrAListaDePasajesAsync() =>
        NavegarAsync<ListaDePasajesPage>();

    public Task IrACuadreDeVentasAsync() =>
        NavegarAsync<CuadreDeVentasPage>();

    public Task IrARegistroDiferidoAsync() =>
        NavegarAsync<RegistroDiferidoPage>();

    public Task IrABitacoraAsync() =>
        NavegarAsync<BitacoraPage>();

    public Task IrAConfiguracionAsync() =>
        NavegarAsync<ConfiguracionPage>();

    public async Task IrADetalleDePasajeAsync(long idPasaje, long? grupoId)
    {
        var pagina = _servicios.GetRequiredService<DetalleDePasajePage>();
        pagina.Preparar(idPasaje, grupoId);
        Preparar(pagina);
        await Shell.Current.Navigation.PushAsync(pagina);
    }

    /// <summary>Solo en la laptop: el celular modifica el pasaje en una hoja del detalle.</summary>
    public async Task IrAModificarPasajeAsync(DatosDePasaje pasaje, string estadoTexto, Action<string>? alGuardar)
    {
        var pagina = _servicios.GetRequiredService<RegistroDePasajePage>();
        pagina.PrepararModificacion(pasaje, estadoTexto, alGuardar);
        Preparar(pagina);
        await Shell.Current.Navigation.PushAsync(pagina);
    }

    public async Task IrAModificarGrupoAsync(long grupoId, Action<string>? alGuardar)
    {
        var pagina = _servicios.GetRequiredService<RegistroDeGrupoPage>();
        pagina.PrepararModificacion(grupoId, alGuardar);
        Preparar(pagina);
        await Shell.Current.Navigation.PushAsync(pagina);
    }

    private Task NavegarAsync<TPagina>() where TPagina : ContentPage =>
        EnTurnoAsync(NavegarSinTurnoAsync<TPagina>);

    private async Task NavegarSinTurnoAsync<TPagina>() where TPagina : ContentPage
    {
        var existente = Shell.Current.Navigation.NavigationStack
            .OfType<TPagina>()
            // «Registrar pasaje» abre un registro nuevo, no el pasaje o grupo que se está modificando.
            .LastOrDefault(abierta => abierta is not (
                RegistroDePasajePage { EsModificacion: true } or RegistroDeGrupoPage { EsModificacion: true }));

        if (existente is not null)
        {
            await LlevarAlTopeAsync(existente);
            return;
        }

        var pagina = _servicios.GetRequiredService<TPagina>();
        Preparar(pagina);
        await EntrarAsync(pagina);
    }

    // Cambiar de módulo desde el menú lateral es como cambiar de pestaña: la animación de Windows
    // (la pantalla que sube desde abajo) tardaba casi medio segundo y se sentía lenta. Ahora la
    // pantalla cambia al instante y su contenido aparece con un fundido corto.
    private const uint DuracionDelFundido = 120;

    private static async Task EntrarAsync(ContentPage pagina)
    {
        var contenido = pagina.Content;
        if (contenido is not null)
        {
            contenido.Opacity = 0;
        }

        try
        {
            await Shell.Current.Navigation.PushAsync(pagina, animated: false);
        }
        finally
        {
            await AparecerAsync(contenido);
        }
    }

    private static async Task AparecerAsync(VisualElement? contenido)
    {
        if (contenido is null)
        {
            return;
        }

        contenido.AbortAnimation("FadeTo");
        if (contenido.Opacity >= 1)
        {
            contenido.Opacity = 0;
        }

        await contenido.FadeToAsync(1, DuracionDelFundido, Easing.CubicOut);
        contenido.Opacity = 1;
    }

    // Las pantallas navegan con su propia barra lateral: el botón «atrás» de Shell
    // aparecía sobre el logo, así que se oculta en todas, como ya se hacía en el panel.
    private static void Preparar(ContentPage pagina)
    {
        Shell.SetBackButtonBehavior(pagina, new BackButtonBehavior
        {
            IsVisible = false,
            IsEnabled = false
        });
        LienzoEscalado.Adaptar(pagina);
    }

    /// <summary>
    /// Vuelve a una pantalla que ya está abierta más atrás (por ejemplo, de Registro diferido al
    /// Panel principal). Las pantallas de en medio se quitan sin animación y solo se ve el mismo
    /// fundido corto que al avanzar; antes se cerraban una por una, cada una con su animación, y
    /// el regreso se veía pesado.
    /// </summary>
    private static async Task LlevarAlTopeAsync(Page pagina)
    {
        var navegacion = Shell.Current.Navigation;
        var pila = navegacion.NavigationStack.ToList();
        var indice = pila.IndexOf(pagina);

        if (indice < 0 || indice == pila.Count - 1)
        {
            return;
        }

        for (var i = pila.Count - 2; i > indice; i--)
        {
            if (pila[i] is { } intermedia)
            {
                navegacion.RemovePage(intermedia);
            }
        }

        var contenido = (pagina as ContentPage)?.Content;
        if (contenido is not null)
        {
            contenido.Opacity = 0;
        }

        try
        {
            await navegacion.PopAsync(animated: false);
        }
        finally
        {
            await AparecerAsync(contenido);
        }
    }

    public Task VolverAsync() =>
        Shell.Current.Navigation.PopAsync();

    public Task CerrarModalAsync() =>
        Shell.Current.Navigation.PopModalAsync();
}
