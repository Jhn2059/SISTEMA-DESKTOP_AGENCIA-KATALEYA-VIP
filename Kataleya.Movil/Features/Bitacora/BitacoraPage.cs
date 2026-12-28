using System.Collections.Specialized;
using Kataleya.Escritorio.Features.Bitacora;
using Kataleya.Movil.Components;

namespace Kataleya.Movil.Features.Bitacora;

/// <summary>IU-P07 en el celular: los filtros consultan al cambiarlos y los registros van en una lista.</summary>
public sealed class BitacoraPage : PaginaDeTarjetas
{
    private readonly BitacoraViewModel _modelo;
    private readonly VerticalStackLayout _lista = new() { Spacing = 0 };
    private readonly Border _tarjeta;
    private bool _pintarPendiente;

    public BitacoraPage(BitacoraViewModel modelo)
        : base("Bitácora", "mas", conVolver: true)
    {
        Barra.Subtitulo = "Historial de operaciones · solo lectura";
        _modelo = modelo;
        BindingContext = modelo;
        modelo.FiltraAlCambiar = true;
        PiezasDeConsulta.PonerAvisos(Cuerpo, modelo);

        var pasaje = new Entry { Placeholder = "P-0000", ReturnType = ReturnType.Search }.Unir(Entry.TextProperty, nameof(modelo.Pasaje));
        var consultado = string.Empty;
        async void Consultar()
        {
            if (consultado != modelo.Pasaje)
            {
                consultado = modelo.Pasaje;
                await modelo.CargarCommand.ExecuteAsync(null);
            }
        }

        pasaje.Completed += (_, _) => Consultar();
        pasaje.Unfocused += (_, _) => Consultar();
        var filtros = PiezasMovil.Tarjeta(
            PiezasDeConsulta.DosColumnas(
                PiezasDeConsulta.Campo("Desde", new FechaMovil { Titulo = "Desde" }.Unir(FechaMovil.DateProperty, nameof(modelo.Desde))),
                PiezasDeConsulta.Campo("Hasta", new FechaMovil { Titulo = "Hasta" }.Unir(FechaMovil.DateProperty, nameof(modelo.Hasta)))),
            PiezasDeConsulta.DosColumnas(
                PiezasDeConsulta.Campo("Usuario", new ListaMovil { Titulo = "Usuario", Campo = "Nombre", ItemsSource = modelo.Usuarios }
                    .Unir(ListaMovil.SelectedItemProperty, nameof(modelo.UsuarioSeleccionado))),
                PiezasDeConsulta.Campo("Pasaje", pasaje)));
        ((VerticalStackLayout)filtros.Content!).Spacing = 10;
        Cuerpo.Add(filtros);

        Cuerpo.Add(PiezasDeConsulta.Vacio("No hay registros con esos filtros.").VisibleSi(nameof(modelo.SinResultados)));
        _tarjeta = PiezasMovil.Tarjeta(_lista);
        _tarjeta.IsVisible = false;
        Cuerpo.Add(_tarjeta);
        Cuerpo.Add(PiezasMovil.Nota(string.Empty).Unir(Label.TextProperty, nameof(modelo.TextoDePagina)).VisibleSi(nameof(modelo.HayPaginas)));
        Cuerpo.Add(PiezasMovil.Paginas(modelo.AnteriorCommand, modelo.SiguienteCommand).VisibleSi(nameof(modelo.HayPaginas)));
        Cuerpo.Add(PiezasMovil.ConIcono("IconoCandado", PiezasMovil.Nota("Nadie puede modificar ni borrar la bitácora, ni siquiera el Administrador.")));

        modelo.Filas.CollectionChanged += AlCambiarFilas;
        modelo.PropertyChanged += (_, cambio) =>
        {
            if (cambio.PropertyName == nameof(modelo.Pagina))
            {
                _ = (Cuerpo.Parent as ScrollView)?.ScrollToAsync(0, 0, false);
            }
        };
    }

    protected override Task RecargarAsync() => _modelo.CargarCommand.ExecuteAsync(null);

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
            _lista.Clear();
            foreach (var fila in _modelo.Filas)
            {
                if (_lista.Count > 0)
                {
                    var linea = PiezasMovil.Linea();
                    linea.Margin = new Thickness(0);
                    _lista.Add(linea);
                }

                _lista.Add(CrearFila(fila));
            }

            _tarjeta.IsVisible = _modelo.Filas.Count > 0;
        });
    }

    private static Grid CrearFila(FilaDeBitacora fila)
    {
        var titulo = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 8 };
        titulo.Add(PiezasMovil.Texto(fila.Operacion, tamano: 14, negrita: true), 0);
        titulo.Add(PiezasMovil.Texto(fila.TextoFecha, "TextoSuave", 12, negrita: true), 1);
        var quien = $"Usuario: {fila.Usuario}" +
            (fila.Pasaje == "—" ? string.Empty : $" · Pasaje: {fila.Pasaje}") +
            (fila.CuentaAfectada == "—" ? string.Empty : $" · Cuenta afectada: {fila.CuentaAfectada}");
        var textos = new VerticalStackLayout { Spacing = 1, Children = { titulo, PiezasMovil.Nota(quien) } };
        if (fila.ValorAnterior != "—")
        {
            textos.Add(PiezasMovil.Nota($"Antes: {fila.ValorAnterior}"));
        }

        if (fila.ValorNuevo != "—")
        {
            textos.Add(PiezasMovil.Nota($"Después: {fila.ValorNuevo}"));
        }

        var rejilla = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) }, ColumnSpacing = 12, Padding = new Thickness(0, 12) };
        rejilla.Add(PiezasDeConsulta.Circulo(Icono(fila.Operacion)), 0);
        rejilla.Add(textos, 1);
        return rejilla;
    }

    private static string Icono(string operacion)
    {
        bool Es(params string[] partes) => partes.Any(parte => operacion.Contains(parte, StringComparison.OrdinalIgnoreCase));
        return Es("sesión") ? "IconoIngresar"
            : Es("contraseña") ? "IconoLlave"
            : Es("desbloque") ? "IconoCandadoAbierto"
            : Es("impresi", "imprimir") ? "IconoImpresora"
            : Es("anula") ? "IconoProhibido"
            : Es("ausente", "sanción", "retirar") ? "IconoPersonaX"
            : Es("avería") ? "IconoAlertaTriangulo"
            : Es("cuenta", "conductor") ? "IconoPersona"
            : Es("reserva", "venta", "grupo", "diferido") ? "IconoPasaje"
            : Es("salida", "llegada", "unidad", "vehículo", "turno") ? "IconoAuto"
            : Es("cobr", "pago", "movimiento", "liquid", "tarifa") ? "IconoDinero"
            : Es("conexión") ? "IconoAlerta"
            : "IconoEditar";
    }
}