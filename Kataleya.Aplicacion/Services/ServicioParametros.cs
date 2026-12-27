using System.Globalization;
using System.Text.Json;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Interfaces;

namespace Kataleya.Aplicacion.Services;

public sealed class ServicioParametros
{
    public const string Horarios = "horarios_salida";
    public const string PlazoDeReserva = "plazo_maximo_reserva_dias";
    public const string AvisoPrevio = "aviso_previo_horas";
    public const string ComisionPorPasajero = "comision_por_pasajero";
    public const string MensualidadDeCochera = "mensualidad_cochera";
    public const string Reingreso = "reingreso";
    public const string Multa = "multa";
    public const string HoraLimiteHuancayo = "hora_limite_huancayo";
    public const string HoraLimiteIca = "hora_limite_ica";
    public const string MinimoCamioneta = "minimo_camioneta";
    public const string MinimoAuto = "minimo_auto";

    private const string OperacionCambioParametro = "Cambio de parámetro";
    private const string OperacionAgregarHorario = "Agregar horario";
    private const string OperacionQuitarHorario = "Quitar horario";
    private const string OperacionAgregarDestino = "Agregar destino";
    private const string OperacionQuitarDestino = "Quitar destino";

    private static readonly string[] Nombres =
    [
        Horarios,
        PlazoDeReserva,
        AvisoPrevio,
        ComisionPorPasajero,
        MensualidadDeCochera,
        Reingreso,
        Multa,
        HoraLimiteHuancayo,
        HoraLimiteIca,
        MinimoCamioneta,
        MinimoAuto
    ];

    private static readonly string[] FormatosDeHora = ["H:mm", "HH:mm"];

    private static readonly TimeOnly[] HorariosIniciales =
    [
        new(6, 0),
        new(10, 0),
        new(13, 0),
        new(15, 0),
        new(20, 0)
    ];

    private readonly IRepositorioParametros _parametros;
    private readonly ServicioBitacora _bitacora;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IReloj _reloj;
    private readonly ContextoDeOperacion _contexto;

    public ServicioParametros(
        IRepositorioParametros parametros,
        ServicioBitacora bitacora,
        IUnidadDeTrabajo unidadDeTrabajo,
        IReloj reloj,
        ContextoDeOperacion contexto)
    {
        _parametros = parametros ?? throw new ArgumentNullException(nameof(parametros));
        _bitacora = bitacora ?? throw new ArgumentNullException(nameof(bitacora));
        _unidadDeTrabajo = unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    public Task<IReadOnlyList<ParametroDelNegocio>> ListarParametrosAsync() =>
        _parametros.ListarAsync();

    public Task<IReadOnlyList<TipoDeVehiculo>> ObtenerTiposDeVehiculoAsync() =>
        _parametros.ListarTiposDeVehiculoAsync();

    public Task<IReadOnlyList<Destino>> ObtenerDestinosAsync() =>
        _parametros.ListarDestinosAsync();

    public async Task<TipoDeVehiculo> ObtenerTipoDeVehiculoPorDefectoAsync()
    {
        var tipos = await _parametros.ListarTiposDeVehiculoAsync();

        return tipos.FirstOrDefault(tipo => tipo.CantidadDeAsientos == 4)
            ?? tipos.FirstOrDefault()
            ?? throw new ReglaDeNegocioException(
                "No hay tipos de vehículo configurados.",
                "tipoVehiculoId");
    }

    public async Task<IReadOnlyList<TimeOnly>> ObtenerHorariosAsync() =>
        await ListarHorariosAsync();

    public async Task<int> ObtenerPlazoDeReservaAsync()
    {
        var parametro = await _parametros.BuscarAsync(PlazoDeReserva);

        return int.TryParse(
                   parametro?.Valor,
                   NumberStyles.Integer,
                   CultureInfo.InvariantCulture,
                   out var dias) &&
               dias is >= 1 and <= 30
            ? dias
            : 7;
    }

    public async Task<TimeSpan> ObtenerAvisoPrevioAsync()
    {
        var parametro = await _parametros.BuscarAsync(AvisoPrevio);

        return int.TryParse(
                   parametro?.Valor,
                   NumberStyles.Integer,
                   CultureInfo.InvariantCulture,
                   out var horas) &&
               horas is >= 0 and <= 24
            ? TimeSpan.FromHours(horas)
            : TimeSpan.FromHours(3);
    }

    public async Task<decimal> ObtenerComisionPorPasajeroAsync() =>
        await ObtenerDecimalAsync(ComisionPorPasajero, 10m);

    public async Task<decimal> ObtenerMensualidadDeCocheraAsync() =>
        await ObtenerDecimalAsync(MensualidadDeCochera, 200m);

    public async Task<decimal> ObtenerReingresoAsync() =>
        await ObtenerDecimalAsync(Reingreso, 200m);

    public async Task<decimal> ObtenerMultaAsync() =>
        await ObtenerDecimalAsync(Multa, 50m);

    /// <summary>Hora límite para marcar el turno según la sede (Huancayo 06:15, Ica 06:30).</summary>
    public async Task<TimeOnly> ObtenerHoraLimiteAsync(string? nombreDeSede)
    {
        var esHuancayo = (nombreDeSede ?? string.Empty)
            .Contains("huancayo", StringComparison.OrdinalIgnoreCase);
        var parametro = await _parametros.BuscarAsync(
            esHuancayo ? HoraLimiteHuancayo : HoraLimiteIca);

        return IntentarLeerHora(parametro?.Valor ?? string.Empty, out var hora)
            ? hora
            : esHuancayo ? new TimeOnly(6, 15) : new TimeOnly(6, 30);
    }

    /// <summary>Mínimo de pasajeros para salir: 3 en auto y 4 en camioneta (RN-01).</summary>
    public async Task<int> ObtenerMinimoDePasajerosAsync(short tipoVehiculoId)
    {
        var tipo = await _parametros.BuscarTipoDeVehiculoAsync(tipoVehiculoId);
        var esAuto = (tipo?.Nombre ?? string.Empty)
            .Contains("auto", StringComparison.OrdinalIgnoreCase);
        var parametro = await _parametros.BuscarAsync(esAuto ? MinimoAuto : MinimoCamioneta);

        return int.TryParse(
                   parametro?.Valor,
                   NumberStyles.Integer,
                   CultureInfo.InvariantCulture,
                   out var minimo) &&
               minimo is >= 1 and <= 20
            ? minimo
            : esAuto ? 3 : 4;
    }

    public async Task<Destino> AgregarDestinoAsync(SolicitudDeDestino solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var nombre = solicitud.Nombre?.Trim() ?? string.Empty;
        if (nombre.Length == 0)
        {
            throw new ReglaDeNegocioException("Escriba el nombre del destino.", "nombre");
        }

        if (nombre.Length > 50)
        {
            throw new ReglaDeNegocioException(
                "El nombre del destino no puede superar los 50 caracteres.",
                "nombre");
        }

        if (await YaSeRegistroAsync())
        {
            var existentes = await _parametros.ListarDestinosAsync();
            return existentes.FirstOrDefault(destino =>
                       string.Equals(destino.Nombre, nombre, StringComparison.OrdinalIgnoreCase))
                   ?? existentes.OrderBy(destino => destino.Orden).LastOrDefault()
                   ?? throw new InvalidOperationException(
                       "La operación ya se registró, pero no se encontró el destino.");
        }

        var destinos = await _parametros.ListarDestinosAsync();
        if (destinos.Any(destino => SonElMismoLugar(destino.Nombre, nombre)))
        {
            throw new ReglaDeNegocioException("Ese destino ya existe.", "nombre");
        }

        var maximoOrden = destinos.Count == 0 ? 0 : destinos.Max(destino => destino.Orden);
        var orden = solicitud.Orden ?? (short)(maximoOrden + 1);
        if (orden < 1 || orden > maximoOrden + 1)
        {
            throw new ReglaDeNegocioException(
                $"El orden debe estar entre 1 y {maximoOrden + 1}.",
                "orden");
        }

        Destino? creado = null;
        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            var anterior = SerializarDestinos(destinos);
            creado = await _parametros.AgregarDestinoAsync(nombre, orden);
            var despues = await _parametros.ListarDestinosAsync();
            await RegistrarBitacoraAsync(
                OperacionAgregarDestino,
                anterior,
                SerializarDestinos(despues));
        });

        return creado ?? throw new InvalidOperationException("No se pudo registrar el destino.");
    }

    public async Task QuitarDestinoAsync(short id)
    {
        if (await YaSeRegistroAsync())
        {
            return;
        }

        var destino = await _parametros.BuscarDestinoAsync(id)
            ?? throw new ReglaDeNegocioException(
                "Ese destino ya no existe.",
                "id");
        var nombreNormalizado = Normalizar(destino.Nombre);
        if (nombreNormalizado is "huancayo" or "ica")
        {
            throw new ReglaDeNegocioException(
                "Huancayo e Ica son los extremos de la ruta; no se pueden quitar.",
                "id");
        }

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            var antes = await _parametros.ListarDestinosAsync();
            await _parametros.QuitarDestinoAsync(id);
            var despues = await _parametros.ListarDestinosAsync();
            await RegistrarBitacoraAsync(
                OperacionQuitarDestino,
                SerializarDestinos(antes),
                SerializarDestinos(despues));
        });
    }

    private async Task<decimal> ObtenerDecimalAsync(string nombre, decimal porDefecto)
    {
        var parametro = await _parametros.BuscarAsync(nombre);

        return decimal.TryParse(
                   parametro?.Valor,
                   NumberStyles.Number,
                   CultureInfo.InvariantCulture,
                   out var valor) &&
               valor >= 0
            ? valor
            : porDefecto;
    }

    private static string SerializarDestinos(IEnumerable<Destino> destinos) =>
        JsonSerializer.Serialize(destinos.Select(destino => new
        {
            destino.Id,
            destino.Nombre,
            destino.Orden
        }).ToList());

    private static bool SonElMismoLugar(string? a, string? b) =>
        string.Equals(Normalizar(a), Normalizar(b), StringComparison.Ordinal);

    private static string Normalizar(string? texto)
    {
        var descompuesto = (texto ?? string.Empty)
            .Trim()
            .ToLowerInvariant()
            .Normalize(System.Text.NormalizationForm.FormD);
        var constructor = new System.Text.StringBuilder(descompuesto.Length);
        foreach (var caracter in descompuesto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(caracter) != UnicodeCategory.NonSpacingMark)
            {
                constructor.Append(caracter);
            }
        }

        return constructor.ToString().Normalize(System.Text.NormalizationForm.FormC);
    }

    public async Task<ParametroDelNegocio> GuardarParametroAsync(string nombre, string valor)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nombre);

        var nombreNormalizado = nombre.Trim();
        if (!Nombres.Contains(nombreNormalizado, StringComparer.Ordinal))
        {
            throw new ReglaDeNegocioException("Elija un parámetro válido.", "nombre");
        }

        var valorNormalizado = valor?.Trim() ?? string.Empty;

        switch (nombreNormalizado)
        {
            case PlazoDeReserva:
                ValidarEntero(valorNormalizado, 1, 30, "Escriba un plazo de 1 a 30 días.");
                break;
            case AvisoPrevio:
                ValidarEntero(valorNormalizado, 0, 24, "Escriba un aviso de 0 a 24 horas.");
                break;
            case Horarios:
                valorNormalizado = UnirHorarios(LeerHorarios(valorNormalizado));
                break;
            case ComisionPorPasajero:
                valorNormalizado = ValidarMonto(valorNormalizado, "Escriba una comisión mayor que cero.");
                break;
            case MensualidadDeCochera:
                valorNormalizado = ValidarMonto(valorNormalizado, "Escriba una mensualidad mayor que cero.");
                break;
            case Reingreso:
                valorNormalizado = ValidarMonto(valorNormalizado, "Escriba un reingreso mayor que cero.");
                break;
            case Multa:
                valorNormalizado = ValidarMonto(valorNormalizado, "Escriba una multa mayor que cero.");
                break;
            case HoraLimiteHuancayo:
            case HoraLimiteIca:
                if (!IntentarLeerHora(valorNormalizado, out var horaLimite))
                {
                    throw new ReglaDeNegocioException(
                        "Escriba la hora en formato de 24 horas, por ejemplo 06:15.",
                        "valor");
                }

                valorNormalizado = horaLimite.ToString("HH:mm", CultureInfo.InvariantCulture);
                break;
            case MinimoCamioneta:
            case MinimoAuto:
                ValidarEntero(valorNormalizado, 1, 20, "Escriba un mínimo de 1 a 20 pasajeros.");
                break;
        }

        if (await YaSeRegistroAsync())
        {
            return await _parametros.BuscarAsync(nombreNormalizado)
                ?? new ParametroDelNegocio(nombreNormalizado, valorNormalizado);
        }

        var anterior = await _parametros.BuscarAsync(nombreNormalizado);
        var parametro = new ParametroDelNegocio(nombreNormalizado, valorNormalizado);
        parametro.CambiarValor(valorNormalizado, Actor);

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            await _parametros.GuardarAsync(parametro);
            await RegistrarBitacoraAsync(
                OperacionCambioParametro,
                anterior is null ? null : Serializar(anterior),
                Serializar(parametro));
        });

        return parametro;
    }

    public async Task AgregarHorarioAsync(TimeOnly hora)
    {
        if (await YaSeRegistroAsync())
        {
            return;
        }

        var horarios = await ListarHorariosAsync();

        if (horarios.Contains(hora))
        {
            throw new ReglaDeNegocioException("Ese horario ya existe.", "hora");
        }

        horarios.Add(hora);
        await GuardarHorariosAsync(horarios, OperacionAgregarHorario);
    }

    public async Task QuitarHorarioAsync(TimeOnly hora)
    {
        if (await YaSeRegistroAsync())
        {
            return;
        }

        var horarios = await ListarHorariosAsync();

        if (!horarios.Contains(hora))
        {
            throw new ReglaDeNegocioException("Ese horario ya no existe.", "hora");
        }

        if (horarios.Count == 1)
        {
            throw new ReglaDeNegocioException(
                "Debe quedar al menos un horario de salida.",
                "hora");
        }

        horarios.Remove(hora);
        await GuardarHorariosAsync(horarios, OperacionQuitarHorario);
    }

    private Usuario Actor =>
        _contexto.Usuario
        ?? throw new InvalidOperationException("No se encontró el usuario de la sesión.");

    private async Task<bool> YaSeRegistroAsync() =>
        _contexto.ClaveDeOperacion is Guid clave &&
        await _bitacora.ExisteAsync(clave);

    private async Task<List<TimeOnly>> ListarHorariosAsync()
    {
        var parametro = await _parametros.BuscarAsync(Horarios);

        if (parametro is null || string.IsNullOrWhiteSpace(parametro.Valor))
        {
            return [.. HorariosIniciales];
        }

        return LeerHorarios(parametro.Valor);
    }

    private async Task GuardarHorariosAsync(List<TimeOnly> horarios, string operacion)
    {
        horarios.Sort();
        var valor = UnirHorarios(horarios);
        var anterior = await _parametros.BuscarAsync(Horarios);
        var parametro = new ParametroDelNegocio(Horarios, valor);
        parametro.CambiarValor(valor, Actor);

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            await _parametros.GuardarAsync(parametro);
            await RegistrarBitacoraAsync(
                operacion,
                anterior is null ? null : Serializar(anterior),
                Serializar(parametro));
        });
    }

    private static List<TimeOnly> LeerHorarios(string valor)
    {
        var horarios = new List<TimeOnly>();

        foreach (var parte in valor.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!IntentarLeerHora(parte, out var hora))
            {
                throw new ReglaDeNegocioException(
                    "Escriba la hora en formato de 24 horas, por ejemplo 07:30.",
                    "hora");
            }

            if (!horarios.Contains(hora))
            {
                horarios.Add(hora);
            }
        }

        if (horarios.Count == 0)
        {
            throw new ReglaDeNegocioException(
                "Escriba al menos un horario de salida.",
                "hora");
        }

        horarios.Sort();
        return horarios;
    }

    private static bool IntentarLeerHora(string texto, out TimeOnly hora) =>
        TimeOnly.TryParseExact(
            texto.Trim(),
            FormatosDeHora,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out hora);

    private static string UnirHorarios(IEnumerable<TimeOnly> horarios) =>
        string.Join(
            ",",
            horarios.Select(hora => hora.ToString("HH:mm", CultureInfo.InvariantCulture)));

    private static void ValidarEntero(
        string valor,
        int minimo,
        int maximo,
        string mensaje)
    {
        if (!int.TryParse(
                valor,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var numero) ||
            numero < minimo ||
            numero > maximo)
        {
            throw new ReglaDeNegocioException(mensaje, "valor");
        }
    }

    private static string ValidarMonto(string valor, string mensaje)
    {
        if (!decimal.TryParse(
                valor,
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out var monto) ||
            monto <= 0 ||
            monto > 99999999.99m ||
            decimal.Round(monto, 2) != monto)
        {
            throw new ReglaDeNegocioException(mensaje, "valor");
        }

        return monto.ToString("0.00", CultureInfo.InvariantCulture);
    }

    private async Task RegistrarBitacoraAsync(
        string operacion,
        string? anterior,
        string? nuevo) =>
        await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
            operacion,
            null,
            null,
            anterior,
            nuevo));

    private static string Serializar(ParametroDelNegocio parametro) =>
        JsonSerializer.Serialize(new
        {
            parametro.Nombre,
            parametro.Valor
        });
}
