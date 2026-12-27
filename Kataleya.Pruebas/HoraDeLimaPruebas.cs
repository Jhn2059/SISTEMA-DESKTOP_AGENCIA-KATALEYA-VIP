using System.Text.Json;
using Kataleya.Cliente;
using Kataleya.Contratos;
using Xunit;

namespace Kataleya.Pruebas;

public sealed class HoraDeLimaPruebas
{
    private static readonly JsonSerializerOptions Formato = new(JsonSerializerDefaults.Web)
    {
        Converters = { new ConvertidorDeHoraDeLima() }
    };

    [Fact]
    public void La_hora_UTC_de_la_api_se_muestra_en_hora_de_Lima()
    {
        var pasaje = JsonSerializer.Deserialize<DatosDePasaje>(
            """{"fechaHoraSalida":"2026-12-13T20:00:00Z","fechaVenta":"2026-12-14T03:30:00Z"}""",
            Formato)!;

        Assert.Equal(new DateTime(2026, 12, 13, 15, 0, 0), pasaje.FechaHoraSalida);
        Assert.Equal(DateTimeKind.Unspecified, pasaje.FechaHoraSalida.Kind);
        Assert.Equal(new DateTime(2026, 12, 13, 22, 30, 0), pasaje.FechaVenta);
    }

    [Fact]
    public void Una_hora_sin_zona_ya_es_de_Lima_y_no_se_mueve()
    {
        var pasaje = JsonSerializer.Deserialize<DatosDePasaje>(
            """{"fechaHoraSalida":"2026-12-13T15:00:00"}""",
            Formato)!;

        Assert.Equal(new DateTime(2026, 12, 13, 15, 0, 0), pasaje.FechaHoraSalida);
    }

    [Fact]
    public void Al_enviar_la_hora_de_Lima_va_sin_zona_y_la_UTC_con_Z()
    {
        var lima = JsonSerializer.Serialize(new DateTime(2026, 12, 13, 15, 0, 0), Formato);
        var utc = JsonSerializer.Serialize(new DateTime(2026, 12, 13, 20, 0, 0, DateTimeKind.Utc), Formato);

        Assert.Equal("\"2026-12-13T15:00:00\"", lima);
        Assert.Equal("\"2026-12-13T20:00:00Z\"", utc);
    }

    [Fact]
    public void Ida_y_vuelta_conserva_la_misma_hora_de_Lima()
    {
        var original = new DatosDePasaje { FechaHoraSalida = new DateTime(2026, 12, 13, 15, 0, 0) };

        var copia = JsonSerializer.Deserialize<DatosDePasaje>(
            JsonSerializer.Serialize(original, Formato), Formato)!;

        Assert.Equal(original.FechaHoraSalida, copia.FechaHoraSalida);
    }
}
