namespace Kataleya.Dominio.Enums;

public enum TipoDeConductor
{
    Fijo,
    Apoyo
}

public enum EstadoConductor
{
    Activo,
    Suspendido,
    Retirado
}

public enum TitularDelVehiculo
{
    Propio,
    DeLaEmpresa
}

public enum EstadoVehiculo
{
    Activo,
    Inactivo
}

public enum EstadoTurno
{
    EnCola,
    Asignado,
    Ausente,
    Terminado
}

public enum DestinoDeLosPasajeros
{
    Apoyo,
    CarrosAjenos
}

public enum AmbitoDelMovimiento
{
    Oficina,
    Conductor,
    VehiculoDeLaEmpresa
}

public enum TipoDeMovimientoDeDinero
{
    Ingreso,
    Egreso
}

public enum OrigenDelMovimiento
{
    Manual,
    Automatico
}

public enum TipoDeSancion
{
    Amonestacion,
    Multa,
    Suspension
}

public enum TipoDeAviso
{
    Salida,
    Llegada,
    LicenciaPorVencer
}

public enum TipoDeReporte
{
    Turno,
    Salida,
    Llegada
}

public enum MomentoDelConductor
{
    SinTurno,
    EnCola,
    ConSalida,
    DeViaje,
    Llego
}
