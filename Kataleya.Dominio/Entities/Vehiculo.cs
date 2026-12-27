using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;

namespace Kataleya.Dominio.Entities;

public sealed class Vehiculo
{
    public const int LongitudMaximaDePlaca = 8;

    public Vehiculo(string placa, short tipoVehiculoId, TitularDelVehiculo titular)
    {
        Placa = NormalizarPlaca(placa);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(tipoVehiculoId);
        TipoVehiculoId = tipoVehiculoId;
        Titular = titular;
        Estado = EstadoVehiculo.Activo;
    }

    internal Vehiculo(
        int id,
        string placa,
        short tipoVehiculoId,
        TitularDelVehiculo titular,
        EstadoVehiculo estado)
    {
        Id = id;
        Placa = placa;
        TipoVehiculoId = tipoVehiculoId;
        Titular = titular;
        Estado = estado;
    }

    public int Id { get; private set; }

    public string Placa { get; private set; }

    public short TipoVehiculoId { get; private set; }

    public TitularDelVehiculo Titular { get; private set; }

    public EstadoVehiculo Estado { get; private set; }

    public bool EstaActivo => Estado == EstadoVehiculo.Activo;

    public void AsignarId(int id)
    {
        if (Id != 0)
        {
            throw new InvalidOperationException("El vehículo ya tiene identificador.");
        }

        Id = id;
    }

    public void Editar(string placa, short tipoVehiculoId, TitularDelVehiculo titular)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(tipoVehiculoId);
        Placa = NormalizarPlaca(placa);
        TipoVehiculoId = tipoVehiculoId;
        Titular = titular;
    }

    public void DarDeBaja() => Estado = EstadoVehiculo.Inactivo;

    public static string NormalizarPlaca(string? placa)
    {
        var valor = placa?.Trim().ToUpperInvariant() ?? string.Empty;

        if (valor.Length == 0)
        {
            throw new ArgumentException("Escriba la placa del vehículo.", nameof(placa));
        }

        if (valor.Length > LongitudMaximaDePlaca)
        {
            throw new ArgumentException(
                $"La placa no puede superar los {LongitudMaximaDePlaca} caracteres.",
                nameof(placa));
        }

        return valor;
    }

    public static Vehiculo Reconstruir(VehiculoGuardado guardado)
    {
        ArgumentNullException.ThrowIfNull(guardado);

        return new Vehiculo(
            guardado.Id,
            guardado.Placa,
            guardado.TipoVehiculoId,
            guardado.Titular,
            guardado.Estado);
    }
}
