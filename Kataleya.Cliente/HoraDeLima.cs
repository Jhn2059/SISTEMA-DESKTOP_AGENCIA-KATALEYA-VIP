using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kataleya.Cliente;

/// <summary>
/// La Web API guarda y devuelve las horas en UTC. Las pantallas trabajan con la hora de Lima,
/// que es la de las sedes, así que el cliente las convierte al leerlas.
/// </summary>
public static class HoraDeLima
{
    private static readonly TimeZoneInfo Zona = BuscarZona();

    public static DateTime Ahora => DesdeUtc(DateTime.UtcNow);

    public static DateTime DesdeUtc(DateTime utc) =>
        DateTime.SpecifyKind(
            TimeZoneInfo.ConvertTimeFromUtc(
                utc.Kind == DateTimeKind.Utc ? utc : utc.ToUniversalTime(),
                Zona),
            DateTimeKind.Unspecified);

    private static TimeZoneInfo BuscarZona()
    {
        foreach (var id in new[] { "America/Lima", "SA Pacific Standard Time" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (Exception excepcion) when (excepcion is TimeZoneNotFoundException or InvalidTimeZoneException)
            {
            }
        }

        return TimeZoneInfo.CreateCustomTimeZone("Lima", TimeSpan.FromHours(-5), "Lima", "Lima");
    }
}

/// <summary>
/// Al leer: una hora con zona (UTC u otro desfase) pasa a hora de Lima; una sin zona ya es de Lima.
/// Al escribir: una hora UTC sale con «Z»; las demás salen sin zona y la Web API las toma como hora de Lima.
/// </summary>
public sealed class ConvertidorDeHoraDeLima : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var fecha = reader.GetDateTime();
        return fecha.Kind == DateTimeKind.Unspecified ? fecha : HoraDeLima.DesdeUtc(fecha);
    }

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
    {
        if (value.Kind == DateTimeKind.Utc)
        {
            writer.WriteStringValue(value);
            return;
        }

        writer.WriteStringValue(value.ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture));
    }
}
