namespace Kataleya.Escritorio;

public static class Configuracion
{
    private const string VariableDeEntorno = "KATALEYA_API";
#if DEBUG
    // Desarrollo: la Web API local.
    private const string DireccionPredeterminada = "http://localhost:5080/";
#else
    // Versión instalada en la agencia: la Web API en Render, por HTTPS (RE-08, IC-06).
    private const string DireccionPredeterminada = "https://backend-kataleya-vip.onrender.com/";
#endif

    public static Uri DireccionApi
    {
        get
        {
            var valor = Environment.GetEnvironmentVariable(VariableDeEntorno);
            var texto = string.IsNullOrWhiteSpace(valor) ? DireccionPredeterminada : valor;

            if (!texto.EndsWith('/'))
            {
                texto += "/";
            }

            return Uri.TryCreate(texto, UriKind.Absolute, out var direccion)
                ? direccion
                : new Uri(DireccionPredeterminada);
        }
    }

    public static int Reintentos =>
        int.TryParse(Environment.GetEnvironmentVariable("KATALEYA_REINTENTOS"), out var valor) &&
        valor >= 0
            ? valor
            : 3;

    public static bool PermitirHttpSinTls =>
        string.Equals(
            Environment.GetEnvironmentVariable("KATALEYA_PERMITIR_HTTP"),
            "true",
            StringComparison.OrdinalIgnoreCase);
}
