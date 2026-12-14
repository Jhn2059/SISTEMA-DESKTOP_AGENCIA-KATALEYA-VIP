namespace Kataleya.Contratos;

public sealed record DatosDelReporteAnual(
    int Anio,
    int CantidadPasajes,
    int CantidadDepurados,
    string NombreArchivo);

/// <summary>RF-32: año del reporte anual pendiente, o null si no queda ninguno.</summary>
public sealed record DatosDeReportePendiente(int? Anio);
