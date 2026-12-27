using Kataleya.Dominio.Entities;

namespace Kataleya.Dominio.Interfaces;

public interface IRepositorioParametros
{
    Task<ParametroDelNegocio?> BuscarAsync(string nombre);

    Task<IReadOnlyList<ParametroDelNegocio>> ListarAsync();

    Task GuardarAsync(ParametroDelNegocio parametro);

    Task<IReadOnlyList<TipoDeVehiculo>> ListarTiposDeVehiculoAsync();

    Task<TipoDeVehiculo?> BuscarTipoDeVehiculoAsync(short id);

    Task<IReadOnlyList<Destino>> ListarDestinosAsync();

    Task<Destino?> BuscarDestinoAsync(short id);

    /// <summary>Agrega un destino en el orden pedido y devuelve el guardado con su id.</summary>
    Task<Destino> AgregarDestinoAsync(string nombre, short orden);

    Task QuitarDestinoAsync(short id);
}
