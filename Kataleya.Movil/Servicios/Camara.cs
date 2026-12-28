namespace Kataleya.Movil.Servicios;

/// <summary>La foto tomada, o por qué no se tomó (Problema vacío: la persona la canceló).</summary>
public sealed record FotoTomada(byte[]? Bytes, string Problema = "");

public interface ICamara
{
    Task<FotoTomada> TomarFotoAsync();
}

/// <summary>Coordenadas del momento, o por qué no se tienen.</summary>
public sealed record UbicacionLeida(decimal? Latitud, decimal? Longitud, string Problema = "");

public interface IUbicacion
{
    Task<UbicacionLeida> LeerAsync();
}

/// <summary>
/// La cámara del celular (punto 84). No deja elegir de la galería: la foto es la de ese momento. Se
/// reduce a 1600 px, suficiente para verla y liviana para enviarla con poca señal.
/// </summary>
public sealed class CamaraDelCelular : ICamara
{
    private const int LadoMaximo = 1600;
    private const int Calidad = 75;

    public async Task<FotoTomada> TomarFotoAsync()
    {
        try
        {
            if (!MediaPicker.Default.IsCaptureSupported)
            {
                return new(null, "Este celular no tiene cámara disponible.");
            }

            var foto = await MediaPicker.Default.CapturePhotoAsync(new MediaPickerOptions
            {
                MaximumWidth = LadoMaximo,
                MaximumHeight = LadoMaximo,
                CompressionQuality = Calidad
            });
            if (foto is null)
            {
                return new(null);
            }

            await using var origen = await foto.OpenReadAsync();
            using var memoria = new MemoryStream();
            await origen.CopyToAsync(memoria);
            return new(memoria.ToArray());
        }
        catch (PermissionException)
        {
            return new(null, "Falta el permiso de la cámara: sin foto no se envía. Actívelo en Ajustes del celular, en los permisos de Kataleya VIP.");
        }
        catch (Exception ex) when (ex is FeatureNotSupportedException or IOException or InvalidOperationException)
        {
            return new(null, "No se pudo tomar la foto. Inténtelo otra vez.");
        }
    }
}

/// <summary>La ubicación del celular al marcar el turno (CD-2).</summary>
public sealed class UbicacionDelCelular : IUbicacion
{
    private static readonly TimeSpan Espera = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan Reciente = TimeSpan.FromMinutes(5);

    public async Task<UbicacionLeida> LeerAsync()
    {
        try
        {
            var lugar = await Geolocation.Default.GetLocationAsync(new GeolocationRequest(GeolocationAccuracy.High, Espera));
            if (lugar is null &&
                await Geolocation.Default.GetLastKnownLocationAsync() is { } ultima &&
                DateTimeOffset.UtcNow - ultima.Timestamp < Reciente)
            {
                lugar = ultima;
            }

            return lugar is null
                ? new(null, null, "No se pudo leer su ubicación. Salga a un lugar abierto e inténtelo otra vez.")
                : new(Math.Round((decimal)lugar.Latitude, 6), Math.Round((decimal)lugar.Longitude, 6));
        }
        catch (PermissionException)
        {
            return new(null, null, "Falta el permiso de ubicación: sin ella no se envía el turno. Actívelo en Ajustes del celular, en los permisos de Kataleya VIP.");
        }
        catch (FeatureNotEnabledException)
        {
            return new(null, null, "La ubicación del celular está apagada. Enciéndala e inténtelo otra vez.");
        }
        catch (FeatureNotSupportedException)
        {
            return new(null, null, "Este celular no puede leer la ubicación.");
        }
    }
}