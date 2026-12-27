using System.Globalization;
using Kataleya.Cliente;
using Kataleya.Escritorio.Features.PanelPrincipal;
using Kataleya.Movil.Components;

namespace Kataleya.Movil.Features.PanelPrincipal;

public partial class PanelPrincipalPage : PaginaMovil
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-PE");

    private readonly PanelPrincipalViewModel _modelo;
    private readonly ClienteApi _cliente;

    public PanelPrincipalPage(PanelPrincipalViewModel modelo, ClienteApi cliente)
    {
        InitializeComponent();
        _modelo = modelo;
        _cliente = cliente;
        BindingContext = modelo;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();

        var nombre = _cliente.CuentaActual?.NombreUsuario ?? _modelo.Nombre;
        var hora = DateTime.Now.Hour;
        var saludo = hora < 12 ? "Buenos días" : hora < 19 ? "Buenas tardes" : "Buenas noches";
        LblSaludo.Text = $"¡{saludo}, {nombre}!";

        var hoy = DateTime.Now.ToString("dddd, d 'de' MMMM 'de' yyyy", Cultura);
        LblFecha.Text = char.ToUpper(hoy[0], Cultura) + hoy[1..];
    }

    // Reporte anual (RF-32): pide la contraseña del PDF; sin contraseña no se genera.
    private async void AlGenerarReporte(object? remitente, EventArgs argumentos)
    {
        var indicacion = $"Contraseña del PDF del reporte de {_modelo.AnioDelReporte}.";

        while (true)
        {
            var contrasena = await DisplayPromptAsync(
                "Generar reporte anual",
                indicacion,
                "Generar reporte",
                "Cancelar",
                "Contraseña del PDF",
                100,
                Keyboard.Text);

            if (contrasena is null)
            {
                return;
            }

            if (!string.IsNullOrEmpty(contrasena))
            {
                await _modelo.GenerarReporteAnualAsync(contrasena);
                return;
            }

            indicacion = "Escriba una contraseña para el PDF.";
        }
    }
}
