using Kataleya.Contratos;
using Kataleya.Dominio.DataObjects;

namespace Kataleya.Escritorio.Servicios;

/// <summary>
/// Registros diferidos escritos sin conexión en la laptop (punto 47, RF-27, CDU-08 A5).
/// Se guardan sellados con la llave pública de la Web API: la laptop los conserva, pero no los
/// puede leer. El documento v4 la ubica en el dominio, pero <see cref="DiferidoSellado"/> está en
/// Kataleya.Contratos, que depende del dominio; por eso va junto a su implementación.
/// </summary>
public interface IColaDeDiferidos
{
    /// <summary>Se avisa cada vez que se guarda, se mueve o se quita un registro.</summary>
    event EventHandler? Cambio;

    /// <summary>Sella la solicitud y la deja en «Por enviar».</summary>
    Task<DiferidoSellado> GuardarAsync(SolicitudDePasaje solicitud, DateTime? fechaHoraEscritura = null);

    /// <summary>
    /// Sella lo escrito sin guardarlo en la cola: sirve para enviar ya corregido un registro de
    /// «Por resolver», que conserva la hora en que se escribió y sigue marcado como escrito sin
    /// conexión.
    /// </summary>
    DiferidoSellado Preparar(SolicitudDePasaje solicitud, DateTime fechaHoraEscritura);

    Task<List<DiferidoSellado>> ListarPorEnviarAsync();

    /// <summary>Lo que la Web API rechazó (número repetido, asiento ocupado…), con su motivo.</summary>
    Task PasarAPorResolverAsync(DiferidoSellado sellado, string motivo);

    Task<List<DiferidoSellado>> ListarPorResolverAsync();

    /// <summary>Quita el registro de la cola, ya sea de «Por enviar» o de «Por resolver».</summary>
    Task QuitarAsync(DiferidoSellado sellado);
}
