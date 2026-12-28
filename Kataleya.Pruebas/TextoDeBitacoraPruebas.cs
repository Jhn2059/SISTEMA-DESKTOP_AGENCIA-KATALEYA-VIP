using Kataleya.Escritorio.Features.Bitacora;

namespace Kataleya.Pruebas;

public sealed class TextoDeBitacoraPruebas
{
    [Fact]
    public void ConLosDosValoresQuedaSoloLoQueCambio()
    {
        var (antes, despues) = TextoDeBitacora.Leer(
            """{"Id": 9, "Estado": "Autorizada", "Numero": 7, "VehiculoId": 9, "FechaHoraSalidaReal": null}""",
            """{"Id": 9, "Estado": "EnViaje", "Numero": 7, "VehiculoId": 9, "FechaHoraSalidaReal": "2026-12-27T23:31:35.4Z"}""");

        Assert.Equal("Estado: Autorizada", antes);
        Assert.Equal("Estado: En viaje · Salió: 27/12/2026 18:31", despues);
    }

    [Fact]
    public void DeUnaListaDeDestinosSeVeElAgregado()
    {
        var (antes, despues) = TextoDeBitacora.Leer(
            """[{"Id": 1, "Orden": 1, "Nombre": "Huancayo"}]""",
            """[{"Id": 1, "Orden": 1, "Nombre": "Huancayo"}, {"Id": 9, "Orden": 2, "Nombre": "Nasca"}]""");

        Assert.Equal("—", antes);
        Assert.Equal("Nasca", despues);
    }

    [Fact]
    public void SinValorAnteriorSeVenLosDatosPrincipalesYSinNumerosInternos()
    {
        var (antes, despues) = TextoDeBitacora.Leer(
            null,
            """{"plin": 0, "pasaje": {"Id": 6, "Estado": 1, "Destino": "Ica", "NumeroAsiento": 3}}""");

        Assert.Equal("—", antes);
        Assert.Equal("Destino: Ica · Asiento: 3", despues);
    }

    [Theory]
    [InlineData("\"Reservado\"", "Reservado")]
    [InlineData("{no es json", "{no es json")]
    public void LoQueNoEsUnObjetoSeMuestraTalCual(string valor, string esperado) =>
        Assert.Equal(esperado, TextoDeBitacora.Leer(null, valor).Nuevo);
}