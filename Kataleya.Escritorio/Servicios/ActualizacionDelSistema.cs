using Kataleya.Cliente;
using PlataformaDelEquipo = Kataleya.Contratos.Versiones.Plataforma;
using Kataleya.Escritorio.Components.Common;

namespace Kataleya.Escritorio.Servicios;

/// <summary>Lo que cambia entre la laptop y el celular al instalar una versión nueva.</summary>
public interface IInstaladorDeVersiones
{
    PlataformaDelEquipo Plataforma { get; }

    string VersionInstalada { get; }

    /// <summary>Abre el instalador ya comprobado. Devuelve true si el programa se está cerrando.</summary>
    Task<bool> InstalarAsync(string ruta);
}

/// <summary>
/// CDU-24, Actualizar el sistema: al iniciar sesión pregunta si hay una versión nueva y la ofrece, a
/// cualquier cuenta y sin obligar. «Más tarde» vuelve a preguntar la próxima vez que se abra el sistema.
/// </summary>
public sealed class ActualizacionDelSistema
{
    private readonly ClienteApi _cliente;
    private readonly IInstaladorDeVersiones _instalador;
    private bool _yaSeOfrecio;

    public ActualizacionDelSistema(ClienteApi cliente, IInstaladorDeVersiones instalador)
    {
        _cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
        _instalador = instalador ?? throw new ArgumentNullException(nameof(instalador));
    }

    /// <summary>Devuelve true si se está instalando y el programa se cierra: no hay que abrir otra pantalla.</summary>
    public async Task<bool> OfrecerAsync()
    {
        if (_yaSeOfrecio)
        {
            return false;
        }

        var version = await _cliente.ObtenerUltimaVersionAsync(_instalador.Plataforma);
        if (version is null || !ClienteApi.EsMasNueva(version.Numero, _instalador.VersionInstalada))
        {
            return false;
        }

        _yaSeOfrecio = true;
        var aceptada = await Dialogo.ConfirmarAccionAsync(
            $"Hay una versión nueva ({version.Numero})",
            "¿Desea instalarla?",
            "Instalar ahora",
            "Más tarde",
            "IconoDescargar");
        if (!aceptada)
        {
            return false;
        }

        using var cancelacion = new CancellationTokenSource();
        var descarga = _cliente.DescargarInstaladorAsync(version, cancelacion.Token);
        var termino = await Dialogo.EsperarAsync(
            $"Descargando la versión {version.Numero}",
            "Puede tardar unos minutos, según su conexión.",
            "Cancelar",
            descarga);
        if (!termino)
        {
            await cancelacion.CancelAsync();
            await descarga;
            return false;
        }

        if (await descarga is { } ruta)
        {
            try
            {
                return await _instalador.InstalarAsync(ruta);
            }
            catch (Exception error)
            {
                await _cliente.AnotarFallaDeActualizacionAsync(version.Numero, error.Message);
            }
        }

        await Dialogo.MostrarErrorAsync(
            "No se pudo actualizar",
            $"[ACT-01] No se pudo instalar la versión {version.Numero}. Se volverá a ofrecer la próxima vez que abra el sistema.");
        return false;
    }
}
