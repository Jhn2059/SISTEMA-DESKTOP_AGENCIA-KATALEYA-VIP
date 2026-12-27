using System.Text.Json;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Aplicacion.Time;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

/// <summary>CDU-37 (punto 68): el padrón de conductores, su retiro y su reingreso.</summary>
public sealed class ServicioConductores
{
    private const string OperacionRegistrar = "Registrar conductor";
    private const string OperacionEditar = "Editar conductor";
    private const string OperacionRetirar = "Retirar conductor";
    private const string OperacionReincorporar = "Reincorporar conductor";

    private readonly IRepositorioConductores _conductores;
    private readonly IRepositorioVehiculos _vehiculos;
    private readonly IRepositorioUsuarios _usuarios;
    private readonly IRepositorioUnidadesSalida _unidades;
    private readonly ServicioParametros _servicioParametros;
    private readonly ServicioMovimientos _movimientos;
    private readonly ServicioBitacora _bitacora;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IReloj _reloj;
    private readonly ContextoDeOperacion _contexto;

    public ServicioConductores(
        IRepositorioConductores conductores,
        IRepositorioVehiculos vehiculos,
        IRepositorioUsuarios usuarios,
        IRepositorioUnidadesSalida unidades,
        ServicioParametros servicioParametros,
        ServicioMovimientos movimientos,
        ServicioBitacora bitacora,
        IUnidadDeTrabajo unidadDeTrabajo,
        IReloj reloj,
        ContextoDeOperacion contexto)
    {
        _conductores = conductores ?? throw new ArgumentNullException(nameof(conductores));
        _vehiculos = vehiculos ?? throw new ArgumentNullException(nameof(vehiculos));
        _usuarios = usuarios ?? throw new ArgumentNullException(nameof(usuarios));
        _unidades = unidades ?? throw new ArgumentNullException(nameof(unidades));
        _servicioParametros = servicioParametros ?? throw new ArgumentNullException(nameof(servicioParametros));
        _movimientos = movimientos ?? throw new ArgumentNullException(nameof(movimientos));
        _bitacora = bitacora ?? throw new ArgumentNullException(nameof(bitacora));
        _unidadDeTrabajo = unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    /// <summary>Los conductores con su vehículo; marca las licencias que vencen en 30 días (RN-79).</summary>
    public async Task<IReadOnlyList<ConductorDelPadron>> ListarAsync()
    {
        var placas = (await _vehiculos.ListarAsync())
            .ToDictionary(vehiculo => vehiculo.Id, vehiculo => vehiculo.Placa);
        return (await _conductores.ListarAsync())
            .Select(conductor => Mapear(
                conductor,
                conductor.VehiculoId is int id ? placas.GetValueOrDefault(id) : null))
            .ToList();
    }

    public async Task<ConductorDelPadron> RegistrarAsync(SolicitudDeConductor solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var conductor = Construir(solicitud);
        var existente = await _conductores.BuscarPorDocumentoAsync(
            conductor.TipoDocumento,
            conductor.NumeroDocumento);
        if (existente is not null)
        {
            return await YaSeRegistroAsync()
                ? await MapearAsync(existente)
                : throw DocumentoRepetido();
        }

        await ValidarVehiculoAsync(conductor.Tipo, conductor.VehiculoId, null);

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            conductor.AsignarId(await _conductores.RegistrarAsync(conductor));
            await RegistrarBitacoraAsync(OperacionRegistrar, null, conductor);
        });

        return await MapearAsync(conductor);
    }

    public async Task<ConductorDelPadron> EditarAsync(int id, SolicitudDeConductor solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var conductor = await BuscarAsync(id);
        if (await YaSeRegistroAsync())
        {
            return await MapearAsync(conductor);
        }

        var candidato = Construir(solicitud);
        var otro = await _conductores.BuscarPorDocumentoAsync(
            candidato.TipoDocumento,
            candidato.NumeroDocumento);
        if (otro is not null && otro.Id != id)
        {
            throw DocumentoRepetido();
        }

        if (conductor.Estado != EstadoConductor.Retirado)
        {
            await ValidarVehiculoAsync(candidato.Tipo, candidato.VehiculoId, id);
        }

        var anterior = Serializar(conductor);
        conductor.Editar(
            candidato.NombreCompleto,
            candidato.TipoDocumento,
            candidato.NumeroDocumento,
            candidato.Telefono,
            candidato.Tipo,
            candidato.LicenciaNumero,
            candidato.LicenciaCategoria,
            candidato.LicenciaVencimiento,
            candidato.ContratoHasta,
            candidato.VehiculoId);

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            await _conductores.ActualizarAsync(conductor);
            await RegistrarBitacoraAsync(OperacionEditar, anterior, conductor);
        });

        return await MapearAsync(conductor);
    }

    /// <summary>Pasa a «Retirado» y desactiva su cuenta; su historial se conserva.</summary>
    public async Task<ConductorDelPadron> RetirarAsync(int id)
    {
        var conductor = await BuscarAsync(id);
        if (conductor.Estado == EstadoConductor.Retirado || await YaSeRegistroAsync())
        {
            return await MapearAsync(conductor);
        }

        var ahora = _reloj.Ahora;
        var unidades = await _unidades.ListarPorConductorEnRangoAsync(
            id,
            ahora.AddDays(-2),
            ahora.AddYears(1));
        if (unidades.Any(unidad => unidad.Estado is EstadoUnidadDeSalida.ConConductor
                or EstadoUnidadDeSalida.Autorizada
                or EstadoUnidadDeSalida.EnViaje))
        {
            throw new ReglaDeNegocioException(
                "El conductor tiene una salida pendiente: asígnela a otro o espere a que llegue.",
                "id");
        }

        var anterior = Serializar(conductor);
        conductor.Retirar();

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            await _conductores.ActualizarAsync(conductor);
            if (await BuscarCuentaAsync(conductor) is { Estado: not EstadoCuenta.Desactivada } cuenta &&
                cuenta.PuedeDesactivarse())
            {
                cuenta.Desactivar();
                await _usuarios.ActualizarAsync(cuenta);
            }

            await RegistrarBitacoraAsync(OperacionRetirar, anterior, conductor);
        });

        return await MapearAsync(conductor);
    }

    /// <summary>Vuelve a «Activo» con el pago del reingreso (RN-67), y su cuenta se reactiva.</summary>
    public async Task<ConductorDelPadron> ReincorporarAsync(
        int id,
        IReadOnlyList<PagoSolicitado>? pagosSolicitados)
    {
        var conductor = await BuscarAsync(id);
        if (await YaSeRegistroAsync())
        {
            return await MapearAsync(conductor);
        }

        if (conductor.Estado != EstadoConductor.Retirado)
        {
            throw new ReglaDeNegocioException("El conductor no está retirado.", "id");
        }

        var pagos = PagosDelDinero.Validar(pagosSolicitados);
        PagosDelDinero.ExigirSuma(
            pagos,
            await _servicioParametros.ObtenerReingresoAsync(),
            "El pago no suma el reingreso.");
        await ValidarVehiculoAsync(conductor.Tipo, conductor.VehiculoId, id);

        var anterior = Serializar(conductor);
        var hoy = ZonaHorariaLima.FechaLocal(_reloj.Ahora);
        conductor.Reincorporar();

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            await _conductores.ActualizarAsync(conductor);
            if (await BuscarCuentaAsync(conductor) is { Estado: EstadoCuenta.Desactivada } cuenta)
            {
                cuenta.Reactivar();
                await _usuarios.ActualizarAsync(cuenta);
            }

            foreach (var pago in pagos)
            {
                await _movimientos.RegistrarAutomaticoAsync(new SolicitudDeMovimiento(
                    AmbitoDelMovimiento.Oficina,
                    TipoDeMovimientoDeDinero.Ingreso,
                    $"Reingreso de {conductor.NombreCompleto}",
                    pago.Importe,
                    hoy,
                    pago.Medio,
                    conductor.Id));
            }

            await RegistrarBitacoraAsync(OperacionReincorporar, anterior, conductor);
        });

        return await MapearAsync(conductor);
    }

    private async Task ValidarVehiculoAsync(TipoDeConductor tipo, int? vehiculoId, int? conductorId)
    {
        if (vehiculoId is not int id)
        {
            return;
        }

        var vehiculo = await _vehiculos.BuscarAsync(id)
            ?? throw new ReglaDeNegocioException("Elija un vehículo válido.", "vehiculoId");
        if (!vehiculo.EstaActivo)
        {
            throw new ReglaDeNegocioException("El vehículo está de baja.", "vehiculoId");
        }

        if (tipo == TipoDeConductor.Fijo &&
            await _conductores.BuscarFijoPorVehiculoAsync(id, conductorId) is Conductor fijo)
        {
            throw new ReglaDeNegocioException(
                $"Ese vehículo ya tiene un conductor fijo: {fijo.NombreCompleto}.",
                "vehiculoId",
                "RN-10");
        }
    }

    private async Task<Conductor> BuscarAsync(int id) =>
        await _conductores.BuscarAsync(id)
            ?? throw new ReglaDeNegocioException("No se encontró el conductor.", "id");

    private async Task<Usuario?> BuscarCuentaAsync(Conductor conductor) =>
        conductor.UsuarioId is int usuarioId ? await _usuarios.BuscarPorIdAsync(usuarioId) : null;

    private static Conductor Construir(SolicitudDeConductor solicitud) =>
        ReglasDelDominio.Aplicar(() => new Conductor(
            solicitud.NombreCompleto,
            solicitud.TipoDocumento,
            solicitud.NumeroDocumento,
            solicitud.Telefono,
            solicitud.Tipo,
            solicitud.LicenciaNumero,
            solicitud.LicenciaCategoria,
            solicitud.LicenciaVencimiento,
            solicitud.ContratoHasta,
            solicitud.VehiculoId));

    private static ReglaDeNegocioException DocumentoRepetido() =>
        new("Ya existe un conductor con ese documento.", "numeroDocumento");

    private async Task<ConductorDelPadron> MapearAsync(Conductor conductor) =>
        Mapear(
            conductor,
            conductor.VehiculoId is int id ? (await _vehiculos.BuscarAsync(id))?.Placa : null);

    private ConductorDelPadron Mapear(Conductor conductor, string? placa)
    {
        var hoy = ZonaHorariaLima.FechaLocal(_reloj.Ahora);
        var suspendido = conductor.EstaSuspendido(hoy);
        var suspensionVencida = conductor.Estado == EstadoConductor.Suspendido && !suspendido;

        return new ConductorDelPadron(
            conductor.Id,
            conductor.NombreCompleto,
            conductor.TipoDocumento,
            conductor.NumeroDocumento,
            conductor.Telefono,
            conductor.Tipo,
            suspensionVencida ? EstadoConductor.Activo : conductor.Estado,
            conductor.LicenciaNumero,
            conductor.LicenciaCategoria,
            conductor.LicenciaVencimiento,
            conductor.ContratoHasta,
            suspensionVencida ? null : conductor.FinSuspension,
            conductor.VehiculoId,
            placa,
            conductor.UsuarioId,
            conductor.LicenciaPorVencer(hoy),
            suspendido);
    }

    private Task RegistrarBitacoraAsync(string operacion, string? anterior, Conductor conductor) =>
        _bitacora.RegistrarAsync(new MovimientoDeBitacora(
            operacion,
            null,
            conductor.UsuarioId,
            anterior,
            Serializar(conductor)));

    private static string Serializar(Conductor conductor) =>
        JsonSerializer.Serialize(new
        {
            conductor.Id,
            conductor.NombreCompleto,
            TipoDocumento = conductor.TipoDocumento.ToString(),
            conductor.NumeroDocumento,
            conductor.Telefono,
            Tipo = conductor.Tipo.ToString(),
            Estado = conductor.Estado.ToString(),
            conductor.LicenciaNumero,
            conductor.LicenciaCategoria,
            conductor.LicenciaVencimiento,
            conductor.ContratoHasta,
            conductor.FinSuspension,
            conductor.VehiculoId
        });

    private Task<bool> YaSeRegistroAsync() =>
        _contexto.ClaveDeOperacion is Guid clave
            ? _bitacora.ExisteAsync(clave)
            : Task.FromResult(false);
}
