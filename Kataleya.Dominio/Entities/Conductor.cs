using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;

namespace Kataleya.Dominio.Entities;

public sealed class Conductor
{
    public const int DiasDeAvisoDeLicencia = 30;

    public Conductor(
        string nombreCompleto,
        TipoDocumento tipoDocumento,
        string numeroDocumento,
        string telefono,
        TipoDeConductor tipo,
        string licenciaNumero,
        string licenciaCategoria,
        DateOnly licenciaVencimiento,
        DateOnly? contratoHasta = null,
        int? vehiculoId = null)
    {
        NombreCompleto = NormalizarTexto(nombreCompleto, "Escriba el nombre del conductor.", 100);
        TipoDocumento = tipoDocumento;
        NumeroDocumento = NormalizarDocumento(tipoDocumento, numeroDocumento);
        Telefono = NormalizarTelefono(telefono);
        Tipo = tipo;
        Estado = EstadoConductor.Activo;
        LicenciaNumero = NormalizarTexto(licenciaNumero, "Escriba el número de licencia.", 12);
        LicenciaCategoria = NormalizarTexto(licenciaCategoria, "Escriba la categoría de la licencia.", 10);
        LicenciaVencimiento = licenciaVencimiento;
        ContratoHasta = contratoHasta;
        VehiculoId = vehiculoId;
    }

    internal Conductor(ConductorGuardado guardado)
    {
        ArgumentNullException.ThrowIfNull(guardado);

        Id = guardado.Id;
        NombreCompleto = guardado.NombreCompleto;
        TipoDocumento = guardado.TipoDocumento;
        NumeroDocumento = guardado.NumeroDocumento;
        Telefono = guardado.Telefono;
        Tipo = guardado.Tipo;
        Estado = guardado.Estado;
        LicenciaNumero = guardado.LicenciaNumero;
        LicenciaCategoria = guardado.LicenciaCategoria;
        LicenciaVencimiento = guardado.LicenciaVencimiento;
        ContratoHasta = guardado.ContratoHasta;
        FinSuspension = guardado.FinSuspension;
        VehiculoId = guardado.VehiculoId;
        UsuarioId = guardado.UsuarioId;
    }

    public int Id { get; private set; }

    public string NombreCompleto { get; private set; }

    public TipoDocumento TipoDocumento { get; private set; }

    public string NumeroDocumento { get; private set; }

    public string Telefono { get; private set; }

    public TipoDeConductor Tipo { get; private set; }

    public EstadoConductor Estado { get; private set; }

    public string LicenciaNumero { get; private set; }

    public string LicenciaCategoria { get; private set; }

    public DateOnly LicenciaVencimiento { get; private set; }

    public DateOnly? ContratoHasta { get; private set; }

    public DateOnly? FinSuspension { get; private set; }

    public int? VehiculoId { get; private set; }

    public int? UsuarioId { get; private set; }

    public bool EstaActivo => Estado == EstadoConductor.Activo;

    public void AsignarId(int id)
    {
        if (Id != 0)
        {
            throw new InvalidOperationException("El conductor ya tiene identificador.");
        }

        Id = id;
    }

    /// <summary>RN-77: suspendido mientras la fecha de fin no haya pasado.</summary>
    public bool EstaSuspendido(DateOnly hoy) =>
        Estado == EstadoConductor.Suspendido &&
        (FinSuspension is null || FinSuspension.Value >= hoy);

    /// <summary>RN-79: la licencia vence en 30 días o menos (o ya venció).</summary>
    public bool LicenciaPorVencer(DateOnly hoy) =>
        Estado != EstadoConductor.Retirado &&
        LicenciaVencimiento <= hoy.AddDays(DiasDeAvisoDeLicencia);

    public void Editar(
        string nombreCompleto,
        TipoDocumento tipoDocumento,
        string numeroDocumento,
        string telefono,
        TipoDeConductor tipo,
        string licenciaNumero,
        string licenciaCategoria,
        DateOnly licenciaVencimiento,
        DateOnly? contratoHasta,
        int? vehiculoId)
    {
        NombreCompleto = NormalizarTexto(nombreCompleto, "Escriba el nombre del conductor.", 100);
        TipoDocumento = tipoDocumento;
        NumeroDocumento = NormalizarDocumento(tipoDocumento, numeroDocumento);
        Telefono = NormalizarTelefono(telefono);
        Tipo = tipo;
        LicenciaNumero = NormalizarTexto(licenciaNumero, "Escriba el número de licencia.", 12);
        LicenciaCategoria = NormalizarTexto(licenciaCategoria, "Escriba la categoría de la licencia.", 10);
        LicenciaVencimiento = licenciaVencimiento;
        ContratoHasta = contratoHasta;
        VehiculoId = vehiculoId;
    }

    public void Suspender(DateOnly hasta)
    {
        Estado = EstadoConductor.Suspendido;
        FinSuspension = hasta;
    }

    /// <summary>Al pasar la fecha de fin, el suspendido vuelve a estar activo. Dice si cambió.</summary>
    public bool LevantarSuspensionVencida(DateOnly hoy)
    {
        if (Estado != EstadoConductor.Suspendido || EstaSuspendido(hoy))
        {
            return false;
        }

        Estado = EstadoConductor.Activo;
        FinSuspension = null;
        return true;
    }

    public void Retirar()
    {
        Estado = EstadoConductor.Retirado;
    }

    public void Reincorporar()
    {
        if (Estado != EstadoConductor.Retirado)
        {
            throw new InvalidOperationException("El conductor no está retirado.");
        }

        Estado = EstadoConductor.Activo;
        FinSuspension = null;
    }

    public void VincularCuenta(int usuarioId)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(usuarioId);

        if (UsuarioId is int actual && actual != usuarioId)
        {
            throw new InvalidOperationException("El conductor ya tiene otra cuenta vinculada.");
        }

        UsuarioId = usuarioId;
    }

    public void DesvincularCuenta() => UsuarioId = null;

    private static string NormalizarTexto(string? valor, string mensaje, int maximo)
    {
        var texto = valor?.Trim() ?? string.Empty;

        if (texto.Length == 0)
        {
            throw new ArgumentException(mensaje);
        }

        if (texto.Length > maximo)
        {
            throw new ArgumentException($"No puede superar los {maximo} caracteres.");
        }

        return texto;
    }

    private static string NormalizarDocumento(TipoDocumento tipo, string? valor)
    {
        var documento = valor?.Trim() ?? string.Empty;

        if (tipo == TipoDocumento.DNI)
        {
            if (documento.Length != 8 || !documento.All(char.IsDigit))
            {
                throw new ArgumentException("El DNI debe tener 8 dígitos.");
            }
        }
        else if (documento.Length == 0 || documento.Length > 12)
        {
            throw new ArgumentException("El documento debe tener hasta 12 caracteres.");
        }

        return documento;
    }

    private static string NormalizarTelefono(string? valor)
    {
        var telefono = valor?.Trim() ?? string.Empty;

        if (telefono.Length != 9 || !telefono.All(char.IsDigit))
        {
            throw new ArgumentException("El teléfono debe tener 9 dígitos.");
        }

        return telefono;
    }

    public static Conductor Reconstruir(ConductorGuardado guardado) => new(guardado);
}
