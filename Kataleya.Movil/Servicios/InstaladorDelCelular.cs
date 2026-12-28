using PlataformaDelEquipo = Kataleya.Contratos.Versiones.Plataforma;
using Kataleya.Escritorio.Servicios;

namespace Kataleya.Movil.Servicios;

/// <summary>
/// En el celular, Android pide su confirmación e instala el APK encima (IS-B05). El APK nuevo debe
/// estar firmado con la misma clave que el instalado y tener un número de compilación mayor.
/// </summary>
public sealed class InstaladorDelCelular : IInstaladorDeVersiones
{
    public PlataformaDelEquipo Plataforma => PlataformaDelEquipo.Android;

    public string VersionInstalada => AppInfo.Current.VersionString;

    public async Task<bool> InstalarAsync(string ruta)
    {
        var abierto = await Launcher.Default.OpenAsync(new OpenFileRequest(
            "Instalar Kataleya VIP",
            new ReadOnlyFile(ruta, "application/vnd.android.package-archive")));
        if (!abierto)
        {
            throw new InvalidOperationException("Android no pudo abrir el instalador.");
        }

        // Android puede dejar la instalación para después: la aplicación sigue abierta.
        return false;
    }
}
