using Kataleya.Aplicacion.Excepciones;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Interfaces;
using Kataleya.Dominio.ValueObjects;

namespace Kataleya.Aplicacion.Services;

public sealed class ServicioBoletos
{
    private readonly IRepositorioBoletos _boletos;
    private readonly IReloj _reloj;
    private readonly ContextoDeOperacion _contexto;

    public ServicioBoletos(
        IRepositorioBoletos boletos,
        IReloj reloj,
        ContextoDeOperacion contexto)
    {
        _boletos = boletos ?? throw new ArgumentNullException(nameof(boletos));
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
}
