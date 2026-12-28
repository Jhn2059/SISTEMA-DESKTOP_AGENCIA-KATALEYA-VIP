using CommunityToolkit.Mvvm.ComponentModel;
using Kataleya.Cliente;
using Kataleya.Contratos.Seguridad;
using Kataleya.Escritorio.Features.Comun;
using Kataleya.Escritorio.Servicios;

namespace Kataleya.Escritorio.Features.Seguridad;

/// <summary>IU-P11 (CDU-25): lo que ve el rol Soporte, solo de lectura y solo en la laptop.</summary>
public sealed partial class SeguridadViewModel : ModuloViewModel
{
    private static readonly PeriodoDeSeguridad[] Periodos =
        [PeriodoDeSeguridad.Hoy, PeriodoDeSeguridad.Ultimos7Dias, PeriodoDeSeguridad.Ultimos30Dias];

    // Se abre con los últimos 7 días.
    [ObservableProperty]
    private int periodo = 1;

    [ObservableProperty]
    private ResumenDeSeguridad? resumen;

    public SeguridadViewModel(ClienteApi cliente, INavegacion navegacion, IDialogos dialogos)
        : base(cliente, navegacion, dialogos)
    {
    }

    /// <summary>Todos los días del periodo, del más antiguo al de hoy, también los que no tuvieron accesos fallidos.</summary>
    public static IReadOnlyList<AccesosPorDia> DiasDelPeriodo(ResumenDeSeguridad resumen, DateOnly hoy)
    {
        var dias = resumen.Periodo switch
        {
            PeriodoDeSeguridad.Hoy => 1,
            PeriodoDeSeguridad.Ultimos30Dias => 30,
            _ => 7
        };
        var cantidades = resumen.PorDia.ToDictionary(dia => dia.Fecha, dia => dia.Cantidad);
        return [.. Enumerable.Range(0, dias)
            .Select(indice => hoy.AddDays(indice - dias + 1))
            .Select(fecha => new AccesosPorDia(fecha, cantidades.GetValueOrDefault(fecha)))];
    }

    protected override async Task LeerAsync()
    {
        var pedido = Periodo;
        while (true)
        {
            var datos = await DatosAsync(
                Cliente.ObtenerSeguridadAsync(Periodos[pedido]),
                "No se pudieron leer los datos de seguridad.");
            if (pedido == Periodo)
            {
                Resumen = datos;
                return;
            }

            // Se eligió otro periodo mientras se leía: vale el último.
            pedido = Periodo;
        }
    }

    partial void OnPeriodoChanged(int value) => CargarCommand.Execute(null);
}
