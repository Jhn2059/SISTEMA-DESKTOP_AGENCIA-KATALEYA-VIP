namespace Kataleya.Escritorio.Servicios;

/// <summary>
/// Textos de los mensajes comunes a todas las pantallas (Penpot, página
/// «06 Especificación — mensajes», tabla «Mensajes comunes a todas las pantallas»).
/// </summary>
public static class MensajesComunes
{
    public const string SinInternet =
        "[CON-01] No hay conexión a internet, así que no se guardó nada. Revise el wifi de la agencia; " +
        "mientras tanto, emita con talonario y regístrelo después en «Registro diferido».";

    public const string ServidorNoResponde =
        "[CON-02] El servidor no responde, así que no se guardó nada. Espere unos minutos y vuelva a intentarlo; " +
        "si no vuelve, emita con talonario y avise al equipo de soporte.";

    public const string NoSeSabeSiSeGuardo =
        "[CON-03] No se pudo confirmar si el registro se guardó. Pulse «Reintentar»: no se registrará dos veces.";

    public const string ConexionNoSegura =
        "[CON-04] La conexión no es segura y se canceló. Avise al equipo de soporte.";

    public const string ErrorInesperado =
        "[GEN-01] Ocurrió un error inesperado y no se guardó nada. Anote el código y la hora y avise al equipo de soporte.";

    public const string ConexionRestablecida = "Conexión restablecida.";
}
