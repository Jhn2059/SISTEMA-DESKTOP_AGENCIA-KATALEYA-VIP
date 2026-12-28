using Kataleya.Escritorio.Components.Common;
using Kataleya.Escritorio.Features.DetalleDePasaje;
using Kataleya.Escritorio.Features.RegistroDePasaje;
using Kataleya.Movil.Components;
using Microsoft.Maui.Controls.Shapes;
using static Kataleya.Movil.Components.PiezasMovil;

namespace Kataleya.Movil.Features.DetalleDePasaje;

/// <summary>Las tres hojas del detalle: cobrar el saldo, modificar el pasaje y cambiar el asiento.</summary>
public sealed partial class DetalleDePasajePage
{
    private View CrearCobro()
    {
        var unMonto = PiezasDeConsulta.Campo("Paga ahora *", Monto(nameof(_modelo.MontoDelCobro))).VisibleSi(nameof(_modelo.CobroConUnMedio));
        var dosMontos = PiezasDeConsulta.DosColumnas(
            CampoConEtiquetaUnida(nameof(_modelo.EtiquetaDelPrimerMonto), Monto(nameof(_modelo.PrimerMontoDelCobro))),
            CampoConEtiquetaUnida(nameof(_modelo.EtiquetaDelSegundoMonto), Monto(nameof(_modelo.SegundoMontoDelCobro))))
            .VisibleSi(nameof(_modelo.CobroConDosMedios));
        return Formulario(
            nameof(_modelo.ErrorDeCobro),
            Boton("Registrar cobro", "IconoCheck", principal: true, _modelo.ConfirmarCobroCommand),
            PiezasDeConsulta.Campo("Medio de pago *", new ListaMovil { Titulo = "Medio de pago", ItemsSource = _modelo.MediosDeCobro }
                .Unir(ListaMovil.SelectedItemProperty, nameof(_modelo.MedioDeCobro))),
            unMonto,
            dosMontos);
    }

    private View CrearModificacion()
    {
        var fecha = new FechaMovil { Titulo = "Fecha de salida" }
            .Unir(FechaMovil.MinimumDateProperty, nameof(_modelo.FechaMinimaEditable))
            .Unir(FechaMovil.MaximumDateProperty, nameof(_modelo.FechaMaximaEditable))
            .Unir(FechaMovil.DateProperty, nameof(_modelo.FechaEditada));
        return Formulario(
            nameof(_modelo.ErrorDeModificacion),
            Boton("Guardar cambios", "IconoCheck", principal: true, GuardarCambiosAsync),
            PiezasDeConsulta.Campo("Nombre completo *", new Entry { Placeholder = "Nombres y apellidos" }.Unir(Entry.TextProperty, nameof(_modelo.NombreEditado))),
            PiezasDeConsulta.DosColumnas(
                PiezasDeConsulta.Campo("Documento *", new ListaMovil { Titulo = "Tipo de documento", Campo = "Texto", ItemsSource = _modelo.TiposDeDocumentoEditables }
                    .Unir(ListaMovil.SelectedItemProperty, nameof(_modelo.TipoDocumentoEditado))),
                PiezasDeConsulta.Campo("N.º de documento *", new Entry { Placeholder = "Número", MaxLength = 12 }.Unir(Entry.TextProperty, nameof(_modelo.DocumentoEditado)))),
            PiezasDeConsulta.Campo("Teléfono (opcional)", new Entry { Placeholder = "9XX XXX XXX", Keyboard = Keyboard.Telephone, MaxLength = 9 }
                .Unir(Entry.TextProperty, nameof(_modelo.CelularEditado))),
            PiezasDeConsulta.DosColumnas(
                PiezasDeConsulta.Campo("Fecha de salida *", fecha),
                PiezasDeConsulta.Campo("Horario *", new ListaMovil { Titulo = "Horario", ItemsSource = _modelo.HorariosEditables }
                    .Unir(ListaMovil.SelectedItemProperty, nameof(_modelo.HorarioEditado)))),
            PiezasDeConsulta.Campo("Unidad y asiento *", new ListaMovil { Titulo = "Unidad y asiento", Campo = "Texto", ItemsSource = _modelo.AsientosEditables }
                .Unir(ListaMovil.SelectedItemProperty, nameof(_modelo.AsientoEditado))),
            Nota("Buscando asientos libres de esa salida…").VisibleSi(nameof(_modelo.CargandoAsientos)),
            PiezasDeConsulta.DosColumnas(
                PiezasDeConsulta.Campo("Cobro adicional (opcional)", Monto(nameof(_modelo.MontoAdicional))),
                PiezasDeConsulta.Campo("Medio", new ListaMovil { Titulo = "Medio de pago", ItemsSource = _modelo.MediosAdicionales }
                    .Unir(ListaMovil.SelectedItemProperty, nameof(_modelo.MedioAdicional))))
                .VisibleSi(nameof(_modelo.PideCobroAdicional)));
    }

    private async Task GuardarCambiosAsync()
    {
        if (_modelo.ValidarModificacion() &&
            await Dialogo.ConfirmarAsync("¿Guardar los cambios del pasaje?", "Se actualizarán los datos del pasaje.", "Sí, guardar") &&
            _modelo.ConfirmarModificacionCommand.CanExecute(null))
        {
            await _modelo.ConfirmarModificacionCommand.ExecuteAsync(null);
        }
    }

    // El mismo mapa de asientos del registro, con el actual marcado.
    private View CrearCambioDeAsiento()
    {
        var mapa = new VerticalStackLayout { Spacing = 8 };
        var carroceria = new Border
        {
            Padding = new Thickness(14, 12),
            BackgroundColor = Color.FromArgb("#E5E7EB"),
            Stroke = Color.FromArgb("#6B7280"),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(30, 30, 12, 12) },
            HorizontalOptions = LayoutOptions.Center,
            Content = mapa
        };
        void Dibujar()
        {
            mapa.Clear();
            carroceria.IsVisible = _modelo.FilasParaCambio.Count > 0;
            foreach (var fila in _modelo.FilasParaCambio)
            {
                var asientos = new HorizontalStackLayout { Spacing = 8 };
                foreach (var celda in fila.Celdas)
                {
                    asientos.Add(CrearAsiento(celda, () =>
                    {
                        _modelo.ElegirAsientoParaCambio(celda);
                        Dibujar();
                    }));
                }

                mapa.Add(asientos);
            }
        }

        void AlCambiarElMapa(object? remitente, System.Collections.Specialized.NotifyCollectionChangedEventArgs cambio) => Dibujar();
        _modelo.FilasParaCambio.CollectionChanged += AlCambiarElMapa;
        mapa.Unloaded += (_, _) => _modelo.FilasParaCambio.CollectionChanged -= AlCambiarElMapa;
        Dibujar();

        var cargando = new ActivityIndicator { HeightRequest = 24, WidthRequest = 24, HorizontalOptions = LayoutOptions.Center }
            .Unir(ActivityIndicator.IsRunningProperty, nameof(_modelo.CargandoCambioDeAsiento))
            .VisibleSi(nameof(_modelo.CargandoCambioDeAsiento));
        return Formulario(
            nameof(_modelo.ErrorDelCambioDeAsiento),
            Boton("Cambiar asiento", "IconoCheck", principal: true, ConfirmarAsientoAsync),
            PiezasDeConsulta.Campo("Unidad", new ListaMovil { Titulo = "Unidad", Campo = "Texto", ItemsSource = _modelo.UnidadesParaCambio }
                .Unir(ListaMovil.SelectedItemProperty, nameof(_modelo.UnidadParaCambio))),
            cargando,
            carroceria,
            Nota("Blanco: libre · gris: ocupado · borde azul: el actual · azul: el elegido."),
            PiezasDeConsulta.DosColumnas(
                Texto(string.Empty, "TextoSuave", 13).Unir(Label.TextProperty, nameof(_modelo.TextoAsientoActual)),
                Texto(string.Empty, tamano: 13, negrita: true).Unir(Label.TextProperty, nameof(_modelo.TextoAsientoNuevo))));
    }

    private static Border CrearAsiento(CeldaDeAsiento celda, Action alTocar)
    {
        // Los colores del vehículo son los mismos en los dos temas, como en el registro.
        var (fondo, borde, color) =
            celda.EstaSeleccionado ? ("#2563EB", "#2563EB", "#FFFFFF")
            : celda.EsElActual ? ("#EFF6FF", "#2563EB", "#1D4ED8")
            : celda.EsConductor ? ("#D1D5DB", "#9AA0A8", "#4B5563")
            : celda.EstaOcupado ? ("#EEF0F3", "#D1D5DB", "#6B7280")
            : ("#FFFFFF", "#1F2329", "#16181D");
        var asiento = new Border
        {
            WidthRequest = 56,
            HeightRequest = 56,
            BackgroundColor = Color.FromArgb(fondo),
            Stroke = Color.FromArgb(borde),
            StrokeThickness = 1.5,
            StrokeShape = new RoundRectangle { CornerRadius = 8 },
            Opacity = celda.EsPasillo ? 0 : 1,
            Content = new Label
            {
                Text = celda.EsConductor ? "Cond." : celda.Texto,
                FontFamily = "InterSemiBold",
                FontSize = celda.EsConductor ? 11 : 15,
                TextColor = Color.FromArgb(color),
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center
            }
        };
        var estado = celda.EsElActual ? ", el actual" : celda.EstaOcupado ? ", ocupado" : string.Empty;
        SemanticProperties.SetDescription(asiento, celda.Descripcion + estado);
        if (celda.EsAsiento)
        {
            AlTocar(asiento, alTocar);
        }

        return asiento;
    }

    private async Task ConfirmarAsientoAsync()
    {
        if (_modelo.TextosDeConfirmacionDelAsiento() is not { } textos)
        {
            _modelo.ErrorDelCambioDeAsiento = "Elija un asiento libre.";
            return;
        }

        if (await Dialogo.ConfirmarAccionAsync(textos.Titulo, textos.Mensaje, "Sí, cambiar", "No, volver", "IconoCambiar"))
        {
            await _modelo.ConfirmarCambioDeAsientoAsync();
        }
    }

    private static VerticalStackLayout Formulario(string rutaDelError, View boton, params View[] campos)
    {
        var columna = new VerticalStackLayout { Spacing = 12 };
        foreach (var campo in campos)
        {
            columna.Add(campo);
        }

        var error = new Label { Style = HojaInferior.Estilo("TextoDeError") }.Unir(Label.TextProperty, rutaDelError);
        error.SetBinding(IsVisibleProperty, rutaDelError, converter: new Escritorio.UIHelpers.Converters.TextoNoVacioABoolConverter());
        columna.Add(error);
        columna.Add(boton);
        return columna;
    }

    private static Entry Monto(string ruta) =>
        new Entry { Placeholder = "S/ 0.00", Keyboard = Keyboard.Numeric }.Unir(Entry.TextProperty, ruta);

    private static VerticalStackLayout CampoConEtiquetaUnida(string rutaDeLaEtiqueta, View control)
    {
        var campo = PiezasDeConsulta.Campo(string.Empty, control);
        ((Label)campo[0]).SetBinding(Label.TextProperty, rutaDeLaEtiqueta);
        return campo;
    }
}