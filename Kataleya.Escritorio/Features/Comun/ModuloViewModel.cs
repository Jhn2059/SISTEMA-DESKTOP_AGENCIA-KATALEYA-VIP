using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kataleya.Cliente;
using Kataleya.Escritorio.Servicios;

namespace Kataleya.Escritorio.Features.Comun;

/// <summary>Lo común de las pantallas IU-P12 a IU-P17: carga, mensajes, errores y sesión.</summary>
public abstract partial class ModuloViewModel : ObservableObject
{
    [ObservableProperty]
    private bool estaCargando;

    [ObservableProperty]
    private string mensajeDeError = string.Empty;

    [ObservableProperty]
    private string mensajeDeExito = string.Empty;

    protected ModuloViewModel(ClienteApi cliente, INavegacion navegacion, IDialogos dialogos)
    {
        Cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
        Navegacion = navegacion ?? throw new ArgumentNullException(nameof(navegacion));
        Dialogos = dialogos ?? throw new ArgumentNullException(nameof(dialogos));
    }

    protected ClienteApi Cliente { get; }

    protected INavegacion Navegacion { get; }

    protected IDialogos Dialogos { get; }

    [RelayCommand]
    private async Task CargarAsync()
    {
        if (EstaCargando)
        {
            return;
        }

        EstaCargando = true;
        MensajeDeError = string.Empty;
        try
        {
            await LeerAsync();
        }
        finally
        {
            EstaCargando = false;
        }
    }

    /// <summary>Lee de la Web API lo que muestra la pantalla.</summary>
    protected abstract Task LeerAsync();

    /// <summary>Datos de la respuesta, o null después de mostrar el error.</summary>
    protected async Task<T?> DatosAsync<T>(Task<ResultadoDeLaApi<T>> pedido, string siFalla) where T : class
    {
        var resultado = await pedido;
        if (resultado.Exito && resultado.Datos is not null)
        {
            return resultado.Datos;
        }

        await MostrarErrorAsync(resultado, siFalla);
        return null;
    }

    /// <summary>Guarda y vuelve a leer la pantalla. Una sola operación a la vez.</summary>
    protected async Task<bool> GuardarAsync(Func<Task<ResultadoDeLaApi>> pedido, string siFalla, string exito)
    {
        if (EstaCargando)
        {
            return false;
        }

        EstaCargando = true;
        MensajeDeError = string.Empty;
        MensajeDeExito = string.Empty;
        try
        {
            var resultado = await pedido();
            if (!resultado.Exito)
            {
                await MostrarErrorAsync(resultado, siFalla);
                return false;
            }

            MensajeDeExito = exito;
            await LeerAsync();
            return true;
        }
        finally
        {
            EstaCargando = false;
        }
    }

    /// <summary>
    /// Guarda desde un formulario: devuelve null si se guardó o el mensaje que el formulario muestra
    /// sin cerrarse, para que no se pierda lo escrito.
    /// </summary>
    protected async Task<string?> GuardarFormularioAsync(Func<Task<ResultadoDeLaApi>> pedido, string siFalla)
    {
        var resultado = await pedido();
        if (resultado.SesionExpirada)
        {
            await MostrarErrorAsync(resultado, siFalla);
            return null;
        }

        return resultado.Exito ? null : TextoDelError(resultado, siFalla);
    }

    /// <summary>Después de un formulario: si se guardó, vuelve a leer y muestra el mensaje.</summary>
    protected async Task TerminarAsync(bool guardado, string exito)
    {
        if (!guardado || !Cliente.SesionActiva)
        {
            return;
        }

        await CargarAsync();
        MensajeDeExito = exito;
    }

    protected async Task MostrarErrorAsync(ResultadoDeLaApi resultado, string siFalla)
    {
        if (resultado.SesionExpirada)
        {
            await CerrarSesionAsync();
            return;
        }

        MensajeDeError = TextoDelError(resultado, siFalla);
    }

    protected static string TextoDelError(ResultadoDeLaApi resultado, string siFalla) =>
        resultado.SinPermiso
            ? "No tiene permiso para esta operación."
            : resultado.Errores.FirstOrDefault()?.Mensaje ?? resultado.Titulo ?? resultado.CodigoDeError switch
            {
                "CON-01" => MensajesComunes.SinInternet,
                "CON-02" => MensajesComunes.ServidorNoResponde,
                _ => siFalla
            };

    protected static void Reemplazar(ObservableCollection<FilaDeTabla> destino, IEnumerable<FilaDeTabla> filas)
    {
        destino.Clear();
        foreach (var fila in filas)
        {
            destino.Add(fila);
        }
    }

    protected static void Marcar(IEnumerable<FilaDeTabla> filas, FilaDeTabla? elegida)
    {
        foreach (var fila in filas)
        {
            fila.EstaSeleccionada = ReferenceEquals(fila, elegida);
        }
    }

    public async Task CerrarSesionAsync()
    {
        Cliente.CerrarSesion();
        await Navegacion.IrAlInicioDeSesionAsync();
    }
}
