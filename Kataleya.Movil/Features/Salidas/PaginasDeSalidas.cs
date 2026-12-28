using Kataleya.Escritorio.Components.Common;
using Kataleya.Escritorio.Features.Comun;
using Kataleya.Escritorio.Features.Conductores;
using Kataleya.Escritorio.Features.SalidasDelDia;
using Kataleya.Escritorio.Features.Turnos;
using Kataleya.Movil.Components;
using static Kataleya.Movil.Components.PiezasMovil;

namespace Kataleya.Movil.Features.Salidas;

/// <summary>IU-P12 en el celular: una tarjeta por unidad; al tocarla, su detalle y lo que se puede hacer.</summary>
public sealed class SalidasDelDiaPage : PaginaDeModuloMovil<SalidasDelDiaViewModel>
{
    private readonly VerticalStackLayout _unidades = new() { Spacing = 16 };
    private bool _dibujoPendiente;

    public SalidasDelDiaPage(SalidasDelDiaViewModel modelo)
        : base(modelo, "Salidas del día", "salidas", conVolver: false)
    {
        var sentido = new PestanasMovil { Opciones = "Huancayo → Ica|Ica → Huancayo" };
        sentido.SetBinding(PestanasMovil.IndiceProperty, static (SalidasDelDiaViewModel m) => m.Sentido, mode: BindingMode.TwoWay);
        Cuerpo.Add(Hoy(Sede));
        Cuerpo.Add(sentido);
        Cuerpo.Add(_unidades);
        Cuerpo.Add(Nota("El sistema propone el siguiente conductor de la cola con su vehículo; usted lo confirma o elige otro. Toque una unidad para ver lo que puede hacer."));
        modelo.Filas.CollectionChanged += (_, _) =>
        {
            // La lista cambia fila por fila: se dibuja una sola vez, al final.
            if (!_dibujoPendiente)
            {
                _dibujoPendiente = true;
                Dispatcher.Dispatch(Dibujar);
            }
        };
    }

    private void Dibujar()
    {
        _dibujoPendiente = false;
        _unidades.Clear();
        foreach (var fila in Modelo.Filas)
        {
            _unidades.Add(CrearUnidad(fila));
        }

        if (Modelo.Filas.Count == 0)
        {
            _unidades.Add(Tarjeta(Nota("Hoy no hay unidades abiertas en este sentido.")));
        }
    }

    private Border CrearUnidad(FilaDeTabla fila)
    {
        var celdas = fila.Celdas;
        var titulo = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 8, Margin = new Thickness(0, 0, 0, 4) };
        titulo.Add(Texto(celdas[0].Texto, tamano: 18, negrita: true), 0);
        var unidad = Texto(celdas[1].Texto, "TextoSuave");
        unidad.VerticalOptions = LayoutOptions.Center;
        titulo.Add(unidad, 1);
        titulo.Add(new Insignia { Texto = celdas[4].Texto, Tono = celdas[4].Tono, VerticalOptions = LayoutOptions.Center }, 2);
        var tarjeta = Tarjeta(
            titulo,
            ConIcono("IconoUsuarios", Texto($"{celdas[2].Texto} pasajeros", "TextoSuave", 12)),
            ConIcono("IconoPersona", Texto(celdas[3].Texto, tamano: 12)));
        var columna = (VerticalStackLayout)tarjeta.Content!;
        if (celdas[5].Accion is { } verFotos)
        {
            columna.Add(Enlace(celdas[5].Texto.Replace("foto", "ver foto"), "IconoCamara", verFotos));
        }

        if (((Kataleya.Dominio.DataObjects.SalidaDelDia)fila.Dato).Estado == Kataleya.Dominio.Enums.EstadoUnidadDeSalida.ConConductor)
        {
            columna.Add(Boton("Revisar y autorizar", "IconoCheckCirculo", true, async () =>
            {
                Modelo.Elegir(fila);
                await Modelo.AutorizarCommand.ExecuteAsync(null);
            }));
        }

        SemanticProperties.SetDescription(tarjeta, $"{celdas[1].Texto} de las {celdas[0].Texto}, {celdas[4].Texto}");
        AlTocar(tarjeta, async () => await AbrirAsync(fila));
        return tarjeta;
    }

    private Task AbrirAsync(FilaDeTabla fila)
    {
        Modelo.MensajeDeError = string.Empty;
        Modelo.MensajeDeExito = string.Empty;
        Modelo.Elegir(fila);
        var detalle = string.Join("\n", new[] { Modelo.TextoDelConductor, Modelo.NotaDelConductor, Modelo.Indicacion }
            .Where(texto => !string.IsNullOrWhiteSpace(texto)));
        return ElegirAccionAsync(
            Modelo.Titulo,
            detalle,
            ("Confirmar al conductor propuesto", "IconoCheck", Modelo.PuedeConfirmar, Modelo.ConfirmarPropuestaCommand),
            ("Elegir otro conductor", "IconoPersona", Modelo.PuedeElegirOtro, Modelo.ElegirOtroCommand),
            ("Marcar ausente al propuesto", "IconoPersonaX", Modelo.PuedeMarcarAusente, Modelo.MarcarAusenteCommand),
            ("Revisar y autorizar la salida", "IconoCheckCirculo", Modelo.PuedeAutorizar, Modelo.AutorizarCommand),
            ("Registrar avería", "IconoAlertaTriangulo", Modelo.PuedeRegistrarAveria, Modelo.RegistrarAveriaCommand),
            ("Pasar a una unidad de apoyo", "IconoAuto", Modelo.PuedeResolverAveria, Modelo.ResolverConApoyoCommand),
            ("Siguen en carros ajenos", "IconoCambiar", Modelo.PuedeResolverAveria, Modelo.ResolverConCarrosAjenosCommand),
            ("Ver las fotos", "IconoCamara", Modelo.PuedeVerFotos, Modelo.VerFotosCommand));
    }
}

/// <summary>IU-P13 en el celular: la cola de cada sede, por orden de llegada.</summary>
public sealed class TurnosPage : PaginaDeModuloMovil<TurnosViewModel>
{
    public TurnosPage(TurnosViewModel modelo)
        : base(modelo, "Turnos", "mas", conVolver: true)
    {
        Cuerpo.Add(Hoy("por orden de llegada"));
        var sede = new PestanasMovil { Opciones = "Cola de Huancayo|Cola de Ica" };
        Cuerpo.Add(sede);
        var huancayo = CrearCola(modelo.Huancayo);
        var ica = CrearCola(modelo.Ica);
        var notaDeHuancayo = new Aviso { Tono = Tono.Azul };
        notaDeHuancayo.SetBinding(Aviso.TextoProperty, static (TurnosViewModel m) => m.NotaDeHuancayo);
        var notaDeIca = new Aviso { Tono = Tono.Azul };
        notaDeIca.SetBinding(Aviso.TextoProperty, static (TurnosViewModel m) => m.NotaDeIcaEnElCelular);
        var enHuancayo = new VerticalStackLayout { Spacing = 16, Children = { notaDeHuancayo, Tarjeta(huancayo) } };
        var enIca = new VerticalStackLayout { Spacing = 16, IsVisible = false, Children = { notaDeIca, Tarjeta(ica) } };
        Cuerpo.Add(enHuancayo);
        Cuerpo.Add(enIca);
        Cuerpo.Add(Nota("Toque un turno para ver su foto y su ubicación, o para marcar ausente a quien no está. Las fotos del turno se borran a los 7 días."));
        sede.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(PestanasMovil.Indice))
            {
                enHuancayo.IsVisible = sede.Indice == 0;
                enIca.IsVisible = sede.Indice == 1;
            }
        };
    }

    private ListaDeFilas CrearCola(IEnumerable<FilaDeTabla> filas)
    {
        var lista = new ListaDeFilas
        {
            Circulo = "[0]",
            Titulo = "[6]",
            Detalles = "[7]|Marcó su turno a las [2]",
            Insignia = 3,
            TextoVacio = "Nadie marcó su turno hoy.",
            Filas = filas
        };
        lista.FilaElegida += async (_, fila) =>
        {
            var clave = await HojaInferior.MostrarAsync(
                this,
                fila.Celdas[6].Texto,
                fila.Celdas[5].Accion is null
                    ? [new("foto", "Ver la foto del turno", "IconoCamara")]
                    : [new("foto", "Ver la foto del turno", "IconoCamara"), new("ausente", "Marcar ausente", "IconoPersonaX")]);
            var accion = clave switch { "foto" => fila.Celdas[4].Accion, "ausente" => fila.Celdas[5].Accion, _ => null };
            if (accion is not null)
            {
                await accion();
            }
        };
        return lista;
    }
}

/// <summary>IU-P14 en el celular: el padrón de conductores y el de vehículos.</summary>
public sealed class ConductoresPage : PaginaDeModuloMovil<ConductoresViewModel>
{
    private readonly View _conductores;
    private readonly View _vehiculos;

    public ConductoresPage(ConductoresViewModel modelo)
        : base(modelo, "Conductores", "mas", conVolver: true)
    {
        var pestanas = new PestanasMovil { Opciones = "Conductores|Vehículos" };
        pestanas.SetBinding(PestanasMovil.IndiceProperty, static (ConductoresViewModel m) => m.Pestana, mode: BindingMode.TwoWay);
        Cuerpo.Add(pestanas);

        var conductores = new ListaDeFilas
        {
            Icono = "IconoPersona",
            Titulo = "[0]",
            Detalles = "[2] · [1]|[3]|[6]",
            Insignia = 5,
            TextoVacio = "Todavía no hay conductores.",
            Filas = modelo.FilasDeConductores
        };
        conductores.FilaElegida += async (_, fila) =>
        {
            modelo.ElegirConductor(fila);
            await ElegirAccionAsync(
                fila.Celdas[0].Texto,
                null,
                ("Editar", "IconoEditar", modelo.PuedeEditarConductor, modelo.EditarConductorCommand),
                ("Retirar", "IconoPersonaX", modelo.PuedeRetirar, modelo.RetirarConductorCommand),
                ("Reincorporar", "IconoPersonaMas", modelo.PuedeReincorporar, modelo.ReincorporarConductorCommand));
        };
        var nota = Nota(string.Empty);
        nota.SetBinding(Label.TextProperty, static (ConductoresViewModel m) => m.Nota);
        _conductores = new VerticalStackLayout
        {
            Spacing = 16,
            Children = { Buscador("Buscar por nombre, documento o placa", texto => conductores.Filtro = texto), Tarjeta(conductores), nota }
        };

        var vehiculos = new ListaDeFilas
        {
            Icono = "IconoAuto",
            Titulo = "[0] · [1]",
            Detalles = "[2]|[5]",
            Insignia = 4,
            TextoVacio = "Todavía no hay vehículos.",
            Filas = modelo.FilasDeVehiculos
        };
        vehiculos.FilaElegida += async (_, fila) =>
        {
            modelo.ElegirVehiculo(fila);
            if (modelo.PuedeEditarVehiculo)
            {
                await ElegirAccionAsync(
                    fila.Celdas[0].Texto,
                    null,
                    ("Editar", "IconoEditar", true, modelo.EditarVehiculoCommand),
                    ("Dar de baja", "IconoProhibido", true, modelo.DarDeBajaCommand));
            }
        };
        _vehiculos = new VerticalStackLayout
        {
            Spacing = 16,
            Children =
            {
                Buscador("Buscar por placa, tipo o conductor", texto => vehiculos.Filtro = texto),
                Tarjeta(vehiculos),
                Nota("Cada vehículo es de uno de los 7 tipos dibujados; su titular es el conductor o la empresa.")
            }
        };
        Cuerpo.Add(_conductores);
        Cuerpo.Add(_vehiculos);
        Mostrar();
    }

    protected override void AlCambiar(string? propiedad)
    {
        if (propiedad == nameof(ConductoresViewModel.Pestana))
        {
            Mostrar();
        }
    }

    private void Mostrar()
    {
        _conductores.IsVisible = Modelo.EnConductores;
        _vehiculos.IsVisible = Modelo.EnVehiculos;
        PonerAcciones(Modelo.EnConductores
            ? Boton("Nuevo conductor", "IconoPersonaMas", true, Modelo.NuevoConductorCommand)
            : Boton("Nuevo vehículo", "IconoMas", true, Modelo.NuevoVehiculoCommand));
    }
}