using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;

namespace Kataleya.Dominio.Interfaces;

public interface IRepositorioConductores
{
    Task<IReadOnlyList<Conductor>> ListarAsync();

    Task<Conductor?> BuscarAsync(int id);

    Task<Conductor?> BuscarPorUsuarioAsync(int usuarioId);

    Task<Conductor?> BuscarPorDocumentoAsync(TipoDocumento tipo, string numeroDocumento);

    /// <summary>Conductor «Fijo» no retirado asignado al vehículo (RN-10).</summary>
    Task<Conductor?> BuscarFijoPorVehiculoAsync(int vehiculoId, int? excluirConductorId = null);

    Task<bool> ExisteCuentaVinculadaAsync(int usuarioId, int? excluirConductorId = null);

    Task<int> RegistrarAsync(Conductor conductor);

    Task ActualizarAsync(Conductor conductor);
}

public interface IRepositorioVehiculos
{
    Task<IReadOnlyList<Vehiculo>> ListarAsync();

    Task<Vehiculo?> BuscarAsync(int id);

    Task<Vehiculo?> BuscarPorPlacaAsync(string placa, int? excluirId = null);

    Task<int> RegistrarAsync(Vehiculo vehiculo);

    Task ActualizarAsync(Vehiculo vehiculo);
}

public interface IRepositorioTurnos
{
    Task<Turno?> BuscarAsync(long id);

    Task<Turno?> BuscarDelDiaAsync(int conductorId, short sedeId, DateOnly fecha);

    Task<IReadOnlyList<Turno>> ListarDelDiaAsync(DateOnly fecha, short? sedeId = null);

    Task<IReadOnlyList<Turno>> ListarEnColaAsync(short sedeId, DateOnly fecha);

    Task<short> SiguienteLugarAsync(short sedeId, DateOnly fecha);

    Task<int> ContarAusenciasAsync(int conductorId);

    /// <summary>Quita la ruta de las fotos de turnos anteriores a la fecha (RN-72).</summary>
    Task<int> LimpiarFotosAnterioresAsync(DateOnly fechaCorte);

    Task<long> RegistrarAsync(Turno turno);

    Task ActualizarAsync(Turno turno);
}

public interface IRepositorioAverias
{
    Task<Averia?> BuscarAsync(long id);

    Task<long> RegistrarAsync(Averia averia);

    Task ActualizarAsync(Averia averia);

    Task<Averia?> BuscarActivaPorUnidadAsync(long unidadSalidaId);

    Task<IReadOnlyList<Averia>> ListarPorUnidadAsync(long unidadSalidaId);
}

public interface IRepositorioLiquidaciones
{
    Task<Liquidacion?> BuscarPorUnidadAsync(long unidadSalidaId);

    Task<long> RegistrarAsync(Liquidacion liquidacion);

    Task<IReadOnlyList<Liquidacion>> ListarPorConductorAsync(
        int conductorId,
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo);

    Task<IReadOnlyList<UnidadPorLiquidar>> ListarUnidadesPorLiquidarAsync();

    Task<CobradoDeLaUnidad> ObtenerCobradoDeLaUnidadAsync(long unidadSalidaId);
}

public interface IRepositorioMovimientos
{
    Task<long> RegistrarAsync(MovimientoDeDinero movimiento);

    Task<IReadOnlyList<MovimientoDeDinero>> ListarAsync(FiltroDeMovimientos filtro);

    Task<int> ContarAsync(FiltroDeMovimientos filtro);

    Task<DineroDelMes> ObtenerDineroDelMesAsync(
        DateOnly mes,
        decimal mensualidadDeCochera);
}

public interface IRepositorioCochera
{
    Task<IReadOnlyList<PagoDeCochera>> ListarDelMesAsync(DateOnly mes);

    Task<PagoDeCochera?> BuscarAsync(int vehiculoId, DateOnly mes);

    /// <summary>
    /// RN-65: el mes, si el vehículo trabajó en él y no lo pagó; nulo si no debe. Un vehículo que
    /// recién entra no debe los meses en que no estuvo.
    /// </summary>
    Task<DateOnly?> BuscarMesImpagoAsync(int vehiculoId, DateOnly hastaMes);

    Task<long> RegistrarAsync(PagoDeCochera pago);
}

public interface IRepositorioSanciones
{
    Task<IReadOnlyList<Sancion>> ListarPorConductorAsync(int conductorId, int pagina);

    Task<int> ContarPorConductorAsync(int conductorId);

    Task<Sancion?> BuscarAsync(long id);

    Task<long> RegistrarAsync(Sancion sancion);

    Task ActualizarAsync(Sancion sancion);
}

public interface IRepositorioAvisos
{
    Task<long> RegistrarAsync(Aviso aviso);

    Task<bool> ExisteAsync(
        TipoDeAviso tipo,
        int? conductorId,
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo);
}

public interface IRepositorioDispositivos
{
    Task RegistrarAsync(int usuarioId, string token, DateTime fechaHora);

    Task<IReadOnlyList<string>> ListarTokensAsync();
}
