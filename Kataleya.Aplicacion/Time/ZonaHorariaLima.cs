namespace Kataleya.Aplicacion.Time;

public static class ZonaHorariaLima
{
    private static readonly TimeZoneInfo Zona =
        TimeZoneInfo.FindSystemTimeZoneById("America/Lima");

    public static DateTime AHoraLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(
            utc.Kind == DateTimeKind.Utc ? utc : utc.ToUniversalTime(),
            Zona);

    public static DateTime ALocalAUtc(DateTime fechaLocal)
    {
        var sinZona = DateTime.SpecifyKind(fechaLocal, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(sinZona, Zona);
    }

    /// <summary>La hora que manda un equipo: sin zona, se entiende que es la de Lima.</summary>
    public static DateTime AUtc(DateTime fecha) => fecha.Kind switch
    {
        DateTimeKind.Utc => fecha,
        DateTimeKind.Local => fecha.ToUniversalTime(),
        _ => ALocalAUtc(fecha)
    };

    public static DateOnly FechaLocal(DateTime utc) =>
        DateOnly.FromDateTime(AHoraLocal(utc));
}
