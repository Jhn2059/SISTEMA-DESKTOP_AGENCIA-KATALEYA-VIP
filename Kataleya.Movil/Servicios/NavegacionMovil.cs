using Kataleya.Escritorio.Servicios;
using Kataleya.Movil.Features.Bitacora;
using Kataleya.Movil.Features.Conductor;
using Kataleya.Movil.Features.Configuracion;
using Kataleya.Movil.Features.CuadreDeVentas;
using Kataleya.Movil.Features.DetalleDePasaje;
using Kataleya.Movil.Features.ListaDePasajes;
using Kataleya.Movil.Features.PanelPrincipal;
using Kataleya.Movil.Features.RegistroDePasaje;
using Kataleya.Movil.Features.RegistroDiferido;
using Kataleya.Movil.Features.Salidas;
using Microsoft.Extensions.DependencyInjection;

namespace Kataleya.Movil.Servicios;

/// <summary>
/// Navegación del celular (Figura 94): primero el inicio de sesión; después, los módulos de la
/// barra inferior (Panel, Registrar, Pasajes, Cuadre o uno de «Más opciones»), que se cambian
/// como pestañas, al instante y sin animación (ver <see cref="AppShell"/>). El detalle del pasaje
/// se abre encima del módulo y «atrás» vuelve a él.
/// </summary>
public sealed class NavegacionMovil : INavegacion
{
    private readonly IServiceProvider _servicios;

    public NavegacionMovil(IServiceProvider servicios) =>
        _servicios = servicios ?? throw new ArgumentNullException(nameof(servicios));

    private static INavigation Pila => Shell.Current.Navigation;

    private static AppShell Contenedor => (AppShell)Shell.Current;

    public bool AdmiteConductor => true;

    public bool AdmiteSoporte => false;

    public Task IrAOpcionAsync(string opcion) => opcion switch
    {
        "inicio-conductor" => IrAPrincipalAsync<InicioDelConductorPage>(),
        "mis-salidas" => IrAPrincipalAsync<MisSalidasPage>(),
        "registrar-pasaje" => IrARegistroDePasajeAsync(),
        "pasajes" => IrAListaDePasajesAsync(),
        "registro-diferido" => IrARegistroDiferidoAsync(),
        "salidas-del-dia" => IrAPrincipalAsync<SalidasDelDiaPage>(),
        "turnos" => IrAPrincipalAsync<TurnosPage>(),
        "conductores" => IrAPrincipalAsync<ConductoresPage>(),
        "cuadre-ventas" => IrACuadreDeVentasAsync(),
        "liquidacion" => IrAPrincipalAsync<LiquidacionPage>(),
        "ingresos-egresos" => IrAPrincipalAsync<IngresosYEgresosPage>(),
        "cochera-sanciones" => IrAPrincipalAsync<CocheraYSancionesPage>(),
        "bitacora" => IrABitacoraAsync(),
        "configuracion" => IrAConfiguracionAsync(),
        _ => IrAlPanelAsync()
    };

    public Task IrAlPanelAsync() => IrAPrincipalAsync<PanelPrincipalPage>();

    public Task IrAlInicioDeSesionAsync() => Contenedor.VolverAlInicioDeSesionAsync();

    // En el celular, las cuentas de usuario son una pestaña de Configuración.
    public Task IrAGestionDeUsuariosAsync() => IrAPrincipalAsync<ConfiguracionPage>();

    public Task IrARegistroDePasajeAsync() => IrAPrincipalAsync<RegistroDePasajePage>();

    public Task IrARegistroDeGrupoAsync() => IrAPrincipalAsync<RegistroDeGrupoPage>();

    public Task IrAListaDePasajesAsync() => IrAPrincipalAsync<ListaDePasajesPage>();

    public Task IrACuadreDeVentasAsync() => IrAPrincipalAsync<CuadreDeVentasPage>();

    public Task IrARegistroDiferidoAsync() => IrAPrincipalAsync<RegistroDiferidoPage>();

    public Task IrABitacoraAsync() => IrAPrincipalAsync<BitacoraPage>();

    public Task IrAConfiguracionAsync() => IrAPrincipalAsync<ConfiguracionPage>();

    public async Task IrADetalleDePasajeAsync(long idPasaje, long? grupoId)
    {
        var pagina = _servicios.GetRequiredService<DetalleDePasajePage>();
        pagina.Preparar(idPasaje, grupoId);
        await Pila.PushAsync(pagina);
    }

    public async Task IrAModificarGrupoAsync(long grupoId, Action<string>? alGuardar)
    {
        var pagina = _servicios.GetRequiredService<RegistroDeGrupoPage>();
        pagina.PrepararModificacion(grupoId, alGuardar);
        await Pila.PushAsync(pagina);
    }

    // Desde una pantalla de «Más opciones» no hay otra debajo: se vuelve al inicio del Administrador.
    public Task VolverAsync() =>
        Pila.NavigationStack.Count > 1
            ? Pila.PopAsync()
            : ServiciosMovil.Obtener<Kataleya.Cliente.ClienteApi>().EsAdministrador ? IrAlPanelAsync() : Task.CompletedTask;

    public Task CerrarModalAsync() =>
        Pila.ModalStack.Count > 0 ? Pila.PopModalAsync() : Task.CompletedTask;

    private static Task IrAPrincipalAsync<TPagina>() where TPagina : Page =>
        Contenedor.MostrarModuloAsync(typeof(TPagina));
}
