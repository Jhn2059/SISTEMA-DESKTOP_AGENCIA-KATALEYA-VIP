using System.Text.Json;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;
using Kataleya.Dominio.ValueObjects;

namespace Kataleya.Aplicacion.Services;

public sealed class ServicioCobros
{
    private const string OperacionCobrarSaldo = "Cobrar saldo del pasaje";

    private readonly IRepositorioPasajes _pasajes;
    private readonly IRepositorioPagos _pagos;
    private readonly IRepositorioBoletos _boletos;
    private readonly HidratadorDePasajes _hidratador;
    private readonly ServicioBitacora _bitacora;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IReloj _reloj;
    private readonly ContextoDeOperacion _contexto;

    public ServicioCobros(
        IRepositorioPasajes pasajes,
        IRepositorioPagos pagos,
        IRepositorioBoletos boletos,
        HidratadorDePasajes hidratador,
        ServicioBitacora bitacora,
        IUnidadDeTrabajo unidadDeTrabajo,
        IReloj reloj,
        ContextoDeOperacion contexto)
    {
        _pasajes = pasajes ?? throw new ArgumentNullException(nameof(pasajes));
        _pagos = pagos ?? throw new ArgumentNullException(nameof(pagos));
        _boletos = boletos ?? throw new ArgumentNullException(nameof(boletos));
        _hidratador = hidratador ?? throw new ArgumentNullException(nameof(hidratador));
        _bitacora = bitacora ?? throw new ArgumentNullException(nameof(bitacora));
        _unidadDeTrabajo = unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    public async Task<Pasaje> RegistrarCobroDelSaldoAsync(
        long pasajeId,
        IReadOnlyList<PagoSolicitado>? pagosSolicitados)
    {
        var actor = Actor;
        var pasaje = await _pasajes.BuscarAsync(pasajeId)
            ?? throw new ReglaDeNegocioException(
                "No se encontró el pasaje.",
                "id");

        if (pasaje.GrupoId is not null)
        {
            throw new ReglaDeNegocioException(
                "Los pagos de un grupo se registran junto con el grupo.",
                "pasajeId");
        }

        pasaje = await _hidratador.HidratarAsync(pasaje);

        if (await YaSeRegistroAsync())
        {
            return pasaje;
        }

        if (pasaje.Estado is EstadoPasaje.Anulado or EstadoPasaje.NoSePresento)
        {
            throw new ReglaDeNegocioException(
                "El pasaje no admite cobros en su estado actual.",
                "estado");
        }

        if (pasaje.Estado == EstadoPasaje.Pagado)
        {
            throw new ReglaDeNegocioException(
                "El pasaje ya está pagado.",
                "estado");
        }

        var pagos = ValidarPagos(pagosSolicitados, pasaje.Saldo);
        var ahora = _reloj.Ahora;

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            foreach (var pagoSolicitado in pagos)
            {
                var pago = new Pago(
                    pasaje.Id,
                    null,
                    pagoSolicitado.Importe,
                    pagoSolicitado.Medio,
                    TipoDeMovimiento.Pago,
                    ahora,
                    actor);

                await _pagos.RegistrarAsync(pago);
                pasaje.AgregarPago(pago);
            }

            await _pasajes.ActualizarEstadoAsync(pasaje.Id, pasaje.Estado);

            if (pasaje.Estado == EstadoPasaje.Pagado && pasaje.Boleto is null)
            {
                var boleto = await _boletos.EmitirAsync(
                    pasaje.Id,
                    NumeroDeBoleto.SeriePredeterminada,
                    ahora,
                    actor.Id,
                    actor.NombrePersona);

                pasaje.FijarBoleto(boleto);
            }

            await RegistrarBitacoraAsync(pasaje, pagos);
        });

        return pasaje;
    }

    private static IReadOnlyList<PagoSolicitado> PagosDe(
        IReadOnlyList<PagoSolicitado>? pagos) =>
        pagos as IReadOnlyList<PagoSolicitado> ?? pagos?.ToList() ?? [];

    private static List<PagoSolicitado> ValidarPagos(
        IReadOnlyList<PagoSolicitado>? pagosSolicitados,
        decimal saldo)
    {
        var pagos = PagosDe(pagosSolicitados).ToList();

        if (pagos.Count == 0)
        {
            throw new ReglaDeNegocioException(
                "Escriba un monto mayor que cero.",
                "pagos");
        }

        var medios = new HashSet<MedioPago>();

        // Efectivo, Yape o Plin, o dos de ellos (corrección de la llamada del 25/12/2026).
        if (pagos.Count > 2)
        {
            throw new ReglaDeNegocioException(
                "Use uno o dos medios de pago: Efectivo, Yape o Plin.",
                "pagos");
        }

        foreach (var pago in pagos)
        {
            if (pago is null)
            {
                throw new ReglaDeNegocioException(
                    "Complete los datos del pago.",
                    "pagos");
            }

            if (!medios.Add(pago.Medio))
            {
                throw new ReglaDeNegocioException(
                    "Cada medio de pago se registra una sola vez.",
                    "pagos");
            }

            if (pago.Medio is not (MedioPago.Efectivo or MedioPago.Yape or MedioPago.Plin))
            {
                throw new ReglaDeNegocioException(
                    "Elija Efectivo, Yape o Plin.",
                    "pagos");
            }

            if (pago.Importe <= 0)
            {
                throw new ReglaDeNegocioException(
                    "Escriba un monto mayor que cero.",
                    "pagos");
            }

            if (decimal.Round(pago.Importe, 2) != pago.Importe)
            {
                throw new ReglaDeNegocioException(
                    "El importe solo puede tener dos decimales.",
                    "pagos");
            }
        }

        var total = pagos.Sum(pago => pago.Importe);

        if (total > saldo)
        {
            throw new ReglaDeNegocioException(
                $"Lo que paga ahora (S/ {total:0.00}) es mayor que el saldo " +
                $"(S/ {saldo:0.00}). Corríjalo.",
                "pagos",
                "PAG-01");
        }

        return pagos;
    }

    private Usuario Actor =>
        _contexto.Usuario
        ?? throw new InvalidOperationException("No se encontró el usuario de la sesión.");

    private Task<bool> YaSeRegistroAsync() =>
        _contexto.ClaveDeOperacion is Guid clave
            ? _bitacora.ExisteAsync(clave)
            : Task.FromResult(false);

    private async Task RegistrarBitacoraAsync(
        Pasaje pasaje,
        IReadOnlyList<PagoSolicitado> pagos)
    {
        var guardado = new PasajeGuardado(
            pasaje.Id,
            pasaje.UnidadDeSalidaId,
            pasaje.GrupoId,
            pasaje.NumeroAsiento,
            pasaje.NombrePasajero,
            pasaje.TipoDocumento,
            pasaje.NumeroDocumento,
            pasaje.Celular,
            pasaje.Origen,
            pasaje.Destino,
            pasaje.FechaHoraSalida,
            pasaje.FechaVenta,
            pasaje.Importe,
            pasaje.Estado,
            pasaje.TipoRegistro,
            pasaje.EmisorId,
            pasaje.Emisor,
            pasaje.EsMenor,
            pasaje.NombrePadreMadre,
            pasaje.MotivoMenor,
            pasaje.EsResponsable,
            pasaje.CodigoDeGrupo,
            pasaje.MotivoDeAnulacion,
            pasaje.FechaDeAnulacion,
            pasaje.EsDiferido,
            TarifaOriginal: pasaje.TarifaOriginal);

        await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
            OperacionCobrarSaldo,
            pasaje.Id,
            null,
            null,
            JsonSerializer.Serialize(new
            {
                pasaje = guardado,
                pagos,
                efectivo = pagos
                    .Where(pago => pago.Medio == MedioPago.Efectivo)
                    .Sum(pago => pago.Importe),
                yape = pagos
                    .Where(pago => pago.Medio == MedioPago.Yape)
                    .Sum(pago => pago.Importe),
                plin = pagos
                    .Where(pago => pago.Medio == MedioPago.Plin)
                    .Sum(pago => pago.Importe)
            })));
    }
}
