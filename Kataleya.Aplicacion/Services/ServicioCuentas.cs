using System.Text.Json;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Contratos.Cuentas;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

public sealed class ServicioCuentas
{
    private const string OperacionCrear = "Crear cuenta";
    private const string OperacionEditar = "Editar cuenta";
    private const string OperacionDesactivar = "Desactivar cuenta";
    private const string OperacionReactivar = "Reactivar cuenta";
    private const string OperacionDesbloquear = "Desbloquear cuenta";
    private const string OperacionRestablecer = "Restablecer contraseña";

    private readonly IRepositorioUsuarios _usuarios;
    private readonly IRepositorioCatalogos _catalogos;
    private readonly IRepositorioPreferencias _preferencias;
    private readonly IRepositorioConductores _conductores;
    private readonly ServicioBitacora _bitacora;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly ContextoDeOperacion _contexto;

    public ServicioCuentas(
        IRepositorioUsuarios usuarios,
        IRepositorioCatalogos catalogos,
        IRepositorioPreferencias preferencias,
        IRepositorioConductores conductores,
        ServicioBitacora bitacora,
        IUnidadDeTrabajo unidadDeTrabajo,
        ContextoDeOperacion contexto)
    {
        _usuarios = usuarios ?? throw new ArgumentNullException(nameof(usuarios));
        _catalogos = catalogos ?? throw new ArgumentNullException(nameof(catalogos));
        _preferencias = preferencias ?? throw new ArgumentNullException(nameof(preferencias));
        _conductores = conductores ?? throw new ArgumentNullException(nameof(conductores));
        _bitacora = bitacora ?? throw new ArgumentNullException(nameof(bitacora));
        _unidadDeTrabajo = unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    public Task<IReadOnlyList<Usuario>> ListarAsync() =>
        _usuarios.ListarAsync();

    public Task<Usuario?> ObtenerAsync(int id) =>
        _usuarios.BuscarPorIdAsync(id);

    public async Task<Usuario> CrearCuentaAsync(SolicitudDeCuenta solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var nombre = solicitud.NombrePersona?.Trim() ?? string.Empty;
        var nombreUsuario = solicitud.NombreUsuario?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(nombre))
        {
            throw new ReglaDeNegocioException("Escriba el nombre.", "nombre");
        }

        if (string.IsNullOrWhiteSpace(nombreUsuario))
        {
            throw new ReglaDeNegocioException("Escriba el nombre de usuario.", "nombreUsuario");
        }

        if (nombre.Length > Usuario.LongitudMaximaDelNombre)
        {
            throw new ReglaDeNegocioException(
                $"El nombre no puede superar los {Usuario.LongitudMaximaDelNombre} caracteres.",
                "nombre");
        }

        if (nombreUsuario.Length > Usuario.LongitudMaximaDelNombreUsuario)
        {
            throw new ReglaDeNegocioException(
                $"El nombre de usuario no puede superar los {Usuario.LongitudMaximaDelNombreUsuario} caracteres.",
                "nombreUsuario");
        }

        if (string.IsNullOrWhiteSpace(solicitud.ContrasenaInicial) ||
            solicitud.ContrasenaInicial.Length < Usuario.LongitudMinimaDeContrasena)
        {
            throw new ReglaDeNegocioException(
                $"La contraseña debe tener al menos {Usuario.LongitudMinimaDeContrasena} caracteres.",
                "contrasenaInicial");
        }

        if (await YaSeRegistroAsync())
        {
            return await _usuarios.BuscarPorNombreUsuarioAsync(nombreUsuario)
                ?? throw new InvalidOperationException(
                    "La operación ya se registró, pero no se encontró la cuenta creada.");
        }

        if (await _usuarios.ExisteNombreUsuarioAsync(nombreUsuario))
        {
            throw new ReglaDeNegocioException(
                "Ese nombre de usuario ya existe.",
                "nombreUsuario");
        }

        var rol = await _catalogos.BuscarRolAsync(solicitud.IdRol)
            ?? throw new ReglaDeNegocioException("Elija un rol válido.", "idRol");
        var sede = await _catalogos.BuscarSedeAsync(solicitud.IdSede)
            ?? throw new ReglaDeNegocioException("Elija una sede válida.", "idSede");

        Conductor? conductor = null;
        if (string.Equals(rol.Nombre, "Conductor", StringComparison.OrdinalIgnoreCase))
        {
            if (solicitud.IdConductor is not int conductorId || conductorId <= 0)
            {
                throw new ReglaDeNegocioException(
                    "Elija el conductor de la cuenta.",
                    "idConductor");
            }

            conductor = await _conductores.BuscarAsync(conductorId)
                ?? throw new ReglaDeNegocioException(
                    "Elija un conductor válido.",
                    "idConductor");
            if (conductor.Estado == EstadoConductor.Retirado)
            {
                throw new ReglaDeNegocioException(
                    "El conductor está retirado.",
                    "idConductor");
            }

            if (conductor.UsuarioId is not null)
            {
                throw new ReglaDeNegocioException(
                    "Ese conductor ya tiene una cuenta.",
                    "idConductor");
            }
        }
        else if (solicitud.IdConductor is not null)
        {
            throw new ReglaDeNegocioException(
                "Solo la cuenta de un conductor se vincula a un conductor.",
                "idConductor");
        }

        var usuario = new Usuario(solicitud, rol, sede);

        Usuario? creada = null;

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            await _usuarios.AgregarAsync(usuario);
            creada = await _usuarios.BuscarPorNombreUsuarioAsync(nombreUsuario);
            var cuenta = creada ?? usuario;

            if (conductor is not null)
            {
                conductor.VincularCuenta(cuenta.Id);
                await _conductores.ActualizarAsync(conductor);
            }

            await RegistrarBitacoraAsync(
                OperacionCrear,
                cuenta.Id,
                null,
                Serializar(cuenta));
        });

        return creada
            ?? await _usuarios.BuscarPorNombreUsuarioAsync(nombreUsuario)
            ?? throw new InvalidOperationException("No se encontró la cuenta recién creada.");
    }

    public async Task<Usuario> EditarCuentaAsync(
        Usuario usuario,
        CambiosDeCuenta cambios)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        ArgumentNullException.ThrowIfNull(cambios);

        var nombre = cambios.NombrePersona?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(nombre))
        {
            throw new ReglaDeNegocioException("Escriba el nombre.", "nombre");
        }

        if (nombre.Length > Usuario.LongitudMaximaDelNombre)
        {
            throw new ReglaDeNegocioException(
                $"El nombre no puede superar los {Usuario.LongitudMaximaDelNombre} caracteres.",
                "nombre");
        }

        var rol = await _catalogos.BuscarRolAsync(cambios.IdRol)
            ?? throw new ReglaDeNegocioException("Elija un rol válido.", "idRol");

        if (usuario.EsCuentaPrincipal &&
            !string.Equals(rol.Nombre, "Administrador", StringComparison.OrdinalIgnoreCase))
        {
            throw new ReglaDeNegocioException(
                "La cuenta de la administradora conserva el rol Administrador.",
                "idRol");
        }

        if (await YaSeRegistroAsync())
        {
            return await _usuarios.BuscarPorIdAsync(usuario.Id) ?? usuario;
        }

        var eraConductor = EsRolConductor(usuario.Rol);
        if (EsRolConductor(rol) && !eraConductor)
        {
            throw new ReglaDeNegocioException(
                "Para dar acceso a un conductor, cree una cuenta nueva y elija al conductor.",
                "idRol");
        }

        var conductor = eraConductor && !EsRolConductor(rol)
            ? await _conductores.BuscarPorUsuarioAsync(usuario.Id)
            : null;
        var anterior = Serializar(usuario);
        usuario.Editar(nombre, rol);

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            await _usuarios.ActualizarAsync(usuario);
            if (conductor is not null)
            {
                conductor.DesvincularCuenta();
                await _conductores.ActualizarAsync(conductor);
            }

            await RegistrarBitacoraAsync(
                OperacionEditar,
                usuario.Id,
                anterior,
                Serializar(usuario));
        });

        return await _usuarios.BuscarPorIdAsync(usuario.Id) ?? usuario;
    }

    public async Task DesactivarAsync(Usuario usuario)
    {
        ArgumentNullException.ThrowIfNull(usuario);

        if (!usuario.PuedeDesactivarse())
        {
            throw new ReglaDeNegocioException(
                "La cuenta de la administradora no puede desactivarse.",
                "cuenta");
        }

        if (await YaSeRegistroAsync() || usuario.Estado == EstadoCuenta.Desactivada)
        {
            return;
        }

        var anterior = Serializar(usuario);
        usuario.Desactivar();

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            await _usuarios.ActualizarAsync(usuario);
            await RegistrarBitacoraAsync(
                OperacionDesactivar,
                usuario.Id,
                anterior,
                Serializar(usuario));
        });
    }

    public async Task ReactivarAsync(Usuario usuario)
    {
        ArgumentNullException.ThrowIfNull(usuario);

        if (await YaSeRegistroAsync())
        {
            return;
        }

        if (usuario.Estado != EstadoCuenta.Desactivada)
        {
            throw new ReglaDeNegocioException("La cuenta no está desactivada.", "cuenta");
        }

        var anterior = Serializar(usuario);
        usuario.Reactivar();

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            await _usuarios.ActualizarAsync(usuario);
            await RegistrarBitacoraAsync(
                OperacionReactivar,
                usuario.Id,
                anterior,
                Serializar(usuario));
        });
    }

    public async Task DesbloquearAsync(Usuario usuario)
    {
        ArgumentNullException.ThrowIfNull(usuario);

        if (await YaSeRegistroAsync())
        {
            return;
        }

        if (usuario.Estado == EstadoCuenta.Desactivada)
        {
            throw new ReglaDeNegocioException(
                "La cuenta está desactivada; primero reactívela.",
                "cuenta");
        }

        if (usuario.Estado != EstadoCuenta.Bloqueada)
        {
            return;
        }

        var anterior = Serializar(usuario);
        usuario.Desbloquear();

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            await _usuarios.ActualizarAsync(usuario);
            await RegistrarBitacoraAsync(
                OperacionDesbloquear,
                usuario.Id,
                anterior,
                Serializar(usuario));
        });
    }

    public async Task RestablecerContrasenaAsync(Usuario usuario, string contrasenaNueva)
    {
        ArgumentNullException.ThrowIfNull(usuario);

        if (string.IsNullOrWhiteSpace(contrasenaNueva) ||
            contrasenaNueva.Length < Usuario.LongitudMinimaDeContrasena)
        {
            throw new ReglaDeNegocioException(
                $"La contraseña debe tener al menos {Usuario.LongitudMinimaDeContrasena} caracteres.",
                "contrasenaNueva");
        }

        if (await YaSeRegistroAsync())
        {
            return;
        }

        usuario.FijarContrasena(contrasenaNueva);

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            await _usuarios.ActualizarAsync(usuario);
            await RegistrarBitacoraAsync(
                OperacionRestablecer,
                usuario.Id,
                null,
                Serializar(usuario));
        });
    }

    // CDU-20: cada cuenta guarda su tema; lo usa al iniciar sesión en cualquier laptop.
    public async Task ElegirTemaAsync(Tema tema)
    {
        var preferencias = await _preferencias.BuscarAsync(_contexto.Usuario.Id)
            ?? new Preferencias(_contexto.Usuario.Id, tema);

        preferencias.ElegirTema(tema);
        await _preferencias.GuardarAsync(preferencias);
    }

    private static bool EsRolConductor(Rol rol) =>
        string.Equals(rol.Nombre, "Conductor", StringComparison.OrdinalIgnoreCase);

    private async Task<bool> YaSeRegistroAsync() =>
        _contexto.ClaveDeOperacion is Guid clave &&
        await _bitacora.ExisteAsync(clave);

    private Task RegistrarBitacoraAsync(
        string operacion,
        int? cuentaAfectadaId,
        string? anterior,
        string? nuevo) =>
        _bitacora.RegistrarAsync(new MovimientoDeBitacora(
            operacion,
            null,
            cuentaAfectadaId,
            anterior,
            nuevo));

    private static string Serializar(Usuario usuario) =>
        JsonSerializer.Serialize(new
        {
            usuario.Id,
            usuario.NombrePersona,
            usuario.NombreUsuario,
            Rol = usuario.Rol.Nombre,
            Sede = usuario.Sede.Nombre,
            Estado = usuario.Estado.ToString(),
            usuario.EsCuentaPrincipal,
            usuario.FinBloqueo
        });
}
