using Kataleya.Escritorio.Components.Common;
using Kataleya.Escritorio.Features.Configuracion;
using Kataleya.Escritorio.Features.GestionDeUsuarios;
using Kataleya.Escritorio.Servicios;
using Kataleya.Movil.Components;
using Path = Microsoft.Maui.Controls.Shapes.Path;

namespace Kataleya.Movil.Features.Configuracion;

/// <summary>
/// Configuración en el celular: solo «Tarifas y parámetros» y «Cuentas de usuario»; la pestaña
/// Equipo (impresora de la laptop) no existe aquí (IH-07).
/// </summary>
public partial class ConfiguracionPage : PaginaMovil
{
    private readonly ConfiguracionViewModel _modelo;
    private readonly TemaServicio _tema;

    public ConfiguracionPage(ConfiguracionViewModel modelo, TemaServicio tema)
    {
        InitializeComponent();
        _modelo = modelo;
        _tema = tema;
        BindingContext = modelo;
        modelo.PropertyChanged += (_, argumentos) =>
        {
            if (argumentos.PropertyName is nameof(ConfiguracionViewModel.FormularioDeTarifaVisible) && modelo.FormularioDeTarifaVisible)
            {
                _ = Desplazamiento.ScrollToAsync(FormularioDeTarifa, ScrollToPosition.Start, true);
            }
        };
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (_modelo.EsPestanaEquipo)
        {
            _modelo.PestanaSeleccionada = 0;
        }

        ActualizarPestanas();
        _tema.TemaCambiado -= AlCambiarTema;
        _tema.TemaCambiado += AlCambiarTema;
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _tema.TemaCambiado -= AlCambiarTema;
    }

    private void AlCambiarTema(object? remitente, EventArgs argumentos) =>
        ActualizarPestanas();

    private void AlTocarPestanaDeTarifas(object? remitente, TappedEventArgs argumentos) =>
        CambiarPestana(0);

    private void AlTocarPestanaDeCuentas(object? remitente, TappedEventArgs argumentos) =>
        CambiarPestana(1);

    private void CambiarPestana(int indice)
    {
        _modelo.PestanaSeleccionada = indice;
        ActualizarPestanas();
    }

    private void ActualizarPestanas()
    {
        AplicarEstado(PestanaTarifas, TextoTarifasPestana, IconoTarifasPestana, _modelo.EsPestanaTarifas);
        AplicarEstado(PestanaCuentas, TextoCuentasPestana, IconoCuentasPestana, _modelo.EsPestanaCuentas);
    }

    // La pestaña activa va en azul (IU-P10), con colores leídos del tema actual.
    private static void AplicarEstado(Border pestana, Label texto, Path icono, bool activa)
    {
        var fondo = activa ? LeerColor("BotonPrimario") : LeerColor("SuperficieActiva");
        var primerPlano = LeerColor(activa ? "BotonPrimarioTexto" : "Texto");
        pestana.BackgroundColor = fondo;
        texto.TextColor = primerPlano;
        icono.Stroke = new SolidColorBrush(primerPlano);
    }

    private static Color LeerColor(string clave) =>
        Application.Current?.Resources.TryGetValue(clave, out var valor) == true && valor is Color color
            ? color
            : Colors.Transparent;

    private void AlSeleccionarTarifa(object? remitente, TappedEventArgs argumentos)
    {
        if (argumentos.Parameter is FilaDeTarifa fila)
        {
            _modelo.SeleccionarTarifa(fila);
        }
    }

    private async void AlQuitarTarifa(object? remitente, EventArgs argumentos)
    {
        if (_modelo.TarifaSeleccionada is not FilaDeTarifa fila)
        {
            return;
        }

        var confirmar = await Dialogo.ConfirmarAsync(
            $"¿Quitar la tarifa programada «{fila.Nombre}»?",
            "En esas fechas se aplicará la tarifa regular.",
            "Sí, quitar");

        if (confirmar)
        {
            await _modelo.QuitarTarifaAsync(fila);
        }
    }

    private async void AlQuitarHorario(object? remitente, TappedEventArgs argumentos)
    {
        if (argumentos.Parameter is not HorarioEnLista horario || _modelo.Horarios.Count <= 1)
        {
            return; // el único horario no se quita
        }

        var confirmar = await Dialogo.ConfirmarAsync(
            $"¿Quitar el horario de las {horario.Texto}?",
            "Ya no podrá elegirse en los pasajes nuevos, en ninguno de los dos sentidos. " +
            "Los pasajes ya registrados para ese horario conservan su horario; " +
            "si hace falta, modifíquelos desde su detalle.",
            "Sí, quitar");

        if (confirmar)
        {
            await _modelo.QuitarHorarioAsync(horario);
        }
    }

    private void AlSeleccionarCuenta(object? remitente, TappedEventArgs argumentos)
    {
        if (argumentos.Parameter is CuentaEnLista cuenta)
        {
            _modelo.Cuentas.SeleccionarCommand.Execute(cuenta);
        }
    }
}
