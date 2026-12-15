using System.Net;

namespace Kataleya.Dominio.Entities;

public sealed class AccesoFallido
{
    public AccesoFallido(Usuario? usuario, string direccionIp, bool frenadoPorLimite = false)
    {
        if (string.IsNullOrWhiteSpace(direccionIp) || !IPAddress.TryParse(direccionIp.Trim(), out var ip))
        {
            throw new ArgumentException("La dirección IP no es válida.", nameof(direccionIp));
        }

        UsuarioId = usuario?.Id;
        NombreUsuario = usuario?.NombreUsuario;
        DireccionIp = ip.ToString();
        FrenadoPorLimite = frenadoPorLimite;
    }

    private AccesoFallido()
    {
    }

    public static AccesoFallido Reconstruir(
        long id,
        DateTime fechaHora,
        int? usuarioId,
        string? nombreUsuario,
        string direccionIp,
        bool frenadoPorLimite) =>
        new()
        {
            Id = id,
            FechaHora = fechaHora,
            UsuarioId = usuarioId,
            NombreUsuario = nombreUsuario,
            DireccionIp = direccionIp,
            FrenadoPorLimite = frenadoPorLimite
        };

    public long Id { get; private set; }

    public DateTime FechaHora { get; private set; }

    public int? UsuarioId { get; private set; }

    public string? NombreUsuario { get; private set; }

    public string DireccionIp { get; private set; } = string.Empty;

    public bool FrenadoPorLimite { get; private set; }
}
