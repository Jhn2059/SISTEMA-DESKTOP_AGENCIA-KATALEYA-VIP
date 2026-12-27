using Kataleya.Aplicacion.Excepciones;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

/// <summary>
/// Punto 77: el nombre a partir del DNI. Primero lo busca en los pasajes guardados; si el pasajero
/// no viajó antes, lo consulta afuera. Sin respuesta, el nombre queda vacío y se escribe a mano.
/// </summary>
public sealed class ServicioDeDni
{
    private readonly IRepositorioPasajes _pasajes;
    private readonly IConsultaDeDni _consulta;

    public ServicioDeDni(IRepositorioPasajes pasajes, IConsultaDeDni consulta)
    {
        _pasajes = pasajes ?? throw new ArgumentNullException(nameof(pasajes));
        _consulta = consulta ?? throw new ArgumentNullException(nameof(consulta));
    }

    public async Task<NombrePorDni> ObtenerNombreAsync(string? dni)
    {
        var numero = dni?.Trim() ?? string.Empty;
        if (numero.Length != 8 || !numero.All(char.IsAsciiDigit))
        {
            throw new ReglaDeNegocioException("El DNI debe tener 8 dígitos.", "dni");
        }

        var nombre = await _pasajes.BuscarNombrePorDocumentoAsync(TipoDocumento.DNI, numero);
        if (string.IsNullOrWhiteSpace(nombre))
        {
            try
            {
                nombre = await _consulta.ObtenerNombreAsync(numero);
            }
            catch (HttpRequestException)
            {
                nombre = null; // La venta no se detiene: el nombre se escribe a mano.
            }
        }

        return new NombrePorDni(numero, string.IsNullOrWhiteSpace(nombre) ? null : nombre.Trim());
    }
}
