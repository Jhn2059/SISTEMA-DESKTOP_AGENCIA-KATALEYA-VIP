using System.Text.Json;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Interfaces;
using Kataleya.Dominio.ValueObjects;

namespace Kataleya.Aplicacion.Services;

public sealed class ServicioBoletos
{
    private const string OperacionImpresion = "Imprimir boleto";
    private const string OperacionReimpresion = "ReimpresionDeBoleto";
    private const string OperacionFalla = "FallaDeImpresion";
    private const int LargoMaximoDelMotivo = 200;

    private readonly IRepositorioBoletos _boletos;
    private readonly ServicioBitacora _bitacora;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IReloj _reloj;
    private readonly ContextoDeOperacion _contexto;

    public ServicioBoletos(
        IRepositorioBoletos boletos,
        ServicioBitacora bitacora,
        IUnidadDeTrabajo unidadDeTrabajo,
        IReloj reloj,
        ContextoDeOperacion contexto)
    {
        _boletos = boletos ?? throw new ArgumentNullException(nameof(boletos));
        _bitacora = bitacora ?? throw new ArgumentNullException(nameof(bitacora));
        _unidadDeTrabajo = unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    public async Task<BoletoDeViaje> EmitirDelGrupoAsync(Grupo grupo)
    {
        ArgumentNullException.ThrowIfNull(grupo);

        var responsable = grupo.Pasajes.FirstOrDefault(pasaje => pasaje.EsResponsable)
            ?? throw new ReglaDeNegocioException(
                "Marque un único responsable del grupo.",
                "responsable");

        if (responsable.Id == 0)
        {
            throw new InvalidOperationException(
                "El responsable del grupo debe estar registrado antes de emitir el boleto.");
        }

        var actor = _contexto.Usuario
            ?? throw new InvalidOperationException("No se encontró el usuario de la sesión.");

        return await _boletos.EmitirAsync(
            responsable.Id,
            NumeroDeBoleto.SeriePredeterminada,
            _reloj.Ahora,
            actor.Id,
            actor.NombrePersona);
    }

    public async Task RegistrarImpresionAsync(string serie, int correlativo)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serie);

        var boleto = await _boletos.BuscarPorNumeroAsync(serie.Trim(), correlativo)
            ?? throw new ReglaDeNegocioException(
                "No se encontró el boleto indicado.",
                "boleto");

        if (boleto.FechaHoraImpresion.HasValue)
        {
            return;
        }

        boleto.AnotarPrimeraImpresion(_reloj.Ahora);

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            await _boletos.ActualizarAsync(boleto);
            await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
                OperacionImpresion,
                boleto.PasajeId,
                null,
                null,
                JsonSerializer.Serialize(new
                {
                    Numero = boleto.Numero.Texto,
                    boleto.FechaHoraImpresion
                })));
        });
    }

    /// <summary>
    /// Reimpresión (RF-05, IH-T05): el mismo boleto, con el mismo número; no consume numeración.
    /// Solo se anota en la bitácora. «Imprimir con los integrantes» también se anota así.
    /// </summary>
    public async Task RegistrarReimpresionAsync(string serie, int correlativo, bool conIntegrantes = false)
    {
        var boleto = await BuscarAsync(serie, correlativo);

        await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
            OperacionReimpresion,
            boleto.PasajeId,
            null,
            null,
            // valor_nuevo es jsonb: el dato va como JSON, igual que en la primera impresión.
            JsonSerializer.Serialize(new
            {
                Numero = boleto.Numero.Texto,
                ConIntegrantes = conIntegrantes
            })));
    }

    /// <summary>
    /// La impresora de la laptop no imprimió (CDU-05 A2): se anota en la bitácora y el boleto
    /// queda «por imprimir» (sin fecha de primera impresión).
    /// </summary>
    public async Task RegistrarFallaAsync(string serie, int correlativo, string? motivo)
    {
        var boleto = await BuscarAsync(serie, correlativo);
        var texto = string.IsNullOrWhiteSpace(motivo) ? "La impresora no respondió." : motivo.Trim();
        if (texto.Length > LargoMaximoDelMotivo)
        {
            texto = texto[..LargoMaximoDelMotivo];
        }

        await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
            OperacionFalla,
            boleto.PasajeId,
            null,
            null,
            JsonSerializer.Serialize(new
            {
                Numero = boleto.Numero.Texto,
                Motivo = texto
            })));
    }

    private async Task<BoletoDeViaje> BuscarAsync(string serie, int correlativo)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serie);

        return await _boletos.BuscarPorNumeroAsync(serie.Trim(), correlativo)
            ?? throw new ReglaDeNegocioException(
                "No se encontró el boleto indicado.",
                "boleto");
    }
}
