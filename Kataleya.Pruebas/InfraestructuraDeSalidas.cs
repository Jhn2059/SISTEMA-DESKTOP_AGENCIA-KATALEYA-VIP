using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Pruebas;

internal sealed class RepositorioVehiculosFalso : IRepositorioVehiculos
{
    private int _siguienteId = 1;

    public List<Vehiculo> Vehiculos { get; } = [];

    public Vehiculo Sembrar(string placa, short tipoVehiculoId, TitularDelVehiculo titular)
    {
        var vehiculo = Vehiculo.Reconstruir(new VehiculoGuardado(
            _siguienteId++,
            placa.Trim().ToUpperInvariant(),
            tipoVehiculoId,
            titular,
            EstadoVehiculo.Activo));
        Vehiculos.Add(vehiculo);
        return vehiculo;
    }

    public Task<IReadOnlyList<Vehiculo>> ListarAsync() =>
        Task.FromResult<IReadOnlyList<Vehiculo>>(
            Vehiculos.OrderBy(vehiculo => vehiculo.Placa, StringComparer.OrdinalIgnoreCase).ToList());

    public Task<Vehiculo?> BuscarAsync(int id) =>
        Task.FromResult(Vehiculos.FirstOrDefault(vehiculo => vehiculo.Id == id));

    public Task<Vehiculo?> BuscarPorPlacaAsync(string placa, int? excluirId = null)
    {
        var normalizada = placa?.Trim() ?? string.Empty;
        return Task.FromResult(Vehiculos.FirstOrDefault(vehiculo =>
            vehiculo.Id != excluirId &&
            vehiculo.Placa.Equals(normalizada, StringComparison.OrdinalIgnoreCase)));
    }

    public Task<int> RegistrarAsync(Vehiculo vehiculo)
    {
        var id = _siguienteId++;
        Vehiculos.Add(vehiculo);
        return Task.FromResult(id);
    }

    public Task ActualizarAsync(Vehiculo vehiculo) => Task.CompletedTask;
}

internal sealed class RepositorioConductoresFalso : IRepositorioConductores
{
    private int _siguienteId = 1;

    public List<Conductor> Conductores { get; } = [];

    public Conductor Sembrar(
        string nombre,
        TipoDeConductor tipo = TipoDeConductor.Fijo,
        int? vehiculoId = null,
        string documento = "12345678",
        DateOnly? licenciaVencimiento = null,
        EstadoConductor estado = EstadoConductor.Activo)
    {
        var conductor = Conductor.Reconstruir(new ConductorGuardado(
            _siguienteId++,
            nombre,
            TipoDocumento.DNI,
            documento,
            "999888777",
            tipo,
            estado,
            "Q12345678",
            "A-IIa",
            licenciaVencimiento ?? new DateOnly(2027, 12, 31),
            null,
            null,
            vehiculoId,
            null));
        Conductores.Add(conductor);
        return conductor;
    }

    public Task<IReadOnlyList<Conductor>> ListarAsync() =>
        Task.FromResult<IReadOnlyList<Conductor>>(
            Conductores.OrderBy(conductor => conductor.NombreCompleto, StringComparer.OrdinalIgnoreCase)
                .ThenBy(conductor => conductor.Id)
                .ToList());

    public Task<Conductor?> BuscarAsync(int id) =>
        Task.FromResult(Conductores.FirstOrDefault(conductor => conductor.Id == id));

    public Task<Conductor?> BuscarPorUsuarioAsync(int usuarioId) =>
        Task.FromResult(Conductores.FirstOrDefault(conductor => conductor.UsuarioId == usuarioId));

    public Task<Conductor?> BuscarPorDocumentoAsync(
        TipoDocumento tipo,
        string numeroDocumento)
    {
        var numero = numeroDocumento?.Trim() ?? string.Empty;
        return Task.FromResult(Conductores.FirstOrDefault(conductor =>
            conductor.TipoDocumento == tipo && conductor.NumeroDocumento == numero));
    }

    public Task<Conductor?> BuscarFijoPorVehiculoAsync(
        int vehiculoId,
        int? excluirConductorId = null) =>
        Task.FromResult(Conductores.FirstOrDefault(conductor =>
            conductor.Id != excluirConductorId &&
            conductor.VehiculoId == vehiculoId &&
            conductor.Tipo == TipoDeConductor.Fijo &&
            conductor.Estado != EstadoConductor.Retirado));

    public Task<bool> ExisteCuentaVinculadaAsync(int usuarioId, int? excluirConductorId = null) =>
        Task.FromResult(Conductores.Any(conductor =>
            conductor.Id != excluirConductorId && conductor.UsuarioId == usuarioId));

    public Task<int> RegistrarAsync(Conductor conductor)
    {
        var id = _siguienteId++;
        Conductores.Add(conductor);
        return Task.FromResult(id);
    }

    public Task ActualizarAsync(Conductor conductor) => Task.CompletedTask;
}

internal sealed class RepositorioTurnosFalso : IRepositorioTurnos
{
    private long _siguienteId = 1;

    public List<Turno> Turnos { get; } = [];

    public Task<Turno?> BuscarAsync(long id) =>
        Task.FromResult(Turnos.FirstOrDefault(turno => turno.Id == id));

    public Task<Turno?> BuscarDelDiaAsync(int conductorId, short sedeId, DateOnly fecha) =>
        Task.FromResult(Turnos.FirstOrDefault(turno =>
            turno.ConductorId == conductorId &&
            turno.SedeId == sedeId &&
            turno.Fecha == fecha));

    public Task<IReadOnlyList<Turno>> ListarDelDiaAsync(DateOnly fecha, short? sedeId = null) =>
        Task.FromResult<IReadOnlyList<Turno>>(Turnos
            .Where(turno => turno.Fecha == fecha && (sedeId is null || turno.SedeId == sedeId))
            .OrderBy(turno => turno.SedeId)
            .ThenBy(turno => turno.FueraDeHora)
            .ThenBy(turno => turno.Lugar ?? short.MaxValue)
            .ThenBy(turno => turno.Id)
            .ToList());

    public Task<IReadOnlyList<Turno>> ListarEnColaAsync(short sedeId, DateOnly fecha) =>
        Task.FromResult<IReadOnlyList<Turno>>(Turnos
            .Where(turno =>
                turno.SedeId == sedeId &&
                turno.Fecha == fecha &&
                turno.Estado == EstadoTurno.EnCola)
            .OrderBy(turno => turno.FueraDeHora)
            .ThenBy(turno => turno.Lugar ?? short.MaxValue)
            .ThenBy(turno => turno.Id)
            .ToList());

    public Task<short> SiguienteLugarAsync(short sedeId, DateOnly fecha)
    {
        var maximo = Turnos
            .Where(turno => turno.SedeId == sedeId && turno.Fecha == fecha)
            .Select(turno => (int)(turno.Lugar ?? 0))
            .DefaultIfEmpty(0)
            .Max();
        return Task.FromResult((short)(maximo + 1));
    }

    public Task<int> ContarAusenciasAsync(int conductorId) =>
        Task.FromResult(Turnos.Count(turno =>
            turno.ConductorId == conductorId && turno.Estado == EstadoTurno.Ausente));

    public Task<int> LimpiarFotosAnterioresAsync(DateOnly fechaCorte)
    {
        var limpiadas = 0;
        foreach (var turno in Turnos)
        {
            if (turno.Fecha < fechaCorte && turno.RutaFoto is not null)
            {
                turno.QuitarFoto();
                limpiadas++;
            }
        }

        return Task.FromResult(limpiadas);
    }

    public Task<long> RegistrarAsync(Turno turno)
    {
        var id = _siguienteId++;
        Turnos.Add(turno);
        return Task.FromResult(id);
    }

    public Task ActualizarAsync(Turno turno) => Task.CompletedTask;
}

internal sealed class RepositorioAveriasFalso : IRepositorioAverias
{
    private long _siguienteId = 1;

    public List<Averia> Averias { get; } = [];

    public Task<Averia?> BuscarAsync(long id) =>
        Task.FromResult(Averias.FirstOrDefault(averia => averia.Id == id));

    public Task<long> RegistrarAsync(Averia averia)
    {
        var id = _siguienteId++;
        Averias.Add(averia);
        return Task.FromResult(id);
    }

    public Task ActualizarAsync(Averia averia) => Task.CompletedTask;

    public Task<Averia?> BuscarActivaPorUnidadAsync(long unidadSalidaId) =>
        Task.FromResult(Averias
            .Where(averia => averia.UnidadSalidaId == unidadSalidaId && !averia.EstaResuelta)
            .OrderByDescending(averia => averia.Id)
            .FirstOrDefault());

    public Task<IReadOnlyList<Averia>> ListarPorUnidadAsync(long unidadSalidaId) =>
        Task.FromResult<IReadOnlyList<Averia>>(Averias
            .Where(averia => averia.UnidadSalidaId == unidadSalidaId)
            .OrderBy(averia => averia.FechaHora)
            .ThenBy(averia => averia.Id)
            .ToList());
}

internal sealed class RepositorioLiquidacionesFalso : IRepositorioLiquidaciones
{
    private long _siguienteId = 1;

    public List<Liquidacion> Liquidaciones { get; } = [];

    public RepositorioUnidadesSalidaFalso? Unidades { get; set; }

    public RepositorioPasajesFalso? Pasajes { get; set; }

    public RepositorioPagosFalso? Pagos { get; set; }

    public RepositorioConductoresFalso? Conductores { get; set; }

    public RepositorioVehiculosFalso? Vehiculos { get; set; }

    public Task<Liquidacion?> BuscarPorUnidadAsync(long unidadSalidaId) =>
        Task.FromResult(Liquidaciones.FirstOrDefault(liquidacion =>
            liquidacion.UnidadSalidaId == unidadSalidaId));

    public Task<long> RegistrarAsync(Liquidacion liquidacion)
    {
        var id = _siguienteId++;
        Liquidaciones.Add(liquidacion);
        return Task.FromResult(id);
    }

    public Task<IReadOnlyList<Liquidacion>> ListarPorConductorAsync(
        int conductorId,
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo) =>
        Task.FromResult<IReadOnlyList<Liquidacion>>(Liquidaciones
            .Where(liquidacion =>
                liquidacion.ConductorId == conductorId &&
                liquidacion.FechaHora >= desdeUtc &&
                liquidacion.FechaHora < hastaUtcExclusivo)
            .OrderByDescending(liquidacion => liquidacion.FechaHora)
            .ThenByDescending(liquidacion => liquidacion.Id)
            .ToList());

    public Task<IReadOnlyList<UnidadPorLiquidar>> ListarUnidadesPorLiquidarAsync()
    {
        if (Unidades is null)
        {
            return Task.FromResult<IReadOnlyList<UnidadPorLiquidar>>([]);
        }

        var resultado = Unidades.Unidades
            .Where(unidad =>
                unidad.FechaHoraSalidaReal is not null &&
                unidad.ConductorId is not null &&
                Liquidaciones.All(liquidacion => liquidacion.UnidadSalidaId != unidad.Id))
            .OrderByDescending(unidad => unidad.FechaHoraSalidaReal)
            .ThenByDescending(unidad => unidad.Id)
            .Select(unidad =>
            {
                var conductor = unidad.ConductorId is int conductorId
                    ? Conductores?.Conductores.FirstOrDefault(item => item.Id == conductorId)
                    : null;
                var vehiculo = unidad.VehiculoId is int vehiculoId
                    ? Vehiculos?.Vehiculos.FirstOrDefault(item => item.Id == vehiculoId)
                    : null;
                return new UnidadPorLiquidar(
                    unidad.Id,
                    unidad.Numero,
                    unidad.Sentido,
                    unidad.FechaHoraSalida,
                    unidad.FechaHoraSalidaReal,
                    unidad.ConductorId ?? 0,
                    conductor?.NombreCompleto ?? string.Empty,
                    vehiculo?.Placa,
                    unidad.PasajerosAlSalir ?? 0);
            })
            .ToList();

        return Task.FromResult<IReadOnlyList<UnidadPorLiquidar>>(resultado);
    }

    public Task<CobradoDeLaUnidad> ObtenerCobradoDeLaUnidadAsync(long unidadSalidaId)
    {
        var unidad = Unidades?.Unidades.FirstOrDefault(item => item.Id == unidadSalidaId);
        if (unidad is null || Pagos is null || Pasajes is null)
        {
            return Task.FromResult(new CobradoDeLaUnidad(0, 0, 0, 0));
        }

        decimal efectivo = 0, yape = 0, plin = 0;
        foreach (var pago in Pagos.Pagos)
        {
            if (pago.Tipo == TipoDeMovimiento.Devolucion)
            {
                continue;
            }

            var corresponde = false;
            if (pago.PasajeId is long pasajeId)
            {
                var pasaje = Pasajes.Pasajes.FirstOrDefault(item => item.Id == pasajeId);
                corresponde = pasaje is not null &&
                    pasaje.UnidadDeSalidaId == unidad.Id &&
                    pasaje.Estado is not (EstadoPasaje.Anulado or EstadoPasaje.NoSePresento);
            }
            else if (pago.GrupoId is long grupoId && unidad.GrupoId is long unidadGrupoId)
            {
                corresponde = grupoId == unidadGrupoId;
            }

            if (!corresponde)
            {
                continue;
            }

            switch (pago.MedioDePago)
            {
                case MedioPago.Efectivo:
                    efectivo += pago.Monto;
                    break;
                case MedioPago.Yape:
                    yape += pago.Monto;
                    break;
                case MedioPago.Plin:
                    plin += pago.Monto;
                    break;
            }
        }

        return Task.FromResult(new CobradoDeLaUnidad(
            efectivo,
            yape,
            plin,
            unidad.PasajerosAlSalir ?? 0));
    }
}

internal sealed class RepositorioMovimientosFalso : IRepositorioMovimientos
{
    private long _siguienteId = 1;

    public List<MovimientoDeDinero> Movimientos { get; } = [];

    public RepositorioCocheraFalso? Cochera { get; set; }

    public RepositorioVehiculosFalso? Vehiculos { get; set; }

    public RepositorioConductoresFalso? Conductores { get; set; }

    public Task<long> RegistrarAsync(MovimientoDeDinero movimiento)
    {
        var id = _siguienteId++;
        Movimientos.Add(movimiento);
        return Task.FromResult(id);
    }

    public Task<IReadOnlyList<MovimientoDeDinero>> ListarAsync(FiltroDeMovimientos filtro)
    {
        var resultado = Filtrar(filtro)
            .OrderByDescending(movimiento => movimiento.Fecha)
            .ThenByDescending(movimiento => movimiento.Id)
            .Skip((Math.Max(1, filtro.Pagina) - 1) * 50)
            .Take(50)
            .ToList();
        return Task.FromResult<IReadOnlyList<MovimientoDeDinero>>(resultado);
    }

    public Task<int> ContarAsync(FiltroDeMovimientos filtro) =>
        Task.FromResult(Filtrar(filtro).Count());

    public Task<DineroDelMes> ObtenerDineroDelMesAsync(
        DateOnly mes,
        decimal mensualidadDeCochera)
    {
        var inicio = new DateOnly(mes.Year, mes.Month, 1);
        var fin = inicio.AddMonths(1);
        var delMes = Movimientos
            .Where(movimiento => movimiento.Fecha >= inicio && movimiento.Fecha < fin)
            .ToList();

        var ambitos = Enum.GetValues<AmbitoDelMovimiento>()
            .Select(ambito => new ResumenPorAmbitoDelMes(
                ambito,
                delMes.Where(m => m.Ambito == ambito && m.Tipo == TipoDeMovimientoDeDinero.Ingreso)
                    .Sum(m => m.Importe),
                delMes.Where(m => m.Ambito == ambito && m.Tipo == TipoDeMovimientoDeDinero.Egreso)
                    .Sum(m => m.Importe)))
            .ToList();

        var automaticos = delMes.Where(m => m.Origen == OrigenDelMovimiento.Automatico).ToList();
        var comisiones = automaticos
            .Where(m => m.Concepto.StartsWith("Comisión", StringComparison.OrdinalIgnoreCase))
            .ToList();
        var reingresos = automaticos
            .Where(m => m.Concepto.StartsWith("Reingreso", StringComparison.OrdinalIgnoreCase))
            .Sum(m => m.Importe);
        var multas = automaticos
            .Where(m => m.Concepto.StartsWith("Multa", StringComparison.OrdinalIgnoreCase))
            .Sum(m => m.Importe);

        var cocheraCobrada = Cochera?.Pagos
            .Where(pago => PagoDeCochera.MesDe(pago.Mes) == inicio)
            .Sum(pago => pago.Importe) ?? 0;

        var cocheraPendienteCantidad = 0;
        if (Vehiculos is not null && Cochera is not null)
        {
            foreach (var vehiculo in Vehiculos.Vehiculos.Where(v =>
                         v.Estado == EstadoVehiculo.Activo &&
                         v.Titular == TitularDelVehiculo.Propio))
            {
                var delVehiculo = Conductores?.Conductores
                    .Where(conductor => conductor.VehiculoId == vehiculo.Id)
                    .ToList() ?? [];
                var soloRetirados = delVehiculo.Count > 0 &&
                    delVehiculo.All(conductor => conductor.Estado == EstadoConductor.Retirado);
                if (soloRetirados)
                {
                    continue;
                }

                if (Cochera.Pagos.All(pago =>
                        pago.VehiculoId != vehiculo.Id ||
                        PagoDeCochera.MesDe(pago.Mes) != inicio))
                {
                    cocheraPendienteCantidad++;
                }
            }
        }

        var comisionesPorVehiculo = comisiones
            .GroupBy(movimiento => movimiento.VehiculoId ?? 0)
            .Select(grupo => new ComisionPorVehiculoDelMes(
                grupo.Key,
                Vehiculos?.Vehiculos.FirstOrDefault(v => v.Id == grupo.Key)?.Placa ?? string.Empty,
                grupo.Sum(movimiento => movimiento.Importe)))
            .OrderBy(item => item.Placa, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var porMedio = new[] { MedioPago.Efectivo, MedioPago.Yape, MedioPago.Plin }
            .Select(medio => new ResumenPorMedioDelMes(
                medio,
                delMes.Where(m => m.Medio == medio && m.Tipo == TipoDeMovimientoDeDinero.Ingreso)
                    .Sum(m => m.Importe),
                delMes.Where(m => m.Medio == medio && m.Tipo == TipoDeMovimientoDeDinero.Egreso)
                    .Sum(m => m.Importe)))
            .ToList();

        return Task.FromResult(new DineroDelMes(
            inicio,
            ambitos,
            cocheraCobrada,
            cocheraPendienteCantidad * mensualidadDeCochera,
            reingresos,
            multas,
            comisiones.Sum(movimiento => movimiento.Importe),
            comisionesPorVehiculo,
            porMedio));
    }

    private IEnumerable<MovimientoDeDinero> Filtrar(FiltroDeMovimientos filtro) =>
        Movimientos.Where(movimiento =>
            movimiento.Fecha >= filtro.Desde &&
            movimiento.Fecha <= filtro.Hasta &&
            (filtro.Ambito is null || movimiento.Ambito == filtro.Ambito) &&
            (filtro.Tipo is null || movimiento.Tipo == filtro.Tipo));
}

internal sealed class RepositorioCocheraFalso : IRepositorioCochera
{
    private long _siguienteId = 1;

    public List<PagoDeCochera> Pagos { get; } = [];

    public Task<IReadOnlyList<PagoDeCochera>> ListarDelMesAsync(DateOnly mes)
    {
        var normalizado = PagoDeCochera.MesDe(mes);
        return Task.FromResult<IReadOnlyList<PagoDeCochera>>(Pagos
            .Where(pago => PagoDeCochera.MesDe(pago.Mes) == normalizado)
            .OrderBy(pago => pago.VehiculoId)
            .ToList());
    }

    public Task<PagoDeCochera?> BuscarAsync(int vehiculoId, DateOnly mes)
    {
        var normalizado = PagoDeCochera.MesDe(mes);
        return Task.FromResult(Pagos.FirstOrDefault(pago =>
            pago.VehiculoId == vehiculoId &&
            PagoDeCochera.MesDe(pago.Mes) == normalizado));
    }

    public Task<DateOnly?> BuscarMesImpagoAsync(int vehiculoId, DateOnly hastaMes)
    {
        var normalizado = PagoDeCochera.MesDe(hastaMes);
        var pagado = Pagos.Any(pago =>
            pago.VehiculoId == vehiculoId &&
            PagoDeCochera.MesDe(pago.Mes) == normalizado);
        return Task.FromResult<DateOnly?>(pagado ? null : normalizado);
    }

    public Task<long> RegistrarAsync(PagoDeCochera pago)
    {
        var id = _siguienteId++;
        Pagos.Add(pago);
        return Task.FromResult(id);
    }
}

internal sealed class RepositorioSancionesFalso : IRepositorioSanciones
{
    private long _siguienteId = 1;

    public List<Sancion> Sanciones { get; } = [];

    public Task<IReadOnlyList<Sancion>> ListarPorConductorAsync(int conductorId, int pagina) =>
        Task.FromResult<IReadOnlyList<Sancion>>(Sanciones
            .Where(sancion => sancion.ConductorId == conductorId)
            .OrderByDescending(sancion => sancion.Fecha)
            .ThenByDescending(sancion => sancion.Id)
            .Skip((Math.Max(1, pagina) - 1) * 50)
            .Take(50)
            .ToList());

    public Task<int> ContarPorConductorAsync(int conductorId) =>
        Task.FromResult(Sanciones.Count(sancion => sancion.ConductorId == conductorId));

    public Task<Sancion?> BuscarAsync(long id) =>
        Task.FromResult(Sanciones.FirstOrDefault(sancion => sancion.Id == id));

    public Task<long> RegistrarAsync(Sancion sancion)
    {
        var id = _siguienteId++;
        Sanciones.Add(sancion);
        return Task.FromResult(id);
    }

    public Task ActualizarAsync(Sancion sancion) => Task.CompletedTask;
}

internal sealed class RepositorioAvisosFalso : IRepositorioAvisos
{
    private long _siguienteId = 1;

    public List<Aviso> Avisos { get; } = [];

    public Task<long> RegistrarAsync(Aviso aviso)
    {
        var id = _siguienteId++;
        Avisos.Add(aviso);
        return Task.FromResult(id);
    }

    public Task<bool> ExisteAsync(
        TipoDeAviso tipo,
        int? conductorId,
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo) =>
        Task.FromResult(Avisos.Any(aviso =>
            aviso.Tipo == tipo &&
            aviso.ConductorId == conductorId &&
            aviso.FechaHora >= desdeUtc &&
            aviso.FechaHora < hastaUtcExclusivo));
}

internal sealed class RepositorioDispositivosFalso : IRepositorioDispositivos
{
    private readonly Dictionary<string, (int UsuarioId, DateTime FechaHora)> _tokens =
        new(StringComparer.Ordinal);

    public Task RegistrarAsync(int usuarioId, string token, DateTime fechaHora)
    {
        _tokens[token] = (usuarioId, fechaHora);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<string>> ListarTokensAsync() =>
        Task.FromResult<IReadOnlyList<string>>(_tokens.Keys.ToList());
}

internal sealed class AlmacenDeFotosFalso : IAlmacenDeFotos
{
    public Dictionary<string, (byte[] Contenido, DateTime SubidaUtc, string Carpeta)> Fotos { get; } = [];

    public DateTime? AhoraDeSubida { get; set; }

    public DateTime? UltimoCorteDeBorrado { get; private set; }

    public Task<string> SubirAsync(
        byte[] contenido,
        string extension,
        string carpeta,
        CancellationToken cancelacion = default)
    {
        var ruta = $"{carpeta}/{Guid.NewGuid():N}.{extension.TrimStart('.')}";
        Fotos[ruta] = (contenido, AhoraDeSubida ?? DateTime.UtcNow, carpeta);
        return Task.FromResult(ruta);
    }

    public Task<string?> ObtenerEnlaceAsync(
        string ruta,
        TimeSpan vigencia,
        CancellationToken cancelacion = default) =>
        Task.FromResult(Fotos.ContainsKey(ruta)
            ? $"https://fotos.test/{ruta}?vigencia={(int)vigencia.TotalSeconds}"
            : null);

    public Task<int> BorrarAnterioresAsync(
        string carpeta,
        DateTime corteUtc,
        CancellationToken cancelacion = default)
    {
        UltimoCorteDeBorrado = corteUtc;
        var claves = Fotos
            .Where(item =>
                item.Value.Carpeta == carpeta &&
                item.Value.SubidaUtc < corteUtc)
            .Select(item => item.Key)
            .ToList();
        foreach (var clave in claves)
        {
            Fotos.Remove(clave);
        }

        return Task.FromResult(claves.Count);
    }
}

internal sealed class EnviadorDeAvisosFalso : IEnviadorDeAvisos
{
    public List<(IReadOnlyCollection<string> Tokens, string Titulo, string Texto)> Enviados { get; } = [];

    public bool Fallar { get; set; }

    public Task EnviarAsync(
        IReadOnlyCollection<string> tokens,
        string titulo,
        string texto,
        CancellationToken cancelacion = default)
    {
        if (Fallar)
        {
            throw new HttpRequestException("Sin conexión con Firebase.");
        }

        Enviados.Add((tokens, titulo, texto));
        return Task.CompletedTask;
    }
}

internal sealed class ConsultaDeDniFalso : IConsultaDeDni
{
    public Dictionary<string, string?> Nombres { get; } = new(StringComparer.Ordinal);

    public List<string> Consultas { get; } = [];

    public string? Error { get; set; }

    public Task<string?> ObtenerNombreAsync(string dni)
    {
        Consultas.Add(dni);
        if (Error is not null)
        {
            throw new HttpRequestException(Error);
        }

        return Task.FromResult(Nombres.GetValueOrDefault(dni));
    }
}
