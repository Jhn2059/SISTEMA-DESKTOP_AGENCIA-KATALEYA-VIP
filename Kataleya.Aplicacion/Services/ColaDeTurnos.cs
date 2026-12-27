using System.Globalization;
using System.Text;
using Kataleya.Aplicacion.Time;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

/// <summary>
/// La cola de la sede de origen de una unidad: saca el turno del conductor asignado y lo
/// devuelve cuando le cambian la unidad (CDU-27).
/// </summary>
public sealed class ColaDeTurnos
{
    private readonly IRepositorioTurnos _turnos;
    private readonly IRepositorioCatalogos _catalogos;
    private IReadOnlyList<Sede>? _sedes;

    public ColaDeTurnos(IRepositorioTurnos turnos, IRepositorioCatalogos catalogos)
    {
        _turnos = turnos ?? throw new ArgumentNullException(nameof(turnos));
        _catalogos = catalogos ?? throw new ArgumentNullException(nameof(catalogos));
    }

    public async Task<short?> SedeDeOrigenAsync(Sentido? sentido)
    {
        if (sentido is null)
        {
            return null;
        }

        _sedes ??= await _catalogos.ListarSedesAsync();
        var origen = sentido == Sentido.HuancayoIca ? "huancayo" : "ica";
        return _sedes.FirstOrDefault(sede => Normalizar(sede.Nombre) == origen)?.Id;
    }

    /// <summary>El sentido de las salidas que parten de la sede; nulo si no es Huancayo ni Ica.</summary>
    public static Sentido? SentidoDesde(Sede sede) => Normalizar(sede.Nombre) switch
    {
        "huancayo" => Sentido.HuancayoIca,
        "ica" => Sentido.IcaHuancayo,
        _ => null
    };

    public async Task<IReadOnlyList<Turno>> ListarEnColaAsync(Sentido? sentido, DateOnly fecha) =>
        await SedeDeOrigenAsync(sentido) is short sedeId
            ? await _turnos.ListarEnColaAsync(sedeId, fecha)
            : [];

    public Task TomarAsync(int conductorId, Sentido? sentido, DateTime fechaHoraSalida) =>
        CambiarAsync(conductorId, sentido, fechaHoraSalida, EstadoTurno.EnCola, turno => turno.Asignar());

    public Task DevolverAsync(int conductorId, Sentido? sentido, DateTime fechaHoraSalida) =>
        CambiarAsync(conductorId, sentido, fechaHoraSalida, EstadoTurno.Asignado, turno => turno.VolverALaCola());

    public Task TerminarAsync(int conductorId, Sentido? sentido, DateTime fechaHoraSalida) =>
        CambiarAsync(conductorId, sentido, fechaHoraSalida, EstadoTurno.Asignado, turno => turno.Terminar());

    private async Task CambiarAsync(
        int conductorId,
        Sentido? sentido,
        DateTime fechaHoraSalida,
        EstadoTurno estado,
        Action<Turno> cambio)
    {
        if (await SedeDeOrigenAsync(sentido) is not short sedeId)
        {
            return;
        }

        var turno = await _turnos.BuscarDelDiaAsync(
            conductorId,
            sedeId,
            ZonaHorariaLima.FechaLocal(fechaHoraSalida));
        if (turno?.Estado == estado)
        {
            cambio(turno);
            await _turnos.ActualizarAsync(turno);
        }
    }

    private static string Normalizar(string texto) =>
        string.Concat(texto.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD)
            .Where(letra => CharUnicodeInfo.GetUnicodeCategory(letra) != UnicodeCategory.NonSpacingMark));
}
