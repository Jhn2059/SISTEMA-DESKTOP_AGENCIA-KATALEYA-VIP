namespace Kataleya.Aplicacion.Excepciones;

/// <summary>CD-3: la cuenta pide algo que no es suyo. La Web API responde 403.</summary>
public sealed class SinPermisoException : ReglaDeNegocioException
{
    public SinPermisoException(string mensaje)
        : base(mensaje)
    {
    }
}
