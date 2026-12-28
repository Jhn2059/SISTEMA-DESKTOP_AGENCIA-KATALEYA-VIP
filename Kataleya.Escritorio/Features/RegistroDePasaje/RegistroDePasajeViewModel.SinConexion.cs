using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Kataleya.Cliente;
using Kataleya.Contratos;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.ValueObjects;
using Kataleya.Escritorio.Servicios;

namespace Kataleya.Escritorio.Features.RegistroDePasaje;

/// <summary>
/// Punto 47 (IU-P07 sin conexión): en la laptop, con la sesión de un Administrador abierta, lo
/// que se escribe en «Registro diferido» sin conexión se guarda sellado en la cola y la barra de
/// acciones muestra «Por enviar» y «Por resolver».
/// </summary>
public partial class RegistroDePasajeViewModel
{
    private readonly IColaDeDiferidos? _cola;

    // El registro de «Por resolver» que se está corrigiendo en el formulario; sale de la cola
    // cuando se registra.
    private DiferidoSellado? _diferidoEnResolucion;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayTextoDeLaCola))]
    private string textoDeLaCola = string.Empty;

    public bool HayTextoDeLaCola => !string.IsNullOrWhiteSpace(TextoDeLaCola);

    // Aviso que llegó mientras la pantalla cargaba: al cargar por primera vez se limpian los
    // avisos, así que se muestra al terminar.
    private string? _avisoAlCargar;

    public void MostrarAviso(string texto)
    {
        if (EstaCargando)
        {
            _avisoAlCargar = texto;
            return;
        }

        MensajeDeExito = texto;
    }

    private void MostrarAvisoPendiente()
    {
        if (_avisoAlCargar is { } aviso)
        {
            _avisoAlCargar = null;
            MensajeDeExito = aviso;
        }
    }

    /// <summary>El formulario está sin tocar: se puede cargar en él un registro por resolver.</summary>
    public bool FormularioVacio =>
        string.IsNullOrWhiteSpace(NombrePasajero) &&
        string.IsNullOrWhiteSpace(NumeroDocumento) &&
        string.IsNullOrWhiteSpace(NumeroTalonario);

    public async Task ActualizarColaAsync()
    {
        if (_cola is null)
        {
            return;
        }

        var porEnviar = await _cola.ListarPorEnviarAsync();
        var porResolver = await _cola.ListarPorResolverAsync();
        var partes = new List<string>();

        if (porResolver.Count > 0)
        {
            var detalle = string.Join(
                "; ",
                porResolver.Select(r => $"N.º {NumeroCorto(r.NumeroTalonario)}: {r.Motivo}"));
            partes.Add($"Por resolver: {Registros(porResolver.Count)} ({detalle}).");
        }

        if (porEnviar.Count > 0)
        {
            var numeros = Enumerar(porEnviar.Select(r => NumeroCorto(r.NumeroTalonario)).ToList());
            partes.Add($"Por enviar: {Registros(porEnviar.Count)} (N.º {numeros}). Se enviarán al volver el internet.");
        }

        TextoDeLaCola = string.Join("  ", partes);
    }

    /// <summary>
    /// Carga en el formulario lo escrito en un registro que la Web API rechazó (CDU-08 A4): se
    /// conserva el número del talonario y el Administrador corrige lo que falló.
    /// </summary>
    public async Task CargarEscritoAsync(DiferidoSellado sellado, SolicitudDePasaje escrita, bool asientoOcupado)
    {
        _diferidoEnResolucion = sellado;

        NumeroTalonario = escrita.Talonario is { } talonario
            ? NumeroCorto(talonario.Texto)
            : NumeroCorto(sellado.NumeroTalonario);

        if (escrita.FechaHoraEmisionTalonario is { } emision)
        {
            FechaEmision = emision.Date;
            HoraEmision = emision.TimeOfDay;
        }

        NombrePasajero = escrita.NombrePasajero;
        TipoDocumentoSeleccionado = TiposDeDocumento.FirstOrDefault(t => t.Valor == escrita.TipoDocumento)
            ?? TipoDocumentoSeleccionado;
        NumeroDocumento = escrita.NumeroDocumento;
        Celular = escrita.Celular ?? string.Empty;
        EsMenor = escrita.EsMenor;
        NombrePadreMadre = escrita.NombrePadreMadre ?? string.Empty;
        MotivoMenor = escrita.MotivoMenor ?? string.Empty;

        if (escrita.Pagos?.FirstOrDefault() is { } pago &&
            MediosDePago.FirstOrDefault(m => m.Valor == pago.Medio) is { } medio)
        {
            MedioDePagoSeleccionado = medio;
        }

        SentidoSeleccionado = string.Equals(escrita.Origen, "Ica", StringComparison.OrdinalIgnoreCase)
            ? Sentidos[1]
            : Sentidos[0];

        if (escrita.FechaHoraSalida is { } salida)
        {
            FechaSalida = salida.Date;
            HoraSeleccionada = Horas.FirstOrDefault(h => h.Hora == TimeOnly.FromDateTime(salida)) ?? HoraSeleccionada;
        }

        ActualizarOrigenYDestino();
        OrigenSeleccionado = BuscarDestino(escrita.Origen) ?? OrigenSeleccionado;
        DestinoSeleccionado = BuscarDestino(escrita.Destino) ?? DestinoSeleccionado;
        await CargarSalidaAsync();

        if (escrita.ImporteAcordado is decimal acordado)
        {
            MontoTotal = acordado.ToString("0.00", CultureInfo.InvariantCulture);
        }

        if (escrita.UnidadDeSalidaId is long idUnidad &&
            Unidades.FirstOrDefault(u => u.Id == idUnidad) is { } unidad)
        {
            UnidadSeleccionada = unidad;
        }

        AsientoSeleccionado = asientoOcupado ? null : escrita.NumeroAsiento;
    }

    // Un registro de «Por resolver» ya corregido se vuelve a enviar sellado: así la Web API lo
    // sigue marcando como escrito sin conexión y con la hora en que se escribió.
    private Task<ResultadoDeLaApi<DatosDePasaje>> RegistrarOEnviarCorregidoAsync(SolicitudDePasaje solicitud) =>
        _cola is not null && _diferidoEnResolucion is { } anterior
            ? _cliente.EnviarDiferidoSelladoAsync(_cola.Preparar(solicitud, anterior.FechaHoraEscritura))
            : _cliente.RegistrarDiferidoAsync(solicitud);

    // Sin conexión, lo escrito se guarda sellado en la cola en lugar de perderse.
    private async Task<bool> GuardarSinConexionAsync(SolicitudDePasaje solicitud, string? codigo)
    {
        if (_cola is null || codigo is not ("CON-01" or "CON-02") || !_cliente.EsAdministrador)
        {
            return false;
        }

        // La Web API solo registra un pasaje diferido en una unidad ya abierta, y sin conexión no
        // se puede abrir una: guardarlo así lo dejaría siempre «Por resolver».
        if (solicitud.UnidadDeSalidaId is null)
        {
            MensajeDeError =
                "Sin conexión no se puede abrir la unidad de esa salida: sin internet solo se guardan los pasajes de salidas que ya tienen una unidad abierta. Regístrelo al volver el internet.";
            return true;
        }

        var sellado = await _cola.GuardarAsync(solicitud, _diferidoEnResolucion?.FechaHoraEscritura);
        if (_diferidoEnResolucion is { } anterior)
        {
            await _cola.QuitarAsync(anterior);
            _diferidoEnResolucion = null;
        }

        LimpiarPasajero();
        NumeroTalonario = string.Empty;
        FechaEmision = DateTime.Today;
        HoraEmision = DateTime.Now.TimeOfDay;
        MensajeDeExito =
            $"Sin conexión: el registro N.º {NumeroCorto(sellado.NumeroTalonario)} quedó en «Por enviar» y se enviará al volver el internet.";
        await ActualizarColaAsync();
        return true;
    }

    // Se registró en línea un registro que estaba por resolver: sale de la cola.
    private async Task QuitarDiferidoResueltoAsync()
    {
        if (_cola is not null && _diferidoEnResolucion is { } resuelto)
        {
            await _cola.QuitarAsync(resuelto);
        }

        _diferidoEnResolucion = null;
        await ActualizarColaAsync();
    }

    // «001-000120» se muestra como «000120», como en Penpot; otra serie se muestra completa.
    private static string NumeroCorto(string numero) =>
        numero.StartsWith(NumeroDeBoleto.SeriePredeterminada + "-", StringComparison.Ordinal)
            ? numero[(NumeroDeBoleto.SeriePredeterminada.Length + 1)..]
            : numero;

    private static string Registros(int cantidad) =>
        cantidad.ToString(CultureInfo.InvariantCulture) + (cantidad == 1 ? " registro" : " registros");

    // «000120, 000121 y 000122».
    private static string Enumerar(IReadOnlyList<string> numeros) =>
        numeros.Count <= 1
            ? string.Join(string.Empty, numeros)
            : $"{string.Join(", ", numeros.Take(numeros.Count - 1))} y {numeros[^1]}";
}
