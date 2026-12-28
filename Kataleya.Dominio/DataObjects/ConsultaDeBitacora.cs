namespace Kataleya.Dominio.DataObjects;

/// <summary>Con Pagina mayor que cero trae 50 registros; con cero, la lista completa.</summary>
public sealed record ConsultaDeBitacora(
    DateOnly Desde,
    DateOnly Hasta,
    int Pagina = 1,
    int? UsuarioId = null,
    long? PasajeId = null);
