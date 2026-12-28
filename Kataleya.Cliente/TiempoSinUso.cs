namespace Kataleya.Cliente;

public enum AccionPorFaltaDeUso
{
    Ninguna,
    Avisar,
    Cerrar
}

/// <summary>
/// Cuenta el tiempo sin un clic ni una tecla (CDU-15 A11): a las 7 horas y media avisa y a las 8
/// cierra la sesión. Una vez que avisó, solo «Seguir conectado» vuelve a contar.
/// </summary>
public sealed class TiempoSinUso
{
    private readonly TimeSpan _limite;
    private readonly TimeSpan _antelacion;
    private DateTime _ultimoUso;
    private bool _avisado;

    public TiempoSinUso(TimeSpan? limite = null, TimeSpan? antelacion = null)
    {
        _limite = limite ?? TimeSpan.FromHours(8);
        _antelacion = antelacion ?? TimeSpan.FromMinutes(30);
    }

    public void Reiniciar(DateTime ahora)
    {
        _ultimoUso = ahora;
        _avisado = false;
    }

    public void AnotarUso(DateTime ahora)
    {
        // Un equipo que despierta después del límite ya no se salva con el primer clic.
        if (!_avisado && ahora - _ultimoUso < _limite - _antelacion)
        {
            _ultimoUso = ahora;
        }
    }

    public AccionPorFaltaDeUso Revisar(DateTime ahora)
    {
        var sinUso = ahora - _ultimoUso;
        if (sinUso >= _limite)
        {
            return AccionPorFaltaDeUso.Cerrar;
        }

        if (_avisado || sinUso < _limite - _antelacion)
        {
            return AccionPorFaltaDeUso.Ninguna;
        }

        _avisado = true;
        return AccionPorFaltaDeUso.Avisar;
    }
}
