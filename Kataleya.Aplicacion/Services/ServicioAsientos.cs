using System.Text.Json;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Aplicacion.Time;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

public sealed class ServicioAsientos
{
    private const string OperacionAbrirUnidad = "Abrir unidad de salida";
    private const string OperacionEliminarUnidad = "Eliminar unidad de salida";

    private readonly IRepositorioUnidadesSalida _unidades;
    private readonly IRepositorioParametros _parametros;
    private readonly ServicioParametros _servicioParametros;
    private readonly ColaDeTurnos _cola;
    private readonly ServicioBitacora _bitacora;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IReloj _reloj;
    private readonly ContextoDeOperacion _contexto;

    public ServicioAsientos(
        IRepositorioUnidadesSalida unidades,
        IRepositorioParametros parametros,
        ServicioParametros servicioParametros,
        ColaDeTurnos cola,
        ServicioBitacora bitacora,
        IUnidadDeTrabajo unidadDeTrabajo,
        IReloj reloj,
        ContextoDeOperacion contexto)
    {
        _unidades = unidades ?? throw new ArgumentNullException(nameof(unidades));
        _parametros = parametros ?? throw new ArgumentNullException(nameof(parametros));
        _servicioParametros = servicioParametros ?? throw new ArgumentNullException(nameof(servicioParametros));
        _cola = cola ?? throw new ArgumentNullException(nameof(cola));
        _bitacora = bitacora ?? throw new ArgumentNullException(nameof(bitacora));
        _unidadDeTrabajo = unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    public async Task<IReadOnlyList<UnidadDeSalidaDisponible>> ObtenerAsientosAsync(
        Sentido sentido,
        DateTime fechaHoraLocal)
    {
        var fechaHoraSalida = ZonaHorariaLima.ALocalAUtc(fechaHoraLocal);
        var unidades = await _unidades.ListarPorSalidaAsync(sentido, fechaHoraSalida);

        if (unidades.Count > 0)
        {
            return unidades;
        }

        var tipo = await _servicioParametros.ObtenerTipoDeVehiculoPorDefectoAsync();

        return
        [
            new UnidadDeSalidaDisponible(
                0,
                1,
                null,
                sentido,
                tipo.Id,
                tipo.Nombre,
                tipo.CantidadDeAsientos,
                [],
                fechaHoraSalida,
                EstadoUnidadDeSalida.Abierta,
                Actor.NombrePersona)
        ];
    }

    /// <summary>
    /// Punto 76 (RP-3 a RP-6): horarios del día con sus asientos libres y si ya salieron.
    /// Un horario de hoy ya salió cuando todas sus unidades marcaron salida o, si no tiene
    /// unidades, cuando ya pasó su hora (CDU-01 A2 y A6).
    /// </summary>
    public async Task<IReadOnlyList<HorarioDelDia>> ObtenerHorariosDelDiaAsync(
        Sentido sentido,
        DateOnly fecha)
    {
        var ahora = _reloj.Ahora;
        var hoy = ZonaHorariaLima.FechaLocal(ahora);
        var plazo = await _servicioParametros.ObtenerPlazoDeReservaAsync();

        if (fecha < hoy || fecha > hoy.AddDays(plazo))
        {
            throw new ReglaDeNegocioException(
                $"Elija una fecha desde hoy hasta dentro de {plazo} días.",
                "fecha");
        }

        var desdeUtc = ZonaHorariaLima.ALocalAUtc(fecha.ToDateTime(TimeOnly.MinValue));
        var hastaUtc = ZonaHorariaLima.ALocalAUtc(fecha.AddDays(1).ToDateTime(TimeOnly.MinValue));
        var unidades = (await _unidades.ListarDelDiaAsync(desdeUtc, hastaUtc))
            .Where(unidad => unidad.Sentido == sentido)
            .ToList();
        var horarios = await _servicioParametros.ObtenerHorariosAsync();
        var tipoPorDefecto = await _servicioParametros.ObtenerTipoDeVehiculoPorDefectoAsync();
        var ahoraLocal = ZonaHorariaLima.AHoraLocal(ahora);
        var horaActual = TimeOnly.FromDateTime(ahoraLocal);

        var resultado = new List<HorarioDelDia>();
        foreach (var horario in horarios)
        {
            var unidadesDelHorario = unidades
                .Where(unidad => TimeOnly.FromDateTime(
                        ZonaHorariaLima.AHoraLocal(unidad.FechaHoraSalida)) == horario)
                .ToList();

            var asientosLibres = 0;
            var yaSalio = true;
            if (unidadesDelHorario.Count > 0)
            {
                yaSalio = true;
                foreach (var unidad in unidadesDelHorario)
                {
                    if (unidad.FechaHoraSalidaReal is not null ||
                        unidad.Estado is EstadoUnidadDeSalida.EnViaje
                            or EstadoUnidadDeSalida.Llego
                            or EstadoUnidadDeSalida.Perdida)
                    {
                        continue;
                    }

                    yaSalio = false;
                    if (!unidad.AdmitePasajes)
                    {
                        continue; // ya autorizada: no vende, aunque le sobren asientos
                    }

                    var tipo = await _parametros.BuscarTipoDeVehiculoAsync(unidad.TipoVehiculoId)
                        ?? tipoPorDefecto;
                    var ocupados = await _unidades.ContarAsientosOcupadosAsync(unidad.Id);
                    asientosLibres += Math.Max(0, tipo.CantidadDeAsientos - ocupados);
                }
            }
            else
            {
                yaSalio = fecha < hoy || (fecha == hoy && horaActual >= horario);
                asientosLibres = yaSalio ? 0 : tipoPorDefecto.CantidadDeAsientos;
            }

            resultado.Add(new HorarioDelDia(horario, asientosLibres, yaSalio));
        }

        return resultado;
    }

    public async Task<UnidadDeSalidaDisponible> AbrirUnidadAsync(
        Sentido sentido,
        DateTime fechaHoraLocal,
        SolicitudDeUnidadDeSalida solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var fechaHoraSalida = ZonaHorariaLima.ALocalAUtc(fechaHoraLocal);
        var plazo = await _servicioParametros.ObtenerPlazoDeReservaAsync();
        var ahora = _reloj.Ahora;
        var horaLocal = ZonaHorariaLima.AHoraLocal(fechaHoraSalida);

        if (fechaHoraSalida <= ahora || fechaHoraSalida > ahora.AddDays(plazo))
        {
            throw new ReglaDeNegocioException(
                $"La salida debe ser desde ahora hasta dentro de {plazo} días.",
                "fechaHora");
        }

        var horarios = await _servicioParametros.ObtenerHorariosAsync();
        if (!horarios.Contains(new TimeOnly(horaLocal.Hour, horaLocal.Minute)))
        {
            throw new ReglaDeNegocioException(
                "Elija uno de los horarios de salida configurados.",
                "fechaHora");
        }

        var tipo = await _parametros.BuscarTipoDeVehiculoAsync(solicitud.TipoVehiculoId)
            ?? throw new ReglaDeNegocioException(
                "Elija un tipo de vehículo válido.",
                "tipoVehiculoId");

        if (await YaSeRegistroAsync())
        {
            var existentes = await _unidades.ListarPorSalidaAsync(sentido, fechaHoraSalida);
            var registrada = existentes.LastOrDefault();
            if (registrada is not null)
            {
                return registrada;
            }
        }

        var numero = await _unidades.SiguienteNumeroAsync(sentido, fechaHoraSalida);
        var unidad = new UnidadDeSalida(numero, sentido, tipo.Id, fechaHoraSalida, Actor);

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            var id = await _unidades.RegistrarAsync(unidad);
            unidad.AsignarId(id);
            await RegistrarBitacoraAsync(unidad, id);
        });

        return new UnidadDeSalidaDisponible(
            unidad.Id,
            unidad.Numero,
            unidad.GrupoId,
            unidad.Sentido
                ?? throw new InvalidOperationException(
                    "Una unidad individual debe tener sentido."),
            unidad.TipoVehiculoId,
            tipo.Nombre,
            tipo.CantidadDeAsientos,
            [],
            unidad.FechaHoraSalida,
            unidad.Estado,
            unidad.AbiertaPor);
    }

    /// <summary>
    /// Elimina una unidad individual que se abrió de más: solo si su salida no pasó y ningún
    /// pasaje la usa (tampoco uno anulado, que se conserva en el historial con su unidad).
    /// Las unidades de un grupo se quitan desde el grupo.
    /// </summary>
    public async Task EliminarUnidadAsync(long id)
    {
        if (await YaSeRegistroAsync())
        {
            return; // reintento de una eliminación que ya se hizo
        }

        var unidad = await _unidades.BuscarAsync(id)
            ?? throw new ReglaDeNegocioException(
                "Esa unidad ya no existe. Se actualizó la lista de unidades.",
                "unidadDeSalidaId");

        if (unidad.GrupoId is not null)
        {
            throw new ReglaDeNegocioException(
                $"La Unidad {unidad.Numero} es de un grupo: se quita desde el detalle del grupo.",
                "unidadDeSalidaId");
        }

        if (!unidad.AdmitePasajes)
        {
            throw new ReglaDeNegocioException(
                $"La Unidad {unidad.Numero} ya fue autorizada o salió; no se puede eliminar.",
                "unidadDeSalidaId");
        }

        if (unidad.FechaHoraSalida <= _reloj.Ahora)
        {
            throw new ReglaDeNegocioException(
                $"La salida de la Unidad {unidad.Numero} ya pasó; no se puede eliminar.",
                "unidadDeSalidaId");
        }

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            if (!await _unidades.EliminarSinPasajesAsync(id))
            {
                throw new ReglaDeNegocioException(
                    $"No se puede eliminar la Unidad {unidad.Numero}: tiene pasajes registrados " +
                    "(también cuentan los anulados).",
                    "unidadDeSalidaId");
            }

            if (unidad.ConductorId is int conductorId)
            {
                await _cola.DevolverAsync(conductorId, unidad.Sentido, unidad.FechaHoraSalida);
            }

            await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
                OperacionEliminarUnidad,
                null,
                null,
                JsonSerializer.Serialize(Guardado(unidad, id)),
                null));
        });
    }

    private Usuario Actor =>
        _contexto.Usuario
        ?? throw new InvalidOperationException("No se encontró el usuario de la sesión.");

    private Task<bool> YaSeRegistroAsync() =>
        _contexto.ClaveDeOperacion is Guid clave
            ? _bitacora.ExisteAsync(clave)
            : Task.FromResult(false);

    private async Task RegistrarBitacoraAsync(UnidadDeSalida unidad, long id)
    {
        await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
            OperacionAbrirUnidad,
            null,
            null,
            null,
            JsonSerializer.Serialize(Guardado(unidad, id))));
    }

    private static UnidadDeSalidaGuardada Guardado(UnidadDeSalida unidad, long id) =>
        new(
            id,
            unidad.Numero,
            unidad.GrupoId,
            unidad.Sentido
                ?? throw new InvalidOperationException(
                    "Una unidad individual debe tener sentido."),
            unidad.TipoVehiculoId,
            unidad.FechaHoraSalida,
            unidad.Estado,
            unidad.AbiertaPorId,
            unidad.AbiertaPor);
}
