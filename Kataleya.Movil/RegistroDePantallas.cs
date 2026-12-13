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
        servicios.AddSingleton<AppShell>();
        return servicios;
    }
}
