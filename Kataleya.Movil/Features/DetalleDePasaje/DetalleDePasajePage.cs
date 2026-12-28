using Kataleya.Escritorio.Components.Common;
using Kataleya.Escritorio.Features.Comun;
using Kataleya.Escritorio.Features.DetalleDePasaje;
using Kataleya.Movil.Components;
using static Kataleya.Movil.Components.PiezasMovil;

namespace Kataleya.Movil.Features.DetalleDePasaje;

/// <summary>
/// IU-P05 en el celular: quién viaja, el viaje, los pagos y las acciones en una lista. Cobrar,
/// modificar y cambiar el asiento se abren en una hoja; «Cobrar saldo» queda fijo abajo.
/// </summary>
public sealed partial class DetalleDePasajePage : PaginaDeTarjetas
{
    private readonly DetalleDePasajeViewModel _modelo;
    private readonly VerticalStackLayout _contenido = new() { Spacing = 16 };
    private readonly ActivityIndicator _cargando = new() { HeightRequest = 24, WidthRequest = 24, HorizontalOptions = LayoutOptions.Center };
    private bool _pintarPendiente;
    private Action? _cerrarHoja;

    public DetalleDePasajePage(DetalleDePasajeViewModel modelo)
        : base("Detalle del pasaje", "pasajes", conVolver: true)
    {
        EsPrincipal = false;
        _modelo = modelo;
        BindingContext = modelo;
        PiezasDeConsulta.PonerAvisos(Cuerpo, modelo);
        Cuerpo.Add(_cargando);
        Cuerpo.Add(_contenido);
        modelo.Pagos.CollectionChanged += (_, _) => PedirPintar();
        modelo.Integrantes.CollectionChanged += (_, _) => PedirPintar();
        modelo.PropertyChanged += (_, cambio) => AlCambiar(cambio.PropertyName);
    }

    public void Preparar(long idPasaje, long? grupoId) => _modelo.Preparar(idPasaje, grupoId);

    protected override Task RecargarAsync() => _modelo.CargarCommand.ExecuteAsync(null);

    private void AlCambiar(string? propiedad)
    {
        switch (propiedad)
        {
            case nameof(_modelo.Pasaje) or nameof(_modelo.Grupo) or nameof(_modelo.EstaCargando) or nameof(_modelo.IntegranteElegido):
                PedirPintar();
                break;
            case nameof(_modelo.MensajeDeExito) or nameof(_modelo.MensajeDeError):
                _ = (Cuerpo.Parent as ScrollView)?.ScrollToAsync(0, 0, true);
                break;
            case nameof(_modelo.MostrarCobro):
                AbrirOCerrar(_modelo.MostrarCobro, "Cobrar saldo", _modelo.MensajeDeCobro, CrearCobro, () => _modelo.MostrarCobro = false);
                break;
            case nameof(_modelo.MostrarModificacion):
                AbrirOCerrar(
                    _modelo.MostrarModificacion,
                    "Modificar pasaje",
                    "Corrija los datos o cambie la fecha, el horario y el asiento.",
                    CrearModificacion,
                    () => _modelo.MostrarModificacion = false);
                break;
            case nameof(_modelo.MostrarCambioDeAsiento):
                AbrirOCerrar(_modelo.MostrarCambioDeAsiento, "Cambiar asiento", _modelo.SubtituloDelCambioDeAsiento, CrearCambioDeAsiento, _modelo.CerrarCambioDeAsiento);
                break;
        }
    }

    // El modelo dice cuándo se ve el formulario; cerrar la hoja (la «X», el fondo o «atrás») se lo avisa.
    private async void AbrirOCerrar(bool abrir, string titulo, string ayuda, Func<View> crear, Action alCerrar)
    {
        if (!abrir)
        {
            _cerrarHoja?.Invoke();
            return;
        }

        await HojaInferior.AbrirAsync(this, titulo, ayuda, cerrar =>
        {
            _cerrarHoja = cerrar;
            var cuerpo = crear();
            cuerpo.BindingContext = _modelo;
            return cuerpo;
        });
        _cerrarHoja = null;
        alCerrar();
    }

    private void PedirPintar()
    {
        if (_pintarPendiente)
        {
            return;
        }

        _pintarPendiente = true;
        Dispatcher.Dispatch(() =>
        {
            _pintarPendiente = false;
            Pintar();
        });
    }

    private void Pintar()
    {
        _cargando.IsRunning = _cargando.IsVisible = _modelo.EstaCargando && _modelo.Pasaje is null;
        Barra.Titulo = _modelo.Titulo;
        _contenido.Clear();
        if (_modelo.Pasaje is not { } pasaje)
        {
            PonerAcciones();
            return;
        }

        var cabecera = Cabecera(_modelo.NombrePasajero, PiezasDeConsulta.Estado(_modelo.EstadoClave, _modelo.EstadoTexto), 18);
        cabecera.Margin = new Thickness(0);
        var identidad = _modelo.TelefonoTexto.StartsWith("Sin", StringComparison.Ordinal)
            ? _modelo.DocumentoTexto
            : $"{_modelo.DocumentoTexto} · {_modelo.TelefonoTexto}";
        _contenido.Add(_modelo.EsGrupo
            ? Tarjeta(cabecera, Texto($"Responsable · {identidad}", "TextoSuave"))
            : Tarjeta(cabecera, Texto(identidad, "TextoSuave"), Nota($"Pasaje {_modelo.CodigoDelPasaje}")));

        _contenido.Add(CrearViaje(pasaje));
        if (_modelo.EsGrupo)
        {
            _contenido.Add(CrearIntegrantes());
            _contenido.Add(CrearPagoDelGrupo());
            _contenido.Add(new Aviso { Tono = Tono.Azul, Texto = _modelo.NotaDelBoletoDelGrupo });
        }
        else
        {
            _contenido.Add(CrearPagos());
            if (_modelo.PuedeAnular)
            {
                _contenido.Add(new Aviso { Tono = Tono.Azul, Texto = _modelo.AvisoDeTiempo });
            }
        }

        if (CrearAcciones() is { } acciones)
        {
            _contenido.Add(acciones);
        }

        PonerBotonesFijos();
    }

    private Border CrearViaje(Kataleya.Contratos.DatosDePasaje pasaje)
    {
        var salida = pasaje.FechaHoraSalida.ToString("dd/MM/yyyy · HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        var tarjeta = Tarjeta(
            Cabecera("Viaje"),
            PiezasDeConsulta.DosColumnas(Dato("Salida", salida), Dato("Ruta", $"{pasaje.Origen} → {pasaje.Destino}")));
        var datos = (VerticalStackLayout)tarjeta.Content!;
        datos.Spacing = 10;
        if (_modelo.EsGrupo)
        {
            datos.Add(PiezasDeConsulta.DosColumnas(Dato("Lugar de recojo", _modelo.LugarDeRecojoTexto), Dato("Unidades del grupo", _modelo.UnidadYAsientoTexto)));
            datos.Add(PiezasDeConsulta.DosColumnas(Dato("N.º de boleto", _modelo.BoletoTexto), Dato("Emisor", _modelo.Emisor)));
        }
        else
        {
            datos.Add(PiezasDeConsulta.DosColumnas(Dato("Asiento", _modelo.UnidadYAsientoTexto), Dato("Emisor", _modelo.Emisor)));
            datos.Add(Dato("N.º de boleto", _modelo.BoletoTexto));
        }

        return tarjeta;
    }

    private static VerticalStackLayout Dato(string nombre, string valor, string color = "Texto") => new()
    {
        Spacing = 2,
        Children = { Nota(nombre), Texto(valor, color, negrita: true) }
    };

    private Border CrearPagos()
    {
        var tarjeta = Tarjeta(Cabecera("Pagos"));
        var columna = (VerticalStackLayout)tarjeta.Content!;
        foreach (var pago in _modelo.Pagos)
        {
            var esDeCelular = pago.MedioTexto is "Yape" or "Plin";
            var fila = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 12, Padding = new Thickness(0, 6) };
            fila.Add(PiezasDeConsulta.Circulo(esDeCelular ? "IconoCelular" : "IconoDinero"), 0);
            fila.Add(new VerticalStackLayout { Children = { Texto($"{pago.TipoTexto} · {pago.MedioTexto}", negrita: true), Nota($"{pago.FechaTexto} · {pago.Cobrador}") } }, 1);
            var monto = Texto(pago.MontoTexto, negrita: true);
            monto.VerticalOptions = LayoutOptions.Center;
            fila.Add(monto, 2);
            columna.Add(fila);
        }

        if (_modelo.Pagos.Count == 0)
        {
            columna.Add(Nota("Todavía no se registraron pagos."));
        }

        columna.Add(Linea());
        columna.Add(CrearTotales("Precio"));
        if (_modelo.PrecioCambiado)
        {
            columna.Add(Texto(_modelo.TextoPrecioCambiado, "AdvertenciaTexto", 12, negrita: true));
        }

        return tarjeta;
    }

    private Border CrearPagoDelGrupo()
    {
        var tarjeta = Tarjeta(Cabecera("Pago"), CrearTotales("Precio acordado"));
        if (_modelo.DetalleDelPagoTexto.Length > 0)
        {
            ((VerticalStackLayout)tarjeta.Content!).Add(Nota(_modelo.DetalleDelPagoTexto));
        }

        return tarjeta;
    }

    private Grid CrearTotales(string precio)
    {
        var fila = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star), new(GridLength.Star) }, ColumnSpacing = 8 };
        fila.Add(Dato(precio, _modelo.ImporteTexto), 0);
        fila.Add(Dato("Pagado", _modelo.PagadoTexto), 1);
        fila.Add(Dato("Saldo", _modelo.SaldoTexto, _modelo.SaldoCero ? "Exito" : "AdvertenciaTexto"), 2);
        return fila;
    }

    private Border CrearIntegrantes()
    {
        var tarjeta = Tarjeta(Cabecera(_modelo.TituloDeIntegrantes));
        var columna = (VerticalStackLayout)tarjeta.Content!;
        foreach (var integrante in _modelo.Integrantes)
        {
            var numero = PiezasDeConsulta.Circulo("IconoPersona", 28);
            var cifra = Texto(integrante.Numero.ToString(System.Globalization.CultureInfo.InvariantCulture), "TextoSuave", 13, negrita: true);
            cifra.HorizontalOptions = cifra.VerticalOptions = LayoutOptions.Center;
            numero.Content = cifra;
            numero.VerticalOptions = LayoutOptions.Center;
            var fila = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 12, Padding = new Thickness(0, 6) };
            fila.Add(numero, 0);
            fila.Add(new VerticalStackLayout { Children = { Texto(integrante.Nombre, negrita: true), Nota(integrante.Documento) } }, 1);
            if (!integrante.PuedeMarcarse)
            {
                fila.Add(new Insignia { Texto = integrante.EstadoAparte, Tono = Tono.Rojo }, 2);
            }
            else if (integrante.EstaElegido)
            {
                fila.Add(new Insignia { Texto = "Elegido", Tono = Tono.Ambar }, 2);
            }
            else if (integrante.EsResponsable)
            {
                fila.Add(new Insignia { Texto = "Responsable", Tono = Tono.Azul }, 2);
            }

            fila.BackgroundColor = Colors.Transparent;
            AlTocar(fila, () => _modelo.ElegirIntegrante(integrante));

            columna.Add(fila);
            columna.Add(Linea());
        }

        var marcar = Boton("Marcar «No se presentó»", "IconoPersonaX", principal: false, MarcarNoSePresentoAsync);
        marcar.IsEnabled = _modelo.PuedeMarcarNoSePresento;
        marcar.Opacity = marcar.IsEnabled ? 1 : 0.5;
        columna.Add(marcar);
        columna.Add(Nota("Después de la hora de salida, toque al integrante que faltó. El precio acordado no cambia."));
        return tarjeta;
    }

    private Border? CrearAcciones()
    {
        var acciones = new List<View>();
        void Agregar(string texto, string icono, Func<Task> accion, bool sePuede = true, string? nota = null, bool esPeligro = false) =>
            acciones.Add(CrearAccion(texto, icono, accion, sePuede, nota, esPeligro));

        if (_modelo.EsGrupo)
        {
            // RF-31: el Administrador modifica el grupo con los pasos de su registro; un grupo no se anula, se cancela.
            if (_modelo.PuedeModificarGrupo)
            {
                Agregar("Modificar", "IconoEditar", _modelo.AbrirModificacionDelGrupoAsync);
            }

            if (_modelo.PuedeImprimirDelGrupo)
            {
                Agregar("Imprimir con los integrantes", "IconoUsuarios", () => ImprimirAsync(conIntegrantes: true));
            }
        }
        else
        {
            if (_modelo.PuedeModificar)
            {
                Agregar("Modificar", "IconoEditar", () =>
                {
                    _modelo.AbrirModificacion();
                    return Task.CompletedTask;
                });
                Agregar("Cambiar asiento", "IconoCambiar", _modelo.AbrirCambioDeAsientoAsync);
            }

            if (_modelo.PuedeReimprimir)
            {
                Agregar("Reimprimir boleto", "IconoImpresora", () => ImprimirAsync());
            }
        }

        Agregar("Copiar datos para otro pasajero", "IconoCopiar", CopiarDatosAsync);
        if (_modelo.PuedeCancelarGrupo)
        {
            Agregar("Cancelar grupo", "IconoProhibido", CancelarGrupoAsync, esPeligro: true);
        }

        if (!_modelo.EsGrupo && _modelo.PuedeAnular)
        {
            Agregar(
                "Marcar «No se presentó»",
                "IconoPersonaX",
                MarcarNoSePresentoAsync,
                _modelo.PuedeMarcarNoSePresento,
                "Se habilita después de la hora de salida, sin devolución.");
            Agregar("Anular", "IconoProhibido", AnularAsync, esPeligro: true);
        }

        var tarjeta = Tarjeta();
        var columna = (VerticalStackLayout)tarjeta.Content!;
        columna.Spacing = 0;
        foreach (var accion in acciones)
        {
            if (columna.Count > 0)
            {
                var linea = Linea();
                linea.Margin = new Thickness(0);
                columna.Add(linea);
            }

            columna.Add(accion);
        }

        return acciones.Count == 0 ? null : tarjeta;
    }

    private static Grid CrearAccion(string texto, string icono, Func<Task> accion, bool sePuede, string? nota, bool esPeligro)
    {
        var color = esPeligro ? "PeligroTexto" : "Texto";
        var textos = new VerticalStackLayout { VerticalOptions = LayoutOptions.Center, Children = { Texto(texto, color) } };
        if (!sePuede && nota is not null)
        {
            textos.Add(Nota(nota));
        }

        var fila = new Grid
        {
            MinimumHeightRequest = 44,
            Padding = new Thickness(0, 6),
            ColumnDefinitions = { new(20), new(GridLength.Star), new(GridLength.Auto) },
            ColumnSpacing = 12,
            BackgroundColor = Colors.Transparent,
            Opacity = sePuede ? 1 : 0.55
        };
        fila.Add(BarraSuperiorMovil.Icono(icono, color, 20), 0);
        fila.Add(textos, 1);
        SemanticProperties.SetDescription(fila, texto);
        if (!sePuede)
        {
            return fila;
        }

        var flecha = BarraSuperiorMovil.Icono("IconoChevron", "TextoSuave", 13);
        flecha.Rotation = -90;
        fila.Add(flecha, 2);
        var ocupado = false;
        AlTocar(fila, async () =>
        {
            if (ocupado)
            {
                return;
            }

            ocupado = true;
            try
            {
                await accion();
            }
            finally
            {
                ocupado = false;
            }
        });
        return fila;
    }

    private void PonerBotonesFijos()
    {
        var botones = new List<View>();
        if (_modelo.PuedeCobrar)
        {
            botones.Add(Boton("Cobrar saldo", "IconoDinero", principal: true, _modelo.AlternarCobroCommand));
        }
        else if (!_modelo.EsGrupo && _modelo.PuedeImprimir)
        {
            botones.Add(Boton("Imprimir boleto", "IconoImpresora", principal: true, () => ImprimirAsync()));
        }
        else if (_modelo.PuedeImprimirDelGrupo)
        {
            botones.Add(Boton(_modelo.TextoBotonDelGrupo, "IconoImpresora", principal: true, () => ImprimirAsync()));
        }

        PonerAcciones([.. botones]);
    }

    private async Task CopiarDatosAsync()
    {
        try
        {
            await Clipboard.Default.SetTextAsync($"{_modelo.NombrePasajero}\t{_modelo.Pasaje?.NumeroDocumento}");
            _modelo.MensajeDeExito = "Datos del pasajero copiados.";
        }
        catch (Exception)
        {
            _modelo.MensajeDeError = "No se pudieron copiar los datos del pasajero.";
        }
    }

    // IU-P05 anular: confirmación con el motivo obligatorio en el mismo diálogo.
    private async Task AnularAsync()
    {
        var aviso = _modelo.FaltanMenosDeTresHoras
            ? "Faltan menos de 3 horas: el adelanto queda retenido. Puede devolverlo solo como excepción, con su motivo."
            : null;
        var devolver = false;
        var motivo = await Dialogo.ConfirmarConMotivoAsync(
            $"¿Anular el pasaje {_modelo.CodigoDelPasaje}?",
            "No se puede deshacer.",
            "Motivo de la anulación",
            "Sí, anular",
            "Escriba el motivo de la anulación.",
            aviso,
            casilla: _modelo.CasillaDeExcepcion,
            alMarcar: marcada => devolver = marcada);
        if (motivo is not null)
        {
            await _modelo.AnularAsync(motivo, devolver);
        }
    }

    private async Task CancelarGrupoAsync()
    {
        var monto = _modelo.CrearMontoADevolver();
        var motivo = await Dialogo.ConfirmarConMotivoYMontoAsync(
            $"¿Cancelar el grupo {_modelo.Grupo?.Codigo}?",
            _modelo.MensajeDeCancelacion,
            "Motivo de la cancelación",
            "Sí, cancelar grupo",
            "Escriba el motivo de la cancelación.",
            monto is null ? null : "Faltan menos de 3 horas para la salida: indique cuánto se devuelve.",
            monto);
        if (motivo is not null)
        {
            await _modelo.CancelarGrupoAsync(motivo, monto?.Valor);
        }
    }

    private async Task MarcarNoSePresentoAsync()
    {
        if (await Dialogo.ConfirmarAsync(
                "¿Marcar «No se presentó»?",
                _modelo.MensajeDeNoSePresento,
                "Sí, marcar"))
        {
            await _modelo.MarcarNoSePresentoAsync();
        }
    }

    // Como en la laptop: los errores con código («[IMP-01] …») llevan el código en el título.
    private async Task ImprimirAsync(bool conIntegrantes = false)
    {
        var mensaje = await _modelo.ImprimirAsync(conIntegrantes);
        if (string.IsNullOrWhiteSpace(mensaje))
        {
            return;
        }

        var titulo = "No se pudo imprimir el boleto";
        var fin = mensaje.StartsWith('[') ? mensaje.IndexOf(']') : -1;
        if (fin is > 0 and < 12)
        {
            var codigo = mensaje[..(fin + 1)];
            mensaje = mensaje[(fin + 1)..].TrimStart();
            titulo = $"{codigo} {(codigo == "[IMP-02]" ? "No se imprimió el boleto" : titulo)}";
        }

        await Dialogo.MostrarErrorAsync(titulo, mensaje);
    }
}