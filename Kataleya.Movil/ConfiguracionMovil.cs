namespace Kataleya.Movil;

/// <summary>
/// Dirección de la Web API para el celular. En Android no hay variables de entorno como en la
/// laptop: la dirección es la del servidor en Render y solo se acepta HTTPS (punto 27).
/// </summary>
public static class ConfiguracionMovil
{
    public static readonly Uri DireccionApi = new("https://backend-kataleya-vip.onrender.com/");

    /// <summary>Tiempo máximo de espera fijado por la ERS (IS-BD-03), igual que en la laptop.</summary>
    public static readonly TimeSpan TiempoDeEspera = TimeSpan.FromSeconds(10);

    public const int Reintentos = 3;
}
