using System.Text.Json;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

/// <summary>CDU-38 (punto 68): padrón de vehículos.</summary>
public sealed class ServicioVehiculos
{
    private const string OperacionRegistrar = "Registrar vehículo";
    private const string OperacionEditar = "Editar vehículo";
    private const string OperacionDarDeBaja = "Dar de baja el vehículo";

    private readonly IRepositorioVehiculos _vehiculos;
    private readonly IRepositorioParametros _parametros;
    private readonly ServicioBitacora _bitacora;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly ContextoDeOperacion _contexto;

    public ServicioVehiculos(
        IRepositorioVehiculos vehiculos,
        IRepositorioParametros parametros,
        ServicioBitacora bitacora,
        IUnidadDeTrabajo unidadDeTrabajo,
        ContextoDeOperacion contexto)
    {
        _vehiculos = vehiculos ?? throw new ArgumentNullException(nameof(vehiculos));
        _parametros = parametros ?? throw new ArgumentNullException(nameof(parametros));
        _bitacora = bitacora ?? throw new ArgumentNullException(nameof(bitacora));
        _unidadDeTrabajo = unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    public async Task<IReadOnlyList<VehiculoDelPadron>> ListarAsync()
    {
        var vehiculos = await _vehiculos.ListarAsync();
        return vehiculos
            .OrderBy(vehiculo => vehiculo.Placa, StringComparer.OrdinalIgnoreCase)
            .Select(Mapear)
            .ToList();
    }

    public async Task<VehiculoDelPadron> RegistrarAsync(SolicitudDeVehiculo solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var vehiculo = Construir(solicitud);
        await ValidarTipoAsync(vehiculo.TipoVehiculoId);

        if (await YaSeRegistroAsync())
        {
            var registrado = await _vehiculos.BuscarPorPlacaAsync(vehiculo.Placa);
            if (registrado is not null)
            {
                return Mapear(registrado);
            }
        }

        if (await _vehiculos.BuscarPorPlacaAsync(vehiculo.Placa) is not null)
        {
            throw new ReglaDeNegocioException(
                "Ya existe un vehículo con esa placa.",
                "placa");
        }

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            var id = await _vehiculos.RegistrarAsync(vehiculo);
            vehiculo.AsignarId(id);
            await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
                OperacionRegistrar,
                null,
                null,
                null,
                JsonSerializer.Serialize(vehiculo)));
        });

        return Mapear(vehiculo);
    }

    public async Task<VehiculoDelPadron> EditarAsync(int id, SolicitudDeVehiculo solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var existente = await _vehiculos.BuscarAsync(id)
            ?? throw new ReglaDeNegocioException("No se encontró el vehículo.", "id");
        var candidato = Construir(solicitud);
        await ValidarTipoAsync(candidato.TipoVehiculoId);

        if (await _vehiculos.BuscarPorPlacaAsync(candidato.Placa, id) is not null)
        {
            throw new ReglaDeNegocioException(
                "Ya existe un vehículo con esa placa.",
                "placa");
        }

        var anterior = JsonSerializer.Serialize(existente);
        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            existente.Editar(
                candidato.Placa,
                candidato.TipoVehiculoId,
                candidato.Titular);
            await _vehiculos.ActualizarAsync(existente);
            await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
                OperacionEditar,
                null,
                null,
                anterior,
                JsonSerializer.Serialize(existente)));
        });

        return Mapear(existente);
    }

    public async Task<VehiculoDelPadron> DarDeBajaAsync(int id)
    {
        var existente = await _vehiculos.BuscarAsync(id)
            ?? throw new ReglaDeNegocioException("No se encontró el vehículo.", "id");

        if (existente.Estado == EstadoVehiculo.Inactivo || await YaSeRegistroAsync())
        {
            return Mapear(existente);
        }

        var anterior = JsonSerializer.Serialize(existente);
        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            existente.DarDeBaja();
            await _vehiculos.ActualizarAsync(existente);
            await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
                OperacionDarDeBaja,
                null,
                null,
                anterior,
                JsonSerializer.Serialize(existente)));
        });

        return Mapear(existente);
    }

    private static Vehiculo Construir(SolicitudDeVehiculo solicitud)
    {
        try
        {
            return new Vehiculo(solicitud.Placa, solicitud.TipoVehiculoId, solicitud.Titular);
        }
        catch (ArgumentException excepcion)
        {
            throw new ReglaDeNegocioException(excepcion.Message, "placa");
        }
    }

    private async Task ValidarTipoAsync(short tipoVehiculoId)
    {
        if (await _parametros.BuscarTipoDeVehiculoAsync(tipoVehiculoId) is null)
        {
            throw new ReglaDeNegocioException(
                "Elija un tipo de vehículo válido.",
                "tipoVehiculoId");
        }
    }

    private static VehiculoDelPadron Mapear(Vehiculo vehiculo) =>
        new(
            vehiculo.Id,
            vehiculo.Placa,
            vehiculo.TipoVehiculoId,
            vehiculo.Titular,
            vehiculo.Estado);

    private Usuario Actor =>
        _contexto.Usuario ?? throw new InvalidOperationException("No hay un usuario autenticado.");

    private Task<bool> YaSeRegistroAsync() =>
        _contexto.ClaveDeOperacion is Guid clave
            ? _bitacora.ExisteAsync(clave)
            : Task.FromResult(false);
}
