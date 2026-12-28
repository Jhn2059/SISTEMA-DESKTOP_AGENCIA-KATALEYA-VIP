using Kataleya.Cliente;

namespace Kataleya.Escritorio.Features.RegistroDePasaje;

/// <summary>
/// Punto 77: al completar los 8 dígitos del DNI, pide el nombre a la Web API y lo pone si el
/// campo está vacío. Nunca pisa lo escrito a mano ni detiene la venta: sin respuesta, no hace nada.
/// </summary>
public sealed class ModelosBuscadorDeNombre
{
    private readonly ClienteApi _cliente;
    private readonly Func<string> _leer;
    private readonly Action<string> _poner;
    private int _consulta;
    private string _puesto = string.Empty;

    public ModelosBuscadorDeNombre(ClienteApi cliente, Func<string> leer, Action<string> poner)
    {
        _cliente = cliente;
        _leer = leer;
        _poner = poner;
    }

    public async Task BuscarAsync(bool esDni, string? numero)
    {
        var consulta = ++_consulta;

        // El nombre que se puso solo era del documento anterior: se quita al cambiarlo.
        if (_puesto.Length > 0 && _leer() == _puesto)
        {
            _poner(string.Empty);
        }

        _puesto = string.Empty;
        var dni = numero?.Trim() ?? string.Empty;
        if (!esDni || dni.Length != 8 || !dni.All(char.IsAsciiDigit) || !_cliente.SesionActiva)
        {
            return;
        }

        var resultado = await _cliente.ObtenerNombrePorDniAsync(dni);
        if (consulta == _consulta &&
            resultado.Datos?.Nombre is { Length: > 0 } nombre &&
            string.IsNullOrWhiteSpace(_leer()))
        {
            _puesto = nombre;
            _poner(nombre);
        }
    }
}
