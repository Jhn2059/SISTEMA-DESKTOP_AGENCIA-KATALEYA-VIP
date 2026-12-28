using System.Globalization;
using Kataleya.Cliente;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;
using Kataleya.Escritorio.Components.Common;
using Kataleya.Escritorio.Features.Comun;
using Kataleya.Escritorio.Features.PanelPrincipal;
using Kataleya.Escritorio.Features.SalidasDelDia;
using Kataleya.Escritorio.Servicios;
using Kataleya.Movil.Components;
using Microsoft.Maui.Controls.Shapes;
using static Kataleya.Movil.Components.PiezasMovil;

namespace Kataleya.Movil.Features.PanelPrincipal;

/// <summary>
/// IU-P02 en el celular: lo cobrado hoy, las salidas de hoy desde la sede y los avisos (copia,
/// reporte anual y licencias por vencer).
/// </summary>
public sealed class PanelPrincipalPage : PaginaDeTarjetas
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-PE");

    private readonly PanelPrincipalViewModel _modelo;
    private readonly ClienteApi _cliente;
    private readonly INavegacion _navegacion;
    private readonly Label _saludo = Texto(string.Empty, tamano: 22, negrita: true);
    private readonly Label _fecha = Nota(string.Empty);
    private readonly VerticalStackLayout _avisos = new() { Spacing = 12 };
    private readonly VerticalStackLayout _resumen = new() { Spacing = 16 };
    private readonly VerticalStackLayout _licencias = new() { Spacing = 12 };

    public PanelPrincipalPage(PanelPrincipalViewModel modelo, ClienteApi cliente, INavegacion navegacion)
        : base("Inicio", "panel", conVolver: false)
    {
        _modelo = modelo;
        _cliente = cliente;
        _navegacion = navegacion;
        Cuerpo.Add(new VerticalStackLayout { Spacing = 4, Children = { _saludo, ConIcono("IconoCalendario", _fecha) } });
        Cuerpo.Add(_avisos);
        Cuerpo.Add(_resumen);
        Cuerpo.Add(_licencias);
    }

    protected override async Task RecargarAsync()
    {
        var ahora = DateTime.Now;
        var saludo = ahora.Hour < 12 ? "Buenos días" : ahora.Hour < 19 ? "Buenas tardes" : "Buenas noches";
        _saludo.Text = $"{saludo}, {_cliente.CuentaActual?.NombreUsuario}";
        var hoy = ahora.ToString("dddd, d 'de' MMMM 'de' yyyy", Cultura);
        _fecha.Text = $"{char.ToUpper(hoy[0], Cultura)}{hoy[1..]} · {Sede}";

        // Juntas: el inicio no espera una consulta para pedir la siguiente.
        var salidas = _cliente.EsAdministrador ? _cliente.ObtenerSalidasDelDiaAsync() : null;
        var conductores = _cliente.EsAdministrador ? _cliente.ObtenerConductoresAsync() : null;
        await _modelo.ActualizarCommand.ExecuteAsync(null);
        PonerAvisos();
        if (!string.IsNullOrEmpty(_modelo.MensajeDeError))
        {
            // Sin datos no se muestran importes en cero, que parecerían los de hoy.
            _resumen.Clear();
            _licencias.Clear();
            return;
        }

        _resumen.Clear();
        _resumen.Add(CrearCobrado());
        if (salidas is not null)
        {
            var resultado = await salidas;
            AgregarSalidas(resultado.Exito ? resultado.Datos : null);
        }

        _licencias.Clear();
        if (conductores is not null && (await conductores).Datos is { } padron)
        {
            AgregarLicencias(padron);
        }
    }

    private void PonerAvisos()
    {
        _avisos.Clear();
        void Agregar(string texto, Tono tono)
        {
            if (!string.IsNullOrWhiteSpace(texto))
            {
                _avisos.Add(new Aviso { Tono = tono, Texto = texto });
            }
        }

        Agregar(_modelo.MensajeDeError, Tono.Rojo);
        Agregar(_modelo.MensajeDeExito, Tono.Verde);
        Agregar(_modelo.AvisoDeCopia, Tono.Ambar);
        if (_modelo.TieneAvisoDeReporte)
        {
            Agregar(_modelo.AvisoDeReporte, Tono.Azul);
            _avisos.Add(Boton("Generar reporte", "IconoBitacora", false, GenerarReporteAsync));
        }

        _avisos.IsVisible = _avisos.Count > 0;
    }

    private Border CrearCobrado()
    {
        var total = _modelo.CobradoEfectivo + _modelo.CobradoYape + _modelo.CobradoPlin;
        var arriba = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
        arriba.Add(new VerticalStackLayout { Children = { Texto("Cobrado hoy", "TextoSuave", 13), Texto(Soles(total), tamano: 30, negrita: true) } }, 0);
        var cuadre = Enlace("Ver cuadre", null, _navegacion.IrACuadreDeVentasAsync);
        cuadre.VerticalOptions = LayoutOptions.Start;
        arriba.Add(cuadre, 1);

        var medios = new Grid
        {
            ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) },
            RowDefinitions = { new(GridLength.Auto), new(GridLength.Auto) },
            RowSpacing = 12,
            Margin = new Thickness(0, 4)
        };
        medios.Add(CrearMedio("Efectivo", "IconoDinero", _modelo.CobradoEfectivoTexto, "TarjetaEfectivo"), 0, 0);
        medios.Add(CrearMedio("Yape", "IconoBilletera", _modelo.CobradoYapeTexto, "TarjetaYape"), 1, 0);
        medios.Add(CrearMedio("Plin", "IconoBilletera", _modelo.CobradoPlinTexto, "TarjetaPlin"), 0, 1);

        var pasajes = _modelo.Ventas + _modelo.ReservasRegistradas;
        var adelantos = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) }, Margin = new Thickness(0, 6, 0, 0) };
        adelantos.Add(ConIcono("IconoReloj", Texto("Adelantos por cobrar", "AdvertenciaTexto"), "Advertencia"), 0);
        adelantos.Add(Texto(_modelo.AdelantosPorCobrarTexto, "AdvertenciaTexto", negrita: true), 1);
        return Tarjeta(
            arriba,
            Linea(),
            medios,
            Linea(),
            ConIcono("IconoPasaje", Texto(
                $"{pasajes} {(pasajes == 1 ? "pasaje" : "pasajes")}: {_modelo.VentasTexto} {(_modelo.Ventas == 1 ? "venta" : "ventas")} " +
                $"y {_modelo.ReservasRegistradasTexto} {(_modelo.ReservasRegistradas == 1 ? "reserva" : "reservas")}")),
            adelantos);
    }

    private static HorizontalStackLayout CrearMedio(string nombre, string icono, string importe, string color)
    {
        var circulo = new Border
        {
            WidthRequest = 32,
            HeightRequest = 32,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 16 },
            Content = BarraSuperiorMovil.Icono(icono, color + "Texto", 16)
        };
        circulo.SetDynamicResource(BackgroundColorProperty, color);
        return new HorizontalStackLayout
        {
            Spacing = 8,
            Children = { circulo, new VerticalStackLayout { Children = { Nota(nombre), Texto(importe, negrita: true) } } }
        };
    }

    private void AgregarSalidas(List<SalidaDelDia>? salidas)
    {
        var sentido = _cliente.CuentaActual?.Sede == "Ica" ? Sentido.IcaHuancayo : Sentido.HuancayoIca;
        var titulo = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
        titulo.Add(new VerticalStackLayout { Children = { Texto("Salidas de hoy", tamano: 16, negrita: true), Nota(Formato.Ruta(sentido)) } }, 0);
        titulo.Add(Enlace("Ver todas", null, () => _navegacion.IrAOpcionAsync("salidas-del-dia")), 1);
        _resumen.Add(titulo);
        if (salidas is null)
        {
            _resumen.Add(Tarjeta(Nota("No se pudieron leer las salidas de hoy.")));
            return;
        }

        var filas = new List<View>();
        foreach (var salida in salidas
                     .Where(s => (s.Sentido ?? Sentido.HuancayoIca) == sentido)
                     .OrderBy(s => s.FechaHoraSalida)
                     .ThenBy(s => s.Numero))
        {
            if (filas.Count > 0)
            {
                filas.Add(Linea());
            }

            filas.Add(CrearSalida(salida));
        }

        _resumen.Add(Tarjeta(filas.Count > 0 ? [.. filas] : [Nota("Hoy no hay unidades abiertas.")]));
    }

    private static Grid CrearSalida(SalidaDelDia salida)
    {
        var fila = new Grid
        {
            ColumnDefinitions = { new(76), new(GridLength.Star), new(GridLength.Auto) },
            ColumnSpacing = 8,
            Padding = new Thickness(0, 6)
        };
        fila.Add(new VerticalStackLayout
        {
            Children = { Texto(Formato.Hora(salida.FechaHoraSalida), negrita: true), Nota($"Unidad {salida.Numero}{(salida.GrupoId is null ? string.Empty : " · grupo")}") }
        }, 0);
        var barra = new ProgressBar
        {
            Progress = Math.Min(1, salida.Pasajeros / (double)Math.Max(1, salida.CantidadAsientos)),
            HeightRequest = 6
        };
        barra.SetDynamicResource(ProgressBar.ProgressColorProperty, "BarraOcupacionActiva");
        fila.Add(new VerticalStackLayout
        {
            Spacing = 4,
            VerticalOptions = LayoutOptions.Center,
            Children = { Texto($"{salida.Pasajeros} de {salida.CantidadAsientos} asientos", tamano: 12), barra }
        }, 1);
        var estado = SalidasDelDiaViewModel.EstadoDe(salida);
        fila.Add(new Insignia { Texto = estado.Texto, Tono = estado.Tono, VerticalOptions = LayoutOptions.Center }, 2);
        return fila;
    }

    private void AgregarLicencias(List<ConductorDelPadron> padron)
    {
        var hoy = DateOnly.FromDateTime(HoraDeLima.Ahora);
        foreach (var conductor in padron
                     .Where(c => c.Estado != EstadoConductor.Retirado && c.LicenciaPorVencer)
                     .OrderBy(c => c.LicenciaVencimiento))
        {
            var dias = conductor.LicenciaVencimiento.DayNumber - hoy.DayNumber;
            _licencias.Add(new Aviso
            {
                Tono = dias < 0 ? Tono.Rojo : Tono.Ambar,
                Texto = dias switch
                {
                    < 0 => $"La licencia de {conductor.NombreCompleto} venció el {Formato.Dia(conductor.LicenciaVencimiento)}.",
                    0 => $"La licencia de {conductor.NombreCompleto} vence hoy.",
                    _ => $"La licencia de {conductor.NombreCompleto} vence el {Formato.Dia(conductor.LicenciaVencimiento)}, en {dias} {(dias == 1 ? "día" : "días")}."
                }
            });
        }
    }

    private static string Soles(decimal importe) => $"S/ {importe.ToString("N2", Cultura)}";

    // Reporte anual (RF-32): pide la contraseña del PDF; sin contraseña no se genera.
    private async Task GenerarReporteAsync()
    {
        var indicacion = $"Contraseña del PDF del reporte de {_modelo.AnioDelReporte}.";
        while (true)
        {
            var contrasena = await DisplayPromptAsync(
                "Generar reporte anual", indicacion, "Generar reporte", "Cancelar", "Contraseña del PDF", 100, Keyboard.Text);
            if (contrasena is null)
            {
                return;
            }

            if (contrasena.Length > 0)
            {
                await _modelo.GenerarReporteAnualAsync(contrasena);
                PonerAvisos();
                return;
            }

            indicacion = "Escriba una contraseña para el PDF.";
        }
    }
}
