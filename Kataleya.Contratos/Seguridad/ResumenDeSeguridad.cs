namespace Kataleya.Contratos.Seguridad;

public enum PeriodoDeSeguridad
{
    Hoy,
    Ultimos7Dias,
    Ultimos30Dias
}

public sealed record ResumenDeSeguridad(
    PeriodoDeSeguridad Periodo,
    int TotalAccesosFallidos,
    IReadOnlyList<AccesosPorDia> PorDia,
    IReadOnlyList<AccesosPorCuenta> PorCuenta,
    IReadOnlyList<AccesosPorDireccion> DireccionesConMasIntentos,
    IReadOnlyList<BloqueoDeCuenta> CuentasBloqueadas,
    int IntentosFrenadosPorLimite,
    bool PosibleAtaque,
    string? MotivoDelAviso,
    EstadoDeCopiaDeSeguridad CopiaSemanal);

public sealed record AccesosPorDia(DateOnly Fecha, int Cantidad);

public sealed record AccesosPorCuenta(string Cuenta, int Cantidad);

public sealed record AccesosPorDireccion(string DireccionIp, int Cantidad);

public sealed record BloqueoDeCuenta(DateTime FechaHora, string Cuenta, string Operacion);

public sealed record EstadoDeCopiaDeSeguridad(
    DateTime? FechaHoraUltimaCopia,
    bool UltimaCopiaCorrecta,
    int FallosSeguidos);
