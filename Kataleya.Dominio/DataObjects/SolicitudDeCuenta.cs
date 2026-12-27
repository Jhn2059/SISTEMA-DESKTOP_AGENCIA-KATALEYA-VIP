namespace Kataleya.Dominio.DataObjects;

public sealed record SolicitudDeCuenta(
    string NombrePersona,
    string NombreUsuario,
    string ContrasenaInicial,
    short IdRol,
    short IdSede,
    int? IdConductor = null);
