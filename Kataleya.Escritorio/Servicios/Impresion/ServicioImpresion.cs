using Kataleya.Cliente;
using Kataleya.Contratos;

namespace Kataleya.Escritorio.Servicios.Impresion;

/// <summary>
/// Imprime el boleto en la impresora de etiquetas de la laptop (CDU-05) y lo anota en la Web API:
/// la primera impresión (POST …/impresiones), una reimpresión (POST …/reimpresiones, sin consumir
/// numeración) o la falla (POST …/fallas), que deja el pasaje como «Boleto por imprimir».
/// </summary>
public sealed class ServicioImpresion : IImpresionDeBoletos
{
    private readonly IImpresora _impresora;
    private readonly ClienteApi _cliente;

    public ServicioImpresion(IImpresora impresora, ClienteApi cliente)
    {
        _impresora = impresora ?? throw new ArgumentNullException(nameof(impresora));
        _cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
    }

    public IReadOnlyList<string> ListarImpresoras() => _impresora.ListarImpresoras();

    public Task<ResultadoDeImpresion> ImprimirBoletoAsync(DatosDePasaje pasaje)
    {
        ArgumentNullException.ThrowIfNull(pasaje);
        var configuracion = ConfiguracionDeImpresora.Leer();
        return ImprimirAsync(pasaje.Boleto, BoletoEscPos.DelPasaje(pasaje, configuracion), configuracion, false);
    }

    public Task<ResultadoDeImpresion> ImprimirBoletoDelGrupoAsync(DatosDeGrupo grupo, bool conIntegrantes)
    {
        ArgumentNullException.ThrowIfNull(grupo);
        var configuracion = ConfiguracionDeImpresora.Leer();
        return ImprimirAsync(
            grupo.Boleto,
            BoletoEscPos.DelGrupo(grupo, conIntegrantes, configuracion),
            configuracion,
            conIntegrantes);
    }

    public async Task<ResultadoDeImpresion> ImprimirPruebaAsync(ConfiguracionDeImpresora configuracion)
    {
        ArgumentNullException.ThrowIfNull(configuracion);
        var estado = await EnviarAsync(
            configuracion.NombreImpresora,
            BoletoEscPos.DePrueba(configuracion.NombreImpresora, configuracion));

        return estado switch
        {
            EstadoImpresora.Impreso => new(estado, "La impresora está lista."),
            EstadoImpresora.NoConfigurada => new(estado, "Elija la impresora de etiquetas."),
            EstadoImpresora.SinPapel => new(estado, "La impresora no tiene papel. Cambie el rollo y vuelva a pulsar «Imprimir prueba»."),
            _ => new(estado, "La impresora no responde. Revísela y vuelva a pulsar «Imprimir prueba».")
        };
    }

    private async Task<ResultadoDeImpresion> ImprimirAsync(
        DatosDeBoleto? boleto,
        byte[] datos,
        ConfiguracionDeImpresora configuracion,
        bool conIntegrantes)
    {
        if (boleto is null)
        {
            return new(EstadoImpresora.NoResponde, "El pasaje aún no tiene boleto emitido. Complete el pago para generarlo.");
        }

        var estado = await EnviarAsync(configuracion.NombreImpresora, datos);

        try
        {
            if (estado == EstadoImpresora.Impreso)
            {
                // La primera impresión se anota en el boleto; las demás son reimpresiones.
                if (boleto.FechaHoraImpresion is null && !conIntegrantes)
                {
                    await _cliente.RegistrarImpresionAsync(boleto.Serie, boleto.Correlativo);
                    boleto.FechaHoraImpresion = DateTime.Now;
                }
                else
                {
                    await _cliente.RegistrarReimpresionAsync(boleto.Serie, boleto.Correlativo, conIntegrantes);
                }
            }
            else
            {
                await _cliente.RegistrarFallaDeImpresionAsync(boleto.Serie, boleto.Correlativo, Describir(estado));
            }
        }
        catch
        {
            // Sin conexión: el boleto ya salió (o no); la anotación no debe tapar el resultado.
        }

        return estado switch
        {
            EstadoImpresora.Impreso => new(estado, $"Boleto N.º {boleto.Numero} enviado a la impresora."),
            EstadoImpresora.NoConfigurada => new(
                estado,
                "No hay una impresora de etiquetas elegida. Elíjala en Configuración › Equipo e imprima el boleto desde el detalle del pasaje."),
            EstadoImpresora.SinPapel => new(estado, "La impresora no tiene papel."),
            _ => new(estado, "La impresora no responde.")
        };
    }

    private async Task<EstadoImpresora> EnviarAsync(string nombreImpresora, byte[] datos)
    {
        if (string.IsNullOrWhiteSpace(nombreImpresora))
        {
            return EstadoImpresora.NoConfigurada;
        }

        try
        {
            return await _impresora.EnviarAsync(nombreImpresora, datos);
        }
        catch
        {
            return EstadoImpresora.NoResponde;
        }
    }

    private static string Describir(EstadoImpresora estado) => estado switch
    {
        EstadoImpresora.SinPapel => "La impresora no tiene papel.",
        EstadoImpresora.NoConfigurada => "No hay una impresora de etiquetas elegida.",
        _ => "La impresora no responde."
    };
}
