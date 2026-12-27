using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;
using Kataleya.Dominio.ValueObjects;

namespace Kataleya.Aplicacion.Services;

/// <summary>Los pasajeros que viajan en una unidad, con su ruta y, si es de un grupo, sus datos.</summary>
public sealed record PasajerosDeLaUnidad(
    Sentido? Sentido,
    string Origen,
    string Destino,
    string? LugarDeRecojo,
    IReadOnlyList<PasajeroDeSalida> Lista,
    decimal ParteDesde,
    decimal ParteHasta)
{
    public int Cantidad => Lista.Count;

    /// <summary>
    /// La parte de lo cobrado que le toca a la unidad. Un pasaje individual es todo de su unidad;
    /// el pago de un grupo se reparte entre sus unidades según los pasajeros que lleva cada una,
    /// y las partes suman exactamente lo cobrado.
    /// </summary>
    public decimal Repartir(decimal monto) =>
        Redondear(monto * ParteHasta) - Redondear(monto * ParteDesde);

    private static decimal Redondear(decimal monto) =>
        decimal.Round(monto, 2, MidpointRounding.AwayFromZero);
}

/// <summary>
/// Reúne los pasajeros de una unidad. Los de un grupo no guardan su unidad: se reparten en orden,
/// el responsable primero, hasta llenar cada unidad del grupo.
/// </summary>
public sealed class LectorDePasajeros
{
    private readonly IRepositorioPasajes _pasajes;
    private readonly IRepositorioPagos _pagos;
    private readonly IRepositorioGrupos _grupos;
    private readonly IRepositorioUnidadesSalida _unidades;
    private readonly IRepositorioParametros _parametros;

    public LectorDePasajeros(
        IRepositorioPasajes pasajes,
        IRepositorioPagos pagos,
        IRepositorioGrupos grupos,
        IRepositorioUnidadesSalida unidades,
        IRepositorioParametros parametros)
    {
        _pasajes = pasajes ?? throw new ArgumentNullException(nameof(pasajes));
        _pagos = pagos ?? throw new ArgumentNullException(nameof(pagos));
        _grupos = grupos ?? throw new ArgumentNullException(nameof(grupos));
        _unidades = unidades ?? throw new ArgumentNullException(nameof(unidades));
        _parametros = parametros ?? throw new ArgumentNullException(nameof(parametros));
    }

    public Task<PasajerosDeLaUnidad> LeerAsync(UnidadDeSalida unidad)
    {
        ArgumentNullException.ThrowIfNull(unidad);

        return unidad.GrupoId is long grupoId
            ? LeerDelGrupoAsync(unidad, grupoId)
            : LeerIndividualesAsync(unidad);
    }

    /// <summary>El sentido de la unidad; el de un grupo sale de su origen y su destino.</summary>
    public async Task<Sentido?> LeerSentidoAsync(UnidadDeSalida unidad)
    {
        ArgumentNullException.ThrowIfNull(unidad);

        if (unidad.Sentido is not null || unidad.GrupoId is not long grupoId)
        {
            return unidad.Sentido;
        }

        return SentidoDe(await _grupos.BuscarAsync(grupoId));
    }

    private async Task<PasajerosDeLaUnidad> LeerIndividualesAsync(UnidadDeSalida unidad)
    {
        var pasajes = (await _pasajes.ListarPorUnidadAsync(unidad.Id)).Where(Viaja).ToList();
        var pagado = await _pagos.SumarPorPasajeAsync(pasajes.Select(pasaje => pasaje.Id).ToList());
        var deIda = unidad.Sentido == Sentido.HuancayoIca;

        return new PasajerosDeLaUnidad(
            unidad.Sentido,
            deIda ? "Huancayo" : "Ica",
            deIda ? "Ica" : "Huancayo",
            null,
            pasajes
                .Select(pasaje => Mapear(pasaje, pasaje.Importe, pagado.GetValueOrDefault(pasaje.Id)))
                .ToList(),
            0,
            1);
    }

    private async Task<PasajerosDeLaUnidad> LeerDelGrupoAsync(UnidadDeSalida unidad, long grupoId)
    {
        var grupo = await _grupos.BuscarAsync(grupoId);
        var integrantes = (await _pasajes.ListarPorGrupoAsync(grupoId))
            .Where(Viaja)
            .OrderByDescending(pasaje => pasaje.EsResponsable)
            .ThenBy(pasaje => pasaje.Id)
            .ToList();
        var unidades = (await _unidades.ListarPorGrupoAsync(grupoId))
            .OrderBy(item => item.Numero)
            .ToList();
        var tipos = (await _parametros.ListarTiposDeVehiculoAsync()).ToDictionary(tipo => tipo.Id);

        var desde = 0;
        foreach (var anterior in unidades.TakeWhile(item => item.Id != unidad.Id))
        {
            desde = Math.Min(integrantes.Count, desde + Asientos(anterior));
        }

        var esLaUltima = unidades.Count == 0 || unidades[^1].Id == unidad.Id;
        var hasta = esLaUltima
            ? integrantes.Count
            : Math.Min(integrantes.Count, desde + Asientos(unidad));

        // El precio y los pagos son del grupo: van con el responsable, no se repiten en cada uno.
        var pagado = (await _pagos.ListarPorGrupoAsync(grupoId))
            .Sum(pago => pago.EsDevolucion ? -pago.Monto : pago.Monto);
        var lista = integrantes
            .Select((pasaje, indice) => indice == 0
                ? Mapear(pasaje, grupo?.PrecioAcordado ?? pasaje.Importe, pagado)
                : Mapear(pasaje, 0, 0))
            .Skip(desde)
            .Take(hasta - desde)
            .ToList();
        var total = integrantes.Count;

        return new PasajerosDeLaUnidad(
            SentidoDe(grupo),
            grupo?.Origen ?? string.Empty,
            grupo?.Destino ?? string.Empty,
            grupo?.LugarDeRecojo,
            lista,
            total == 0 ? 0 : (decimal)desde / total,
            total == 0 ? (esLaUltima ? 1 : 0) : (decimal)hasta / total);

        int Asientos(UnidadDeSalida item) =>
            tipos.GetValueOrDefault(item.TipoVehiculoId)?.CantidadDeAsientos ?? 0;
    }

    private static Sentido? SentidoDe(Grupo? grupo) =>
        grupo is not null && DatosDelViaje.TryDeterminarSentido(grupo.Origen, grupo.Destino, out var sentido)
            ? sentido
            : null;

    private static bool Viaja(Pasaje pasaje) =>
        pasaje.Estado is not (EstadoPasaje.Anulado or EstadoPasaje.NoSePresento);

    private static PasajeroDeSalida Mapear(Pasaje pasaje, decimal importe, decimal pagado) =>
        new(
            pasaje.Id,
            pasaje.NombrePasajero,
            pasaje.NumeroAsiento,
            pasaje.NumeroDocumento,
            pasaje.Celular,
            pasaje.Origen,
            pasaje.Destino,
            importe,
            pagado,
            Math.Max(0, importe - pagado),
            pasaje.Estado,
            pasaje.EsResponsable);
}
