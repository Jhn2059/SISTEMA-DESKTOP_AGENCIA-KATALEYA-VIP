using Kataleya.Dominio.Entities;

namespace Kataleya.Aplicacion;

public sealed class ContextoDeOperacion
{
    public Guid? ClaveDeOperacion { get; set; }

    public Usuario Usuario { get; set; } = null!;
}
