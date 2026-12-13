using Microsoft.Extensions.DependencyInjection;

namespace Kataleya.Movil.Servicios;

/// <summary>Acceso a los servicios desde las barras superior e inferior, que se crean en el XAML.</summary>
public static class ServiciosMovil
{
    public static IServiceProvider? Proveedor { get; set; }

    public static T Obtener<T>() where T : notnull =>
        (Proveedor ?? throw new InvalidOperationException("La aplicación todavía no inició."))
            .GetRequiredService<T>();
}
