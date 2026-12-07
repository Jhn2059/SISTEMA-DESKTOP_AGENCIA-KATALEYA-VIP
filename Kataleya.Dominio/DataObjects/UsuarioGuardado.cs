using Kataleya.Dominio.Enums;

namespace Kataleya.Dominio.DataObjects;

public sealed record UsuarioGuardado(
    int Id,
    string NombrePersona,
    string NombreUsuario,
    string ResumenContrasena,
    string Sal,
    bool EsCuentaPrincipal,
    RolGuardado Rol,
    SedeGuardada Sede,
    EstadoCuenta Estado,
    int CantidadDeIntentosFallidos,
    DateTime? FinBloqueo);
