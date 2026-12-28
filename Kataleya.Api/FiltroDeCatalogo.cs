using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;

/// <summary>
/// Los destinos, los tipos de vehículo y los parámetros casi no cambian (OP-6, punto 85): la
/// respuesta lleva una etiqueta (ETag) y, si el equipo ya tiene esa misma, se contesta 304 sin datos.
/// </summary>
public sealed class FiltroDeCatalogo(IOptions<JsonOptions> opciones) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext contexto, EndpointFilterDelegate siguiente)
    {
        var resultado = await siguiente(contexto);
        if (resultado is not IValueHttpResult { Value: { } valor })
        {
            return resultado;
        }

        var texto = JsonSerializer.SerializeToUtf8Bytes(valor, valor.GetType(), opciones.Value.SerializerOptions);
        var etiqueta = $"\"{Convert.ToHexString(SHA256.HashData(texto))[..32]}\"";
        contexto.HttpContext.Response.Headers.ETag = etiqueta;
        return contexto.HttpContext.Request.Headers.IfNoneMatch.Contains(etiqueta)
            ? Results.StatusCode(StatusCodes.Status304NotModified)
            : resultado;
    }
}