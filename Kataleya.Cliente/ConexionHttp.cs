namespace Kataleya.Cliente;

/// <summary>
/// Crea el HttpClient de la laptop y del celular. Las conexiones abiertas con el servidor se
/// descartan pronto: si el equipo cambia de red (otro wifi o datos móviles), una conexión vieja
/// ya no sirve y, si se reutilizara, la solicitud esperaría hasta agotar el tiempo y se vería
/// «[CON-02] El servidor no responde» aunque el servidor esté bien.
/// </summary>
public static class ConexionHttp
{
    public static HttpClient Crear(Uri direccion, TimeSpan tiempoDeEspera) =>
        new(new SocketsHttpHandler
        {
            // Una conexión sin uso por más de 15 s se cierra; la siguiente solicitud abre otra.
            PooledConnectionIdleTimeout = TimeSpan.FromSeconds(15),
            // Ninguna conexión vive más de 2 minutos, aunque se use seguido.
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            // Si no se logra conectar, se falla antes y queda tiempo para los reintentos (IC-03).
            ConnectTimeout = tiempoDeEspera
        })
        {
            BaseAddress = direccion,
            Timeout = tiempoDeEspera
        };
}
