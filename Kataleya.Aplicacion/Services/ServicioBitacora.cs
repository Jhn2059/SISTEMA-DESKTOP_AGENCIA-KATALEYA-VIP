using System.Globalization;
using System.Text.Json;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Aplicacion.Time;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

public sealed class ServicioBitacora
{
    private readonly IRepositorioBitacora _repositorio;
    private readonly ContextoDeOperacion _contexto;

    public ServicioBitacora(
        IRepositorioBitacora repositorio,
        ContextoDeOperacion contexto)
    {
        _repositorio = repositorio ?? throw new ArgumentNullException(nameof(repositorio));
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    public Task RegistrarAsync(MovimientoDeBitacora movimiento)
    {
        ArgumentNullException.ThrowIfNull(movimiento);

        var usuario = _contexto.Usuario
            ?? throw new InvalidOperationException("No hay un usuario autenticado.");

        return _repositorio.AgregarAsync(new RegistroDeBitacora(
            movimiento,
            usuario,
            _contexto.ClaveDeOperacion));
    }

    /// <summary>
    /// IC-02, IS-02: al restablecerse la conexión con la Web API, la laptop informa el intervalo
    /// del corte, que queda en la bitácora con las horas de Lima. Un reintento con la misma
    /// clave de operación no lo duplica (IC-05).
    /// </summary>
    public async Task RegistrarCorteDeConexionAsync(
        DateTime desdeUtc,
        DateTime hastaUtc,
        string? tipo,
        DateTime ahoraUtc)
    {
        desdeUtc = AUtc(desdeUtc);
        hastaUtc = AUtc(hastaUtc);

        // La hora de la laptop puede ir un poco adelantada; nunca se anota un fin en el futuro.
        if (hastaUtc > ahoraUtc)
        {
            hastaUtc = ahoraUtc;
        }

        if (desdeUtc >= hastaUtc)
        {
            throw new ReglaDeNegocioException(
                "El inicio del corte debe ser anterior a su fin.",
                "desde");
        }

        if (_contexto.ClaveDeOperacion is Guid clave && await ExisteAsync(clave))
        {
            return;
        }

        var duracion = hastaUtc - desdeUtc;
        var formato = CultureInfo.InvariantCulture;
        await RegistrarAsync(new MovimientoDeBitacora(
            OperacionCorteDeConexion,
            null,
            null,
            null,
            JsonSerializer.Serialize(new
            {
                Desde = ZonaHorariaLima.AHoraLocal(desdeUtc).ToString("dd/MM/yyyy HH:mm:ss", formato),
                Hasta = ZonaHorariaLima.AHoraLocal(hastaUtc).ToString("dd/MM/yyyy HH:mm:ss", formato),
                Duracion = $"{(int)duracion.TotalHours:00}:{duracion.Minutes:00}:{duracion.Seconds:00}",
                Tipo = tipo == "SinInternet" ? "Sin internet" : "El servidor no respondió"
            })));
    }

    public const string OperacionCorteDeConexion = "CorteDeConexion";

    private static DateTime AUtc(DateTime fecha) => fecha.Kind switch
    {
        DateTimeKind.Utc => fecha,
        DateTimeKind.Local => fecha.ToUniversalTime(),
        _ => DateTime.SpecifyKind(fecha, DateTimeKind.Utc)
    };

    public Task<bool> ExisteAsync(Guid clave) =>
        _repositorio.ExisteClaveAsync(clave);

    public Task<IReadOnlyList<RegistroDeBitacora>> ConsultarAsync(
        ConsultaDeBitacora consulta)
    {
        ArgumentNullException.ThrowIfNull(consulta);

        if (consulta.Desde > consulta.Hasta)
        {
            throw new ReglaDeNegocioException(
                "La fecha 'Desde' no puede ser posterior a 'Hasta'.",
                "desde");
        }

        var usuario = _contexto.Usuario
            ?? throw new InvalidOperationException("No hay un usuario autenticado.");
        var usuarioId = string.Equals(
            usuario.Rol.Nombre,
            "Administrador",
            StringComparison.OrdinalIgnoreCase)
            ? consulta.UsuarioId
            : usuario.Id;
        var desdeUtc = ZonaHorariaLima.ALocalAUtc(
            consulta.Desde.ToDateTime(TimeOnly.MinValue));
        var hastaUtc = ZonaHorariaLima.ALocalAUtc(
            consulta.Hasta.AddDays(1).ToDateTime(TimeOnly.MinValue));

        if (consulta.Pagina < 0)
        {
            throw new ReglaDeNegocioException(
                "La página debe ser mayor que cero.",
                "pagina");
        }

        return _repositorio.ListarAsync(desdeUtc, hastaUtc, usuarioId, consulta.Pagina, consulta.PasajeId);
    }
}
