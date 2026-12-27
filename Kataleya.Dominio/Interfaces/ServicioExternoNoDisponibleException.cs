namespace Kataleya.Dominio.Interfaces;

/// <summary>Un servicio de afuera (como el de las fotos) no está configurado o no respondió.</summary>
public sealed class ServicioExternoNoDisponibleException : Exception
{
    public ServicioExternoNoDisponibleException(string mensaje, Exception? causa = null)
        : base(mensaje, causa)
    {
    }
}
