using Kataleya.Aplicacion.Time;
using Kataleya.Contratos.Seguridad;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

public sealed class OpcionesDeSeguridad
{
    public const string Seccion = "Seguridad";

    public int LimiteAccesosPorHora { get; set; } = 20;

    public int LimiteBloqueosPorDia { get; set; } = 3;
}

public sealed class ServicioSeguridad
{
    private readonly IRepositorioAccesosFallidos _accesosFallidos;
    private readonly IRepositorioBitacora _bitacora;
    private readonly ServicioCopiaDeDatos _copias;
    private readonly IReloj _reloj;
    private readonly OpcionesDeSeguridad _opciones;

    public ServicioSeguridad(
        IRepositorioAccesosFallidos accesosFallidos,
        IRepositorioBitacora bitacora,
        ServicioCopiaDeDatos copias,
        IReloj reloj,
        OpcionesDeSeguridad? opciones = null)
    {
        _accesosFallidos = accesosFallidos ?? throw new ArgumentNullException(nameof(accesosFallidos));
        _bitacora = bitacora ?? throw new ArgumentNullException(nameof(bitacora));
        _copias = copias ?? throw new ArgumentNullException(nameof(copias));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _opciones = opciones ?? new OpcionesDeSeguridad();
    }

    public async Task<ResumenDeSeguridad> ObtenerResumenAsync(
        PeriodoDeSeguridad periodo = PeriodoDeSeguridad.Ultimos7Dias,
        CancellationToken cancelacion = default)
    {
        var hoyLocal = ZonaHorariaLima.FechaLocal(_reloj.Ahora);
        var dias = periodo switch
        {
            PeriodoDeSeguridad.Hoy => 1,
            PeriodoDeSeguridad.Ultimos30Dias => 30,
            _ => 7
        };

        var desdeLocal = hoyLocal.AddDays(-(dias - 1));
        var desdeUtc = ZonaHorariaLima.ALocalAUtc(desdeLocal.ToDateTime(TimeOnly.MinValue));
        var hastaUtc = ZonaHorariaLima.ALocalAUtc(hoyLocal.AddDays(1).ToDateTime(TimeOnly.MinValue));

        var limitePorHora = _opciones.LimiteAccesosPorHora > 0 ? _opciones.LimiteAccesosPorHora : 20;
        var limiteBloqueosPorDia = _opciones.LimiteBloqueosPorDia > 0 ? _opciones.LimiteBloqueosPorDia : 3;

        var accesos = await _accesosFallidos.ListarAsync(desdeUtc, hastaUtc, cancelacion);
        var sospechosas = await _accesosFallidos.BuscarDireccionesSospechosasAsync(
            desdeUtc,
            hastaUtc,
            limitePorHora,
            cancelacion);
        var bloqueos = await _bitacora.BuscarBloqueosAsync(desdeUtc, hastaUtc);
        var estadoCopia = await _copias.ObtenerEstadoAsync();

        var porDia = accesos
            .GroupBy(a => ZonaHorariaLima.FechaLocal(a.FechaHora))
            .OrderByDescending(g => g.Key)
            .Select(g => new AccesosPorDia(g.Key, g.Count()))
            .ToList();

        var porCuenta = accesos
            .GroupBy(a => string.IsNullOrWhiteSpace(a.NombreUsuario) ? "Cuenta que no existe" : a.NombreUsuario)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => new AccesosPorCuenta(g.Key, g.Count()))
            .ToList();

        var topDirecciones = accesos
            .GroupBy(a => a.DireccionIp)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key, StringComparer.Ordinal)
            .Take(10)
            .Select(g => new AccesosPorDireccion(g.Key, g.Count()))
            .ToList();

        var cuentasBloqueadas = bloqueos
            .Select(b => new BloqueoDeCuenta(
                ZonaHorariaLima.AHoraLocal(b.FechaHora),
                b.Usuario.NombreUsuario,
                b.Operacion))
            .ToList();

        var frenados = accesos.Count(a => a.FrenadoPorLimite);

        var diaConMasBloqueos = bloqueos
            .GroupBy(b => ZonaHorariaLima.FechaLocal(b.FechaHora))
            .OrderByDescending(g => g.Count())
            .FirstOrDefault(g => g.Count() >= limiteBloqueosPorDia);

        var posibleAtaque = sospechosas.Count > 0 || diaConMasBloqueos is not null;
        string? motivoDelAviso = null;
        string Cuando(DateOnly fecha) => fecha == hoyLocal ? "hoy" : $"el {fecha:dd/MM/yyyy}";
        if (sospechosas.Count > 0)
        {
            var top = sospechosas[0];
            var horaLocal = ZonaHorariaLima.AHoraLocal(top.HoraUtc);
            motivoDelAviso =
                $"Posible ataque: {Cuando(DateOnly.FromDateTime(horaLocal))} hubo {top.Cantidad} accesos fallidos entre las {horaLocal:HH}:00 y las {horaLocal.AddHours(1):HH}:00 desde la dirección {top.DireccionIp}.";
        }
        else if (diaConMasBloqueos is not null)
        {
            motivoDelAviso =
                $"Posible ataque: {Cuando(diaConMasBloqueos.Key)} hubo {diaConMasBloqueos.Count()} bloqueos de cuenta: " +
                string.Join(", ", diaConMasBloqueos
                    .OrderBy(b => b.FechaHora)
                    .Select(b => $"{b.Usuario.NombreUsuario} ({ZonaHorariaLima.AHoraLocal(b.FechaHora):HH:mm})")) + ".";
        }

        return new ResumenDeSeguridad(
            periodo,
            accesos.Count,
            porDia,
            porCuenta,
            topDirecciones,
            cuentasBloqueadas,
            frenados,
            posibleAtaque,
            motivoDelAviso,
            new EstadoDeCopiaDeSeguridad(
                estadoCopia.FechaHoraUltimaCopia is null
                    ? null
                    : ZonaHorariaLima.AHoraLocal(estadoCopia.FechaHoraUltimaCopia.Value),
                estadoCopia.UltimaCopiaCorrecta,
                estadoCopia.FallosSeguidos));
    }
}
