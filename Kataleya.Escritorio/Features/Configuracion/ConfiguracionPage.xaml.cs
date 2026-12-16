using Kataleya.Cliente;
using Kataleya.Escritorio.Components.Common;
using Kataleya.Escritorio.Components.Layout;
using Kataleya.Escritorio.Features.GestionDeUsuarios;
using Kataleya.Escritorio.Servicios;
using Kataleya.Escritorio.UIHelpers;
using Microsoft.Maui.Controls.Shapes;
using Path = Microsoft.Maui.Controls.Shapes.Path;

namespace Kataleya.Escritorio.Features.Configuracion;

public partial class ConfiguracionPage : ContentPage
{
    private readonly ClienteApi _cliente;
    private readonly INavegacion _navegacion;
    private readonly TemaServicio _tema;

    public ConfiguracionPage(
        ConfiguracionViewModel modelo,
        ClienteApi cliente,
        INavegacion navegacion,
        TemaServicio tema)
    {
        InitializeComponent();
        _cliente = cliente;
        _navegacion = navegacion;
        _tema = tema;
        BindingContext = modelo;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Lateral.AjustarA(Raiz);

        var cuenta = _cliente.CuentaActual;

        Superior.Nombre = cuenta?.NombreUsuario ?? string.Empty;
        Superior.Rol = cuenta?.Rol ?? string.Empty;
        Superior.Sede = cuenta?.Sede ?? string.Empty;
        BarraDeTitulo.ModoAplicacion(
            cuenta?.NombreUsuario ?? string.Empty,
            cuenta?.Rol ?? string.Empty,
            cuenta?.Sede ?? string.Empty,
            AlternarLateral,
            AbrirMenuDeCuentaAsync);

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

    private void AlSolicitarMenu(object? remitente, EventArgs argumentos) =>
        AlternarLateral();

    private void AlternarLateral() =>
        Lateral.Alternar(Raiz);

    private void AlTocarPestanaDeTarifas(object? remitente, TappedEventArgs argumentos) =>
        CambiarPestana(0);

    private void AlTocarPestanaDeCuentas(object? remitente, TappedEventArgs argumentos) =>
        CambiarPestana(1);

    private void AlTocarPestanaDeEquipo(object? remitente, TappedEventArgs argumentos) =>
        CambiarPestana(2);

    private void CambiarPestana(int indice)
    {
        if (BindingContext is ConfiguracionViewModel modelo)
        {
            modelo.PestanaSeleccionada = indice;
            if (indice == 2)
            {
                modelo.CargarImpresoras(); // por si se conectó una impresora
            }
        }

        ActualizarPestanas();
    }

    private void ActualizarPestanas()
    {
        if (BindingContext is not ConfiguracionViewModel modelo)
        {
            return;
        }

        AplicarEstado(
            PestanaTarifas,
            TextoTarifasPestana,
            IconoTarifasPestana,
            modelo.EsPestanaTarifas);

        AplicarEstado(
            PestanaCuentas,
            TextoCuentasPestana,
            IconoCuentasPestana,
            modelo.EsPestanaCuentas);

        AplicarEstado(
            PestanaEquipo,
            TextoEquipoPestana,
            IconoEquipoPestana,
            modelo.EsPestanaEquipo);
    }

    // La pestaña activa va en azul (diseño IU-P10). Se asignan colores leídos del tema actual:
    // con SetDynamicResource el fondo del Border no se pintaba en Windows y el texto blanco
    // quedaba ilegible en el tema claro. Se vuelve a aplicar al cambiar de tema.
    private static void AplicarEstado(Border pestana, Label texto, Path icono, bool activa)
    {
        var fondo = activa ? LeerColor("BotonPrimario") : Colors.Transparent;
        var primerPlano = LeerColor(activa ? "BotonPrimarioTexto" : "Texto");

        pestana.Background = new SolidColorBrush(fondo);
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
        if (argumentos.Parameter is FilaDeTarifa fila &&
            BindingContext is ConfiguracionViewModel modelo)
        {
            modelo.SeleccionarTarifa(fila);
        }
    }

    private async void AlQuitarTarifa(object? remitente, TappedEventArgs argumentos)
    {
        if (BindingContext is not ConfiguracionViewModel modelo ||
            modelo.TarifaSeleccionada is not FilaDeTarifa fila)
        {
            return;
        }

        var confirmar = await Dialogo.ConfirmarAsync(
            $"¿Quitar la tarifa programada «{fila.Nombre}»?",
            "En esas fechas se aplicará la tarifa regular.",
            "Sí, quitar");

        if (confirmar)
        {
            await modelo.QuitarTarifaAsync(fila);
        }
    }

    private async void AlQuitarHorario(object? remitente, TappedEventArgs argumentos)
    {
        if (argumentos.Parameter is not HorarioEnLista horario ||
            BindingContext is not ConfiguracionViewModel modelo)
        {
            return;
        }

        if (modelo.Horarios.Count <= 1)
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
            await modelo.QuitarHorarioAsync(horario);
        }
    }

    private void AlSeleccionarCuenta(object? remitente, TappedEventArgs argumentos)
    {
        if (argumentos.Parameter is CuentaEnLista cuenta &&
            BindingContext is ConfiguracionViewModel modelo)
        {
            modelo.Cuentas.SeleccionarCommand.Execute(cuenta);
        }
    }

    private async void AlEditarCuenta(object? remitente, TappedEventArgs argumentos)
    {
        if (BindingContext is not ConfiguracionViewModel modelo ||
            modelo.Cuentas.CuentaSeleccionada is not CuentaEnLista cuenta)
        {
            await Kataleya.Escritorio.Components.Common.Dialogo.MostrarErrorAsync(
                "Editar cuenta",
                "Seleccione una cuenta de la tabla para editarla.");
            return;
        }

        if (await modelo.Cuentas.ObtenerRolesParaEditarAsync() is not { Count: > 0 } roles)
        {
            return;
        }

        var nombres = roles.Select(rol => rol.Nombre).ToList();
        var indice = nombres.FindIndex(nombre => nombre.Equals(cuenta.Rol, StringComparison.OrdinalIgnoreCase));

        // IU-P10 editar cuenta (y confirmar rol si cambia); el aviso verde lo pone el modelo.
        await Kataleya.Escritorio.Components.Common.Dialogo.EditarCuentaAsync(
            cuenta.NombreUsuario,
            cuenta.Sede,
            cuenta.Nombre,
            nombres,
            indice,
            rolFijo: cuenta.EsAdministradora,
            (nombre, elegido) => modelo.Cuentas.GuardarCambiosDeCuentaAsync(cuenta, nombre, roles[elegido]));
    }

    private async void AlTocarOpcion(object? remitente, OpcionSeleccionadaEventArgs argumentos)
    {
        switch (argumentos.Opcion)
        {
            case "configuracion":
                return;
            case "panel":
                await _navegacion.IrAlPanelAsync();
                return;
            case "registrar-pasaje":
                await _navegacion.IrARegistroDePasajeAsync();
                return;
            case "pasajes":
                await _navegacion.IrAListaDePasajesAsync();
                return;
            case "cuadre-ventas":
                await _navegacion.IrACuadreDeVentasAsync();
                return;
            case "registro-diferido":
                await _navegacion.IrARegistroDiferidoAsync();
                return;
            case "bitacora":
                await _navegacion.IrABitacoraAsync();
                return;
        }

        await DisplayAlertAsync(
            "Próximamente",
            $"La pantalla «{argumentos.Opcion}» se implementará en la siguiente entrega.",
            "Entendido");
    }

    private void AlSolicitarMenuDeCuenta(object? remitente, EventArgs argumentos) =>
        _ = AbrirMenuDeCuentaAsync();

    private void AlSolicitarCierreDeSesion(object? remitente, EventArgs argumentos) =>
        _ = ConfirmarCierreDeSesionAsync();

    private Task AbrirMenuDeCuentaAsync() =>
        MenuDeCuenta.MostrarAsync(this, _cliente, _tema, ConfirmarCierreDeSesionAsync);

    private async Task ConfirmarCierreDeSesionAsync()
    {
        var confirmar = await Kataleya.Escritorio.Components.Common.Dialogo.ConfirmarCierreDeSesionAsync();

        if (confirmar && BindingContext is ConfiguracionViewModel modelo)
        {
            await modelo.CerrarSesionAsync();
        }
    }
}
