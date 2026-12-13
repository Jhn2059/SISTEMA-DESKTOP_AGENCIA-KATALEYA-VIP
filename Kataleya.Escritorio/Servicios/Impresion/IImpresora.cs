namespace Kataleya.Escritorio.Servicios.Impresion;

/// <summary>Acceso a las impresoras instaladas en Windows (USB, Bluetooth, Wi-Fi o red).</summary>
public interface IImpresora
{
    IReadOnlyList<string> ListarImpresoras();

    /// <summary>Envía los bytes ESC/POS sin procesar a la impresora y responde cómo quedó.</summary>
    Task<EstadoImpresora> EnviarAsync(string nombreImpresora, byte[] datos);
}
