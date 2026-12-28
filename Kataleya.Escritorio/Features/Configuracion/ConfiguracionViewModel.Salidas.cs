using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kataleya.Cliente;
using Kataleya.Contratos;
using Kataleya.Contratos.Configuracion;
using Kataleya.Dominio.DataObjects;

namespace Kataleya.Escritorio.Features.Configuracion;

/// <summary>
/// Punto 80: los destinos y las paradas de la ruta, y los montos, horas límite y mínimos de las
/// salidas. La pestaña no está dibujada en Penpot: sigue el estilo de sus otras tarjetas.
/// </summary>
public partial class ConfiguracionViewModel
{
    [ObservableProperty]
    private string nuevoDestino = string.Empty;

    [ObservableProperty]
    private string errorDeDestino = string.Empty;

    /// <summary>El lugar de la ruta después del cual va el destino nuevo.</summary>
    [ObservableProperty]
    private DestinoEnLista? destinoAnterior;

    public ObservableCollection<DestinoEnLista> Destinos { get; } = [];

    public IReadOnlyList<ParametroEditable> MontosDeSalidas { get; } =
    [
        new("comision_por_pasajero", "Comisión por pasajero (S/)", "10.00"),
        new("mensualidad_cochera", "Mensualidad de la cochera (S/)", "200.00"),
        new("reingreso", "Reingreso del conductor (S/)", "200.00"),
        new("multa", "Multa (S/)", "50.00"),
        new("hora_limite_huancayo", "Hora límite del turno, Huancayo", "06:15"),
        new("hora_limite_ica", "Hora límite del turno, Ica", "06:30"),
        new("minimo_camioneta", "Mínimo de pasajeros, camioneta", "4"),
        new("minimo_auto", "Mínimo de pasajeros, auto", "3")
    ];

    partial void OnNuevoDestinoChanged(string value) => ErrorDeDestino = string.Empty;

    partial void OnDestinoAnteriorChanged(DestinoEnLista? oldValue, DestinoEnLista? newValue)
    {
        if (newValue is null && oldValue is not null && Destinos.Contains(oldValue))
        {
            DestinoAnterior = oldValue;
        }
    }

    private void PonerMontos(IReadOnlyDictionary<string, string> parametros)
    {
        foreach (var monto in MontosDeSalidas)
        {
            monto.Poner(parametros.GetValueOrDefault(monto.Nombre, monto.PorDefecto));
        }
    }

    private async Task CargarDestinosAsync()
    {
        var resultado = await _cliente.ObtenerDestinosAsync();
        if (!resultado.Exito || resultado.Datos is null)
        {
            await ManejarErrorAsync(resultado, "No se pudieron consultar los destinos.");
            return;
        }

        Destinos.Clear();
        foreach (var destino in resultado.Datos.OrderBy(destino => destino.Orden))
        {
            Destinos.Add(new DestinoEnLista(destino));
        }

        DestinoAnterior = Destinos.LastOrDefault();
    }

    [RelayCommand]
    private async Task AgregarDestinoAsync()
    {
        LimpiarMensajes();
        var nombre = NuevoDestino.Trim();
        if (nombre.Length == 0)
        {
            ErrorDeDestino = "Escriba el nombre del destino.";
            return;
        }

        var resultado = await _cliente.AgregarDestinoAsync(
            new SolicitudDeDestino(nombre, DestinoAnterior is null ? null : (short)(DestinoAnterior.Orden + 1)));
        if (!resultado.Exito)
        {
            if (resultado.Errores.FirstOrDefault() is { } error && !resultado.SesionExpirada)
            {
                ErrorDeDestino = error.Mensaje;
                return;
            }

            await ManejarErrorAsync(resultado, "No se pudo agregar el destino.");
            return;
        }

        NuevoDestino = string.Empty;
        await CargarDestinosAsync();
        MensajeDeExito = $"{nombre} se agregó a la ruta.";
    }

    public async Task QuitarDestinoAsync(DestinoEnLista destino)
    {
        LimpiarMensajes();
        var resultado = await _cliente.QuitarDestinoAsync(destino.Id);
        if (!resultado.Exito)
        {
            await ManejarErrorAsync(resultado, "No se pudo quitar el destino.");
            return;
        }

        await CargarDestinosAsync();
        MensajeDeExito = $"{destino.Nombre} se quitó de la ruta.";
    }

    [RelayCommand]
    private async Task GuardarMontosAsync()
    {
        LimpiarMensajes();
        var cambiados = MontosDeSalidas.Where(monto => monto.Cambio).ToList();
        if (cambiados.Count == 0)
        {
            MensajeDeExito = "No hay cambios por guardar.";
            return;
        }

        var guardados = 0;
        foreach (var monto in cambiados)
        {
            monto.Error = string.Empty;
            var resultado = await _cliente.GuardarParametroAsync(monto.Nombre, monto.Valor.Trim());
            if (resultado.Exito)
            {
                monto.Poner(monto.Valor.Trim());
                guardados++;
                continue;
            }

            if (resultado.SesionExpirada || resultado.SinPermiso || resultado.Errores.Count == 0)
            {
                await ManejarErrorAsync(resultado, "No se pudieron guardar los cambios.");
                return;
            }

            monto.Error = resultado.Errores[0].Mensaje;
        }

        if (guardados < cambiados.Count)
        {
            MensajeDeError = "Revise los campos marcados: esos valores no se guardaron.";
        }
        else
        {
            MensajeDeExito = "Cambios guardados; quedan en la bitácora.";
        }
    }
}

public sealed class DestinoEnLista
{
    public DestinoEnLista(DatosDeDestino datos)
    {
        Id = datos.Id;
        Nombre = datos.Nombre;
        Orden = datos.Orden;
    }

    public short Id { get; }

    public string Nombre { get; }

    public short Orden { get; }

    /// <summary>Huancayo e Ica son los extremos de la ruta y no se quitan (R-1).</summary>
    public bool SePuedeQuitar =>
        !string.Equals(Nombre, "Huancayo", StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(Nombre, "Ica", StringComparison.OrdinalIgnoreCase);

    public override string ToString() => Nombre;
}

public sealed partial class ParametroEditable : ObservableObject
{
    private string _guardado = string.Empty;

    public ParametroEditable(string nombre, string etiqueta, string porDefecto)
    {
        Nombre = nombre;
        Etiqueta = etiqueta;
        PorDefecto = porDefecto;
        valor = porDefecto;
        _guardado = porDefecto;
    }

    public string Nombre { get; }

    public string Etiqueta { get; }

    public string PorDefecto { get; }

    [ObservableProperty]
    private string valor;

    [ObservableProperty]
    private string error = string.Empty;

    public bool Cambio => !string.Equals(Valor.Trim(), _guardado, StringComparison.Ordinal);

    public void Poner(string nuevo)
    {
        _guardado = nuevo;
        Valor = nuevo;
        Error = string.Empty;
    }

    partial void OnValorChanged(string value) => Error = string.Empty;
}
