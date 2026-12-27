using System.Globalization;
using Kataleya.Aplicacion.Time;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

/// <summary>
/// Punto 70: tarea diaria que pide Supabase Cron con la clave del programador.
/// Borra fotos antiguas (tres meses para salidas y llegadas, siete días para turnos),
/// deja la ruta en NULL en la base y avisa las licencias que vencen en 30 días.
/// </summary>
public sealed class ServicioTareasDiarias
{
    private const string CarpetaDeSalidas = "salidas";
    private const string CarpetaDeLlegadas = "llegadas";
    private const string CarpetaDeTurnos = "turnos";

    private readonly IRepositorioUnidadesSalida _unidades;
    private readonly IRepositorioTurnos _turnos;
    private readonly IRepositorioConductores _conductores;
    private readonly IRepositorioAvisos _avisos;
    private readonly IAlmacenDeFotos _fotos;
    private readonly ServicioAvisos _servicioAvisos;
    private readonly IReloj _reloj;

    public ServicioTareasDiarias(
        IRepositorioUnidadesSalida unidades,
        IRepositorioTurnos turnos,
        IRepositorioConductores conductores,
        IRepositorioAvisos avisos,
        IAlmacenDeFotos fotos,
        ServicioAvisos servicioAvisos,
        IReloj reloj)
    {
        _unidades = unidades ?? throw new ArgumentNullException(nameof(unidades));
        _turnos = turnos ?? throw new ArgumentNullException(nameof(turnos));
        _conductores = conductores ?? throw new ArgumentNullException(nameof(conductores));
        _avisos = avisos ?? throw new ArgumentNullException(nameof(avisos));
        _fotos = fotos ?? throw new ArgumentNullException(nameof(fotos));
        _servicioAvisos = servicioAvisos ?? throw new ArgumentNullException(nameof(servicioAvisos));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
    }

    public async Task HacerTareasDiariasAsync()
    {
        var ahora = _reloj.Ahora;
        var hoy = ZonaHorariaLima.FechaLocal(ahora);
        var corteDeTresMeses = ahora.AddMonths(-3);
        var corteDeSieteDias = ahora.AddDays(-7);

        // 1) Aviso al celular de la empresa por cada licencia que vence en 30 días (RN-79). Va primero:
        //    una falla del almacén de fotos no debe dejar sin avisos.
        var desdeUtc = ZonaHorariaLima.ALocalAUtc(hoy.ToDateTime(TimeOnly.MinValue));
        var hastaUtc = ZonaHorariaLima.ALocalAUtc(hoy.AddDays(1).ToDateTime(TimeOnly.MinValue));
        var conductores = await _conductores.ListarAsync();

        foreach (var conductor in conductores)
        {
            if (!conductor.LicenciaPorVencer(hoy))
            {
                continue;
            }

            if (await _avisos.ExisteAsync(
                    TipoDeAviso.LicenciaPorVencer,
                    conductor.Id,
                    desdeUtc,
                    hastaUtc))
            {
                continue;
            }

            var vencimiento = conductor.LicenciaVencimiento
                .ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            var texto = conductor.LicenciaVencimiento <= hoy
                ? $"La licencia de {conductor.NombreCompleto} venció el {vencimiento}."
                : $"La licencia de {conductor.NombreCompleto} vence el {vencimiento}.";

            await _servicioAvisos.RegistrarYEnviarAsync(
                TipoDeAviso.LicenciaPorVencer,
                texto,
                null,
                conductor.Id,
                ahora);
        }

        // 2) Fotos de salida y llegada de más de tres meses (RN-26).
        await _fotos.BorrarAnterioresAsync(CarpetaDeSalidas, corteDeTresMeses);
        await _fotos.BorrarAnterioresAsync(CarpetaDeLlegadas, corteDeTresMeses);
        await _unidades.LimpiarFotosAnterioresAsync(corteDeTresMeses);

        // 3) Fotos de turnos de más de siete días (RN-72).
        await _fotos.BorrarAnterioresAsync(CarpetaDeTurnos, corteDeSieteDias);
        await _turnos.LimpiarFotosAnterioresAsync(hoy.AddDays(-7));
    }
}
