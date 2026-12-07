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
}
