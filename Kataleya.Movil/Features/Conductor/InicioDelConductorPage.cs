using Kataleya.Cliente;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;
using Kataleya.Escritorio.Components.Common;
using Kataleya.Escritorio.Features.Comun;
using Kataleya.Movil.Components;
using static Kataleya.Movil.Components.PiezasMovil;

namespace Kataleya.Movil.Features.Conductor;

/// <summary>IU-P18 (Imágenes 42 y 43): una tarjeta por cada cosa que el conductor necesita en ese momento.</summary>
public sealed class InicioDelConductorPage : PaginaDeModuloMovil<InicioDelConductorViewModel>
{
    private static readonly TimeSpan CadaCuanto = TimeSpan.FromSeconds(30);

    private readonly VerticalStackLayout _tarjetas = new() { Spacing = 16 };
    private IDispatcherTimer? _reloj;

    public InicioDelConductorPage(InicioDelConductorViewModel modelo)
        : base(modelo, "Inicio", "inicio-conductor", conVolver: false)
    {
        Cuerpo.Add(_tarjetas);
        modelo.AlCambiarLaCola += (_, _) => Dispatcher.Dispatch(Dibujar);
        Dibujar();
    }

    protected override async Task RecargarAsync()
    {
        Modelo.MensajeDeExito = string.Empty;
        await base.RecargarAsync();
        Dibujar();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        // La cola, la asignación y la autorización las cambia la agencia: se vuelven a leer solas.
        _reloj ??= CrearReloj();
        _reloj.Start();
    }

    protected override void OnDisappearing()
    {
        _reloj?.Stop();
        base.OnDisappearing();
    }

    private IDispatcherTimer CrearReloj()
    {
        var reloj = Dispatcher.CreateTimer();
        reloj.Interval = CadaCuanto;
        reloj.Tick += async (_, _) => await RecargarAsync();
        return reloj;
    }

    private void Dibujar()
    {
        _tarjetas.Clear();
        foreach (var vista in Vistas())
        {
            _tarjetas.Add(vista);
        }

        List<View> acciones = [];
        if (Modelo.PuedeRegistrarAveria)
        {
            acciones.Add(Boton("Registrar avería", "IconoAlertaTriangulo", false, ConDibujo(Modelo.RegistrarAveriaAsync)));
        }

        if (Modelo.PuedeMarcarTurno)
        {
            acciones.Add(Boton("Marcar turno", "IconoCamara", true, ConDibujo(Modelo.MarcarTurnoAsync)));
        }
        else if (Modelo.PuedeMarcarSalida)
        {
            acciones.Add(Boton("Marcar salida", "IconoCamara", true, ConDibujo(Modelo.MarcarSalidaAsync)));
        }
        else if (Modelo.PuedeMarcarLlegada)
        {
            acciones.Add(Boton("Marcar llegada", "IconoCamara", true, ConDibujo(Modelo.MarcarLlegadaAsync)));
        }

        PonerAcciones([.. acciones]);
    }

    private Func<Task> ConDibujo(Func<Task> accion) => async () =>
    {
        await accion();
        Dibujar();
    };

    private IEnumerable<View> Vistas()
    {
        if (SinSenal() is { } aviso)
        {
            yield return aviso;
        }

        var momento = Modelo.Momento;
        if (momento is MomentoDelConductor.SinTurno or MomentoDelConductor.EnCola)
        {
            yield return Saludo();
        }

        if (Modelo.Datos is { } datos)
        {
            foreach (var tarjeta in momento switch
                     {
                         MomentoDelConductor.SinTurno => SinTurno(datos),
                         MomentoDelConductor.EnCola => EnCola(datos),
                         _ => ConSalida(datos, momento)
                     })
            {
                yield return tarjeta;
            }
        }

        if (Modelo.SinSenal)
        {
            yield return Nota(Modelo.TextoDeLectura);
        }
    }

    private Aviso? SinSenal()
    {
        var guardado = Modelo.PorEnviar(TipoDeReporte.Llegada) ?? Modelo.PorEnviar(TipoDeReporte.Salida) ?? Modelo.PorEnviar(TipoDeReporte.Turno);
        if (guardado is null)
        {
            return Modelo.SinSenal ? new Aviso { Tono = Tono.Ambar, Texto = "Sin señal. Lo que marque se guarda y se envía al volver." } : null;
        }

        var que = guardado.Tipo switch
        {
            TipoDeReporte.Turno => "Su turno se guardó",
            TipoDeReporte.Salida => "Su salida se guardó",
            _ => "Su llegada se guardó"
        };
        return new Aviso
        {
            Tono = Tono.Ambar,
            Texto = $"Sin señal. {que} a las {Formato.Hora(guardado.FechaHoraMarcada)} y se enviará al volver la señal, con esa hora."
        };
    }

    private VerticalStackLayout Saludo()
    {
        var ahora = HoraDeLima.Ahora;
        var saludo = ahora.Hour < 12 ? "Buenos días" : ahora.Hour < 19 ? "Buenas tardes" : "Buenas noches";
        return new VerticalStackLayout
        {
            Spacing = 4,
            Children =
            {
                Texto($"{saludo}, {Modelo.Usuario}", tamano: 20, negrita: true),
                ConIcono("IconoCalendario", Nota($"{Formato.DiaDeLaSemana(ahora)}, {Formato.FechaLarga(ahora)} · Sede {Modelo.Sede}"))
            }
        };
    }

    private IEnumerable<View> SinTurno(DatosDelInicioDelConductor datos)
    {
        if (Modelo.PorEnviar(TipoDeReporte.Turno) is { } guardado)
        {
            yield return Tarjeta(
                Cabecera("Su turno de hoy", new Insignia { Texto = "Por enviar", Tono = Tono.Ambar }),
                Texto($"{Modelo.Sede} · marcado a las {Formato.Hora(guardado.FechaHoraMarcada)}, con foto y ubicación."),
                Nota("Su lugar en la cola se ve al enviarse."));
        }
        else
        {
            var limite = datos.Detalle is { } d ? $" Hora límite: {d.HoraLimite:H\\:mm}; después, entra al final de la cola." : string.Empty;
            yield return Tarjeta(
                Cabecera("Su turno de hoy"),
                Texto($"Todavía no marcó su turno en {Modelo.Sede}.{limite}"),
                Nota("Tome una foto al llegar a la agencia; se guarda su ubicación de ese momento."));
        }

        if (datos.Detalle is { } detalle)
        {
            yield return TarjetaDelVehiculo(detalle);
        }
    }

    private static Border TarjetaDelVehiculo(DetalleDelInicioDelConductor detalle)
    {
        var fila = new Grid { ColumnDefinitions = { new(36), new(GridLength.Star) }, ColumnSpacing = 12, Margin = new Thickness(0, 4, 0, 0) };
        fila.Add(BarraSuperiorMovil.Icono("IconoAuto", "TextoSuave", 20), 0);
        fila.Add(new VerticalStackLayout
        {
            Children =
            {
                Texto(detalle.Vehiculo ?? "Sin vehículo registrado", negrita: true),
                Nota($"Licencia vence el {Formato.Dia(detalle.LicenciaVencimiento)}")
            }
        }, 1);
        return Tarjeta(Cabecera("Su vehículo"), fila);
    }

    private IEnumerable<View> EnCola(DatosDelInicioDelConductor datos)
    {
        var tarjeta = Tarjeta(
            Cabecera(
                "Su lugar en la cola",
                datos.FueraDeHora
                    ? new Insignia { Texto = "Fuera de hora", Tono = Tono.Ambar }
                    : new Insignia { Texto = "En la cola", Tono = Tono.Azul }),
            Texto(datos.LugarEnCola is { } lugar ? $"{lugar}.º" : "—", tamano: 36, negrita: true),
            Texto($"Cola de {Modelo.Sede} · marcó su turno a las {Formato.Hora(datos.Turno?.FechaHoraLlegada)}", "TextoSuave", 13));
        if (Modelo.HayFotoDelTurno)
        {
            ((VerticalStackLayout)tarjeta.Content!).Add(Enlace("Ver la foto del turno", "IconoCamara", Modelo.VerFotoDelTurnoAsync));
        }

        yield return tarjeta;

        if (datos.FechaHoraEstimadaDeSalida is not { } estimada)
        {
            yield return Tarjeta(
                Cabecera("Su próxima salida estimada"),
                Nota("Todavía no hay una unidad abierta para su lugar en la cola."));
            yield break;
        }

        var ruta = Formato.Ruta(string.Equals(Modelo.Sede, "Ica", StringComparison.OrdinalIgnoreCase) ? Sentido.IcaHuancayo : Sentido.HuancayoIca);
        var fila = new Grid { ColumnDefinitions = { new(56), new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 8 };
        fila.Add(Texto(Formato.Hora(estimada), negrita: true), 0);
        fila.Add(Texto(datos.Detalle?.NumeroEstimado is { } numero ? $"Unidad {numero} · {ruta}" : ruta, negrita: true), 1);
        fila.Add(new Insignia { Texto = "Por confirmar", Tono = Tono.Neutro }, 2);
        yield return Tarjeta(
            Cabecera("Su próxima salida estimada"),
            fila,
            Nota("Sale según su lugar en la cola y las unidades abiertas del día. La confirma el Administrador."));
    }

    private IEnumerable<View> ConSalida(DatosDelInicioDelConductor datos, MomentoDelConductor momento)
    {
        if (datos.Salida is not { } salida)
        {
            yield break;
        }

        yield return TarjetaDeLaSalida(datos, salida, momento);

        if (Modelo.ConAveria)
        {
            yield return new Aviso { Tono = Tono.Rojo, Texto = "Avería registrada. La agencia le indicará qué pasa con los pasajeros." };
        }

        if (momento == MomentoDelConductor.Llego)
        {
            if (datos.Liquidacion is { } liquidacion)
            {
                yield return TarjetaDeLiquidacion(liquidacion);
            }
            else
            {
                yield return Tarjeta(Cabecera("Su liquidación"), Nota("La agencia todavía no registró su liquidación."));
            }

            yield break;
        }

        var enViaje = momento == MomentoDelConductor.DeViaje;
        var pasajeros = salida.Pasajeros.Where(p => !enViaje || p.PendienteDePago).ToList();
        if (pasajeros.Count > 0)
        {
            var tarjeta = Tarjeta(Cabecera($"{(enViaje ? "Falta pagar" : "Sus pasajeros")} ({pasajeros.Count})"));
            var columna = (VerticalStackLayout)tarjeta.Content!;
            foreach (var (pasajero, i) in pasajeros.Select((p, i) => (p, i)))
            {
                if (i > 0)
                {
                    columna.Add(Linea());
                }

                columna.Add(FilaDelPasajero(pasajero, enViaje));
            }

            if (enViaje)
            {
                columna.Add(Nota("El cobro lo registra la agencia."));
            }

            yield return tarjeta;
        }

        yield return Nota(enViaje
            ? "Los reportes durante el viaje siguen por el grupo de WhatsApp de la empresa."
            : salida.Estado == EstadoUnidadDeSalida.Autorizada
                ? "Tome la foto al salir de la agencia. Sin señal, se guarda y se envía después."
                : "Podrá marcar su salida cuando la agencia la autorice.");
    }

    private Border TarjetaDeLaSalida(DatosDelInicioDelConductor datos, SalidaDelConductor salida, MomentoDelConductor momento)
    {
        var porEnviar = Modelo.PorEnviar(TipoDeReporte.Llegada) ?? Modelo.PorEnviar(TipoDeReporte.Salida);
        var insignia = porEnviar is not null
            ? new Insignia { Texto = "Por enviar", Tono = Tono.Ambar }
            : momento switch
            {
                MomentoDelConductor.Llego => new Insignia { Texto = "Llegó", Tono = Tono.Verde },
                MomentoDelConductor.DeViaje => new Insignia { Texto = "En viaje", Tono = Tono.Azul },
                _ when salida.Estado == EstadoUnidadDeSalida.Autorizada => new Insignia { Texto = "Autorizada", Tono = Tono.Verde },
                _ => new Insignia { Texto = "Por autorizar", Tono = Tono.Neutro }
            };
        var tarjeta = Tarjeta(
            Cabecera($"{Formato.Hora(salida.FechaHoraSalida)} · Unidad {salida.Numero}", insignia, 18),
            Texto($"{Formato.Ruta(salida.Sentido)} · {datos.Detalle?.VehiculoDeLaSalida ?? salida.VehiculoPlaca ?? "sin vehículo"}", "TextoSuave", 13));
        var columna = (VerticalStackLayout)tarjeta.Content!;
        var salio = salida.FechaHoraSalidaReal ?? Modelo.PorEnviar(TipoDeReporte.Salida)?.FechaHoraMarcada;
        var llego = salida.FechaHoraLlegada ?? Modelo.PorEnviar(TipoDeReporte.Llegada)?.FechaHoraMarcada;
        if (momento == MomentoDelConductor.Llego && llego is not null)
        {
            columna.Add(ConIcono("IconoBandera", Texto($"Llegó a {salida.Destino} a las {Formato.Hora(llego)}", tamano: 12)));
            columna.Add(ConIcono("IconoCheckCirculo", Texto(porEnviar is null ? "Foto de llegada enviada" : "Foto de llegada guardada", tamano: 12)));
        }
        else if (momento == MomentoDelConductor.DeViaje && salio is not null)
        {
            columna.Add(ConIcono("IconoRuta", Texto(
                $"Salió a las {Formato.Hora(salio)} con {Formato.Pasajeros(datos.Detalle?.PasajerosAlSalir ?? salida.Pasajeros.Count)}", tamano: 12)));
        }
        else if (datos.Detalle?.FechaHoraAutorizacion is { } autorizada)
        {
            columna.Add(ConIcono("IconoCheckCirculo", Texto($"Autorizada a las {Formato.Hora(autorizada)} por la agencia", tamano: 12)));
        }

        return tarjeta;
    }

    private static Grid FilaDelPasajero(PasajeroDelConductor pasajero, bool enViaje)
    {
        var asiento = pasajero.NumeroAsiento is { } numero ? $" · Asiento N.º {numero}" : string.Empty;
        var fila = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 8, Padding = new Thickness(0, 6) };
        fila.Add(new VerticalStackLayout
        {
            Children =
            {
                Texto(pasajero.Nombre + asiento, tamano: 13, negrita: true),
                Nota(enViaje ? $"Baja en {pasajero.Destino}" : $"Recojo: {pasajero.LugarDeRecojo ?? "agencia"} · baja en {pasajero.Destino}")
            }
        }, 0);
        View derecha = pasajero.PendienteDePago
            ? Texto($"Saldo {Formato.Soles(pasajero.Saldo)}", "AdvertenciaTexto", 13, negrita: true)
            : new Insignia { Texto = "Pagado", Tono = Tono.Verde };
        derecha.VerticalOptions = LayoutOptions.Center;
        fila.Add(derecha, 1);
        return fila;
    }

    private static Border TarjetaDeLiquidacion(LiquidacionDelConductor l)
    {
        var debe = l.Diferencia < 0;
        var medios = string.Join(" y ", new[] { ("efectivo", l.EntregadoEfectivo), ("Yape", l.EntregadoYape), ("Plin", l.EntregadoPlin) }
            .Where(medio => medio.Item2 > 0)
            .Select(medio => medio.Item1));
        return Tarjeta(
            Cabecera("Su liquidación"),
            Renglon("Cobrado por la agencia", Texto(Formato.Soles(l.TotalCobrado))),
            Renglon($"Comisión ({l.CantidadPasajeros} × {Formato.Soles(l.ComisionPorPasajero)})", Texto($"− {Formato.Soles(l.Comision)}", "PeligroTexto")),
            Linea(),
            Renglon(debe ? "Debe a la agencia" : "Recibió", Texto(Formato.Soles(Math.Abs(l.Diferencia)), debe ? "PeligroTexto" : "Exito", 22, negrita: true)),
            Nota($"{(medios.Length > 0 ? $"En {medios} · l" : "L")}iquidado a las {Formato.Hora(l.FechaHora)}. La liquidación no cambia."));
    }
}