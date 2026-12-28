using Kataleya.Aplicacion;
using Kataleya.Aplicacion.Services;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Pruebas;

internal sealed class RepositorioUsuariosFalso : IRepositorioUsuarios
{
    private readonly List<Usuario> _usuarios = [];

    public IReadOnlyList<Usuario> Todos => _usuarios;

    public void Sembrar(Usuario usuario) =>
        _usuarios.Add(usuario);

    public Task<Usuario?> BuscarPorNombreUsuarioAsync(string nombreUsuario) =>
        Task.FromResult(_usuarios.FirstOrDefault(usuario =>
            usuario.NombreUsuario.Equals(nombreUsuario, StringComparison.OrdinalIgnoreCase)));

    public Task<Usuario?> BuscarPorIdAsync(int id) =>
        Task.FromResult(_usuarios.FirstOrDefault(usuario => usuario.Id == id));

    public Task<IReadOnlyList<Usuario>> ListarAsync() =>
        Task.FromResult<IReadOnlyList<Usuario>>(_usuarios.ToList());

    public Task<bool> ExisteNombreUsuarioAsync(string nombreUsuario) =>
        Task.FromResult(_usuarios.Any(usuario =>
            usuario.NombreUsuario.Equals(nombreUsuario, StringComparison.OrdinalIgnoreCase)));

    public Task AgregarAsync(Usuario usuario)
    {
        var siguienteId = _usuarios.Count == 0 ? 1 : _usuarios.Max(item => item.Id) + 1;

        _usuarios.Add(Usuario.Reconstruir(new UsuarioGuardado(
            siguienteId,
            usuario.NombrePersona,
            usuario.NombreUsuario,
            usuario.ResumenContrasena,
            usuario.Sal,
            usuario.EsCuentaPrincipal,
            new RolGuardado(usuario.Rol.Id, usuario.Rol.Nombre),
            new SedeGuardada(usuario.Sede.Id, usuario.Sede.Nombre),
            usuario.Estado,
            usuario.CantidadDeIntentosFallidos,
            usuario.FinBloqueo)));

        return Task.CompletedTask;
    }

    public Task ActualizarAsync(Usuario usuario) =>
        Task.CompletedTask;
}

internal sealed class RepositorioCatalogosFalso : IRepositorioCatalogos
{
    public List<Rol> Roles { get; } =
    [
        new(1, "Administrador"),
        new(2, "Vendedor"),
        new(3, "Conductor")
    ];

    public List<Sede> Sedes { get; } =
    [
        new(1, "Central")
    ];

    public Task<IReadOnlyList<Rol>> ListarRolesAsync() =>
        Task.FromResult<IReadOnlyList<Rol>>(Roles);

    public Task<IReadOnlyList<Sede>> ListarSedesAsync() =>
        Task.FromResult<IReadOnlyList<Sede>>(Sedes);

    public Task<Rol?> BuscarRolAsync(short id) =>
        Task.FromResult(Roles.FirstOrDefault(rol => rol.Id == id));

    public Task<Sede?> BuscarSedeAsync(short id) =>
        Task.FromResult(Sedes.FirstOrDefault(sede => sede.Id == id));
}

internal sealed class RepositorioBitacoraFalso : IRepositorioBitacora
{
    public List<RegistroDeBitacora> Registros { get; } = [];

    public Task AgregarAsync(RegistroDeBitacora registro)
    {
        // Como en la base: registro_bitacora.operacion es varchar(40).
        Assert.True(registro.Operacion.Length <= 40, $"«{registro.Operacion}» no cabe en la bitácora.");
        Registros.Add(registro);
        return Task.CompletedTask;
    }

    public Task<bool> ExisteClaveAsync(Guid clave) =>
        Task.FromResult(Registros.Any(registro => registro.ClaveDeOperacion == clave));

    public Task<IReadOnlyList<RegistroDeBitacora>> ListarAsync(
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo,
        int? usuarioId,
        int pagina = 1,
        long? pasajeId = null)
    {
        IReadOnlyList<RegistroDeBitacora> resultado = Registros
            .Where(registro =>
                registro.FechaHora >= desdeUtc &&
                registro.FechaHora < hastaUtcExclusivo &&
                (usuarioId is null || registro.Usuario.Id == usuarioId) &&
                (pasajeId is null || registro.PasajeId == pasajeId))
            .OrderByDescending(registro => registro.FechaHora)
            .ThenByDescending(registro => registro.Id)
            .Skip((Math.Max(1, pagina) - 1) * 50)
            .Take(50)
            .ToList();

        return Task.FromResult(resultado);
    }

    public Task<IReadOnlyList<RegistroDeBitacora>> BuscarBloqueosAsync(
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo)
    {
        IReadOnlyList<RegistroDeBitacora> resultado = Registros
            .Where(r =>
                r.FechaHora >= desdeUtc &&
                r.FechaHora < hastaUtcExclusivo &&
                r.Operacion.Contains("se bloqueó por", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(r => r.FechaHora)
            .ThenByDescending(r => r.Id)
            .ToList();

        return Task.FromResult(resultado);
    }

    public Task<IReadOnlyList<RegistroDeBitacora>> ListarHistoriaDeAsync(
        IReadOnlyCollection<long> pasajeIds)
    {
        IReadOnlyList<RegistroDeBitacora> resultado = Registros
            .Where(r => r.PasajeId is long id && pasajeIds.Contains(id))
            .OrderBy(r => r.FechaHora)
            .ThenBy(r => r.Id)
            .ToList();
        return Task.FromResult(resultado);
    }

    public Task EliminarHistoriaDeAsync(IReadOnlyCollection<long> pasajeIds)
    {
        Registros.RemoveAll(r => r.PasajeId is long id && pasajeIds.Contains(id));
        return Task.CompletedTask;
    }
}

internal sealed class RepositorioPreferenciasFalso : IRepositorioPreferencias
{
    private readonly Dictionary<int, Preferencias> _preferencias = [];

    public Task<Preferencias?> BuscarAsync(int idUsuario) =>
        Task.FromResult(_preferencias.GetValueOrDefault(idUsuario));

    public Task GuardarAsync(Preferencias preferencias)
    {
        _preferencias[preferencias.IdUsuario] = preferencias;
        return Task.CompletedTask;
    }
}

internal sealed class UnidadDeTrabajoFalsa : IUnidadDeTrabajo
{
    public Task EjecutarEnTransaccionAsync(Func<Task> trabajo) =>
        trabajo();
}

internal sealed class RelojFalso : IReloj
{
    public RelojFalso(DateTime ahora) =>
        Ahora = ahora;

    public DateTime Ahora { get; set; }
}

internal sealed class Escenario
{
    public Escenario()
    {
        Reloj = new RelojFalso(new DateTime(2026, 10, 20, 9, 0, 0, DateTimeKind.Utc));
        Contexto = new ContextoDeOperacion();
        Usuarios = new RepositorioUsuariosFalso();
        Catalogos = new RepositorioCatalogosFalso();
        Bitacora = new RepositorioBitacoraFalso();
        Preferencias = new RepositorioPreferenciasFalso();
        Conductores = new RepositorioConductoresFalso();

        Administradora = Usuario.Reconstruir(new UsuarioGuardado(
            1,
            "Administradora",
            "admin",
            string.Empty,
            string.Empty,
            true,
            new RolGuardado(1, "Administrador"),
            new SedeGuardada(1, "Central"),
            EstadoCuenta.Activa,
            0,
            null));
        Administradora.FijarContrasena("Admin1234");
        Usuarios.Sembrar(Administradora);
        Contexto.Usuario = Administradora;

        AccesosFallidos = new RepositorioAccesosFallidosFalso(Reloj);
        var servicioBitacora = new ServicioBitacora(Bitacora, Contexto);
        var unidad = new UnidadDeTrabajoFalsa();

        Cuentas = new ServicioCuentas(
            Usuarios,
            Catalogos,
            Preferencias,
            Conductores,
            servicioBitacora,
            unidad,
            Contexto);
        Sesion = new ServicioSesion(
            Usuarios,
            AccesosFallidos,
            Preferencias,
            servicioBitacora,
            unidad,
            Reloj,
            Contexto);
    }

    public RelojFalso Reloj { get; }

    public ContextoDeOperacion Contexto { get; }

    public RepositorioUsuariosFalso Usuarios { get; }

    public RepositorioAccesosFallidosFalso AccesosFallidos { get; }

    public RepositorioCatalogosFalso Catalogos { get; }

    public RepositorioBitacoraFalso Bitacora { get; }

    public RepositorioPreferenciasFalso Preferencias { get; }

    public RepositorioConductoresFalso Conductores { get; }

    public Usuario Administradora { get; }

    public ServicioCuentas Cuentas { get; }

    public ServicioSesion Sesion { get; }

    internal sealed class RepositorioAccesosFallidosFalso : IRepositorioAccesosFallidos
    {
        private readonly RelojFalso _reloj;
        private long _siguienteId = 1;

        public RepositorioAccesosFallidosFalso(RelojFalso reloj) => _reloj = reloj;

        public List<AccesoFallido> Registros { get; } = [];

        public Task AgregarAsync(AccesoFallido acceso, CancellationToken cancelacion = default)
        {
            Registros.Add(AccesoFallido.Reconstruir(
                _siguienteId++,
                _reloj.Ahora,
                acceso.UsuarioId,
                acceso.NombreUsuario,
                acceso.DireccionIp,
                acceso.FrenadoPorLimite));
            return Task.CompletedTask;
        }

        public Task<bool> ExisteFrenadoRecienteAsync(
            string direccionIp,
            DateTime desdeUtc,
            CancellationToken cancelacion = default) =>
            Task.FromResult(Registros.Any(r =>
                r.DireccionIp == direccionIp &&
                r.FrenadoPorLimite &&
                r.FechaHora >= desdeUtc));

        public Task<IReadOnlyList<AccesoFallido>> ListarAsync(
            DateTime desdeUtc,
            DateTime hastaUtc,
            CancellationToken cancelacion = default)
        {
            IReadOnlyList<AccesoFallido> resultado = Registros
                .Where(r => r.FechaHora >= desdeUtc && r.FechaHora < hastaUtc)
                .OrderByDescending(r => r.FechaHora)
                .ThenByDescending(r => r.Id)
                .ToList();
            return Task.FromResult(resultado);
        }

        public Task<IReadOnlyList<DireccionSospechosa>> BuscarDireccionesSospechosasAsync(
            DateTime desdeUtc,
            DateTime hastaUtc,
            int limitePorHora,
            CancellationToken cancelacion = default)
        {
            IReadOnlyList<DireccionSospechosa> resultado = Registros
                .Where(r => r.FechaHora >= desdeUtc && r.FechaHora < hastaUtc)
                .GroupBy(r => new
                {
                    r.DireccionIp,
                    Hora = new DateTime(
                        r.FechaHora.Year,
                        r.FechaHora.Month,
                        r.FechaHora.Day,
                        r.FechaHora.Hour,
                        0,
                        0,
                        DateTimeKind.Utc)
                })
                .Where(g => g.Count() > limitePorHora)
                .Select(g => new DireccionSospechosa(g.Key.DireccionIp, g.Key.Hora, g.Count()))
                .OrderByDescending(d => d.Cantidad)
                .ToList();
            return Task.FromResult(resultado);
        }
    }

    public Usuario AgregarUsuario(
        string nombreUsuario,
        string contrasena,
        EstadoCuenta estado = EstadoCuenta.Activa)
    {
        var siguienteId = Usuarios.Todos.Count == 0
            ? 1
            : Usuarios.Todos.Max(usuario => usuario.Id) + 1;

        var usuario = Usuario.Reconstruir(new UsuarioGuardado(
            siguienteId,
            $"Persona {nombreUsuario}",
            nombreUsuario,
            string.Empty,
            string.Empty,
            false,
            new RolGuardado(Catalogos.Roles[1].Id, Catalogos.Roles[1].Nombre),
            new SedeGuardada(Catalogos.Sedes[0].Id, Catalogos.Sedes[0].Nombre),
            estado,
            0,
            null));
        usuario.FijarContrasena(contrasena);
        Usuarios.Sembrar(usuario);
        return usuario;
    }
}
