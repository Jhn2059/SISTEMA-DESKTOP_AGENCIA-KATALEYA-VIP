using Kataleya.Dominio.DataObjects;

namespace Kataleya.Dominio.Entities;

public sealed class Destino
{
    public Destino(short id, string nombre, short orden)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nombre);

        Id = id;
        Nombre = nombre.Trim();
        Orden = orden;
    }

    public short Id { get; }

    public string Nombre { get; }

    public short Orden { get; }

    public static Destino Reconstruir(DestinoGuardado guardado)
    {
        ArgumentNullException.ThrowIfNull(guardado);

        return new Destino(guardado.Id, guardado.Nombre, guardado.Orden);
    }
}
