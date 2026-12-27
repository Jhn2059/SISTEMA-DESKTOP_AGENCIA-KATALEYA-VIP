using Kataleya.Aplicacion.Excepciones;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

/// <summary>
/// Punto 71: registra cada aviso en la tabla aviso y lo envía al celular de la empresa por
/// Firebase Cloud Messaging. También guarda el token del celular (POST /dispositivos).
/// </summary>
public sealed class ServicioAvisos
{
    private readonly IRepositorioAvisos _avisos;
    private readonly IRepositorioDispositivos _dispositivos;
    private readonly IEnviadorDeAvisos _enviador;
    private readonly IReloj _reloj;
    private readonly ContextoDeOperacion _contexto;

    public ServicioAvisos(
        IRepositorioAvisos avisos,
        IRepositorioDispositivos dispositivos,
        IEnviadorDeAvisos enviador,
        IReloj reloj,
        ContextoDeOperacion contexto)
    {
        _avisos = avisos ?? throw new ArgumentNullException(nameof(avisos));
        _dispositivos = dispositivos ?? throw new ArgumentNullException(nameof(dispositivos));
        _enviador = enviador ?? throw new ArgumentNullException(nameof(enviador));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    public async Task<Aviso> RegistrarYEnviarAsync(
        TipoDeAviso tipo,
        string texto,
        long? unidadSalidaId = null,
        int? conductorId = null,
        DateTime? fechaHora = null)
    {
        var aviso = await RegistrarAsync(tipo, texto, unidadSalidaId, conductorId, fechaHora);
        await EnviarAsync(aviso);
        return aviso;
    }

    /// <summary>Solo guarda el aviso; va dentro de la transacción de la operación que lo origina.</summary>
    public async Task<Aviso> RegistrarAsync(
        TipoDeAviso tipo,
        string texto,
        long? unidadSalidaId = null,
        int? conductorId = null,
        DateTime? fechaHora = null)
    {
        var aviso = new Aviso(
            tipo,
            fechaHora ?? _reloj.Ahora,
            texto,
            unidadSalidaId,
            conductorId);
        var id = await _avisos.RegistrarAsync(aviso);
        aviso.AsignarId(id);
        return aviso;
    }

    /// <summary>Envía al celular de la empresa un aviso ya guardado; si falla, no detiene nada.</summary>
    public async Task EnviarAsync(Aviso aviso)
    {
        ArgumentNullException.ThrowIfNull(aviso);

        var tokens = await _dispositivos.ListarTokensAsync();
        if (tokens.Count > 0)
        {
            var titulo = aviso.Tipo switch
            {
                TipoDeAviso.Salida => "Salida de unidad",
                TipoDeAviso.Llegada => "Llegada de unidad",
                TipoDeAviso.LicenciaPorVencer => "Licencia por vencer",
                _ => "Aviso de Kataleya VIP"
            };

            try
            {
                await _enviador.EnviarAsync(tokens, titulo, aviso.Texto);
            }
            catch
            {
                // El aviso ya quedó guardado; un fallo de Firebase no debe anular la operación.
            }
        }
    }

    /// <summary>El celular de la empresa registra el token con el que recibe los avisos.</summary>
    public async Task RegistrarDispositivoAsync(SolicitudDeDispositivo solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var token = solicitud.Token?.Trim() ?? string.Empty;
        if (token.Length == 0)
        {
            throw new ReglaDeNegocioException("Escriba el token del dispositivo.", "token");
        }

        if (token.Length > 4096)
        {
            throw new ReglaDeNegocioException("El token del dispositivo no es válido.", "token");
        }

        var actor = _contexto.Usuario
            ?? throw new InvalidOperationException("No hay un usuario autenticado.");

        await _dispositivos.RegistrarAsync(actor.Id, token, _reloj.Ahora);
    }

    public Task<bool> ExisteAsync(
        TipoDeAviso tipo,
        int? conductorId,
        DateTime desdeUtc,
        DateTime hastaUtcExclusivo) =>
        _avisos.ExisteAsync(tipo, conductorId, desdeUtc, hastaUtcExclusivo);
}
