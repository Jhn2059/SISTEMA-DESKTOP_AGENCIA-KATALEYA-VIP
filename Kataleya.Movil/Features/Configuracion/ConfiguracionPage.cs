using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Input;
using Kataleya.Escritorio.Components.Common;
using Kataleya.Escritorio.Features.Comun;
using Kataleya.Escritorio.Features.Configuracion;
using Kataleya.Escritorio.UIHelpers.Converters;
using Kataleya.Movil.Components;
using Microsoft.Maui.Controls.Shapes;

namespace Kataleya.Movil.Features.Configuracion;

/// <summary>
/// IU-P10 en el celular: tarifas y parámetros, cuentas de usuario y la impresora Bluetooth, con el
/// mismo modelo de vista que la laptop. La tercera pestaña no está en el diseño (D-8).
/// </summary>
public sealed partial class ConfiguracionPage : PaginaDeTarjetas
{
    private readonly ConfiguracionViewModel _modelo;
    private readonly VerticalStackLayout _tarifas = new() { Spacing = 16 };
    private readonly VerticalStackLayout _cuentas = new() { Spacing = 16 };
    private readonly VerticalStackLayout _equipo = new() { Spacing = 16 };
    private readonly VerticalStackLayout _programadas = new();
    private readonly FlexLayout _horarios = new() { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
    private readonly FlexLayout _destinos = new() { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
    private readonly VerticalStackLayout _listaDeCuentas = new();
    private readonly HashSet<object> _pintando = [];

    public ConfiguracionPage(ConfiguracionViewModel modelo)
        : base("Configuración", "mas", conVolver: true)
    {
        _modelo = modelo;
        BindingContext = modelo;
        Cuerpo.Add(new PestanasMovil { Opciones = "Tarifas|Cuentas|Impresora" }
            .Unir(PestanasMovil.IndiceProperty, nameof(modelo.PestanaSeleccionada)));

        PiezasDeConsulta.PonerAvisos(_tarifas, modelo);
        _tarifas.Add(CrearTarifaRegular());
        _tarifas.Add(CrearTarifasProgramadas());
        _tarifas.Add(CrearHorarios());
        _tarifas.Add(CrearParametros());
        _tarifas.Add(CrearDestinos());
        PiezasDeConsulta.PonerAvisos(_cuentas, modelo.Cuentas);
        _cuentas.Add(PiezasMovil.Tarjeta(_listaDeCuentas));
        _cuentas.Add(PiezasMovil.Nota("Toque una cuenta para editarla, desbloquearla, restablecer su contraseña o desactivarla."));
        _equipo.Add(CrearImpresora());
        Cuerpo.Add(_tarifas);
        Cuerpo.Add(_cuentas);
        Cuerpo.Add(_equipo);

        PintarCon(modelo.TarifasProgramadas, _programadas, CrearFilaDeTarifa, conLinea: true);
        PintarCon(modelo.Horarios, _horarios, horario =>
            CrearFicha(horario.Texto, modelo.Horarios.Count > 1 ? () => QuitarHorarioAsync(horario) : null));
        PintarCon(modelo.Destinos, _destinos, destino =>
            CrearFicha(destino.Nombre, destino.SePuedeQuitar ? () => QuitarDestinoAsync(destino) : null));
        PintarCon(modelo.Cuentas.Cuentas, _listaDeCuentas, CrearFilaDeCuenta, conLinea: true);

        modelo.PropertyChanged += (_, cambio) =>
        {
            if (cambio.PropertyName == nameof(modelo.PestanaSeleccionada))
            {
                MostrarPestana();
            }
            else if (cambio.PropertyName is nameof(modelo.MensajeDeError) or nameof(modelo.MensajeDeExito) &&
                (modelo.HayMensajeDeError || modelo.HayMensajeDeExito))
            {
                SubirAlAviso();
            }
        };
        MostrarElPrimerError(modelo, (ScrollView)Cuerpo.Parent);
        modelo.Cuentas.PropertyChanged += (_, cambio) =>
        {
            if (cambio.PropertyName is nameof(modelo.Cuentas.MensajeDeError) or nameof(modelo.Cuentas.MensajeDeExito))
            {
                SubirAlAviso();
            }
        };
        MostrarPestana();
    }

    protected override async Task RecargarAsync()
    {
        await _modelo.CargarCommand.ExecuteAsync(null);
        if (_modelo.EsPestanaEquipo)
        {
            await ActualizarImpresorasAsync();
        }
    }

    private void MostrarPestana()
    {
        _tarifas.IsVisible = _modelo.EsPestanaTarifas;
        _cuentas.IsVisible = _modelo.EsPestanaCuentas;
        _equipo.IsVisible = _modelo.EsPestanaEquipo;
        if (_modelo.EsPestanaCuentas)
        {
            PonerAcciones(PiezasMovil.Boton("Crear cuenta", "IconoPersonaMas", true, _modelo.Cuentas.CrearCuentaCommand));
        }
        else
        {
            PonerAcciones();
        }

        SubirAlAviso();
        if (_modelo.EsPestanaEquipo)
        {
            _ = ActualizarImpresorasAsync();
        }
    }

    // Los avisos están arriba y el botón pulsado puede estar muy abajo.
    private void SubirAlAviso() => _ = (Cuerpo.Parent as ScrollView)?.ScrollToAsync(0, 0, false);

    /// <summary>Vuelve a dibujar la lista una sola vez por cada tanda de cambios.</summary>
    private void PintarCon<T>(IEnumerable<T> filas, Microsoft.Maui.Controls.Layout destino, Func<T, View> crear, bool conLinea = false)
    {
        ((INotifyCollectionChanged)filas).CollectionChanged += (_, _) =>
        {
            if (!_pintando.Add(destino))
            {
                return;
            }

            Dispatcher.Dispatch(() =>
            {
                _pintando.Remove(destino);
                destino.Clear();
                foreach (var fila in filas)
                {
                    if (conLinea && destino.Count > 0)
                    {
                        var linea = PiezasMovil.Linea();
                        linea.Margin = new Thickness(0);
                        destino.Add(linea);
                    }

                    destino.Add(crear(fila));
                }
            });
        };
    }

    private static Border Tarjeta(string titulo, string? nota, params View[] hijos)
    {
        var tarjeta = PiezasMovil.Tarjeta(PiezasMovil.Texto(titulo, tamano: 16, negrita: true));
        var columna = (VerticalStackLayout)tarjeta.Content!;
        if (nota is not null)
        {
            var texto = PiezasMovil.Nota(nota);
            texto.Margin = new Thickness(0, 0, 0, 8);
            columna.Add(texto);
        }

        foreach (var hijo in hijos)
        {
            columna.Add(hijo);
        }

        return tarjeta;
    }

    private static void Enlazar(BindableObject vista, BindableProperty propiedad, string ruta, object? origen, IValueConverter? conversor = null)
    {
        var enlace = new Binding(ruta) { Converter = conversor };
        if (origen is not null)
        {
            enlace.Source = origen;
        }

        vista.SetBinding(propiedad, enlace);
    }

    /// <summary>Entrada con «S/» delante o «días» detrás.</summary>
    private static Grid Entrada(string ruta, string? antes = null, string? despues = null, object? origen = null)
    {
        var entrada = new Entry { FontSize = 14, Keyboard = Keyboard.Numeric };
        Enlazar(entrada, Entry.TextProperty, ruta, origen);
        var fila = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 6 };
        foreach (var (texto, columna) in new[] { (antes, 0), (despues, 2) })
        {
            if (texto is not null)
            {
                var etiqueta = PiezasMovil.Texto(texto, "TextoSuave");
                etiqueta.VerticalOptions = LayoutOptions.Center;
                fila.Add(etiqueta, columna);
            }
        }

        fila.Add(entrada, 1);
        return fila;
    }

    private static Label Error(string ruta, object? origen = null)
    {
        var error = new Label { Style = HojaInferior.Estilo("TextoDeError") };
        Enlazar(error, Label.TextProperty, ruta, origen);
        Enlazar(error, IsVisibleProperty, ruta, origen, new TextoNoVacioABoolConverter());
        return error;
    }

    private static VerticalStackLayout CampoConError(string etiqueta, View control, string rutaDelError, object? origen = null)
    {
        var campo = PiezasDeConsulta.Campo(etiqueta, control);
        campo.Spacing = 2;
        campo.Add(Error(rutaDelError, origen));
        return campo;
    }

    private Border CrearTarifaRegular()
    {
        View Fila(string sentido, string ruta, ICommand guardar)
        {
            var fila = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 8, Margin = new Thickness(0, 4, 0, 0) };
            var boton = PiezasMovil.Boton("Guardar", null, false, guardar);
            boton.Padding = new Thickness(16, 0);
            boton.VerticalOptions = LayoutOptions.End;
            SemanticProperties.SetDescription(boton, $"Guardar {sentido}");
            fila.Add(PiezasDeConsulta.Campo(sentido, Entrada(ruta, "S/")), 0);
            fila.Add(boton, 1);
            return fila;
        }

        var nota = PiezasMovil.Nota("El precio de un grupo no sale de estas tarifas: se acuerda en el momento, según el destino.");
        nota.Margin = new Thickness(0, 8, 0, 0);
        return Tarjeta(
            "Tarifa regular",
            "Si no hay una programada para la fecha del viaje.",
            Fila("Huancayo → Ica", nameof(_modelo.TarifaRegularIda), _modelo.GuardarTarifaRegularIdaCommand),
            Fila("Ica → Huancayo", nameof(_modelo.TarifaRegularVuelta), _modelo.GuardarTarifaRegularVueltaCommand),
            nota);
    }

    private Border CrearTarifasProgramadas()
    {
        var agregar = PiezasMovil.Boton("Agregar tarifa", "IconoMas", false, async () =>
        {
            _modelo.AbrirFormularioDeTarifaCommand.Execute(null);
            await AbrirFormularioDeTarifaAsync();
        });
        agregar.Margin = new Thickness(0, 8, 0, 0);
        return Tarjeta("Tarifas programadas", "Se aplican según la fecha del viaje.", _programadas, agregar);
    }

    private Grid CrearFilaDeTarifa(FilaDeTarifa tarifa)
    {
        var textos = new VerticalStackLayout
        {
            BackgroundColor = Colors.Transparent,
            VerticalOptions = LayoutOptions.Center,
            Spacing = 1,
            Children =
            {
                PiezasMovil.Texto(tarifa.Nombre, negrita: true),
                PiezasMovil.Nota($"{Formato.Dia(tarifa.Desde)} – {Formato.Dia(tarifa.Hasta)} · {tarifa.TextoSentido}"),
                PiezasMovil.Nota($"Fijada por {tarifa.FijadaPor}")
            }
        };
        SemanticProperties.SetDescription(textos, $"Editar {tarifa.Nombre}");
        PiezasMovil.AlTocar(textos, async () =>
        {
            _modelo.SeleccionarTarifa(tarifa);
            _modelo.EditarTarifaCommand.Execute(null);
            await AbrirFormularioDeTarifaAsync();
        });
        var importe = PiezasMovil.Texto(tarifa.TextoImporte, negrita: true);
        importe.VerticalOptions = LayoutOptions.Center;
        var quitar = BotonDeIcono("IconoBasura", $"Quitar {tarifa.Nombre}", 18, async () =>
        {
            if (await Dialogo.ConfirmarAsync(
                $"¿Quitar la tarifa programada «{tarifa.Nombre}»?",
                "En esas fechas se aplicará la tarifa regular.",
                "Sí, quitar"))
            {
                await _modelo.QuitarTarifaAsync(tarifa);
            }
        });
        var fila = new Grid
        {
            Padding = new Thickness(0, 10),
            ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto), new(36) },
            ColumnSpacing = 6
        };
        fila.Add(textos, 0);
        fila.Add(importe, 1);
        fila.Add(quitar, 2);
        return fila;
    }

    private static Grid BotonDeIcono(string icono, string nombre, double tamano, Func<Task> alTocar)
    {
        var boton = new Grid
        {
            WidthRequest = 36,
            HeightRequest = 36,
            BackgroundColor = Colors.Transparent,
            Children = { BarraSuperiorMovil.Icono(icono, "TextoSuave", tamano) }
        };
        SemanticProperties.SetDescription(boton, nombre);
        PiezasMovil.AlTocar(boton, async () => await alTocar());
        return boton;
    }

    /// <summary>Agregar o editar la tarifa en una hoja; se cierra sola cuando se guarda.</summary>
    private async Task AbrirFormularioDeTarifaAsync()
    {
        PropertyChangedEventHandler? alCambiar = null;
        await HojaInferior.AbrirAsync(this, _modelo.TituloDelFormularioDeTarifa, null, cerrar =>
        {
            alCambiar = (_, cambio) =>
            {
                if (cambio.PropertyName == nameof(_modelo.FormularioDeTarifaVisible) && !_modelo.FormularioDeTarifaVisible)
                {
                    cerrar();
                }
            };
            _modelo.PropertyChanged += alCambiar;
            var nombre = new Entry { Placeholder = "Fiestas Patrias", FontSize = 14 }.Unir(Entry.TextProperty, nameof(_modelo.NombreDeTarifa));
            return new VerticalStackLayout
            {
                Spacing = 10,
                Children =
                {
                    new Aviso { Tono = Tono.Rojo }.Unir(Aviso.TextoProperty, nameof(_modelo.MensajeDeError)),
                    CampoConError("Nombre *", nombre, nameof(_modelo.ErrorDeNombreDeTarifa)),
                    PiezasDeConsulta.DosColumnas(
                        CampoConError("Importe *", Entrada(nameof(_modelo.ImporteDeTarifa), "S/"), nameof(_modelo.ErrorDeImporteDeTarifa)),
                        PiezasDeConsulta.Campo("Sentido *", new ListaMovil { Titulo = "Sentido", Campo = "Nombre", ItemsSource = _modelo.Sentidos }
                            .Unir(ListaMovil.SelectedItemProperty, nameof(_modelo.SentidoDeTarifa)))),
                    PiezasDeConsulta.DosColumnas(
                        PiezasDeConsulta.Campo("Desde *", new FechaMovil { Titulo = "Desde" }.Unir(FechaMovil.DateProperty, nameof(_modelo.DesdeDeTarifa))),
                        PiezasDeConsulta.Campo("Hasta *", new FechaMovil { Titulo = "Hasta" }.Unir(FechaMovil.DateProperty, nameof(_modelo.HastaDeTarifa)))),
                    Error(nameof(_modelo.ErrorDeFechasDeTarifa)),
                    PiezasMovil.Boton("Guardar tarifa", "IconoCheck", true, _modelo.GuardarFormularioDeTarifaCommand)
                }
            };
        });
        _modelo.PropertyChanged -= alCambiar;
        _modelo.CancelarFormularioDeTarifaCommand.Execute(null);
    }

    private Border CrearHorarios()
    {
        var hora = new HoraMovil { Titulo = "Hora de salida", Time = new TimeSpan(7, 30, 0) };
        var agregar = PiezasMovil.Boton("Agregar", "IconoMas", false, async () =>
        {
            _modelo.NuevoHorario = hora.Time.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
            await _modelo.AgregarHorarioCommand.ExecuteAsync(null);
        });
        agregar.Padding = new Thickness(16, 0);
        agregar.VerticalOptions = LayoutOptions.End;
        SemanticProperties.SetDescription(agregar, "Agregar horario");
        var fila = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 8 };
        fila.Add(PiezasDeConsulta.Campo("Hora de salida (24 h)", hora), 0);
        fila.Add(agregar, 1);
        return Tarjeta("Horarios de salida", "Los mismos en ambos sentidos.", _horarios, fila);
    }

    private async Task QuitarHorarioAsync(HorarioEnLista horario)
    {
        if (await Dialogo.ConfirmarAsync(
            $"¿Quitar el horario de las {horario.Texto}?",
            await _modelo.AvisoDeQuitarHorarioAsync(horario),
            "Sí, quitar"))
        {
            await _modelo.QuitarHorarioAsync(horario);
        }
    }

    /// <summary>Ficha gris con «×» si se puede quitar.</summary>
    private static Grid CrearFicha(string texto, Func<Task>? quitar)
    {
        var etiqueta = PiezasMovil.Texto(texto, tamano: 13, negrita: true);
        etiqueta.VerticalOptions = LayoutOptions.Center;
        var fila = new HorizontalStackLayout { Children = { etiqueta } };
        if (quitar is not null)
        {
            fila.Add(BotonDeIcono("IconoCerrar", $"Quitar {texto}", 10, quitar));
        }

        var ficha = new Border
        {
            HeightRequest = 36,
            Padding = new Thickness(12, 0, quitar is null ? 12 : 0, 0),
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 18 },
            Content = fila
        };
        ficha.SetDynamicResource(BackgroundColorProperty, "SuperficieActiva");
        // Con su propio espacio alrededor: FlexLayout recorta los márgenes.
        return new Grid { Padding = new Thickness(0, 0, 8, 8), Children = { ficha } };
    }

    private Border CrearParametros()
    {
        ParametroEditable Monto(string nombre) => _modelo.MontosDeSalidas.First(monto => monto.Nombre == nombre);
        View Numero(string etiqueta, string nombre, string? antes = null) =>
            CampoConError(etiqueta, Entrada(nameof(ParametroEditable.Valor), antes, null, Monto(nombre)), nameof(ParametroEditable.Error), Monto(nombre));
        View Hora(string etiqueta, string nombre) =>
            CampoConError(etiqueta, CampoDeHora(Monto(nombre), etiqueta), nameof(ParametroEditable.Error), Monto(nombre));

        var guardar = PiezasMovil.Boton("Guardar cambios", "IconoCheck", true, GuardarParametrosAsync);
        guardar.Margin = new Thickness(0, 6, 0, 0);
        var tarjeta = Tarjeta(
            "Parámetros del negocio",
            null,
            PiezasDeConsulta.DosColumnas(
                CampoConError("Plazo de reserva *", Entrada(nameof(_modelo.PlazoMaximoDeReserva), null, "días"), nameof(_modelo.ErrorDePlazo)),
                CampoConError("Anular o cambiar *", Entrada(nameof(_modelo.AvisoPrevioParaAnular), null, "horas"), nameof(_modelo.ErrorDeAviso))),
            PiezasDeConsulta.DosColumnas(
                Numero("Comisión/pasajero *", "comision_por_pasajero", "S/"),
                Numero("Cochera mensual *", "mensualidad_cochera", "S/")),
            PiezasDeConsulta.DosColumnas(Numero("Reingreso *", "reingreso", "S/"), Numero("Multa *", "multa", "S/")),
            PiezasMovil.Texto("Hora límite del turno", tamano: 13, negrita: true),
            PiezasDeConsulta.DosColumnas(Hora("Huancayo *", "hora_limite_huancayo"), Hora("Ica *", "hora_limite_ica")),
            PiezasMovil.Texto("Mínimo de pasajeros para salir", tamano: 13, negrita: true),
            PiezasDeConsulta.DosColumnas(Numero("Camioneta *", "minimo_camioneta"), Numero("Auto *", "minimo_auto")),
            guardar);
        ((VerticalStackLayout)tarjeta.Content!).Spacing = 10;
        return tarjeta;
    }

    private static HoraMovil CampoDeHora(ParametroEditable monto, string titulo)
    {
        var campo = new HoraMovil { Titulo = $"Hora límite, {titulo.Replace(" *", string.Empty)}" };
        void Leer()
        {
            if (TimeOnly.TryParseExact(monto.Valor, ["HH:mm", "H:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var hora))
            {
                campo.Time = hora.ToTimeSpan();
            }
        }

        Leer();
        monto.PropertyChanged += (_, cambio) =>
        {
            if (cambio.PropertyName == nameof(monto.Valor))
            {
                Leer();
            }
        };
        campo.PropertyChanged += (_, cambio) =>
        {
            if (cambio.PropertyName == nameof(HoraMovil.Time))
            {
                monto.Valor = campo.Time.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
            }
        };
        return campo;
    }

    // Un solo botón para los plazos y los montos, que se guardan por separado.
    private async Task GuardarParametrosAsync()
    {
        await _modelo.GuardarParametrosCommand.ExecuteAsync(null);
        if (_modelo.ErrorDePlazo.Length == 0 && _modelo.ErrorDeAviso.Length == 0 && !_modelo.HayMensajeDeError &&
            _modelo.MontosDeSalidas.Any(monto => monto.Cambio))
        {
            await _modelo.GuardarMontosCommand.ExecuteAsync(null);
        }
    }

    private Border CrearDestinos() => Tarjeta(
        "Destinos y paradas",
        "Huancayo e Ica son los extremos; las demás, paradas.",
        _destinos,
        PiezasMovil.Boton("Agregar destino", "IconoMas", false, AgregarDestinoAsync));

    private async Task AgregarDestinoAsync()
    {
        _modelo.NuevoDestino = string.Empty;
        _modelo.ErrorDeDestino = string.Empty;
        await HojaInferior.AbrirAsync(this, "Agregar destino", null, cerrar =>
        {
            var nombre = new Entry { Placeholder = "Ayacucho", MaxLength = 50, FontSize = 14 }.Unir(Entry.TextProperty, nameof(_modelo.NuevoDestino));
            return new VerticalStackLayout
            {
                Spacing = 10,
                Children =
                {
                    CampoConError("Nombre del destino *", nombre, nameof(_modelo.ErrorDeDestino)),
                    PiezasDeConsulta.Campo("Va después de *", new ListaMovil { Titulo = "Va después de", Campo = "Nombre", ItemsSource = _modelo.Destinos }
                        .Unir(ListaMovil.SelectedItemProperty, nameof(_modelo.DestinoAnterior))),
                    PiezasMovil.Boton("Agregar", "IconoMas", true, async () =>
                    {
                        await _modelo.AgregarDestinoCommand.ExecuteAsync(null);
                        if (_modelo.ErrorDeDestino.Length == 0)
                        {
                            cerrar();
                        }
                    })
                }
            };
        });
    }

    private async Task QuitarDestinoAsync(DestinoEnLista destino)
    {
        if (await Dialogo.ConfirmarAsync(
            $"¿Quitar {destino.Nombre} de la ruta?",
            "Ya no podrá elegirse en los pasajes nuevos. Los pasajes ya registrados conservan su destino.",
            "Sí, quitar"))
        {
            await _modelo.QuitarDestinoAsync(destino);
        }
    }
}
