using Kataleya.Escritorio.Components.Common;
using Kataleya.Escritorio.Features.CocheraYSanciones;
using Kataleya.Escritorio.Features.Comun;
using Kataleya.Escritorio.Features.IngresosYEgresos;
using Kataleya.Escritorio.Features.Liquidacion;
using Kataleya.Movil.Components;
using static Kataleya.Movil.Components.PiezasMovil;

namespace Kataleya.Movil.Features.Salidas;

/// <summary>IU-P15 en el celular: la lista por liquidar y, al tocar una unidad, su cálculo y la entrega.</summary>
public sealed class LiquidacionPage : PaginaDeModuloMovil<LiquidacionViewModel>
{
    private readonly View _lista;
    private readonly View _liquidadas;
    private readonly VerticalStackLayout _detalle = new() { Spacing = 16, IsVisible = false };
    private readonly Label _titulo = Texto(string.Empty, tamano: 16, negrita: true);

    public LiquidacionPage(LiquidacionViewModel modelo)
        : base(modelo, "Liquidación", "mas", conVolver: true)
    {
        var filas = new ListaDeFilas
        {
            Titulo = "[0]",
            Detalles = "[1]|[2] pasajeros",
            Insignia = 3,
            TextoVacio = "No hay unidades por liquidar.",
            Filas = modelo.Filas
        };
        filas.FilaElegida += async (_, fila) =>
        {
            await modelo.ElegirAsync(fila);
            VerDetalle(modelo.HayDatos);
        };
        modelo.Filas.CollectionChanged += (_, _) => _titulo.Text = $"Por liquidar ({modelo.Filas.Count})";
        _lista = Tarjeta(_titulo, Nota("Aparece aquí cada unidad al salir; la comisión ya se descontó."), new BoxView { HeightRequest = 8, Color = Colors.Transparent }, filas);
        modelo.ConLiquidadas = true;
        var titulo = Texto("Liquidadas hoy (0)", tamano: 16, negrita: true);
        modelo.Liquidadas.CollectionChanged += (_, _) => titulo.Text = $"Liquidadas hoy ({modelo.Liquidadas.Count})";
        _liquidadas = new VerticalStackLayout
        {
            Spacing = 16,
            Children =
            {
                Tarjeta(titulo, new BoxView { HeightRequest = 8, Color = Colors.Transparent }, new ListaDeFilas
                {
                    Titulo = "[0]", Detalles = "[4]|[1]|[2]", Insignia = 3,
                    TextoVacio = "Todavía no se liquidó ninguna unidad hoy.", Filas = modelo.Liquidadas
                }),
                Enlace("Total del mes por vehículo", "IconoDinero", VerTotalDelMesAsync)
            }
        };
        Cuerpo.Add(Hoy(Sede));
        Cuerpo.Add(_lista);
        Cuerpo.Add(_liquidadas);
        Cuerpo.Add(_detalle);
        Barra.Volver += async (_, _) =>
        {
            if (_detalle.IsVisible)
            {
                VerDetalle(false);
            }
            else
            {
                await Servicios.ServiciosMovil.Obtener<Escritorio.Servicios.INavegacion>().VolverAsync();
            }
        };
    }

    protected override void AlCambiar(string? propiedad)
    {
        if (propiedad == nameof(LiquidacionViewModel.MensajeDeExito) && Modelo.MensajeDeExito.Length > 0)
        {
            VerDetalle(false);
        }
        else if (propiedad == nameof(LiquidacionViewModel.Medio) && _detalle.IsVisible)
        {
            DibujarDetalle();
        }
    }

    // Las comisiones por vehículo están en «Dinero del mes» de Ingresos y egresos.
    private static async Task VerTotalDelMesAsync()
    {
        IngresosYEgresosPage.AbrirEnDineroDelMes = true;
        await Servicios.ServiciosMovil.Obtener<Escritorio.Servicios.INavegacion>().IrAOpcionAsync("ingresos-egresos");
    }

    private void VerDetalle(bool ver)
    {
        _lista.IsVisible = _liquidadas.IsVisible = !ver;
        _detalle.IsVisible = ver;
        if (ver)
        {
            DibujarDetalle();
            PonerAcciones(Boton("Guardar liquidación", "IconoCheck", true, Modelo.GuardarLiquidacionCommand));
        }
        else
        {
            PonerAcciones();
        }
    }

    private void DibujarDetalle()
    {
        var m = Modelo;
        _detalle.Clear();
        _detalle.Add(Tarjeta(
            Cabecera(m.Titulo),
            Texto(m.Subtitulo, "TextoSuave", 13),
            Renglon("Efectivo", Texto(m.Efectivo)),
            Renglon("Yape", Texto(m.Yape)),
            Renglon("Plin", Texto(m.Plin)),
            Renglon("Cobrado por la agencia", Texto(m.TotalCobrado, negrita: true)),
            Renglon(m.EtiquetaDeComision, Texto(m.Comision, "PeligroTexto")),
            Linea(),
            Renglon(m.EtiquetaDeDiferencia, Texto(m.Diferencia, m.ElConductorDebe ? "PeligroTexto" : "Exito", 22, negrita: true))));
        if (m.HayEntrega)
        {
            var medio = new PestanasMovil { EnFichas = true, Opciones = "Efectivo|Yape|Plin|Dos medios", Indice = m.Medio };
            medio.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(PestanasMovil.Indice))
                {
                    m.Medio = medio.Indice;
                }
            };
            var tarjeta = Tarjeta(Cabecera("Cómo se entrega"), medio);
            if (m.ConDosMedios)
            {
                var columna = (VerticalStackLayout)tarjeta.Content!;
                var par = new PestanasMovil
                {
                    EnFichas = true,
                    Opciones = "Efectivo y Yape|Efectivo y Plin|Yape y Plin"
                };
                par.SetBinding(PestanasMovil.IndiceProperty, static (LiquidacionViewModel x) => x.Combinacion, mode: BindingMode.TwoWay);
                var etiqueta = Texto(string.Empty, "TextoSuave", 13);
                etiqueta.SetBinding(Label.TextProperty, static (LiquidacionViewModel x) => x.EtiquetaDelPrimero);
                var monto = new Entry { Placeholder = "0.00", Keyboard = Keyboard.Numeric };
                monto.SetBinding(Entry.TextProperty, static (LiquidacionViewModel x) => x.MontoDelPrimero, mode: BindingMode.TwoWay);
                var resto = Nota(string.Empty);
                resto.SetBinding(Label.TextProperty, static (LiquidacionViewModel x) => x.TextoDelSegundo);
                columna.Add(par);
                columna.Add(etiqueta);
                columna.Add(new Border { Style = HojaInferior.Estilo("CampoMovil"), Content = monto });
                columna.Add(resto);
            }

            _detalle.Add(tarjeta);
        }

        _detalle.Add(new Aviso { Tono = Tono.Ambar, Texto = "Una vez guardada, la liquidación no cambia. Si el conductor recibe por Yape o Plin, envíe el monto antes de guardar." });
    }
}

/// <summary>IU-P16 en el celular: los movimientos por ámbito y el dinero del mes.</summary>
public sealed class IngresosYEgresosPage : PaginaDeModuloMovil<IngresosYEgresosViewModel>
{
    private readonly View _movimientos;

    /// <summary>Lo pide «Total del mes por vehículo» de Liquidación, una sola vez.</summary>
    internal static bool AbrirEnDineroDelMes { get; set; }

    private readonly View _dinero;

    public IngresosYEgresosPage(IngresosYEgresosViewModel modelo)
        : base(modelo, "Ingresos y egresos", "mas", conVolver: true)
    {
        modelo.Acumula = true;
        var pestanas = new PestanasMovil { Opciones = "Movimientos|Dinero del mes" };
        pestanas.SetBinding(PestanasMovil.IndiceProperty, static (IngresosYEgresosViewModel m) => m.Pestana, mode: BindingMode.TwoWay);
        var mes = new MesMovil();
        mes.SetBinding(MesMovil.MesProperty, static (IngresosYEgresosViewModel m) => m.Mes, mode: BindingMode.TwoWay);
        Cuerpo.Add(pestanas);
        Cuerpo.Add(new VerticalStackLayout { Spacing = 6, Children = { Texto("Mes", tamano: 13, negrita: true), mes } });

        var ambito = new PestanasMovil { EnFichas = true, Opciones = "Oficina|Conductores|Vehículos de la empresa" };
        ambito.SetBinding(PestanasMovil.IndiceProperty, static (IngresosYEgresosViewModel m) => m.Ambito, mode: BindingMode.TwoWay);
        var ingresos = Texto(string.Empty, "Exito", negrita: true);
        ingresos.SetBinding(Label.TextProperty, static (IngresosYEgresosViewModel m) => m.Ingresos);
        var egresos = Texto(string.Empty, "PeligroTexto", negrita: true);
        egresos.SetBinding(Label.TextProperty, static (IngresosYEgresosViewModel m) => m.Egresos);
        var etiqueta = Texto(string.Empty, "TextoSuave", 13);
        etiqueta.SetBinding(Label.TextProperty, static (IngresosYEgresosViewModel m) => m.EtiquetaDelSaldo);
        var saldo = Texto(string.Empty, tamano: 22, negrita: true);
        saldo.SetBinding(Label.TextProperty, static (IngresosYEgresosViewModel m) => m.Saldo);
        var pagina = Nota(string.Empty);
        pagina.SetBinding(Label.TextProperty, static (IngresosYEgresosViewModel m) => m.TextoDePagina);
        pagina.HorizontalTextAlignment = TextAlignment.Center;
        var verMas = Boton("Ver más", null, false, modelo.SiguienteCommand);
        verMas.SetBinding(IsVisibleProperty, static (IngresosYEgresosViewModel m) => m.HaySiguiente);
        _movimientos = new VerticalStackLayout
        {
            Spacing = 16,
            Children =
            {
                ambito,
                Tarjeta(Renglon("Ingresos", ingresos), Renglon("Egresos", egresos), Linea(), etiqueta, saldo),
                Tarjeta(Cabecera("Movimientos"), new ListaDeFilas
                {
                    Izquierda = "[0]", LargoDeLaIzquierda = 5, AnchoDeLaIzquierda = 46,
                    Titulo = "[1]", Detalles = "[4] · [5]", Ingreso = 2, Egreso = 3,
                    TextoVacio = "No hay movimientos en este mes.", Filas = modelo.Movimientos
                }),
                pagina,
                verMas
            }
        };

        var ambitos = new ListaDeFilas { Titulo = "[0]", Detalles = "Ingresos [1]|Egresos [2]", Derecha = "[3]", TextoVacio = "Sin datos.", Filas = modelo.Ambitos };
        ambitos.FilaElegida += (_, fila) => modelo.VerMovimientosDe(fila);
        _dinero = new VerticalStackLayout
        {
            Spacing = 16,
            Children =
            {
                Tarjeta(Cabecera("Por ámbito"), ambitos),
                Tarjeta(Cabecera("Por concepto"), new ListaDeFilas { Titulo = "[0]", Derecha = "[1]", TextoVacio = "Sin datos.", Filas = modelo.Conceptos }),
                Tarjeta(Cabecera("Por medio de pago"), new ListaDeFilas { Titulo = "[0]", Detalles = "Ingresos [1]|Egresos [2]", TextoVacio = "Sin datos.", Filas = modelo.PorMedio }),
                Tarjeta(Cabecera("Comisiones por vehículo"), new ListaDeFilas { Titulo = "[0]", Derecha = "[1]", TextoVacio = "Sin comisiones en este mes.", Filas = modelo.Comisiones })
            }
        };
        Cuerpo.Add(_movimientos);
        Cuerpo.Add(_dinero);
        // Al final: cambiar de pestaña ya usa las dos vistas.
        if (AbrirEnDineroDelMes)
        {
            AbrirEnDineroDelMes = false;
            modelo.Pestana = 1;
        }

        Mostrar();
    }

    protected override void AlCambiar(string? propiedad)
    {
        if (propiedad == nameof(IngresosYEgresosViewModel.Pestana))
        {
            Mostrar();
        }
    }

    private void Mostrar()
    {
        _movimientos.IsVisible = Modelo.EnMovimientos;
        _dinero.IsVisible = Modelo.EnDineroDelMes;
        if (Modelo.EnMovimientos)
        {
            PonerAcciones(Boton("Registrar movimiento", "IconoMas", true, Modelo.RegistrarMovimientoCommand));
        }
        else
        {
            PonerAcciones();
        }
    }
}

/// <summary>IU-P17 en el celular: la cochera del mes y las sanciones de cada conductor.</summary>
public sealed class CocheraYSancionesPage : PaginaDeModuloMovil<CocheraYSancionesViewModel>
{
    private readonly View _cochera;
    private readonly View _sanciones;

    public CocheraYSancionesPage(CocheraYSancionesViewModel modelo)
        : base(modelo, "Cochera y sanciones", "mas", conVolver: true)
    {
        var pestanas = new PestanasMovil { Opciones = "Cochera|Sanciones" };
        pestanas.SetBinding(PestanasMovil.IndiceProperty, static (CocheraYSancionesViewModel m) => m.Pestana, mode: BindingMode.TwoWay);
        Cuerpo.Add(pestanas);

        var mes = new MesMovil();
        mes.SetBinding(MesMovil.MesProperty, static (CocheraYSancionesViewModel m) => m.Mes, mode: BindingMode.TwoWay);
        var mensualidad = Nota(string.Empty);
        mensualidad.SetBinding(Label.TextProperty, static (CocheraYSancionesViewModel m) => m.TextoDeMensualidad);
        var vehiculos = new ListaDeFilas
        {
            Icono = "IconoCochera",
            Titulo = "[0]",
            Detalles = "[6]|[7]",
            Insignia = 4,
            TextoVacio = "No hay vehículos.",
            Filas = modelo.Vehiculos
        };
        vehiculos.FilaElegida += async (_, fila) =>
        {
            modelo.ElegirVehiculo(fila);
            if (modelo.PuedeRegistrarPago)
            {
                await modelo.RegistrarPagoCommand.ExecuteAsync(null);
            }
        };
        _cochera = new VerticalStackLayout
        {
            Spacing = 16,
            Children =
            {
                new VerticalStackLayout { Spacing = 6, Children = { Texto("Mes", tamano: 13, negrita: true), mes, mensualidad } },
                Tarjeta(vehiculos),
                new Aviso { Tono = Tono.Ambar, Texto = "Quien tiene la cochera vencida no puede marcar su turno hasta pagarla. El conductor retirado no paga mientras está fuera." }
            }
        };

        modelo.ConTodasLasSanciones = true;
        var sanciones = new ListaDeFilas
        {
            Titulo = "[0]", Detalles = "[1]|[2]|[3]", Insignia = 4,
            TextoVacio = "Ningún conductor tiene sanciones.", Filas = modelo.TodasLasSanciones
        };
        _sanciones = new VerticalStackLayout
        {
            Spacing = 16,
            Children =
            {
                Nota("El sistema propone el nivel según las faltas anteriores: amonestación, multa y suspensión."),
                Buscador("Buscar por nombre o placa", texto => sanciones.Filtro = texto),
                Tarjeta(sanciones)
            }
        };
        Cuerpo.Add(_cochera);
        Cuerpo.Add(_sanciones);
        Mostrar();
    }

    protected override void AlCambiar(string? propiedad)
    {
        if (propiedad == nameof(CocheraYSancionesViewModel.Pestana))
        {
            Mostrar();
        }
    }

    private void Mostrar()
    {
        _cochera.IsVisible = Modelo.EnCochera;
        _sanciones.IsVisible = Modelo.EnSanciones;
        if (Modelo.EnCochera)
        {
            PonerAcciones(Boton("Registrar pago", "IconoDinero", true, ElegirVehiculoYPagarAsync));
        }
        else
        {
            PonerAcciones(Boton("Registrar sanción", "IconoMas", true, ElegirConductorYSancionarAsync));
        }
    }

    private async Task ElegirVehiculoYPagarAsync()
    {
        var pendientes = Modelo.Vehiculos
            .Where(fila => fila.Celdas[4].Texto is "Pendiente" or "Vencido")
            .ToList();
        var clave = await HojaInferior.MostrarAsync(
            this,
            "Registrar pago de cochera",
            pendientes.Select((fila, i) => new OpcionDeHoja(i.ToString(), $"{fila.Celdas[0].Texto} · {fila.Celdas[2].Texto}", "IconoAuto")).ToList(),
            ayuda: pendientes.Count == 0 ? "Ningún vehículo debe la cochera de este mes." : "Elija el vehículo que paga.");
        if (clave is not null)
        {
            Modelo.ElegirVehiculo(pendientes[int.Parse(clave)]);
            await Modelo.RegistrarPagoCommand.ExecuteAsync(null);
        }
    }

    private async Task ElegirConductorYSancionarAsync()
    {
        var conductores = Modelo.Conductores.ToList();
        var clave = await HojaInferior.MostrarAsync(
            this,
            "Registrar sanción",
            conductores.Select((fila, i) => new OpcionDeHoja(i.ToString(), fila.Celdas[1].Texto == "—" ? fila.Celdas[0].Texto : $"{fila.Celdas[0].Texto} — {fila.Celdas[1].Texto}", "IconoPersona")).ToList(),
            ayuda: conductores.Count == 0 ? "No hay conductores." : "Elija al conductor.");
        if (clave is not null)
        {
            await Modelo.ElegirConductorAsync(conductores[int.Parse(clave)]);
            await Modelo.RegistrarSancionCommand.ExecuteAsync(null);
        }
    }
}
