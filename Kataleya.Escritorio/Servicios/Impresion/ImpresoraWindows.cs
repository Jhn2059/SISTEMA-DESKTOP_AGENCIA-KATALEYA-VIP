using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Kataleya.Escritorio.Servicios.Impresion;

/// <summary>
/// Impresión RAW por la cola de Windows (winspool): la impresora térmica recibe los comandos
/// ESC/POS tal cual, sin controlador gráfico. Antes de enviar revisa si la cola informa que
/// la impresora está sin papel o fuera de línea.
/// </summary>
public sealed class ImpresoraWindows : IImpresora
{
    private const uint PrinterEnumLocal = 0x2;
    private const uint PrinterEnumConnections = 0x4;

    private const uint EstadoError = 0x2;
    private const uint EstadoAtasco = 0x8;
    private const uint EstadoSinPapel = 0x10;
    private const uint EstadoProblemaDePapel = 0x40;
    private const uint EstadoFueraDeLinea = 0x80;
    private const uint EstadoNoDisponible = 0x1000;

    public IReadOnlyList<string> ListarImpresoras()
    {
        try
        {
            var flags = PrinterEnumLocal | PrinterEnumConnections;
            EnumPrinters(flags, null, 4, IntPtr.Zero, 0, out var necesarios, out _);
            if (necesarios == 0)
            {
                return [];
            }

            var memoria = Marshal.AllocHGlobal((int)necesarios);
            try
            {
                if (!EnumPrinters(flags, null, 4, memoria, necesarios, out _, out var cantidad))
                {
                    return [];
                }

                var tamano = Marshal.SizeOf<PrinterInfo4>();
                var nombres = new List<string>();
                for (var i = 0; i < cantidad; i++)
                {
                    var info = Marshal.PtrToStructure<PrinterInfo4>(memoria + (i * tamano));
                    if (!string.IsNullOrWhiteSpace(info.NombreImpresora))
                    {
                        nombres.Add(info.NombreImpresora);
                    }
                }

                return nombres.Order(StringComparer.CurrentCultureIgnoreCase).ToList();
            }
            finally
            {
                Marshal.FreeHGlobal(memoria);
            }
        }
        catch
        {
            return [];
        }
    }

    public Task<EstadoImpresora> EnviarAsync(string nombreImpresora, byte[] datos) =>
        Task.Run(() => Enviar(nombreImpresora, datos));

    private static EstadoImpresora Enviar(string nombreImpresora, byte[] datos)
    {
        if (string.IsNullOrWhiteSpace(nombreImpresora))
        {
            return EstadoImpresora.NoConfigurada;
        }

        if (!OpenPrinter(nombreImpresora, out var manejador, IntPtr.Zero))
        {
            return EstadoImpresora.NoResponde;
        }

        try
        {
            var estado = LeerEstado(manejador);
            if ((estado & (EstadoSinPapel | EstadoProblemaDePapel)) != 0)
            {
                return EstadoImpresora.SinPapel;
            }

            if ((estado & (EstadoFueraDeLinea | EstadoNoDisponible | EstadoError | EstadoAtasco)) != 0)
            {
                return EstadoImpresora.NoResponde;
            }

            var documento = new DocInfo1 { Nombre = "Boleto de viaje", Salida = null, TipoDeDatos = "RAW" };
            if (StartDocPrinter(manejador, 1, documento) == 0)
            {
                return EstadoImpresora.NoResponde;
            }

            try
            {
                if (!StartPagePrinter(manejador))
                {
                    return EstadoImpresora.NoResponde;
                }

                var memoria = Marshal.AllocHGlobal(datos.Length);
                try
                {
                    Marshal.Copy(datos, 0, memoria, datos.Length);
                    var escrito = WritePrinter(manejador, memoria, datos.Length, out var escritos);
                    EndPagePrinter(manejador);
                    return escrito && escritos == datos.Length
                        ? EstadoImpresora.Impreso
                        : EstadoImpresora.NoResponde;
                }
                finally
                {
                    Marshal.FreeHGlobal(memoria);
                }
            }
            finally
            {
                EndDocPrinter(manejador);
            }
        }
        catch (Win32Exception)
        {
            return EstadoImpresora.NoResponde;
        }
        finally
        {
            ClosePrinter(manejador);
        }
    }

    private static uint LeerEstado(IntPtr manejador)
    {
        GetPrinter(manejador, 2, IntPtr.Zero, 0, out var necesarios);
        if (necesarios == 0)
        {
            return 0;
        }

        var memoria = Marshal.AllocHGlobal((int)necesarios);
        try
        {
            if (!GetPrinter(manejador, 2, memoria, necesarios, out _))
            {
                return 0;
            }

            // PRINTER_INFO_2.Status va después de 13 punteros (pServerName … pSecurityDescriptor)
            // y de Attributes, Priority, DefaultPriority, StartTime y UntilTime (5 DWORD).
            var desplazamiento = (13 * IntPtr.Size) + (5 * sizeof(uint));
            return (uint)Marshal.ReadInt32(memoria, desplazamiento);
        }
        finally
        {
            Marshal.FreeHGlobal(memoria);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PrinterInfo4
    {
        [MarshalAs(UnmanagedType.LPWStr)]
        public string NombreImpresora;

        [MarshalAs(UnmanagedType.LPWStr)]
        public string NombreServidor;

        public uint Atributos;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private sealed class DocInfo1
    {
        [MarshalAs(UnmanagedType.LPWStr)]
        public string Nombre = string.Empty;

        [MarshalAs(UnmanagedType.LPWStr)]
        public string? Salida;

        [MarshalAs(UnmanagedType.LPWStr)]
        public string TipoDeDatos = "RAW";
    }

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool EnumPrinters(
        uint flags, string? nombre, uint nivel, IntPtr impresoras, uint tamano,
        out uint necesarios, out uint cantidad);

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool OpenPrinter(string nombre, out IntPtr manejador, IntPtr predeterminado);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool ClosePrinter(IntPtr manejador);

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetPrinter(
        IntPtr manejador, uint nivel, IntPtr datos, uint tamano, out uint necesarios);

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int StartDocPrinter(
        IntPtr manejador, int nivel, [In, MarshalAs(UnmanagedType.LPStruct)] DocInfo1 documento);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool EndDocPrinter(IntPtr manejador);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool StartPagePrinter(IntPtr manejador);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool EndPagePrinter(IntPtr manejador);

    [DllImport("winspool.drv", SetLastError = true)]
    private static extern bool WritePrinter(IntPtr manejador, IntPtr datos, int cantidad, out int escritos);
}
