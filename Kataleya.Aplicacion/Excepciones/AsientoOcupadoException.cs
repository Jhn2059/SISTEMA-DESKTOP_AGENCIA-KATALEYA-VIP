using Kataleya.Contratos;

namespace Kataleya.Aplicacion.Excepciones;

public sealed class AsientoOcupadoException : ReglaDeNegocioException
{
    public AsientoOcupadoException(string mensaje, AsientoOcupado detalle)
        : base(mensaje, "numeroAsiento", "VAL-02")
    {
        Detalle = detalle ?? throw new ArgumentNullException(nameof(detalle));
    }

    public AsientoOcupado Detalle { get; }
}
