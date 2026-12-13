using Microsoft.Maui.Handlers;

namespace Kataleya.Movil.Servicios;

/// <summary>
/// Los campos del diseño ya tienen su recuadro (Border): en Android se quita la línea inferior
/// que el sistema dibuja en Entry, Picker y DatePicker.
/// </summary>
public static class AjustesDeControles
{
    public static void Aplicar()
    {
#if ANDROID
        EntryHandler.Mapper.AppendToMapping("Kataleya.SinLinea", (handler, _) =>
        {
            handler.PlatformView.Background = null;
            handler.PlatformView.SetPadding(0, 0, 0, 0);
        });

        PickerHandler.Mapper.AppendToMapping("Kataleya.SinLinea", (handler, _) =>
        {
            handler.PlatformView.Background = null;
            handler.PlatformView.SetPadding(0, 0, 0, 0);
        });

        DatePickerHandler.Mapper.AppendToMapping("Kataleya.SinLinea", (handler, _) =>
        {
            handler.PlatformView.Background = null;
            handler.PlatformView.SetPadding(0, 0, 0, 0);
        });

        TimePickerHandler.Mapper.AppendToMapping("Kataleya.SinLinea", (handler, _) =>
        {
            handler.PlatformView.Background = null;
            handler.PlatformView.SetPadding(0, 0, 0, 0);
        });
#endif
    }
}
