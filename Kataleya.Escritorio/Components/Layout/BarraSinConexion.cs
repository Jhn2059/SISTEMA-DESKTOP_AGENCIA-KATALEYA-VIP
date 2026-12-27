using System.Globalization;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Networking;

namespace Kataleya.Escritorio.Components.Layout;

/// <summary>
/// Pie de la ventana cuando se corta la conexión (mensajes comunes, IC-INT-02 e IC-INT-04):
/// una barra ámbar mientras dura el corte y un aviso verde «Conexión restablecida.» al volver.
/// Se pone sobre el pie de cada pantalla y solo se ve durante el corte o el aviso.
/// </summary>
public sealed class BarraSinConexion : ContentView
{
    private static DateTime? _sinConexionDesde;

    private readonly Label _texto;
    private readonly Border _barra;
    private CancellationTokenSource? _ocultar;

    public BarraSinConexion()
    {
        ZIndex = 10;
        IsVisible = false;
        InputTransparent = true;

        _texto = new Label
        {
            FontSize = 12,
            FontFamily = "InterMedium",
            VerticalOptions = LayoutOptions.Center,
            HorizontalOptions = LayoutOptions.Center
        };

        _barra = new Border
        {
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 0 },
            Padding = new Thickness(12, 0),
            Content = _texto
        };

        Content = _barra;

        Loaded += (_, _) =>
        {
            Connectivity.Current.ConnectivityChanged += AlCambiarConectividad;
            Actualizar(Connectivity.Current.NetworkAccess, recienRestablecida: false);
        };

        Unloaded += (_, _) =>
            Connectivity.Current.ConnectivityChanged -= AlCambiarConectividad;
    }

    private void AlCambiarConectividad(object? remitente, ConnectivityChangedEventArgs argumentos) =>
        MainThread.BeginInvokeOnMainThread(() =>
            Actualizar(argumentos.NetworkAccess, recienRestablecida: true));

    private void Actualizar(NetworkAccess acceso, bool recienRestablecida)
    {
        _ocultar?.Cancel();

        if (acceso != NetworkAccess.Internet)
        {
            _sinConexionDesde ??= DateTime.Now;
            var hora = _sinConexionDesde.Value.ToString("HH:mm", CultureInfo.InvariantCulture);

            // Punto 47: en la laptop, el Administrador puede escribir el registro diferido sin
            // conexión; la barra del Encargado de ventas no cambia.
            _texto.Text = EsAdministrador()
                ? $"Sin conexión desde las {hora}. Emita con talonario y regístrelo en «Registro diferido»: se enviará al volver el internet."
                : $"Sin conexión desde las {hora}. Emita con talonario; los pasajes de hoy se consultan en la copia local.";
            Pintar("AdvertenciaFondo", "AdvertenciaBorde", "AdvertenciaTexto");
            IsVisible = true;
            return;
        }

        var habiaCorte = _sinConexionDesde is not null;
        _sinConexionDesde = null;

        if (!habiaCorte || !recienRestablecida)
        {
            IsVisible = false;
            return;
        }

        _texto.Text = "Conexión restablecida.";
        Pintar("ExitoFondo", "ExitoBorde", "Exito");
        IsVisible = true;

        var cancelar = _ocultar = new CancellationTokenSource();
        _ = OcultarDespuesAsync(cancelar.Token);
    }

    private static bool EsAdministrador() =>
        Application.Current?.Handler?.MauiContext?.Services.GetService(typeof(Kataleya.Cliente.ClienteApi))
            is Kataleya.Cliente.ClienteApi { EsAdministrador: true };

    private async Task OcultarDespuesAsync(CancellationToken cancelar)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(4), cancelar);
            IsVisible = false;
        }
        catch (TaskCanceledException)
        {
        }
    }

    private void Pintar(string fondo, string borde, string texto)
    {
        _barra.SetDynamicResource(BackgroundColorProperty, fondo);
        _barra.SetDynamicResource(Border.StrokeProperty, borde);
        _texto.SetDynamicResource(Label.TextColorProperty, texto);
    }
}
