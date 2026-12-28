using Kataleya.Contratos.Cuentas;
using Kataleya.Contratos.Session;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

public sealed class ServicioSesion
{
    private const string OperacionDeAcceso = "Iniciar sesión";

    // La columna admite 40 caracteres, y «Seguridad» lo busca por «se bloqueó por». La cuenta va en el registro.
    private const string OperacionDeBloqueo = "La cuenta se bloqueó por 5 intentos";

    private readonly IRepositorioUsuarios _repositorioUsuarios;
    private readonly IRepositorioAccesosFallidos _accesosFallidos;
    private readonly IRepositorioPreferencias _preferencias;
    private readonly ServicioBitacora _servicioBitacora;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IReloj _reloj;
    private readonly ContextoDeOperacion _contexto;

    public ServicioSesion(
        IRepositorioUsuarios repositorioUsuarios,
        IRepositorioAccesosFallidos accesosFallidos,
        IRepositorioPreferencias preferencias,
        ServicioBitacora servicioBitacora,
        IUnidadDeTrabajo unidadDeTrabajo,
        IReloj reloj,
        ContextoDeOperacion contexto)
    {
        _repositorioUsuarios = repositorioUsuarios ?? throw new ArgumentNullException(nameof(repositorioUsuarios));
        _accesosFallidos = accesosFallidos ?? throw new ArgumentNullException(nameof(accesosFallidos));
        _preferencias = preferencias ?? throw new ArgumentNullException(nameof(preferencias));
        _servicioBitacora = servicioBitacora ?? throw new ArgumentNullException(nameof(servicioBitacora));
        _unidadDeTrabajo = unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    public async Task<ResultadoDeInicioDeSesion> IniciarSesionAsync(
        string nombreUsuario,
        string contrasena,
        string direccionIp = "127.0.0.1")
    {
        var ip = string.IsNullOrWhiteSpace(direccionIp) ? "127.0.0.1" : direccionIp.Trim();
        var ahora = _reloj.Ahora;
        var usuario = await _repositorioUsuarios.BuscarPorNombreUsuarioAsync(nombreUsuario);

        if (usuario is null)
        {
            await _accesosFallidos.AgregarAsync(new AccesoFallido(null, ip));
            return Rechazo(MotivoDeRechazo.DatosIncorrectos);
        }

        if (usuario.EstaBloqueada(ahora))
        {
            await _accesosFallidos.AgregarAsync(new AccesoFallido(usuario, ip));
            return Rechazo(MotivoDeRechazo.CuentaBloqueada, usuario.FinBloqueo);
        }

        if (!usuario.VerificarContrasena(contrasena))
        {
            var estabaBloqueada = usuario.EstaBloqueada(ahora);
            usuario.RegistrarIntentoFallido(ahora);
            var seBloqueo = !estabaBloqueada && usuario.EstaBloqueada(ahora);

            await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
            {
                await _repositorioUsuarios.ActualizarAsync(usuario);
                await _accesosFallidos.AgregarAsync(new AccesoFallido(usuario, ip));

                if (seBloqueo)
                {
                    _contexto.Usuario = usuario;
                    await _servicioBitacora.RegistrarAsync(new MovimientoDeBitacora(
                        OperacionDeBloqueo,
                        null,
                        null,
                        null,
                        null));
                }
            });

            return usuario.EstaBloqueada(ahora)
                ? Rechazo(MotivoDeRechazo.CuentaBloqueada, usuario.FinBloqueo)
                : Rechazo(MotivoDeRechazo.DatosIncorrectos);
        }

        if (usuario.Estado == EstadoCuenta.Desactivada)
        {
            await _accesosFallidos.AgregarAsync(new AccesoFallido(usuario, ip));
            return Rechazo(MotivoDeRechazo.CuentaDesactivada);
        }

        usuario.RegistrarAccesoExitoso();
        _contexto.Usuario = usuario;

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            await _repositorioUsuarios.ActualizarAsync(usuario);
            await _servicioBitacora.RegistrarAsync(new MovimientoDeBitacora(
                OperacionDeAcceso,
                null,
                null,
                null,
                null));
        });

        return new ResultadoDeInicioDeSesion
        {
            Cuenta = new DatosDeCuenta
            {
                Id = usuario.Id,
                NombrePersona = usuario.NombrePersona,
                NombreUsuario = usuario.NombreUsuario,
                Rol = usuario.Rol.Nombre,
                Sede = usuario.Sede.Nombre,
                Estado = usuario.Estado,
                FinBloqueo = usuario.FinBloqueo,
                PuedeDesactivarse = usuario.PuedeDesactivarse(),
                Tema = (await _preferencias.BuscarAsync(usuario.Id))?.Tema
            }
        };
    }

    private static ResultadoDeInicioDeSesion Rechazo(MotivoDeRechazo motivo, DateTime? finBloqueo = null) =>
        new()
        {
            Rechazo = motivo,
            FinBloqueo = finBloqueo
        };
}
