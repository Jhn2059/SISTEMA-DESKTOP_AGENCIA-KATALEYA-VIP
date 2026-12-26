using Kataleya.Cliente;
using Kataleya.Contratos;
using Kataleya.Escritorio.Servicios.Impresion;

namespace Kataleya.Movil.Servicios;

/// <summary>
/// Impresión del boleto desde el celular, en la impresora Bluetooth elegida en Configuración ›
/// Equipo. Es la misma de la laptop (<see cref="ServicioImpresion"/>: boleto ESC/POS y anotación
/// en la Web API); mientras no se elija impresora, el celular no imprime, como antes.
/// </summary>
public sealed class ImpresionDelCelular : IImpresionDeBoletos
{
    private readonly ServicioImpresion _servicio;

    public ImpresionDelCelular(IImpresora impresora, ClienteApi cliente) =>
        _servicio = new ServicioImpresion(impresora, cliente);

    public bool EstaDisponible =>
        !string.IsNullOrWhiteSpace(ConfiguracionDeImpresora.Leer().NombreImpresora);

    public IReadOnlyList<string> ListarImpresoras() => _servicio.ListarImpresoras();

    public Task<ResultadoDeImpresion> ImprimirBoletoAsync(DatosDePasaje pasaje) =>
        _servicio.ImprimirBoletoAsync(pasaje);

    public Task<ResultadoDeImpresion> ImprimirBoletoDelGrupoAsync(DatosDeGrupo grupo, bool conIntegrantes) =>
        _servicio.ImprimirBoletoDelGrupoAsync(grupo, conIntegrantes);

    public Task<ResultadoDeImpresion> ImprimirPruebaAsync(ConfiguracionDeImpresora configuracion) =>
        _servicio.ImprimirPruebaAsync(configuracion);
}
