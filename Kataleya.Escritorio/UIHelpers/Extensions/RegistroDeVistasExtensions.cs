using Kataleya.Escritorio.Features.Autenticacion.InicioDeSesion;
using Kataleya.Escritorio.Features.Bitacora;
using Kataleya.Escritorio.Features.Configuracion;
using Kataleya.Escritorio.Features.CuadreDeVentas;
using Kataleya.Escritorio.Features.DetalleDePasaje;
using Kataleya.Escritorio.Features.GestionDeUsuarios;
using Kataleya.Escritorio.Features.GestionDeUsuarios.CrearCuenta;
using Kataleya.Escritorio.Features.GestionDeUsuarios.RestablecerContrasena;
using Kataleya.Escritorio.Features.PanelPrincipal;
using Kataleya.Escritorio.Features.ListaDePasajes;
using Kataleya.Escritorio.Features.RegistroDePasaje;
using Kataleya.Escritorio.Features.RegistroDiferido;
using Kataleya.Escritorio.Features.SalidasDelDia;
using Kataleya.Escritorio.Features.Seguridad;
using Kataleya.Escritorio.Features.Turnos;
using Kataleya.Escritorio.Features.Conductores;
using Kataleya.Escritorio.Features.Liquidacion;
using Kataleya.Escritorio.Features.IngresosYEgresos;
using Kataleya.Escritorio.Features.CocheraYSanciones;
using Microsoft.Extensions.DependencyInjection;

namespace Kataleya.Escritorio.UIHelpers.Extensions;

public static class RegistroDeVistasExtensions
{
    public static IServiceCollection AgregarVistasDeKataleya(
        this IServiceCollection servicios)
    {
        servicios.AddTransient<InicioDeSesionViewModel>();
        servicios.AddTransient<InicioDeSesionPage>();
        servicios.AddTransient<PanelPrincipalViewModel>();
        servicios.AddTransient<PanelPrincipalPage>();
        servicios.AddTransient<RegistroDePasajeViewModel>();
        servicios.AddTransient<RegistroDePasajePage>();
        servicios.AddTransient<RegistroDeGrupoViewModel>();
        servicios.AddTransient<RegistroDeGrupoPage>();
        servicios.AddTransient<ListaDePasajesViewModel>();
        servicios.AddTransient<ListaDePasajesPage>();
        servicios.AddTransient<CuadreDeVentasViewModel>();
        servicios.AddTransient<CuadreDeVentasPage>();
        servicios.AddTransient<RegistroDiferidoPage>();
        servicios.AddTransient<BitacoraViewModel>();
        servicios.AddTransient<BitacoraPage>();
        servicios.AddTransient<ConfiguracionViewModel>();
        servicios.AddTransient<ConfiguracionPage>();
        servicios.AddTransient<DetalleDePasajeViewModel>();
        servicios.AddTransient<DetalleDePasajePage>();
        servicios.AddTransient<GestionDeUsuariosViewModel>();
        servicios.AddTransient<GestionDeUsuariosPage>();
        servicios.AddTransient<DialogoDeCuentaViewModel>();
        servicios.AddTransient<DialogoDeCuentaPage>();
        servicios.AddTransient<DialogoDeContrasenaViewModel>();
        servicios.AddTransient<DialogoDeContrasenaPage>();
        servicios.AddTransient<SalidasDelDiaViewModel>();
        servicios.AddTransient<SalidasDelDiaPage>();
        servicios.AddTransient<TurnosViewModel>();
        servicios.AddTransient<TurnosPage>();
        servicios.AddTransient<ConductoresViewModel>();
        servicios.AddTransient<ConductoresPage>();
        servicios.AddTransient<LiquidacionViewModel>();
        servicios.AddTransient<LiquidacionPage>();
        servicios.AddTransient<IngresosYEgresosViewModel>();
        servicios.AddTransient<IngresosYEgresosPage>();
        servicios.AddTransient<CocheraYSancionesViewModel>();
        servicios.AddTransient<CocheraYSancionesPage>();
        servicios.AddTransient<SeguridadViewModel>();
        servicios.AddTransient<SeguridadPage>();
        servicios.AddSingleton<AppShell>();

        return servicios;
    }
}
