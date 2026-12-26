using Android.Bluetooth;
using Android.Content;
using Android.Content.PM;
using AndroidX.Core.Content;
using Java.Util;
using Kataleya.Escritorio.Servicios.Impresion;

namespace Kataleya.Movil.Impresion;

/// <summary>
/// Impresora térmica Bluetooth emparejada con el celular (perfil serie SPP, el de las impresoras de
/// 57 y 80 mm). Recibe los mismos bytes ESC/POS que la impresora de la laptop.
/// </summary>
public sealed class ImpresoraBluetooth : IImpresora
{
    // Perfil de puerto serie (SPP).
    private static readonly UUID PuertoSerie = UUID.FromString("00001101-0000-1000-8000-00805F9B34FB")!;
    private const int TamanoDeBloque = 512;

    public IReadOnlyList<string> ListarImpresoras()
    {
        if (!TienePermiso() || Adaptador() is not { IsEnabled: true } adaptador)
        {
            return [];
        }

        return (adaptador.BondedDevices ?? [])
            .Select(dispositivo => dispositivo.Name)
            .OfType<string>()
            .Where(nombre => nombre.Trim().Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(nombre => nombre, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<EstadoImpresora> EnviarAsync(string nombreImpresora, byte[] datos)
    {
        if (!await PermisoBluetooth.PedirAsync() || Adaptador() is not { IsEnabled: true } adaptador)
        {
            return EstadoImpresora.NoResponde;
        }

        var dispositivo = (adaptador.BondedDevices ?? []).FirstOrDefault(candidato =>
            string.Equals(candidato.Name?.Trim(), nombreImpresora.Trim(), StringComparison.OrdinalIgnoreCase));
        if (dispositivo is null)
        {
            return EstadoImpresora.NoResponde; // ya no está emparejada
        }

        return await Task.Run(() => Enviar(adaptador, dispositivo, datos));
    }

    private static EstadoImpresora Enviar(BluetoothAdapter adaptador, BluetoothDevice dispositivo, byte[] datos)
    {
        // La búsqueda de equipos hace lenta la conexión; en Android 12+ cancelarla pide otro permiso.
        if (!OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            try { adaptador.CancelDiscovery(); } catch (Java.Lang.Exception) { }
        }

        BluetoothSocket? conexion = null;
        try
        {
            conexion = Conectar(dispositivo);
            if (conexion?.OutputStream is not { } salida)
            {
                return EstadoImpresora.NoResponde;
            }

            // Por bloques: las impresoras baratas tienen poco búfer y pierden datos si se llenan.
            for (var inicio = 0; inicio < datos.Length; inicio += TamanoDeBloque)
            {
                salida.Write(datos, inicio, Math.Min(TamanoDeBloque, datos.Length - inicio));
                salida.Flush();
                Thread.Sleep(15);
            }

            // Si se cierra enseguida, algunas impresoras cortan lo último del boleto.
            Thread.Sleep(600);
            return EstadoImpresora.Impreso;
        }
        catch (Exception)
        {
            return EstadoImpresora.NoResponde;
        }
        finally
        {
            try { conexion?.Close(); } catch (Exception) { }
        }
    }

    private static BluetoothSocket? Conectar(BluetoothDevice dispositivo)
    {
        try
        {
            var segura = dispositivo.CreateRfcommSocketToServiceRecord(PuertoSerie);
            segura?.Connect();
            return segura;
        }
        catch (Exception)
        {
            // Varias impresoras térmicas solo aceptan la conexión sin cifrar.
            var sinCifrar = dispositivo.CreateInsecureRfcommSocketToServiceRecord(PuertoSerie);
            sinCifrar?.Connect();
            return sinCifrar;
        }
    }

    private static BluetoothAdapter? Adaptador() =>
        (global::Android.App.Application.Context.GetSystemService(Context.BluetoothService) as BluetoothManager)?.Adapter;

    private static bool TienePermiso() =>
        !OperatingSystem.IsAndroidVersionAtLeast(31) ||
        ContextCompat.CheckSelfPermission(
            global::Android.App.Application.Context,
            global::Android.Manifest.Permission.BluetoothConnect) == Permission.Granted;
}

/// <summary>«Dispositivos cercanos» (Android 12+): conectarse con la impresora emparejada.</summary>
public sealed class PermisoBluetooth : Permissions.BasePlatformPermission
{
    public override (string androidPermission, bool isRuntime)[] RequiredPermissions =>
        OperatingSystem.IsAndroidVersionAtLeast(31)
            ? [(global::Android.Manifest.Permission.BluetoothConnect, true)]
            : [];

    /// <summary>Lo pide si falta; responde si quedó concedido.</summary>
    public static async Task<bool> PedirAsync()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            return true;
        }

        return await MainThread.InvokeOnMainThreadAsync(async () =>
        {
            var estado = await Permissions.CheckStatusAsync<PermisoBluetooth>();
            if (estado != PermissionStatus.Granted)
            {
                estado = await Permissions.RequestAsync<PermisoBluetooth>();
            }

            return estado == PermissionStatus.Granted;
        });
    }
}
