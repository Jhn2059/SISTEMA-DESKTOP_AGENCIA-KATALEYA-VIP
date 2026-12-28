using System.Collections.Specialized;
using System.Globalization;
using Kataleya.Escritorio.Features.ListaDePasajes;
using Kataleya.Movil.Components;
using Microsoft.Maui.Controls.Shapes;

namespace Kataleya.Movil.Features.ListaDePasajes;

/// <summary>IU-P04 en el celular: buscador, fichas de fecha y filtros, y una tarjeta por pasaje.</summary>
public sealed class ListaDePasajesPage : PaginaDeTarjetas
{
    private readonly ListaDePasajesViewModel _modelo;
    private readonly Label _fechas;
    private readonly Label _filtros;
    private readonly VerticalStackLayout _tarjetas = new() { Spacing = 16 };
    private CancellationTokenSource? _escribiendo;
    private bool _pintarPendiente;

    public ListaDePasajesPage(ListaDePasajesViewModel modelo)
        : base("Pasajes", "pasajes", conVolver: false)
    {
        _modelo = modelo;
        BindingContext = modelo;
        PiezasDeConsulta.PonerAvisos(Cuerpo, modelo);
        Cuerpo.Add(PiezasMovil.Buscador("Buscar por nombre o documento", AlEscribir));

        (var fichaDeFechas, _fechas) = PiezasDeConsulta.Ficha("IconoCalendario", ElegirFechasAsync);
        (var fichaDeFiltros, _filtros) = PiezasDeConsulta.Ficha("IconoFiltro", ElegirFiltrosAsync);
        Cuerpo.Add(new HorizontalStackLayout { Spacing = 8, Children = { fichaDeFechas, fichaDeFiltros } });

        var cantidad = PiezasMovil.Texto(string.Empty, "TextoSuave", 13);
        cantidad.FontFamily = "InterMedium";
        Cuerpo.Add(cantidad.Unir(Label.TextProperty, nameof(modelo.TextoCantidad)));
        Cuerpo.Add(PiezasDeConsulta.Vacio("No hay pasajes con esos filtros.").VisibleSi(nameof(modelo.SinResultados)));
        Cuerpo.Add(_tarjetas);
        Cuerpo.Add(PiezasMovil.Nota(string.Empty).Unir(Label.TextProperty, nameof(modelo.TextoDePagina)).VisibleSi(nameof(modelo.HayPaginas)));
        Cuerpo.Add(PiezasMovil.Paginas(modelo.AnteriorCommand, modelo.SiguienteCommand).VisibleSi(nameof(modelo.HayPaginas)));

        modelo.Filas.CollectionChanged += AlCambiarFilas;
        modelo.PropertyChanged += (_, cambio) =>
        {
            if (cambio.PropertyName == nameof(modelo.Pagina))
            {
                _ = (Cuerpo.Parent as ScrollView)?.ScrollToAsync(0, 0, false);
            }
        };
        PintarFichas();
    }

    protected override async Task RecargarAsync()
    {
        await _modelo.CargarCommand.ExecuteAsync(null);
        PintarFichas();
    }

    // Se busca solo, un momento después de dejar de escribir.
    private async void AlEscribir(string texto)
    {
        _escribiendo?.Cancel();
        var espera = _escribiendo = new CancellationTokenSource();
        try
        {
            await Task.Delay(350, espera.Token);
        }
        catch (TaskCanceledException)
        {
            return;
        }

        _modelo.Pasajero = texto;
        await _modelo.BuscarCommand.ExecuteAsync(null);
    }

    private void PintarFichas()
    {
        var cultura = CultureInfo.InvariantCulture;
        _fechas.Text = _modelo.Desde.Date != _modelo.Hasta.Date
            ? $"{_modelo.Desde.ToString("dd/MM", cultura)} – {_modelo.Hasta.ToString("dd/MM", cultura)}"
            : _modelo.Desde.Date == DateTime.Today ? "Hoy" : _modelo.Desde.ToString("dd/MM/yyyy", cultura);
        var elegidos = new[] { _modelo.HorarioSeleccionado, _modelo.EstadoSeleccionado, _modelo.TipoDePasajeSeleccionado, _modelo.EmisorSeleccionado }
            .Where(opcion => !string.IsNullOrEmpty(opcion?.Valor))
            .Select(opcion => opcion!.Texto)
            .ToList();
        _filtros.Text = elegidos.Count switch
        {
            0 => "Filtros · Todos",
            1 => $"Filtros · {elegidos[0]}",
            _ => $"Filtros · {elegidos.Count}"
        };
    }

    private Task ElegirFechasAsync()
    {
        var desde = new FechaMovil { Titulo = "Desde", Date = _modelo.Desde };
        var hasta = new FechaMovil { Titulo = "Hasta", Date = _modelo.Hasta };
        return ElegirAsync(
            "Fecha de salida",
            "Hasta 31 días.",
            [PiezasDeConsulta.DosColumnas(PiezasDeConsulta.Campo("Desde", desde), PiezasDeConsulta.Campo("Hasta", hasta))],
            () => (_modelo.Desde, _modelo.Hasta) = (desde.Date, hasta.Date));
    }

    private Task ElegirFiltrosAsync()
    {
        ListaMovil Lista(string titulo, IEnumerable<OpcionDeFiltro> opciones, OpcionDeFiltro elegida) =>
            new() { Titulo = titulo, Campo = "Texto", ItemsSource = opciones.ToList(), SelectedItem = elegida };
        var horario = Lista("Horario", _modelo.Horarios, _modelo.HorarioSeleccionado);
        var estado = Lista("Estado", _modelo.Estados, _modelo.EstadoSeleccionado);
        var tipo = Lista("Tipo de pasaje", _modelo.TiposDePasaje, _modelo.TipoDePasajeSeleccionado);
        var emisor = Lista("Emisor", _modelo.Emisores, _modelo.EmisorSeleccionado);
        return ElegirAsync(
            "Filtros",
            null,
            [
                PiezasDeConsulta.DosColumnas(PiezasDeConsulta.Campo("Horario", horario), PiezasDeConsulta.Campo("Estado", estado)),
                PiezasDeConsulta.DosColumnas(PiezasDeConsulta.Campo("Tipo de pasaje", tipo), PiezasDeConsulta.Campo("Emisor", emisor))
            ],
            () =>
            {
                _modelo.HorarioSeleccionado = (OpcionDeFiltro)horario.SelectedItem!;
                _modelo.EstadoSeleccionado = (OpcionDeFiltro)estado.SelectedItem!;
                _modelo.TipoDePasajeSeleccionado = (OpcionDeFiltro)tipo.SelectedItem!;
                _modelo.EmisorSeleccionado = (OpcionDeFiltro)emisor.SelectedItem!;
            });
    }

    // Lo elegido vale al tocar «Aplicar»; cerrar la hoja deja los filtros como estaban.
    private async Task ElegirAsync(string titulo, string? ayuda, View[] campos, Action guardar)
    {
        var aplicar = false;
        await HojaInferior.AbrirAsync(this, titulo, ayuda, cerrar =>
        {
            var cuerpo = new VerticalStackLayout { Spacing = 12 };
            foreach (var campo in campos)
            {
                cuerpo.Add(campo);
            }

            cuerpo.Add(PiezasMovil.Boton("Aplicar", "IconoCheck", principal: true, () =>
            {
                aplicar = true;
                cerrar();
                return Task.CompletedTask;
            }));
            return cuerpo;
        });
        if (!aplicar)
        {
            return;
        }

        guardar();
        await _modelo.BuscarCommand.ExecuteAsync(null);
        PintarFichas();
    }

    private void AlCambiarFilas(object? remitente, NotifyCollectionChangedEventArgs cambio)
    {
        if (_pintarPendiente)
        {
            return;
        }

        _pintarPendiente = true;
        Dispatcher.Dispatch(() =>
        {
            _pintarPendiente = false;
            _tarjetas.Clear();
            foreach (var fila in _modelo.Filas)
            {
                _tarjetas.Add(CrearTarjeta(fila));
            }
        });
    }

    private Border CrearTarjeta(FilaDePasaje fila)
    {
        var arriba = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 6 };
        arriba.Add(BarraSuperiorMovil.Icono("IconoCalendario", "TextoSuave", 14), 0);
        var salida = PiezasMovil.Texto($"{fila.FechaTexto} · {fila.HoraTexto}", "TextoSuave", 13);
        salida.VerticalOptions = LayoutOptions.Center;
        arriba.Add(salida, 1);
        arriba.Add(PiezasDeConsulta.Estado(fila.EstadoClave, fila.EstadoTexto), 2);

        var ruta = $"{fila.Datos.Origen} → {fila.Destino}";
        var textos = new VerticalStackLayout
        {
            Spacing = 1,
            Children =
            {
                PiezasMovil.Texto(fila.EsGrupo ? $"{fila.Nombre} · {fila.TextoAsiento}" : fila.Nombre, tamano: 14, negrita: true),
                PiezasMovil.Nota(fila.EsGrupo
                    ? $"{fila.Documento} · {ruta} · {fila.Integrantes + 1} integrantes"
                    : fila.Datos.NumeroAsiento is null ? $"{fila.Documento} · {ruta}" : $"{fila.Documento} · {ruta} · Asiento {fila.TextoAsiento}")
            }
        };
        var flecha = BarraSuperiorMovil.Icono("IconoChevron", "TextoSuave", 13);
        flecha.Rotation = -90;
        var medio = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 10 };
        medio.Add(textos, 0);
        medio.Add(flecha, 1);

        var importe = PiezasMovil.Texto(string.Empty, tamano: 12);
        importe.FormattedText = new FormattedString
        {
            Spans =
            {
                new Span { Text = $"Importe {fila.ImporteTexto} · " },
                new Span { Text = $"Saldo {fila.SaldoTexto}", FontFamily = "InterSemiBold" }
            }
        };
        var emisor = PiezasMovil.Nota(fila.Emisor);
        emisor.LineBreakMode = LineBreakMode.TailTruncation;
        emisor.HorizontalOptions = LayoutOptions.End;
        importe.LineBreakMode = LineBreakMode.NoWrap;
        var abajo = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star) }, ColumnSpacing = 5 };
        // El dinero se ve siempre entero; si falta lugar, se recorta el nombre del emisor.
        abajo.Add(importe, 0);
        abajo.Add(BarraSuperiorMovil.Icono("IconoPersona", "TextoSuave", 13), 1);
        abajo.Add(emisor, 2);

        var tarjeta = PiezasMovil.Tarjeta(arriba, medio, abajo);
        SemanticProperties.SetDescription(tarjeta, $"{fila.Nombre}, {fila.FechaTexto} {fila.HoraTexto}, {fila.EstadoTexto}");
        PiezasMovil.AlTocar(tarjeta, async () =>
        {
            if (!_modelo.AbrirDetalleCommand.IsRunning)
            {
                _modelo.SeleccionarFila(fila);
                await _modelo.AbrirDetalleCommand.ExecuteAsync(null);
            }
        });
        return tarjeta;
    }
}