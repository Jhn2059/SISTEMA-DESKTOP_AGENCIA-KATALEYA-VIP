using Kataleya.Cliente;

namespace Kataleya.Pruebas;

/// <summary>CDU-15 A11: aviso a las 7 h 30 min sin uso y cierre a las 8 horas.</summary>
public sealed class TiempoSinUsoPruebas
{
    private static readonly DateTime Inicio = new(2026, 12, 27, 13, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Avisa_una_vez_y_despues_cierra()
    {
        var tiempo = Nuevo();

        Assert.Equal(AccionPorFaltaDeUso.Ninguna, tiempo.Revisar(Inicio.AddHours(7)));
        Assert.Equal(AccionPorFaltaDeUso.Avisar, tiempo.Revisar(Inicio.AddHours(7.5)));
        Assert.Equal(AccionPorFaltaDeUso.Ninguna, tiempo.Revisar(Inicio.AddHours(7.6)));
        Assert.Equal(AccionPorFaltaDeUso.Cerrar, tiempo.Revisar(Inicio.AddHours(8)));
    }

    [Fact]
    public void El_uso_vuelve_a_contar_las_ocho_horas()
    {
        var tiempo = Nuevo();
        tiempo.AnotarUso(Inicio.AddHours(5));

        Assert.Equal(AccionPorFaltaDeUso.Ninguna, tiempo.Revisar(Inicio.AddHours(12)));
        Assert.Equal(AccionPorFaltaDeUso.Avisar, tiempo.Revisar(Inicio.AddHours(12.5)));
    }

    [Fact]
    public void Despues_del_aviso_solo_seguir_conectado_mantiene_la_sesion()
    {
        var tiempo = Nuevo();
        tiempo.Revisar(Inicio.AddHours(7.5));
        tiempo.AnotarUso(Inicio.AddHours(7.7));
        Assert.Equal(AccionPorFaltaDeUso.Cerrar, tiempo.Revisar(Inicio.AddHours(8)));

        tiempo.Reiniciar(Inicio.AddHours(8));
        Assert.Equal(AccionPorFaltaDeUso.Ninguna, tiempo.Revisar(Inicio.AddHours(9)));
    }

    [Fact]
    public void Un_clic_al_despertar_el_equipo_no_salva_la_sesion_vencida()
    {
        var tiempo = Nuevo();
        tiempo.AnotarUso(Inicio.AddHours(10));

        Assert.Equal(AccionPorFaltaDeUso.Cerrar, tiempo.Revisar(Inicio.AddHours(10)));
    }

    private static TiempoSinUso Nuevo()
    {
        var tiempo = new TiempoSinUso();
        tiempo.Reiniciar(Inicio);
        return tiempo;
    }
}
