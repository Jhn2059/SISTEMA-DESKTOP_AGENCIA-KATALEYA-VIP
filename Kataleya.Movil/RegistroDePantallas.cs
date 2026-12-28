using Kataleya.Escritorio.Features.Autenticacion.InicioDeSesion;
using Kataleya.Escritorio.Features.Bitacora;
using Kataleya.Escritorio.Features.Configuracion;
using Kataleya.Escritorio.Features.CuadreDeVentas;
using Kataleya.Escritorio.Features.DetalleDePasaje;
using Kataleya.Escritorio.Features.GestionDeUsuarios;
using Kataleya.Escritorio.Features.GestionDeUsuarios.CrearCuenta;
using Kataleya.Escritorio.Features.GestionDeUsuarios.RestablecerContrasena;
using Kataleya.Escritorio.Features.ListaDePasajes;
using Kataleya.Escritorio.Features.PanelPrincipal;
using Kataleya.Escritorio.Features.RegistroDePasaje;
using Microsoft.Extensions.DependencyInjection;

namespace Kataleya.Movil;

/// <summary>
/// Pantallas del celular con los mismos modelos de vista que la laptop (mismas funciones y
/// permisos por rol). Todo es transitorio, como en la laptop, salvo el Shell.
/// </summary>
public static class RegistroDePantallas
{
    public static IServiceCollection AgregarPantallasDelCelular(this IServiceCollection servicios)
    {
        servicios.AddTransient<InicioDeSesionViewModel>();
        servicios.AddTransient<Features.InicioDeSesion.InicioDeSesionPage>();
        servicios.AddTransient<PanelPrincipalViewModel>();
        servicios.AddTransient<Features.PanelPrincipal.PanelPrincipalPage>();
        servicios.AddTransient<RegistroDePasajeViewModel>();
        servicios.AddTransient<Features.RegistroDePasaje.RegistroDePasajePage>();
        servicios.AddTransient<RegistroDeGrupoViewModel>();
        servicios.AddTransient<Features.RegistroDePasaje.RegistroDeGrupoPage>();
        servicios.AddTransient<ListaDePasajesViewModel>();
        servicios.AddTransient<Features.ListaDePasajes.ListaDePasajesPage>();
        servicios.AddTransient<CuadreDeVentasViewModel>();
        servicios.AddTransient<Features.CuadreDeVentas.CuadreDeVentasPage>();
        servicios.AddTransient<Features.RegistroDiferido.RegistroDiferidoPage>();
        servicios.AddTransient<BitacoraViewModel>();
        servicios.AddTransient<Features.Bitacora.BitacoraPage>();
        servicios.AddTransient<ConfiguracionViewModel>();
        servicios.AddTransient<Features.Configuracion.ConfiguracionPage>();
        servicios.AddTransient<DetalleDePasajeViewModel>();
        servicios.AddTransient<Features.DetalleDePasaje.DetalleDePasajePage>();
        servicios.AddTransient<GestionDeUsuariosViewModel>();
        servicios.AddTransient<DialogoDeCuentaViewModel>();
        servicios.AddTransient<Features.Cuentas.DialogoDeCuentaPage>();
        servicios.AddTransient<DialogoDeContrasenaViewModel>();
        servicios.AddTransient<Features.Cuentas.DialogoDeContrasenaPage>();
        servicios.AddTransient<Kataleya.Escritorio.Features.SalidasDelDia.SalidasDelDiaViewModel>();
        servicios.AddTransient<Features.Salidas.SalidasDelDiaPage>();
        servicios.AddTransient<Kataleya.Escritorio.Features.Turnos.TurnosViewModel>();
        servicios.AddTransient<Features.Salidas.TurnosPage>();
        servicios.AddTransient<Kataleya.Escritorio.Features.Conductores.ConductoresViewModel>();
        servicios.AddTransient<Features.Salidas.ConductoresPage>();
        servicios.AddTransient<Kataleya.Escritorio.Features.Liquidacion.LiquidacionViewModel>();
        servicios.AddTransient<Features.Salidas.LiquidacionPage>();
        servicios.AddTransient<Kataleya.Escritorio.Features.IngresosYEgresos.IngresosYEgresosViewModel>();
        servicios.AddTransient<Features.Salidas.IngresosYEgresosPage>();
        servicios.AddTransient<Kataleya.Escritorio.Features.CocheraYSanciones.CocheraYSancionesViewModel>();
        servicios.AddTransient<Features.Salidas.CocheraYSancionesPage>();
        servicios.AddTransient<Features.Conductor.InicioDelConductorViewModel>();
        servicios.AddTransient<Features.Conductor.InicioDelConductorPage>();
        servicios.AddTransient<Features.Conductor.MisSalidasViewModel>();
        servicios.AddTransient<Features.Conductor.MisSalidasPage>();
        servicios.AddSingleton<AppShell>();
        return servicios;
    }
}
