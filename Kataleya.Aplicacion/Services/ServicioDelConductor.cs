using Kataleya.Aplicacion.Excepciones;
using Kataleya.Aplicacion.Time;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

/// <summary>CDU-31 (punto 69): lo que ve el conductor de la sesión, y nada de otros (CD-3).</summary>
public sealed class ServicioDelConductor
{
    private readonly IRepositorioConductores _conductores;
    private readonly IRepositorioVehiculos _vehiculos;
    private readonly IRepositorioTurnos _turnos;
    private readonly IRepositorioUnidadesSalida _unidades;
    private readonly IRepositorioLiquidaciones _liquidaciones;
    private readonly IRepositorioAverias _averias;
    private readonly ServicioParametros _parametros;
    private readonly LectorDePasajeros _lector;
    private readonly IReloj _reloj;
    private readonly ContextoDeOperacion _contexto;

    public ServicioDelConductor(
        IRepositorioConductores conductores,
        IRepositorioVehiculos vehiculos,
        IRepositorioTurnos turnos,
        IRepositorioUnidadesSalida unidades,
        IRepositorioLiquidaciones liquidaciones,
        IRepositorioAverias averias,
        ServicioParametros parametros,
        LectorDePasajeros lector,
        IReloj reloj,
        ContextoDeOperacion contexto)
    {
        _conductores = conductores ?? throw new ArgumentNullException(nameof(conductores));
        _vehiculos = vehiculos ?? throw new ArgumentNullException(nameof(vehiculos));
        _turnos = turnos ?? throw new ArgumentNullException(nameof(turnos));
        _unidades = unidades ?? throw new ArgumentNullException(nameof(unidades));
        _liquidaciones = liquidaciones ?? throw new ArgumentNullException(nameof(liquidaciones));
        _averias = averias ?? throw new ArgumentNullException(nameof(averias));
        _parametros = parametros ?? throw new ArgumentNullException(nameof(parametros));
        _lector = lector ?? throw new ArgumentNullException(nameof(lector));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    /// <summary>El inicio según su momento: sin turno, en la cola, con salida, de viaje o llegó.</summary>
    public async Task<DatosDelInicioDelConductor> ObtenerInicioAsync()
    {
        var conductor = await BuscarConductorAsync();
        var sede = Actor.Sede;
        var hoy = ZonaHorariaLima.FechaLocal(_reloj.Ahora);
        var turno = await _turnos.BuscarDelDiaAsync(conductor.Id, sede.Id, hoy);
        // Desde ayer: puede seguir de viaje una unidad que salió la noche anterior.
        var unidades = await _unidades.ListarPorConductorEnRangoAsync(
            conductor.Id,
            InicioDelDia(hoy.AddDays(-1)),
            InicioDelDia(hoy.AddDays(1)));
        var deHoy = unidades
            .Where(unidad => ZonaHorariaLima.FechaLocal(unidad.FechaHoraSalida) == hoy)
            .ToList();

        var deViaje = unidades.LastOrDefault(unidad => unidad.Estado == EstadoUnidadDeSalida.EnViaje);
        var conSalida = deHoy.FirstOrDefault(unidad =>
            unidad.Estado is EstadoUnidadDeSalida.ConConductor or EstadoUnidadDeSalida.Autorizada);
        var llego = deHoy.LastOrDefault(unidad => unidad.Estado == EstadoUnidadDeSalida.Llego);
        var enCola = turno?.Estado == EstadoTurno.EnCola;

        var (momento, elegida) =
            deViaje is not null ? (MomentoDelConductor.DeViaje, deViaje)
            : conSalida is not null ? (MomentoDelConductor.ConSalida, conSalida)
            : enCola ? (MomentoDelConductor.EnCola, null)
            : llego is not null ? (MomentoDelConductor.Llego, llego)
            : (MomentoDelConductor.SinTurno, (UnidadDeSalida?)null);

        short? lugar = null;
        UnidadDeSalida? estimada = null;
        if (momento == MomentoDelConductor.EnCola)
        {
            (lugar, estimada) = await CalcularLugarAsync(turno!, sede, hoy);
        }

        SalidaDelConductor? salida = null;
        Vehiculo? deLaSalida = null;
        if (elegida is not null)
        {
            var liquidacion = await _liquidaciones.BuscarPorUnidadAsync(elegida.Id);
            deLaSalida = elegida.VehiculoId is int vehiculoId ? await _vehiculos.BuscarAsync(vehiculoId) : null;
            salida = MapeadorDelConductor.Salida(
                elegida,
                await _lector.LeerAsync(elegida),
                conductor,
                deLaSalida,
                liquidacion);
        }

        return new DatosDelInicioDelConductor(
            momento,
            hoy,
            turno is null ? null : MapeadorDelConductor.Turno(turno),
            lugar,
            turno?.FueraDeHora ?? false,
            estimada?.FechaHoraSalida,
            sede.Id,
            sede.Nombre,
            salida,
            salida?.Liquidacion,
            new DetalleDelInicioDelConductor(
                await _parametros.ObtenerHoraLimiteAsync(sede.Nombre),
                await DescribirAsync(
                    conductor.VehiculoId is int suyo ? await _vehiculos.BuscarAsync(suyo) : null),
                conductor.LicenciaVencimiento,
                estimada?.Numero,
                await DescribirAsync(deLaSalida),
                elegida?.FechaHoraAutorizacion,
                elegida?.PasajerosAlSalir,
                elegida is not null && await _averias.BuscarActivaPorUnidadAsync(elegida.Id) is not null));
    }

    /// <summary>«DEF-456 · Camioneta · propio».</summary>
    private async Task<string?> DescribirAsync(Vehiculo? vehiculo)
    {
        if (vehiculo is null)
        {
            return null;
        }

        var tipo = (await _parametros.ObtenerTiposDeVehiculoAsync())
            .FirstOrDefault(tipo => tipo.Id == vehiculo.TipoVehiculoId)?.Nombre;
        var titular = vehiculo.Titular == TitularDelVehiculo.Propio ? "propio" : "de la empresa";
        return tipo is null ? $"{vehiculo.Placa} · {titular}" : $"{vehiculo.Placa} · {tipo} · {titular}";
    }

    /// <summary>Sus salidas del mes con su liquidación, de solo lectura.</summary>
    public async Task<IReadOnlyList<SalidaDelConductor>> ListarSalidasDelMesAsync(DateOnly mes)
    {
        var conductor = await BuscarConductorAsync();
        var inicio = new DateOnly(mes.Year, mes.Month, 1);
        var desde = InicioDelDia(inicio);
        var unidades = await _unidades.ListarPorConductorEnRangoAsync(
            conductor.Id,
            desde,
            InicioDelDia(inicio.AddMonths(1)));
        var liquidaciones = (await _liquidaciones.ListarPorConductorAsync(
                conductor.Id,
                desde,
                _reloj.Ahora.AddDays(1)))
            .ToDictionary(liquidacion => liquidacion.UnidadSalidaId);
        var vehiculos = (await _vehiculos.ListarAsync()).ToDictionary(vehiculo => vehiculo.Id);
        var salidas = new List<SalidaDelConductor>();

        foreach (var unidad in unidades.OrderByDescending(unidad => unidad.FechaHoraSalida))
        {
            var sentido = await _lector.LeerSentidoAsync(unidad);
            var deIda = sentido != Sentido.IcaHuancayo;
            salidas.Add(MapeadorDelConductor.Salida(
                unidad,
                sentido,
                deIda ? "Huancayo" : "Ica",
                deIda ? "Ica" : "Huancayo",
                conductor,
                unidad.VehiculoId is int id ? vehiculos.GetValueOrDefault(id) : null,
                [],
                liquidaciones.GetValueOrDefault(unidad.Id)));
        }

        return salidas;
    }

    /// <summary>
    /// Su lugar en la cola y la hora de la unidad que le tocaría entre las que todavía no tienen
    /// conductor; si no hay una para él, vacío («Por confirmar»).
    /// </summary>
    private async Task<(short? Lugar, UnidadDeSalida? Estimada)> CalcularLugarAsync(
        Turno turno,
        Sede sede,
        DateOnly hoy)
    {
        var cola = await _turnos.ListarEnColaAsync(sede.Id, hoy);
        var indice = cola.ToList().FindIndex(item => item.Id == turno.Id);
        if (indice < 0)
        {
            return (null, null);
        }

        var sentido = ColaDeTurnos.SentidoDesde(sede);
        var libres = new List<UnidadDeSalida>();
        foreach (var unidad in await _unidades.ListarDelDiaAsync(
                     InicioDelDia(hoy),
                     InicioDelDia(hoy.AddDays(1))))
        {
            if (unidad.Estado == EstadoUnidadDeSalida.Abierta &&
                sentido is not null &&
                await _lector.LeerSentidoAsync(unidad) == sentido)
            {
                libres.Add(unidad);
            }
        }

        var suya = libres
            .OrderBy(unidad => unidad.FechaHoraSalida)
            .ThenBy(unidad => unidad.Numero)
            .ElementAtOrDefault(indice);
        return ((short)(indice + 1), suya);
    }

    private async Task<Conductor> BuscarConductorAsync() =>
        await _conductores.BuscarPorUsuarioAsync(Actor.Id)
            ?? throw new SinPermisoException("La cuenta no está vinculada a un conductor.");

    private static DateTime InicioDelDia(DateOnly fecha) =>
        ZonaHorariaLima.ALocalAUtc(fecha.ToDateTime(TimeOnly.MinValue));

    private Usuario Actor =>
        _contexto.Usuario ?? throw new InvalidOperationException("No hay un usuario autenticado.");
}
