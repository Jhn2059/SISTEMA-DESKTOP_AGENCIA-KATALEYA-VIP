using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;

namespace Kataleya.Dominio.Entities;

public sealed class UnidadDeSalida
{
    public const int LongitudMaximaRutaDeFoto = 500;

    public UnidadDeSalida(
        int numero,
        Sentido sentido,
        short tipoVehiculoId,
        DateTime fechaHoraSalida,
        Usuario abiertaPor)
        : this(
            0,
            numero,
            null,
            sentido,
            tipoVehiculoId,
            fechaHoraSalida,
            EstadoUnidadDeSalida.Abierta,
            (abiertaPor ?? throw new ArgumentNullException(nameof(abiertaPor))).Id,
            abiertaPor.NombrePersona)
    {
    }

    public UnidadDeSalida(
        int numero,
        long grupoId,
        short tipoVehiculoId,
        DateTime fechaHoraSalida,
        Usuario abiertaPor)
        : this(
            0,
            numero,
            grupoId,
            null,
            tipoVehiculoId,
            fechaHoraSalida,
            EstadoUnidadDeSalida.Abierta,
            (abiertaPor ?? throw new ArgumentNullException(nameof(abiertaPor))).Id,
            abiertaPor.NombrePersona)
    {
    }

    internal UnidadDeSalida(
        long id,
        int numero,
        long? grupoId,
        Sentido? sentido,
        short tipoVehiculoId,
        DateTime fechaHoraSalida,
        EstadoUnidadDeSalida estado,
        int abiertaPorId,
        string abiertaPor,
        int? conductorId = null,
        int? vehiculoId = null,
        int? autorizadaPorId = null,
        DateTime? fechaHoraAutorizacion = null,
        DateTime? fechaHoraSalidaReal = null,
        string? rutaFotoSalida = null,
        DateTime? fechaHoraLlegada = null,
        string? rutaFotoLlegada = null,
        int? pasajerosAlSalir = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(numero);
        ArgumentException.ThrowIfNullOrWhiteSpace(abiertaPor);

        if (grupoId is null && sentido is null)
        {
            throw new ArgumentException(
                "Una unidad regular debe tener sentido.",
                nameof(sentido));
        }

        Id = id;
        Numero = numero;
        GrupoId = grupoId;
        Sentido = sentido;
        TipoVehiculoId = tipoVehiculoId;
        FechaHoraSalida = fechaHoraSalida;
        Estado = estado;
        AbiertaPorId = abiertaPorId;
        AbiertaPor = abiertaPor;
        ConductorId = conductorId;
        VehiculoId = vehiculoId;
        AutorizadaPorId = autorizadaPorId;
        FechaHoraAutorizacion = fechaHoraAutorizacion;
        FechaHoraSalidaReal = fechaHoraSalidaReal;
        RutaFotoSalida = rutaFotoSalida;
        FechaHoraLlegada = fechaHoraLlegada;
        RutaFotoLlegada = rutaFotoLlegada;
        PasajerosAlSalir = pasajerosAlSalir;
    }

    public long Id { get; private set; }

    public int Numero { get; }

    public long? GrupoId { get; }

    public Sentido? Sentido { get; }

    public short TipoVehiculoId { get; }

    public DateTime FechaHoraSalida { get; }

    public EstadoUnidadDeSalida Estado { get; private set; }

    public int AbiertaPorId { get; }

    public string AbiertaPor { get; }

    public int? ConductorId { get; private set; }

    public int? VehiculoId { get; private set; }

    public int? AutorizadaPorId { get; private set; }

    public DateTime? FechaHoraAutorizacion { get; private set; }

    public DateTime? FechaHoraSalidaReal { get; private set; }

    public string? RutaFotoSalida { get; private set; }

    public DateTime? FechaHoraLlegada { get; private set; }

    public string? RutaFotoLlegada { get; private set; }

    public int? PasajerosAlSalir { get; private set; }

    public bool EsDeGrupo => GrupoId is not null;

    /// <summary>Solo se pueden registrar pasajes mientras la salida no se haya autorizado.</summary>
    public bool AdmitePasajes =>
        Estado is EstadoUnidadDeSalida.Abierta or EstadoUnidadDeSalida.ConConductor;

    public bool TieneConductor => ConductorId is not null && VehiculoId is not null;

    public void AsignarId(long id)
    {
        if (Id != 0)
        {
            throw new InvalidOperationException("La unidad de salida ya tiene identificador.");
        }

        Id = id;
    }

    /// <summary>
    /// RN-05 y CDU-27: asigna conductor y vehículo mientras la unidad no haya sido autorizada.
    /// La comprobación de asientos (RN-73) la hace el servicio con el tipo de vehículo.
    /// </summary>
    public void AsignarConductor(Conductor conductor, Vehiculo vehiculo)
    {
        ArgumentNullException.ThrowIfNull(conductor);
        ArgumentNullException.ThrowIfNull(vehiculo);

        if (!AdmitePasajes)
        {
            throw new InvalidOperationException(
                "La salida ya fue autorizada o salió; no se puede cambiar el conductor.");
        }

        if (!conductor.EstaActivo)
        {
            throw new InvalidOperationException("El conductor no está activo.");
        }

        if (!vehiculo.EstaActivo)
        {
            throw new InvalidOperationException("El vehículo no está activo.");
        }

        ConductorId = conductor.Id;
        VehiculoId = vehiculo.Id;
        Estado = EstadoUnidadDeSalida.ConConductor;
    }

    /// <summary>Quita el conductor de una unidad que todavía no se autorizó (cambió su fecha).</summary>
    public void QuitarConductor()
    {
        if (!AdmitePasajes)
        {
            throw new InvalidOperationException(
                "La salida ya fue autorizada o salió; no se puede cambiar el conductor.");
        }

        ConductorId = null;
        VehiculoId = null;
        Estado = EstadoUnidadDeSalida.Abierta;
    }

    /// <summary>CDU-28: solo se autoriza una salida con conductor y vehículo (RN-05).</summary>
    public void Autorizar(Usuario autorizadaPor, DateTime fechaHora)
    {
        ArgumentNullException.ThrowIfNull(autorizadaPor);

        if (!TieneConductor)
        {
            throw new InvalidOperationException(
                "La salida no tiene conductor y vehículo asignados.");
        }

        if (Estado != EstadoUnidadDeSalida.ConConductor)
        {
            throw new InvalidOperationException(
                "Solo se autoriza una salida que tiene conductor y vehículo asignados.");
        }

        Estado = EstadoUnidadDeSalida.Autorizada;
        AutorizadaPorId = autorizadaPor.Id;
        FechaHoraAutorizacion = fechaHora;
    }

    /// <summary>
    /// CDU-29: registra la salida (solo autorizada, RN-05), fija los pasajeros que salen
    /// (RN-04) y pasa la unidad a «EnViaje».
    /// </summary>
    public void RegistrarSalida(DateTime fechaHora, string rutaFoto, int pasajerosQueSalen)
    {
        if (Estado != EstadoUnidadDeSalida.Autorizada)
        {
            throw new InvalidOperationException("La salida no está autorizada.");
        }

        if (string.IsNullOrWhiteSpace(rutaFoto))
        {
            throw new ArgumentException("Falta la foto de la salida.", nameof(rutaFoto));
        }

        if (pasajerosQueSalen < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pasajerosQueSalen));
        }

        Estado = EstadoUnidadDeSalida.EnViaje;
        FechaHoraSalidaReal = fechaHora;
        RutaFotoSalida = rutaFoto.Trim();
        PasajerosAlSalir = pasajerosQueSalen;
    }

    /// <summary>CDU-29: registra la llegada y pasa la unidad a «Llego».</summary>
    public void RegistrarLlegada(DateTime fechaHora, string rutaFoto)
    {
        if (Estado != EstadoUnidadDeSalida.EnViaje)
        {
            throw new InvalidOperationException("La unidad no está en viaje.");
        }

        if (string.IsNullOrWhiteSpace(rutaFoto))
        {
            throw new ArgumentException("Falta la foto de la llegada.", nameof(rutaFoto));
        }

        Estado = EstadoUnidadDeSalida.Llego;
        FechaHoraLlegada = fechaHora;
        RutaFotoLlegada = rutaFoto.Trim();
    }

    /// <summary>
    /// RN-61: la unidad averiada pasa al conductor y vehículo de apoyo y sigue en viaje con
    /// la liquidación a nombre del conductor de apoyo.
    /// </summary>
    public void CambiarAlApoyo(Conductor conductor, Vehiculo vehiculo)
    {
        ArgumentNullException.ThrowIfNull(conductor);
        ArgumentNullException.ThrowIfNull(vehiculo);

        if (Estado is not (EstadoUnidadDeSalida.EnViaje or EstadoUnidadDeSalida.Autorizada))
        {
            throw new InvalidOperationException(
                "Solo se cambia a una unidad de apoyo una salida autorizada o en viaje.");
        }

        if (!conductor.EstaActivo)
        {
            throw new InvalidOperationException("El conductor de apoyo no está activo.");
        }

        if (!vehiculo.EstaActivo)
        {
            throw new InvalidOperationException("El vehículo de apoyo no está activo.");
        }

        ConductorId = conductor.Id;
        VehiculoId = vehiculo.Id;
    }

    /// <summary>RN-60: avería resuelta con carros ajenos: la unidad queda «Perdida».</summary>
    public void MarcarPerdida()
    {
        if (Estado is not (EstadoUnidadDeSalida.EnViaje or EstadoUnidadDeSalida.Autorizada))
        {
            throw new InvalidOperationException(
                "Solo se marca perdida una salida autorizada o en viaje.");
        }

        Estado = EstadoUnidadDeSalida.Perdida;
    }

    /// <summary>RN-01: compara los pasajeros que salen con el mínimo del tipo de vehículo.</summary>
    public bool FaltanPasajeros(int minimo, int pasajerosQueSalen)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minimo);
        return pasajerosQueSalen < minimo;
    }

    public int AsientosQueFaltan(int cantidadDeAsientos, int pasajerosQueSalen)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(cantidadDeAsientos);
        return Math.Max(0, pasajerosQueSalen - cantidadDeAsientos);
    }

    public static UnidadDeSalida Reconstruir(UnidadDeSalidaGuardada guardado)
    {
        ArgumentNullException.ThrowIfNull(guardado);

        return new UnidadDeSalida(
            guardado.Id,
            guardado.Numero,
            guardado.GrupoId,
            guardado.Sentido,
            guardado.TipoVehiculoId,
            guardado.FechaHoraSalida,
            guardado.Estado,
            guardado.AbiertaPorId,
            guardado.AbiertaPor,
            guardado.ConductorId,
            guardado.VehiculoId,
            guardado.AutorizadaPorId,
            guardado.FechaHoraAutorizacion,
            guardado.FechaHoraSalidaReal,
            guardado.RutaFotoSalida,
            guardado.FechaHoraLlegada,
            guardado.RutaFotoLlegada,
            guardado.PasajerosAlSalir);
    }
}
