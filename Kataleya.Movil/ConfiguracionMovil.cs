namespace Kataleya.Movil;

/// <summary>
/// Dirección de la Web API para el celular. En Android no hay variables de entorno como en la
/// laptop: la dirección es la del servidor en Render y solo se acepta HTTPS (punto 27).
/// </summary>
public static class ConfiguracionMovil
{
#if KATALEYA_API_LOCAL
    // Solo para probar en un celular conectado por USB contra la Web API de la laptop
    // («adb reverse tcp:5080 tcp:5080»). Se activa compilando con -p:KataleyaApiLocal=true;
    // el APK de entrega nunca lo lleva.
    public static readonly Uri DireccionApi = new("http://127.0.0.1:5080/");

    public const bool PermitirHttp = true;
#else
    public static readonly Uri DireccionApi = new("https://backend-kataleya-vip.onrender.com/");

    public const bool PermitirHttp = false;
#endif

    /// <summary>Tiempo máximo de espera fijado por la ERS (IS-BD-03), igual que en la laptop.</summary>
    public static readonly TimeSpan TiempoDeEspera = TimeSpan.FromSeconds(10);

    public const int Reintentos = 3;
}
