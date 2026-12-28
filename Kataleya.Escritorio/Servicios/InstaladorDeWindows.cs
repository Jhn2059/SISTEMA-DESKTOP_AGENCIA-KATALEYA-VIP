using System.Diagnostics;
using PlataformaDelEquipo = Kataleya.Contratos.Versiones.Plataforma;
using Kataleya.Escritorio.Components.Common;

namespace Kataleya.Escritorio.Servicios;

/// <summary>
/// En la laptop, el instalador de Inno Setup se instala encima de la versión anterior (IS-04): el
/// programa se cierra, el instalador muestra solo su avance y, al terminar, vuelve a abrir Kataleya.
/// </summary>
public sealed class InstaladorDeWindows : IInstaladorDeVersiones
{
    public PlataformaDelEquipo Plataforma => PlataformaDelEquipo.Windows;

    public string VersionInstalada => Dialogo.VersionDelSistema;

    public Task<bool> InstalarAsync(string ruta)
    {
        using var proceso = Process.Start(new ProcessStartInfo(ruta, "/SILENT /NORESTART") { UseShellExecute = true });
        Application.Current?.Quit();
        return Task.FromResult(true);
    }
}
