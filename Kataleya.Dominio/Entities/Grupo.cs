using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.ValueObjects;

namespace Kataleya.Dominio.Entities;

public sealed class Grupo
{
    public const int MinimoDeIntegrantes = 2;
    public const int LongitudMaximaTelefono = 12;

    private readonly List<UnidadDeSalida> _unidades = [];
    private readonly List<Pasaje> _pasajes = [];
    private readonly List<Pago> _pagos = [];

    public Grupo(
        string codigo,
        string? telefonoContacto,
        decimal precioAcordado,
        DatosDelViaje viaje,
        string lugarDeRecojo,
        Usuario creadoPor,
        DateTime fechaRegistro,
        Guid? claveDeOperacion = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);

        Codigo = codigo.Trim();
        TelefonoContacto = string.IsNullOrWhiteSpace(telefonoContacto)
            ? null
            : telefonoContacto.Trim();
        PrecioAcordado = precioAcordado;
        Viaje = (viaje ?? throw new ArgumentNullException(nameof(viaje))).Normalizar();
        LugarDeRecojo = lugarDeRecojo?.Trim() ?? string.Empty;
        CreadoPorId = (creadoPor ?? throw new ArgumentNullException(nameof(creadoPor))).Id;
        CreadoPor = creadoPor.NombrePersona;
        FechaRegistro = fechaRegistro;
        ClaveDeOperacion = claveDeOperacion;
    }

    public long Id { get; private set; }

    public string Codigo { get; }

    public string? TelefonoContacto { get; }

    public decimal PrecioAcordado { get; }

    public DatosDelViaje Viaje { get; }

    public string Origen => Viaje.Origen;

    public string Destino => Viaje.Destino;

    public string LugarDeRecojo { get; }

    public DateTime FechaHoraSalida => Viaje.FechaHoraSalida;

    public DateTime FechaRegistro { get; }

    public int CreadoPorId { get; }

    public string CreadoPor { get; }

    public Guid? ClaveDeOperacion { get; }

    public IReadOnlyList<UnidadDeSalida> Unidades => _unidades;

    public IReadOnlyList<Pasaje> Pasajes => _pasajes;

    public IReadOnlyList<Pago> Pagos => _pagos;

    public string? Responsable =>
        _pasajes.FirstOrDefault(pasaje => pasaje.EsResponsable)?.NombrePasajero;

    public decimal Pagado => _pagos.Sum(pago =>
        pago.Tipo == TipoDeMovimiento.Devolucion ? -pago.Monto : pago.Monto);

    /// <summary>
    /// Un grupo no se anula: se cancela completo. Se guarda como «Anulado» en cada pasaje, para no
    /// cambiar la base, y se muestra «Cancelado».
    /// </summary>
    public bool EstaCancelado =>
        _pasajes.Count > 0 && _pasajes.All(pasaje => pasaje.Estado == EstadoPasaje.Anulado);

    public decimal Saldo => EstaCancelado ? 0 : Math.Max(0, PrecioAcordado - Pagado);

    public EstadoPasaje Estado =>
        EstaCancelado
            ? EstadoPasaje.Anulado
            : Pagado >= PrecioAcordado
            ? EstadoPasaje.Pagado
            : Pagado > 0
                ? EstadoPasaje.ReservadoConAdelanto
                : EstadoPasaje.Reservado;

    public void AsignarId(long id)
    {
        if (Id != 0)
        {
            throw new InvalidOperationException("El grupo ya tiene identificador.");
        }

        Id = id;
    }

    public void AgregarUnidad(UnidadDeSalida unidad)
    {
        ArgumentNullException.ThrowIfNull(unidad);
        _unidades.Add(unidad);
    }

    public void AgregarPasaje(Pasaje pasaje)
    {
        ArgumentNullException.ThrowIfNull(pasaje);
        _pasajes.Add(pasaje);
    }

    public void AgregarPago(Pago pago)
    {
        ArgumentNullException.ThrowIfNull(pago);

        if (pago.Id != 0 && _pagos.Any(existente => existente.Id == pago.Id))
        {
            return;
        }

        _pagos.Add(pago);

        foreach (var pasaje in _pasajes)
        {
            pasaje.AgregarPago(pago);
        }
    }

    public List<ErrorDeCampo> Validar()
    {
        var errores = new List<ErrorDeCampo>();

        if (PrecioAcordado <= 0)
        {
            errores.Add(new ErrorDeCampo("precioAcordado", "El precio acordado debe ser mayor que cero."));
        }
        else if (decimal.Round(PrecioAcordado, 2) != PrecioAcordado)
        {
            errores.Add(new ErrorDeCampo("precioAcordado", "El precio acordado solo puede tener dos decimales."));
        }

        if (!string.IsNullOrWhiteSpace(TelefonoContacto) &&
            (TelefonoContacto.Length != 9 ||
             !TelefonoContacto.All(char.IsDigit) ||
             !TelefonoContacto.StartsWith("9", StringComparison.Ordinal)))
        {
            errores.Add(new ErrorDeCampo("telefonoContacto", "El celular debe tener 9 dígitos y empezar con 9."));
        }

        AgregarErroresDelViaje(errores);

        if (_pasajes.Count < MinimoDeIntegrantes)
        {
            errores.Add(new ErrorDeCampo("integrantes", "Un grupo tiene al menos dos integrantes."));
        }

        if (_pasajes.Count(pasaje => pasaje.EsResponsable) != 1)
        {
            errores.Add(new ErrorDeCampo("responsable", "Marque un único responsable del grupo."));
        }

        if (_unidades.Count == 0)
        {
            errores.Add(new ErrorDeCampo("tiposDeVehiculo", "Elija al menos una unidad para el grupo."));
        }

        return errores;
    }

    private void AgregarErroresDelViaje(List<ErrorDeCampo> errores)
    {
        if (string.IsNullOrWhiteSpace(Origen))
        {
            errores.Add(new ErrorDeCampo("origen", "Escriba el origen."));
        }
        else if (Origen.Length > DatosDelViaje.LongitudMaximaOrigenDestino)
        {
            errores.Add(new ErrorDeCampo("origen", $"El origen no puede superar los {DatosDelViaje.LongitudMaximaOrigenDestino} caracteres."));
        }

        if (string.IsNullOrWhiteSpace(Destino))
        {
            errores.Add(new ErrorDeCampo("destino", "Escriba el destino."));
        }
        else if (Destino.Length > DatosDelViaje.LongitudMaximaOrigenDestino)
        {
            errores.Add(new ErrorDeCampo("destino", $"El destino no puede superar los {DatosDelViaje.LongitudMaximaOrigenDestino} caracteres."));
        }

        if (DatosDelViaje.SonElMismoLugar(Origen, Destino))
        {
            errores.Add(new ErrorDeCampo("destino", "El origen y el destino no pueden ser el mismo lugar."));
        }

        if (string.IsNullOrWhiteSpace(LugarDeRecojo))
        {
            errores.Add(new ErrorDeCampo("lugarDeRecojo", "Escriba el lugar de recojo."));
        }
        else if (LugarDeRecojo.Length > DatosDelViaje.LongitudMaximaLugarDeRecojo)
        {
            errores.Add(new ErrorDeCampo("lugarDeRecojo", $"El lugar de recojo no puede superar los {DatosDelViaje.LongitudMaximaLugarDeRecojo} caracteres."));
        }
    }

    public static Grupo Reconstruir(GrupoGuardado guardado)
    {
        ArgumentNullException.ThrowIfNull(guardado);

        var grupo = new Grupo(
            guardado.Codigo,
            guardado.TelefonoContacto,
            guardado.PrecioAcordado,
            new DatosDelViaje(
                guardado.Origen,
                guardado.Destino,
                guardado.FechaHoraSalida),
            guardado.LugarDeRecojo,
            Usuario.Reconstruir(new UsuarioGuardado(
                guardado.CreadoPorId,
                guardado.CreadoPor,
                guardado.CreadoPor,
                string.Empty,
                string.Empty,
                false,
                new RolGuardado(0, "Desconocido"),
                new SedeGuardada(0, "Desconocida"),
                EstadoCuenta.Activa,
                0,
                null)),
            guardado.FechaRegistro,
            guardado.ClaveDeOperacion);

        grupo.AsignarId(guardado.Id);
        return grupo;
    }
}
