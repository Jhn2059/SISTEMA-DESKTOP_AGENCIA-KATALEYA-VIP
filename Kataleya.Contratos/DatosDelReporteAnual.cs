namespace Kataleya.Contratos;

public sealed record DatosDelReporteAnual(
    int Anio,
    int CantidadPasajes,
    int CantidadDepurados,
    string NombreArchivo);
