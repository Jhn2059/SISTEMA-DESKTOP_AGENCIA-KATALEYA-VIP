namespace Kataleya.Escritorio.Features.PanelPrincipal;

public sealed class FilaDeHorario
{
    public string Hora { get; init; } = string.Empty;

    public string Periodo { get; init; } = string.Empty;

    public string OcupacionTexto { get; init; } = string.Empty;

    public double Ocupacion { get; init; }

    public bool EsGrupo { get; init; }

    public int Pasajes { get; init; }

    public int Pagados { get; init; }

    public int Reservados { get; init; }

    public int ConAdelanto { get; init; }

    public bool EsAlterna { get; init; }

    // Barra de ocupación de 120 px (diseño IU-P02); los grupos no llevan barra.
    public double AnchoDeBarra => Math.Clamp(Ocupacion, 0, 1) * 120;

    public bool MostrarBarra => !EsGrupo;

    public bool NoEsGrupo => !EsGrupo;
}
