namespace Kataleya.Contratos.Configuracion;

public sealed class DatosDeTipoDeVehiculo
{
    public short Id { get; set; }

    public string Nombre { get; set; } = string.Empty;

    public int CantidadDeAsientos { get; set; }

    public string? Distribucion { get; set; }
}
