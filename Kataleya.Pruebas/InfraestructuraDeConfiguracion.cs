using Kataleya.Aplicacion;
using Kataleya.Aplicacion.Services;
using Kataleya.Aplicacion.Time;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Pruebas;

internal sealed class RepositorioTarifasFalso : IRepositorioTarifas
{
    public List<Tarifa> Tarifas { get; } = [];

    public Task<Tarifa?> BuscarVigenteAsync(DateOnly fecha, Sentido sentido)
    {
        var programada = Tarifas
            .OfType<TarifaProgramada>()
            .Where(tarifa =>
                tarifa.Vigencia.Desde <= fecha &&
                fecha <= tarifa.Vigencia.Hasta &&
                (tarifa.Sentido is null || tarifa.Sentido == sentido))
            .OrderByDescending(tarifa => tarifa.Sentido == sentido)
            .ThenByDescending(tarifa => tarifa.Id)
            .FirstOrDefault();

        if (programada is not null)
        {
            return Task.FromResult<Tarifa?>(programada);
        }

        return Task.FromResult<Tarifa?>(
            Tarifas.OfType<TarifaRegular>().FirstOrDefault(tarifa => tarifa.Sentido == sentido));
    }

    public Task<IReadOnlyList<Tarifa>> ListarAsync() =>
        Task.FromResult<IReadOnlyList<Tarifa>>(Tarifas.OrderBy(tarifa => tarifa.Id).ToList());

    public Task<int> GuardarAsync(Tarifa tarifa)
    {
        if (tarifa.Id == 0)
        {
            var id = Tarifas.Count == 0 ? 1 : Tarifas.Max(item => item.Id) + 1;
            Tarifas.Add(ConId(tarifa, id));
            return Task.FromResult(id);
        }

        var indice = Tarifas.FindIndex(item => item.Id == tarifa.Id);
        if (indice >= 0)
        {
            Tarifas[indice] = tarifa;
        }

        return Task.FromResult(tarifa.Id);
    }

    public Task QuitarAsync(TarifaProgramada tarifa)
    {
        Tarifas.RemoveAll(item => item.Id == tarifa.Id);
        return Task.CompletedTask;
    }

    private static Tarifa ConId(Tarifa tarifa, int id) =>
        tarifa switch
        {
            TarifaRegular regular => Tarifa.Reconstruir(new TarifaGuardada(
                id,
                TipoDeTarifa.Regular,
                null,
                regular.Importe,
                null,
                regular.IdUsuario,
                regular.FijadaPor,
                regular.Sentido)),
            TarifaProgramada programada => Tarifa.Reconstruir(new TarifaGuardada(
                id,
                TipoDeTarifa.Programada,
                programada.Nombre,
                programada.Importe,
                programada.Vigencia,
                programada.IdUsuario,
                programada.FijadaPor,
                programada.Sentido)),
            _ => throw new ArgumentOutOfRangeException(nameof(tarifa))
        };
}

internal sealed class RepositorioParametrosFalso : IRepositorioParametros
{
    private readonly Dictionary<string, ParametroDelNegocio> _parametros =
        new(StringComparer.Ordinal);

    public List<TipoDeVehiculo> Tipos { get; } = [];

    public List<Destino> Destinos { get; } = [];

    public void Sembrar(string nombre, string valor)
    {
        _parametros[nombre] = new ParametroDelNegocio(nombre, valor);
    }

    public Task<ParametroDelNegocio?> BuscarAsync(string nombre) =>
        Task.FromResult(_parametros.GetValueOrDefault(nombre));

    public Task<IReadOnlyList<ParametroDelNegocio>> ListarAsync() =>
        Task.FromResult<IReadOnlyList<ParametroDelNegocio>>(
            _parametros.Values.OrderBy(parametro => parametro.Nombre, StringComparer.Ordinal).ToList());

    public Task<IReadOnlyList<TipoDeVehiculo>> ListarTiposDeVehiculoAsync() =>
        Task.FromResult<IReadOnlyList<TipoDeVehiculo>>(Tipos.ToList());

    public Task<TipoDeVehiculo?> BuscarTipoDeVehiculoAsync(short id) =>
        Task.FromResult(Tipos.FirstOrDefault(tipo => tipo.Id == id));

    public Task<IReadOnlyList<Destino>> ListarDestinosAsync() =>
        Task.FromResult<IReadOnlyList<Destino>>(
            Destinos.OrderBy(destino => destino.Orden).ToList());

    public Task<Destino?> BuscarDestinoAsync(short id) =>
        Task.FromResult(Destinos.FirstOrDefault(destino => destino.Id == id));

    public Task<Destino> AgregarDestinoAsync(string nombre, short orden)
    {
        for (var indice = 0; indice < Destinos.Count; indice++)
        {
            var existente = Destinos[indice];
            if (existente.Orden >= orden)
            {
                Destinos[indice] = Destino.Reconstruir(new DestinoGuardado(
                    existente.Id,
                    existente.Nombre,
                    (short)(existente.Orden + 1)));
            }
        }

        var id = (short)(Destinos.Count == 0 ? 1 : Destinos.Max(destino => destino.Id) + 1);
        var nuevo = Destino.Reconstruir(new DestinoGuardado(id, nombre.Trim(), orden));
        Destinos.Add(nuevo);
        return Task.FromResult(nuevo);
    }

    public Task QuitarDestinoAsync(short id)
    {
        Destinos.RemoveAll(destino => destino.Id == id);
        return Task.CompletedTask;
    }

    public Task GuardarAsync(ParametroDelNegocio parametro)
    {
        _parametros[parametro.Nombre] = ParametroDelNegocio.Reconstruir(
            new ParametroDelNegocioGuardado(
                parametro.Nombre,
                parametro.Valor,
                parametro.IdUsuario,
                DateTime.UtcNow));

        return Task.CompletedTask;
    }
}

internal sealed class RepositorioPasajesFalso : IRepositorioPasajes
{
    public int Cantidad { get; set; }
    public TimeOnly? HoraConsultada { get; private set; }
    public List<Pasaje> Pasajes { get; } = [];
    public bool AsientoOcupadoResultado { get; set; }
    public RepositorioUnidadesSalidaFalso? Unidades { get; set; }

    public Task<long> RegistrarAsync(Pasaje pasaje)
    {
        var id = Pasajes.Count == 0 ? 1L : Pasajes.Max(p => p.Id) + 1;
        Pasajes.Add(Clonar(pasaje, id, pasaje.Estado));
        return Task.FromResult(id);
    }

    public Task<Pasaje?> BuscarAsync(long id) =>
        Task.FromResult(Pasajes.FirstOrDefault(p => p.Id == id));

    public Task<Pasaje?> BuscarPorAsientoAsync(long unidadDeSalidaId, int numeroAsiento) =>
        Task.FromResult(Pasajes.FirstOrDefault(p =>
            p.UnidadDeSalidaId == unidadDeSalidaId &&
            p.NumeroAsiento == numeroAsiento &&
            p.Estado != EstadoPasaje.Anulado));

    public Task<IReadOnlyList<Pasaje>> ListarAsync(FiltroDePasajes filtro)
    {
        IEnumerable<Pasaje> consulta = Pasajes.Where(p =>
            ZonaHorariaLima.FechaLocal(p.FechaHoraSalida) == filtro.Fecha);

        if (filtro.Hora is not null)
        {
            consulta = consulta.Where(p =>
                TimeOnly.FromDateTime(ZonaHorariaLima.AHoraLocal(p.FechaHoraSalida)) == filtro.Hora);
        }

        if (filtro.Estado is not null)
        {
            consulta = consulta.Where(p => p.Estado == filtro.Estado);
        }

        if (!string.IsNullOrWhiteSpace(filtro.NumeroDocumento))
        {
            consulta = consulta.Where(p => p.NumeroDocumento == filtro.NumeroDocumento);
        }

        if (filtro.Sentido is not null && Unidades is not null)
        {
            var ids = Unidades.Unidades
                .Where(u => u.Sentido == filtro.Sentido)
                .Select(u => u.Id)
                .ToHashSet();

            consulta = consulta.Where(p =>
                p.UnidadDeSalidaId is long unidadId && ids.Contains(unidadId));
        }

        var pagina = consulta
            .OrderBy(p => p.FechaHoraSalida)
            .ThenBy(p => p.NumeroAsiento ?? int.MaxValue)
            .ThenBy(p => p.Id)
            .Skip((Math.Max(1, filtro.Pagina) - 1) * 50)
            .Take(50)
            .ToList();
        return Task.FromResult<IReadOnlyList<Pasaje>>(pagina);
    }

    public Task<IReadOnlyList<Pasaje>> ListarPorGrupoAsync(long grupoId) =>
        Task.FromResult<IReadOnlyList<Pasaje>>(Pasajes
            .Where(p => p.GrupoId == grupoId)
            .OrderBy(p => p.Id)
            .ToList());

    public Task<IReadOnlyList<Pasaje>> ListarPorUnidadAsync(long unidadId) =>
        Task.FromResult<IReadOnlyList<Pasaje>>(Pasajes
            .Where(p => p.UnidadDeSalidaId == unidadId && p.Estado != EstadoPasaje.Anulado)
            .OrderBy(p => p.NumeroAsiento ?? int.MaxValue)
            .ThenBy(p => p.Id)
            .ToList());

    public Task<string?> BuscarNombrePorDocumentoAsync(
        TipoDocumento tipo,
        string numeroDocumento)
    {
        var documento = numeroDocumento?.Trim() ?? string.Empty;
        var pasaje = Pasajes
            .Where(p =>
                p.TipoDocumento == tipo &&
                p.NumeroDocumento == documento &&
                p.Estado != EstadoPasaje.Anulado)
            .OrderByDescending(p => p.Id)
            .FirstOrDefault();

        return Task.FromResult(pasaje?.NombrePasajero);
    }

    public Task ActualizarEstadoAsync(long id, EstadoPasaje estado)
    {
        var indice = Pasajes.FindIndex(p => p.Id == id);
        if (indice >= 0)
        {
            Pasajes[indice] = Clonar(Pasajes[indice], id, estado);
        }

        return Task.CompletedTask;
    }

    public Task ActualizarAsync(Pasaje pasaje)
    {
        var indice = Pasajes.FindIndex(p => p.Id == pasaje.Id);
        if (indice >= 0)
        {
            Pasajes[indice] = Clonar(pasaje, pasaje.Id, pasaje.Estado);
        }

        return Task.CompletedTask;
    }

    public Task<int> ContarPasajesDelHorarioAsync(TimeOnly hora)
    {
        HoraConsultada = hora;
        return Task.FromResult(Cantidad);
    }

    public Task<bool> AsientoEstaOcupadoAsync(
        long unidadDeSalidaId,
        int numeroAsiento,
        long? excluirPasajeId = null) =>
        Task.FromResult(
            AsientoOcupadoResultado ||
            Pasajes.Any(p =>
                p.Id != excluirPasajeId &&
                p.UnidadDeSalidaId == unidadDeSalidaId &&
                p.NumeroAsiento == numeroAsiento &&
                p.Estado != EstadoPasaje.Anulado));

    public List<PasajeDeCuadre> AnuladosDeCuadre { get; } = [];

    public List<PasajeDeCuadre> PendientesDeCuadre { get; } = [];

    public Task<IReadOnlyList<PasajeDeCuadre>> ListarAnuladosEnPeriodoAsync(
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo,
        int? emisorId) =>
        Task.FromResult<IReadOnlyList<PasajeDeCuadre>>(AnuladosDeCuadre
            .Where(pasaje =>
                pasaje.FechaDeAnulacion >= desdeUtc &&
                pasaje.FechaDeAnulacion < hastaUtcExclusivo)
            .Where(pasaje => emisorId is null || pasaje.EmisorId == emisorId)
            .OrderBy(pasaje => pasaje.FechaDeAnulacion)
            .ThenBy(pasaje => pasaje.Id)
            .ToList());

    public Task<IReadOnlyList<PasajeDeCuadre>> ListarPendientesDeSaldoAsync(int? emisorId) =>
        Task.FromResult<IReadOnlyList<PasajeDeCuadre>>(PendientesDeCuadre
            .Where(pasaje => emisorId is null || pasaje.EmisorId == emisorId)
            .OrderBy(pasaje => pasaje.FechaHoraSalida)
            .ThenBy(pasaje => pasaje.Id)
            .ToList());

    public Task<IReadOnlyList<Pasaje>> ListarDelAnioAsync(
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo) =>
        Task.FromResult<IReadOnlyList<Pasaje>>(Pasajes
            .Where(pasaje =>
                pasaje.FechaHoraSalida >= desdeUtc &&
                pasaje.FechaHoraSalida < hastaUtcExclusivo)
            .OrderBy(pasaje => pasaje.FechaHoraSalida)
            .ThenBy(pasaje => pasaje.Id)
            .ToList());

    public Task<DateTime?> ObtenerPrimeraSalidaAntesDeAsync(DateTime hastaUtcExclusivo) =>
        Task.FromResult(Pasajes
            .Where(pasaje => pasaje.FechaHoraSalida < hastaUtcExclusivo)
            .Select(pasaje => (DateTime?)pasaje.FechaHoraSalida)
            .Min());

    public Task<int> EliminarDelAnioAsync(
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo)
    {
        var eliminados = Pasajes.RemoveAll(pasaje =>
            pasaje.FechaHoraSalida >= desdeUtc &&
            pasaje.FechaHoraSalida < hastaUtcExclusivo);
        return Task.FromResult(eliminados);
    }

    private static Pasaje Clonar(Pasaje pasaje, long id, EstadoPasaje estado) =>
        Pasaje.Reconstruir(new PasajeGuardado(
            id,
            pasaje.UnidadDeSalidaId,
            pasaje.GrupoId,
            pasaje.NumeroAsiento,
            pasaje.NombrePasajero,
            pasaje.TipoDocumento,
            pasaje.NumeroDocumento,
            pasaje.Celular,
            pasaje.Origen,
            pasaje.Destino,
            pasaje.FechaHoraSalida,
            pasaje.FechaVenta,
            pasaje.Importe,
            estado,
            pasaje.TipoRegistro,
            pasaje.EmisorId,
            pasaje.Emisor,
            pasaje.EsMenor,
            pasaje.NombrePadreMadre,
            pasaje.MotivoMenor,
            pasaje.EsResponsable,
            pasaje.CodigoDeGrupo,
            pasaje.MotivoDeAnulacion,
            pasaje.FechaDeAnulacion,
            pasaje.EsDiferido,
            TarifaOriginal: pasaje.TarifaOriginal));
}

internal sealed class RepositorioUnidadesSalidaFalso : IRepositorioUnidadesSalida
{
    public List<UnidadDeSalida> Unidades { get; } = [];
    public RepositorioParametrosFalso? Tipos { get; set; }
    public RepositorioPasajesFalso? Pasajes { get; set; }

    public void Sembrar(UnidadDeSalida unidad)
    {
        var id = Unidades.Count == 0 ? 1L : Unidades.Max(u => u.Id) + 1;
        Unidades.Add(Clonar(unidad, id));
    }

    public Task<IReadOnlyList<UnidadDeSalidaDisponible>> ListarPorSalidaAsync(
        Sentido sentido,
        DateTime fechaHoraSalida)
    {
        var disponibles = Unidades
            .Where(u => u.Sentido == sentido && u.FechaHoraSalida == fechaHoraSalida)
            .Select(Mapear)
            .ToList();

        return Task.FromResult<IReadOnlyList<UnidadDeSalidaDisponible>>(disponibles);
    }

    public Task<UnidadDeSalida?> BuscarAsync(long id) =>
        Task.FromResult(Unidades.FirstOrDefault(u => u.Id == id));

    public Task<IReadOnlyList<UnidadDeSalida>> ListarPorGrupoAsync(long grupoId) =>
        Task.FromResult<IReadOnlyList<UnidadDeSalida>>(Unidades
            .Where(u => u.GrupoId == grupoId)
            .OrderBy(u => u.Numero)
            .ToList());

    public Task<int> SiguienteNumeroAsync(Sentido sentido, DateTime fechaHoraSalida)
    {
        var numero = Unidades
            .Where(u => u.Sentido == sentido && u.FechaHoraSalida == fechaHoraSalida)
            .Select(u => u.Numero)
            .DefaultIfEmpty(0)
            .Max() + 1;

        return Task.FromResult(numero);
    }

    public Task<long> RegistrarAsync(UnidadDeSalida unidad)
    {
        var id = Unidades.Count == 0 ? 1L : Unidades.Max(u => u.Id) + 1;
        Unidades.Add(Clonar(unidad, id));
        return Task.FromResult(id);
    }

    public Task ActualizarAsync(UnidadDeSalida unidad)
    {
        var indice = Unidades.FindIndex(u => u.Id == unidad.Id);
        if (indice >= 0)
        {
            Unidades[indice] = Clonar(unidad, unidad.Id);
        }

        return Task.CompletedTask;
    }

    public Task EliminarAsync(long id)
    {
        Unidades.RemoveAll(u => u.Id == id);
        return Task.CompletedTask;
    }

    public Task<bool> EliminarSinPasajesAsync(long id)
    {
        if (Pasajes?.Pasajes.Any(p => p.UnidadDeSalidaId == id) == true)
        {
            return Task.FromResult(false);
        }

        return Task.FromResult(Unidades.RemoveAll(u => u.Id == id) > 0);
    }

    public Task<int> ContarAsientosOcupadosAsync(long unidadDeSalidaId) =>
        Task.FromResult(Pasajes?.Pasajes.Count(p =>
            p.UnidadDeSalidaId == unidadDeSalidaId &&
            p.Estado != EstadoPasaje.Anulado) ?? 0);

    public Task<IReadOnlyList<UnidadDeSalida>> ListarDelDiaAsync(
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo) =>
        Task.FromResult<IReadOnlyList<UnidadDeSalida>>(Unidades
            .Where(u => u.FechaHoraSalida >= desdeUtc && u.FechaHoraSalida < hastaUtcExclusivo)
            .OrderBy(u => u.FechaHoraSalida)
            .ThenBy(u => u.Numero)
            .ToList());

    public Task<int> LimpiarFotosAnterioresAsync(DateTime corteUtc)
    {
        var limpiadas = 0;
        for (var indice = 0; indice < Unidades.Count; indice++)
        {
            var unidad = Unidades[indice];
            var salida = unidad.RutaFotoSalida is not null &&
                         unidad.FechaHoraSalidaReal is DateTime salidaReal &&
                         salidaReal < corteUtc;
            var llegada = unidad.RutaFotoLlegada is not null &&
                          unidad.FechaHoraLlegada is DateTime llegadaReal &&
                          llegadaReal < corteUtc;
            if (!salida && !llegada)
            {
                continue;
            }

            Unidades[indice] = UnidadDeSalida.Reconstruir(new UnidadDeSalidaGuardada(
                unidad.Id,
                unidad.Numero,
                unidad.GrupoId,
                unidad.Sentido,
                unidad.TipoVehiculoId,
                unidad.FechaHoraSalida,
                unidad.Estado,
                unidad.AbiertaPorId,
                unidad.AbiertaPor,
                unidad.ConductorId,
                unidad.VehiculoId,
                unidad.AutorizadaPorId,
                unidad.FechaHoraAutorizacion,
                unidad.FechaHoraSalidaReal,
                salida ? null : unidad.RutaFotoSalida,
                unidad.FechaHoraLlegada,
                llegada ? null : unidad.RutaFotoLlegada,
                unidad.PasajerosAlSalir));
            limpiadas += (salida ? 1 : 0) + (llegada ? 1 : 0);
        }

        return Task.FromResult(limpiadas);
    }

    public Task<IReadOnlyList<UnidadDeSalida>> ListarPorConductorEnRangoAsync(
        int conductorId,
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo) =>
        Task.FromResult<IReadOnlyList<UnidadDeSalida>>(Unidades
            .Where(u =>
                u.ConductorId == conductorId &&
                u.FechaHoraSalida >= desdeUtc &&
                u.FechaHoraSalida < hastaUtcExclusivo)
            .OrderBy(u => u.FechaHoraSalida)
            .ThenBy(u => u.Numero)
            .ToList());

    private UnidadDeSalidaDisponible Mapear(UnidadDeSalida unidad)
    {
        var tipo = Tipos?.Tipos.FirstOrDefault(t => t.Id == unidad.TipoVehiculoId);
        var ocupados = Pasajes?.Pasajes
            .Where(p => p.UnidadDeSalidaId == unidad.Id && p.Estado != EstadoPasaje.Anulado)
            .Select(p => p.NumeroAsiento)
            .OfType<int>()
            .ToList() ?? [];

        return new UnidadDeSalidaDisponible(
            unidad.Id,
            unidad.Numero,
            unidad.GrupoId,
            unidad.Sentido
                ?? throw new InvalidOperationException(
                    "Una unidad individual debe tener sentido."),
            unidad.TipoVehiculoId,
            tipo?.Nombre ?? "Unidad",
            tipo?.CantidadDeAsientos ?? 40,
            ocupados,
            unidad.FechaHoraSalida,
            unidad.Estado,
            unidad.AbiertaPor);
    }

    private static UnidadDeSalida Clonar(UnidadDeSalida unidad, long id) =>
        UnidadDeSalida.Reconstruir(new UnidadDeSalidaGuardada(
            id,
            unidad.Numero,
            unidad.GrupoId,
            unidad.Sentido,
            unidad.TipoVehiculoId,
            unidad.FechaHoraSalida,
            unidad.Estado,
            unidad.AbiertaPorId,
            unidad.AbiertaPor,
            unidad.ConductorId,
            unidad.VehiculoId,
            unidad.AutorizadaPorId,
            unidad.FechaHoraAutorizacion,
            unidad.FechaHoraSalidaReal,
            unidad.RutaFotoSalida,
            unidad.FechaHoraLlegada,
            unidad.RutaFotoLlegada,
            unidad.PasajerosAlSalir));
}

internal sealed class RepositorioPagosFalso : IRepositorioPagos
{
    public List<Pago> Pagos { get; } = [];

    public Task<long> RegistrarAsync(Pago pago)
    {
        var id = Pagos.Count == 0 ? 1L : Pagos.Max(p => p.Id) + 1;
        Pagos.Add(Pago.Reconstruir(new PagoGuardado(
            id,
            pago.PasajeId,
            pago.GrupoId,
            pago.Monto,
            pago.MedioDePago,
            pago.Tipo,
            pago.FechaPago,
            pago.CobradorId,
            pago.Cobrador)));

        return Task.FromResult(id);
    }

    public Task<IReadOnlyList<Pago>> ListarPorPasajeAsync(long pasajeId) =>
        Task.FromResult<IReadOnlyList<Pago>>(Pagos
            .Where(p => p.PasajeId == pasajeId)
            .OrderBy(p => p.FechaPago)
            .ThenBy(p => p.Id)
            .ToList());

    public Task<IReadOnlyList<Pago>> ListarPorGrupoAsync(long grupoId) =>
        Task.FromResult<IReadOnlyList<Pago>>(Pagos
            .Where(p => p.GrupoId == grupoId)
            .OrderBy(p => p.FechaPago)
            .ThenBy(p => p.Id)
            .ToList());

    public List<MovimientoDeCuadre> MovimientosDeCuadre { get; } = [];

    public IRepositorioPasajes? Pasajes { get; set; }

    public Task<IReadOnlyDictionary<long, decimal>> SumarPorPasajeAsync(
        IReadOnlyCollection<long> pasajeIds) =>
        Task.FromResult<IReadOnlyDictionary<long, decimal>>(Pagos
            .Where(p => p.PasajeId is long id && pasajeIds.Contains(id))
            .GroupBy(p => p.PasajeId!.Value)
            .ToDictionary(
                g => g.Key,
                g => g.Sum(p => p.EsDevolucion ? -p.Monto : p.Monto)));

    public async Task<IReadOnlyList<TotalesPorEmisor>> SumarCuadreAsync(
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo,
        int? emisorId)
    {
        var movimientos = await ListarMovimientosDeCuadreAsync(desdeUtc, hastaUtcExclusivo, emisorId);
        var anulados = Pasajes is null
            ? []
            : await Pasajes.ListarAnuladosEnPeriodoAsync(desdeUtc, hastaUtcExclusivo, emisorId);
        var pendientes = Pasajes is null
            ? []
            : await Pasajes.ListarPendientesDeSaldoAsync(emisorId);

        decimal Cobrado(int id, MedioPago medio) => movimientos
            .Where(m => m.EmisorId == id && m.Tipo != TipoDeMovimiento.Devolucion && m.MedioDePago == medio)
            .Sum(m => m.Monto);

        return movimientos.Select(m => (m.EmisorId, m.Emisor))
            .Concat(anulados.Select(p => (p.EmisorId, p.Emisor)))
            .Concat(pendientes.Select(p => (p.EmisorId, p.Emisor)))
            .DistinctBy(e => e.EmisorId)
            .Select(e => new TotalesPorEmisor(
                e.EmisorId,
                e.Emisor,
                new TotalesDeCuadre(
                    Cobrado(e.EmisorId, MedioPago.Efectivo),
                    Cobrado(e.EmisorId, MedioPago.Yape),
                    movimientos
                        .Where(m => m.EmisorId == e.EmisorId && m.Tipo == TipoDeMovimiento.Devolucion)
                        .Sum(m => m.Monto),
                    anulados.Where(p => p.EmisorId == e.EmisorId).Sum(p => Math.Max(0, p.Pagado)),
                    anulados.Count(p => p.EmisorId == e.EmisorId),
                    anulados.Where(p => p.EmisorId == e.EmisorId).Sum(p => p.Importe),
                    pendientes.Count(p => p.EmisorId == e.EmisorId),
                    pendientes.Where(p => p.EmisorId == e.EmisorId).Sum(p => p.Saldo),
                    Cobrado(e.EmisorId, MedioPago.Plin))))
            .ToList();
    }

    public Task<IReadOnlyList<MovimientoDeCuadre>> ListarMovimientosDeCuadreAsync(
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo,
        int? emisorId) =>
        Task.FromResult<IReadOnlyList<MovimientoDeCuadre>>(MovimientosDeCuadre
            .Where(movimiento =>
                movimiento.FechaPago >= desdeUtc &&
                movimiento.FechaPago < hastaUtcExclusivo)
            .Where(movimiento => emisorId is null || movimiento.EmisorId == emisorId)
            .OrderBy(movimiento => movimiento.FechaPago)
            .ThenBy(movimiento => movimiento.PagoId)
            .ToList());
}

internal sealed class RepositorioGruposFalso : IRepositorioGrupos
{
    public List<Grupo> Grupos { get; } = [];

    public Task<string> SiguienteCodigoAsync()
    {
        var siguiente = Grupos.Count + 1;
        return Task.FromResult($"G{siguiente:0000}");
    }

    public Task<long> RegistrarAsync(Grupo grupo)
    {
        var id = Grupos.Count == 0 ? 1L : Grupos.Max(g => g.Id) + 1;
        Grupos.Add(Clonar(grupo, id));
        return Task.FromResult(id);
    }

    public Task<Grupo?> BuscarPorClaveDeOperacionAsync(Guid clave) =>
        Task.FromResult(Grupos.FirstOrDefault(g => g.ClaveDeOperacion == clave));

    public Task<Grupo?> BuscarAsync(long id) =>
        // Como en la base: cada lectura trae un grupo nuevo, sin los pasajes ya cargados en otra.
        Task.FromResult(Grupos.FirstOrDefault(g => g.Id == id) is Grupo grupo ? Clonar(grupo, id) : null);

    public Task ActualizarAsync(Grupo grupo)
    {
        var indice = Grupos.FindIndex(g => g.Id == grupo.Id);
        if (indice >= 0)
        {
            Grupos[indice] = Clonar(grupo, grupo.Id);
        }

        return Task.CompletedTask;
    }

    private static Grupo Clonar(Grupo grupo, long id) =>
        Grupo.Reconstruir(new GrupoGuardado(
            id,
            grupo.Codigo,
            grupo.TelefonoContacto,
            grupo.PrecioAcordado,
            grupo.Origen,
            grupo.Destino,
            grupo.LugarDeRecojo,
            grupo.FechaHoraSalida,
            grupo.FechaRegistro,
            grupo.CreadoPorId,
            grupo.CreadoPor,
            grupo.ClaveDeOperacion));
}

internal sealed class RepositorioBoletosFalso : IRepositorioBoletos
{
    private readonly Dictionary<string, int> _correlativos =
        new(StringComparer.OrdinalIgnoreCase);

    public List<BoletoDeViaje> Boletos { get; } = [];

    public Task<BoletoDeViaje> EmitirAsync(
        long pasajeId,
        string serie,
        DateTime fechaEmision,
        int emitidoPorId,
        string emitidoPor)
    {
        var existente = Boletos.FirstOrDefault(b => b.PasajeId == pasajeId);
        if (existente is not null)
        {
            return Task.FromResult(existente);
        }

        var correlativo = _correlativos.GetValueOrDefault(serie) + 1;
        _correlativos[serie] = correlativo;

        return RegistrarAsync(
            pasajeId,
            serie,
            correlativo,
            fechaEmision,
            emitidoPorId,
            emitidoPor);
    }

    public Task<BoletoDeViaje> RegistrarAsync(
        long pasajeId,
        string serie,
        int correlativo,
        DateTime fechaEmision,
        int emitidoPorId,
        string emitidoPor)
    {
        var existente = Boletos.FirstOrDefault(b => b.PasajeId == pasajeId);
        if (existente is not null)
        {
            return Task.FromResult(existente);
        }

        var boleto = BoletoDeViaje.Reconstruir(new BoletoGuardado(
            Boletos.Count + 1L,
            pasajeId,
            serie,
            correlativo,
            fechaEmision,
            emitidoPorId,
            emitidoPor));

        Boletos.Add(boleto);
        return Task.FromResult(boleto);
    }

    public Task<BoletoDeViaje?> BuscarPorPasajeAsync(long pasajeId) =>
        Task.FromResult(Boletos.FirstOrDefault(b => b.PasajeId == pasajeId));

    public Task<BoletoDeViaje?> BuscarPorNumeroAsync(string serie, int correlativo) =>
        Task.FromResult(Boletos.FirstOrDefault(b =>
            string.Equals(b.Numero.Serie, serie, StringComparison.OrdinalIgnoreCase) &&
            b.Numero.Correlativo == correlativo));

    public Task ActualizarAsync(BoletoDeViaje boleto)
    {
        var indice = Boletos.FindIndex(b => b.Id == boleto.Id);
        if (indice >= 0)
        {
            Boletos[indice] = boleto;
        }

        return Task.CompletedTask;
    }
}

internal sealed class EscenarioDeConfiguracion
{
    public EscenarioDeConfiguracion()
    {
        Reloj = new RelojFalso(new DateTime(2026, 10, 30, 9, 0, 0, DateTimeKind.Utc));
        Contexto = new ContextoDeOperacion();
        Bitacora = new RepositorioBitacoraFalso();
        TarifasRepositorio = new RepositorioTarifasFalso();
        ParametrosRepositorio = new RepositorioParametrosFalso();
        PasajesRepositorio = new RepositorioPasajesFalso();
        UnidadesSalidaRepositorio = new RepositorioUnidadesSalidaFalso();
        PagosRepositorio = new RepositorioPagosFalso();
        GruposRepositorio = new RepositorioGruposFalso();
        BoletosRepositorio = new RepositorioBoletosFalso();
        ConductoresRepositorio = new RepositorioConductoresFalso();
        VehiculosRepositorio = new RepositorioVehiculosFalso();
        TurnosRepositorio = new RepositorioTurnosFalso();
        AveriasRepositorio = new RepositorioAveriasFalso();
        LiquidacionesRepositorio = new RepositorioLiquidacionesFalso();
        MovimientosRepositorio = new RepositorioMovimientosFalso();
        CocheraRepositorio = new RepositorioCocheraFalso();
        SancionesRepositorio = new RepositorioSancionesFalso();
        AvisosRepositorio = new RepositorioAvisosFalso();
        DispositivosRepositorio = new RepositorioDispositivosFalso();
        Fotos = new AlmacenDeFotosFalso { AhoraDeSubida = Reloj.Ahora };
        EnviadorDeAvisos = new EnviadorDeAvisosFalso();

        Administradora = Usuario.Reconstruir(new UsuarioGuardado(
            1,
            "Administradora",
            "admin",
            string.Empty,
            string.Empty,
            true,
            new RolGuardado(1, "Administrador"),
            new SedeGuardada(1, "Central"),
            EstadoCuenta.Activa,
            0,
            null));
        Administradora.FijarContrasena("Admin1234");

        Contexto.Usuario = Administradora;

        ParametrosRepositorio.Tipos.Add(TipoDeVehiculo.Reconstruir(
            new TipoDeVehiculoGuardado(1, "Auto de 4", 4)));
        ParametrosRepositorio.Tipos.Add(TipoDeVehiculo.Reconstruir(
            new TipoDeVehiculoGuardado(2, "Combi de 20", 20)));

        var destinos = new[]
        {
            "Huancayo",
            "Ica",
            "Cañete",
            "Paracas",
            "Chincha",
            "Barrio Chino",
            "Pisco",
            "Expansión"
        };

        for (var indice = 0; indice < destinos.Length; indice++)
        {
            ParametrosRepositorio.Destinos.Add(Destino.Reconstruir(
                new DestinoGuardado(
                    (short)(indice + 1),
                    destinos[indice],
                    (short)(indice + 1))));
        }

        UnidadesSalidaRepositorio.Tipos = ParametrosRepositorio;
        UnidadesSalidaRepositorio.Pasajes = PasajesRepositorio;
        PasajesRepositorio.Unidades = UnidadesSalidaRepositorio;
        PagosRepositorio.Pasajes = PasajesRepositorio;

        var servicioBitacora = new ServicioBitacora(Bitacora, Contexto);
        BitacoraServicio = servicioBitacora;
        var unidad = new UnidadDeTrabajoFalsa();

        Tarifas = new ServicioTarifas(
            TarifasRepositorio,
            servicioBitacora,
            unidad,
            Reloj,
            Contexto);
        Parametros = new ServicioParametros(
            ParametrosRepositorio,
            servicioBitacora,
            unidad,
            Reloj,
            Contexto);
        Hidratador = new HidratadorDePasajes(PagosRepositorio, BoletosRepositorio);
        Consultas = new ServicioConsultas(PasajesRepositorio, Hidratador);
        CatalogosRepositorio = new RepositorioCatalogosFalso();
        Cola = new ColaDeTurnos(TurnosRepositorio, CatalogosRepositorio);
        Asientos = new ServicioAsientos(
            UnidadesSalidaRepositorio,
            ParametrosRepositorio,
            Parametros,
            Cola,
            servicioBitacora,
            unidad,
            Reloj,
            Contexto);
        Boletos = new ServicioBoletos(BoletosRepositorio, servicioBitacora, unidad, Reloj, Contexto);
        Ventas = new ServicioReservasYVentas(
            PasajesRepositorio,
            UnidadesSalidaRepositorio,
            GruposRepositorio,
            PagosRepositorio,
            BoletosRepositorio,
            Boletos,
            TarifasRepositorio,
            ParametrosRepositorio,
            Parametros,
            Hidratador,
            servicioBitacora,
            unidad,
            Reloj,
            Contexto,
            new SelloDeDiferidos(LlaveSello.ExportPkcs8PrivateKeyPem()));
        Cobros = new ServicioCobros(
            PasajesRepositorio,
            PagosRepositorio,
            BoletosRepositorio,
            Hidratador,
            servicioBitacora,
            unidad,
            Reloj,
            Contexto);
        Gestion = new ServicioGestionDePasajes(
            PasajesRepositorio,
            PagosRepositorio,
            UnidadesSalidaRepositorio,
            GruposRepositorio,
            ParametrosRepositorio,
            Parametros,
            Hidratador,
            Cola,
            servicioBitacora,
            unidad,
            Reloj,
            Contexto);
        Cuadre = new ServicioCuadre(
            PagosRepositorio,
            PasajesRepositorio,
            Contexto);
        Cuentas = new ServicioCuentas(
            new RepositorioUsuariosFalso(),
            CatalogosRepositorio,
            new RepositorioPreferenciasFalso(),
            ConductoresRepositorio,
            servicioBitacora,
            unidad,
            Contexto);
    }

    public RelojFalso Reloj { get; }

    public ContextoDeOperacion Contexto { get; }

    public RepositorioBitacoraFalso Bitacora { get; }

    public ServicioBitacora BitacoraServicio { get; }

    public RepositorioTarifasFalso TarifasRepositorio { get; }

    public RepositorioParametrosFalso ParametrosRepositorio { get; }

    public RepositorioPasajesFalso PasajesRepositorio { get; }

    public RepositorioUnidadesSalidaFalso UnidadesSalidaRepositorio { get; }

    public RepositorioPagosFalso PagosRepositorio { get; }

    public RepositorioGruposFalso GruposRepositorio { get; }

    public RepositorioBoletosFalso BoletosRepositorio { get; }

    public RepositorioConductoresFalso ConductoresRepositorio { get; }

    public RepositorioVehiculosFalso VehiculosRepositorio { get; }

    public RepositorioTurnosFalso TurnosRepositorio { get; }

    public RepositorioAveriasFalso AveriasRepositorio { get; }

    public RepositorioLiquidacionesFalso LiquidacionesRepositorio { get; }

    public RepositorioMovimientosFalso MovimientosRepositorio { get; }

    public RepositorioCocheraFalso CocheraRepositorio { get; }

    public RepositorioSancionesFalso SancionesRepositorio { get; }

    public RepositorioAvisosFalso AvisosRepositorio { get; }

    public RepositorioDispositivosFalso DispositivosRepositorio { get; }

    public AlmacenDeFotosFalso Fotos { get; }

    public EnviadorDeAvisosFalso EnviadorDeAvisos { get; }

    public Usuario Administradora { get; }

    public RepositorioCatalogosFalso CatalogosRepositorio { get; }

    public ColaDeTurnos Cola { get; }

    public ServicioTarifas Tarifas { get; }

    public ServicioParametros Parametros { get; }

    public HidratadorDePasajes Hidratador { get; }

    public ServicioConsultas Consultas { get; }

    public ServicioAsientos Asientos { get; }

    public ServicioBoletos Boletos { get; }

    public System.Security.Cryptography.RSA LlaveSello { get; } = System.Security.Cryptography.RSA.Create(2048);

    public ServicioReservasYVentas Ventas { get; }

    public ServicioCobros Cobros { get; }

    public ServicioGestionDePasajes Gestion { get; }

    public ServicioCuadre Cuadre { get; }

    public ServicioCuentas Cuentas { get; }

    public void CambiarActor(Usuario usuario)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        Contexto.Usuario = usuario;
    }

    public UnidadDeSalida SembrarUnidad(
        Sentido sentido,
        DateTime fechaHoraSalida,
        int numero = 1,
        short tipoVehiculoId = 1)
    {
        var unidad = new UnidadDeSalida(
            numero,
            sentido,
            tipoVehiculoId,
            fechaHoraSalida,
            Administradora);

        UnidadesSalidaRepositorio.Sembrar(unidad);
        return UnidadesSalidaRepositorio.Unidades[^1];
    }
}
