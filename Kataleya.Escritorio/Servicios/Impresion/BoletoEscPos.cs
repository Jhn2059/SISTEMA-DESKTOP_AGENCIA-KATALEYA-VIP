using System.Globalization;
using System.Reflection;
using System.Text;
using Kataleya.Contratos;
using Kataleya.Dominio.Enums;

namespace Kataleya.Escritorio.Servicios.Impresion;

/// <summary>
/// Arma el boleto de viaje en ESC/POS, según «07 Especificación — Boleto de viaje» (Penpot)
/// y la ERS 3.1.1.4: logo en blanco y negro (GS v 0), fuente A para todo, negrita (ESC E) para
/// pasajero, destino, asiento e importe, y fuente B (ESC M) para las leyendas.
/// </summary>
public sealed class BoletoEscPos
{
    private const string RazonSocial = "EMPRESA TURISMO VIP KATALEYA SV E.I.R.L.";
    private const string Ruc = "RUC 20614980002";
    private static readonly string[] Leyendas =
    [
        "Todo pasajero que no se presente a la hora indicada perderá su pasaje.",
        "Todo pasajero tendrá derecho a 12 kg de equipaje."
    ];

    private static readonly CultureInfo Peru = new("es-PE");
    private static readonly Encoding Codificacion;
    private static readonly byte[]? Logo = CargarLogo();

    private readonly List<byte> _bytes = [];
    private readonly int _ancho;
    private readonly int _anchoPequeno;
    private string? _numero;

    static BoletoEscPos()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Codificacion = Encoding.GetEncoding(850);
    }

    private BoletoEscPos(ConfiguracionDeImpresora configuracion)
    {
        _ancho = configuracion.CaracteresPorLinea;
        _anchoPequeno = configuracion.CaracteresPorLineaPequena;
        Comando(0x1B, 0x40);       // ESC @: reinicia la impresora
        Comando(0x1B, 0x74, 0x02); // ESC t 2: página de códigos PC850 (tildes, ñ, «», º)
    }

    public static byte[] DelPasaje(DatosDePasaje pasaje, ConfiguracionDeImpresora configuracion)
    {
        ArgumentNullException.ThrowIfNull(pasaje);
        var boleto = new BoletoEscPos(configuracion);
        boleto.Encabezado(pasaje.Boleto);

        boleto.Linea($"Emisión: {Fecha(pasaje.Boleto?.FechaEmision ?? pasaje.FechaVenta)}");
        boleto.Negrita($"Pasajero: {pasaje.NombrePasajero.ToUpper(Peru)}");
        boleto.Linea($"Doc.: {Documento(pasaje.TipoDocumento, pasaje.NumeroDocumento)}");
        if (!string.IsNullOrWhiteSpace(pasaje.Celular))
        {
            boleto.Linea($"Tel.: {pasaje.Celular.Trim()}");
        }

        boleto.Linea($"Origen: {pasaje.Origen}");
        boleto.Negrita($"Destino: {pasaje.Destino}");
        boleto.Linea($"Salida: {Salida(pasaje.FechaHoraSalida)}");
        boleto.Negrita(pasaje.NumeroAsiento is { } asiento
            ? $"Asiento: N.º {asiento}"
            : $"Asiento: Grupo {pasaje.CodigoDeGrupo}");
        boleto.Linea($"Medio de pago: {MedioDePago(pasaje.Pagos)}");
        boleto.Linea($"Emisor: {pasaje.Emisor}");
        boleto.Raya();
        boleto.Negrita($"IMPORTE: {Soles(pasaje.Importe)}");
        boleto.Linea(NumeroEnLetras.Soles(pasaje.Importe));
        boleto.Pie();
        return boleto.Terminar();
    }

    /// <summary>
    /// Un grupo tiene un solo boleto, a nombre del responsable. Con <paramref name="conIntegrantes"/>,
    /// el mismo boleto lleva la lista de nombres (primero el responsable, el único en negrita).
    /// </summary>
    public static byte[] DelGrupo(DatosDeGrupo grupo, bool conIntegrantes, ConfiguracionDeImpresora configuracion)
    {
        ArgumentNullException.ThrowIfNull(grupo);
        var integrantes = grupo.Pasajes
            .Where(pasaje => pasaje.Estado != "Anulado")
            .OrderByDescending(pasaje => pasaje.EsResponsable)
            .ToList();
        var responsable = integrantes.FirstOrDefault(pasaje => pasaje.EsResponsable) ?? integrantes.FirstOrDefault();
        var telefono = !string.IsNullOrWhiteSpace(grupo.TelefonoContacto)
            ? grupo.TelefonoContacto.Trim()
            : responsable?.Celular?.Trim();
        var pagos = grupo.Pagos.Count > 0 ? grupo.Pagos : integrantes.SelectMany(pasaje => pasaje.Pagos).ToList();

        var boleto = new BoletoEscPos(configuracion);
        boleto.Encabezado(grupo.Boleto);
        boleto.Linea($"Emisión: {Fecha(grupo.Boleto?.FechaEmision ?? responsable?.FechaVenta ?? DateTime.Now)}");

        if (conIntegrantes)
        {
            boleto.Linea($"Grupo: {grupo.Codigo}");
            boleto.Linea($"Origen: {grupo.Origen}");
            boleto.Negrita($"Destino: {grupo.Destino}");
            boleto.Linea($"Salida: {Salida(grupo.FechaHoraSalida)}");
            boleto.Avance();
            boleto.Linea($"Pasajeros: {integrantes.Count}");

            for (var i = 0; i < integrantes.Count; i++)
            {
                var integrante = integrantes[i];
                var nombre = $"{i + 1}. {integrante.NombrePasajero.ToUpper(Peru)}";
                if (integrante == responsable)
                {
                    boleto.Negrita(nombre);
                    boleto.Linea("   Responsable");
                    if (!string.IsNullOrWhiteSpace(telefono))
                    {
                        boleto.Linea($"   Tel.: {telefono}");
                    }
                }
                else
                {
                    boleto.Linea(nombre);
                }
            }

            boleto.Avance();
        }
        else
        {
            boleto.Negrita($"Responsable: {(responsable?.NombrePasajero ?? grupo.Responsable ?? string.Empty).ToUpper(Peru)}");
            if (responsable is not null)
            {
                boleto.Linea($"Doc.: {Documento(responsable.TipoDocumento, responsable.NumeroDocumento)}");
            }

            if (!string.IsNullOrWhiteSpace(telefono))
            {
                boleto.Linea($"Tel.: {telefono}");
            }

            boleto.Linea($"Pasajeros: {integrantes.Count}");
            boleto.Linea($"Origen: {grupo.Origen}");
            boleto.Negrita($"Destino: {grupo.Destino}");
            boleto.Linea($"Salida: {Salida(grupo.FechaHoraSalida)}");
            boleto.Negrita($"Asiento: Grupo {grupo.Codigo}");
        }

        boleto.Linea($"Medio de pago: {MedioDePago(pagos)}");
        boleto.Linea($"Emisor: {responsable?.Emisor ?? grupo.Boleto?.EmitidoPor ?? string.Empty}");
        boleto.Raya();
        boleto.Negrita($"IMPORTE DEL GRUPO: {Soles(grupo.PrecioAcordado)}");
        boleto.Linea(NumeroEnLetras.Soles(grupo.PrecioAcordado));
        boleto.Pie();
        return boleto.Terminar();
    }

    /// <summary>Etiqueta de prueba de «Equipo» (CDU-21): logo, negrita y fuente pequeña.</summary>
    public static byte[] DePrueba(string nombreImpresora, ConfiguracionDeImpresora configuracion)
    {
        var boleto = new BoletoEscPos(configuracion);
        boleto.ImprimirLogo();
        boleto.Centrado(["PRUEBA DE IMPRESIÓN"]);
        boleto.Raya();
        boleto.Linea($"Impresora: {nombreImpresora}");
        boleto.Linea($"Papel: {(configuracion.AnchoDePapel == AnchoDePapel.Mm80 ? "80" : "57")} mm");
        boleto.Linea($"Fecha: {Fecha(DateTime.Now)}");
        boleto.Negrita("Texto en negrita: ñ á é í ó ú");
        boleto.Pequena("Texto pequeño (fuente B): «Uniendo a las familias peruanas».");
        boleto.Raya();
        return boleto.Terminar();
    }

    private void Encabezado(DatosDeBoleto? datos)
    {
        ImprimirLogo();
        Centrado(Ajustar(RazonSocial, _ancho));
        Centrado([Ruc]);
        Linea("Huancayo: Ancash y Ferrocarril");
        Linea("  (frente a Ataco)");
        Linea("Ica: Terminal Ormeño");
        Linea("  (Jr. Lambayeque)");
        Raya();
        _numero = datos?.Numero;
        Centrado(["BOLETO DE VIAJE", datos?.Numero ?? string.Empty]);
        Raya();
    }

    private void Pie()
    {
        Raya();
        Linea("Copia: pasajero");
        foreach (var leyenda in Leyendas)
        {
            Pequena(leyenda);
        }

        Avance();
        Centrado(["Uniendo a las familias peruanas", "Ica - Hyo. - viceversa"]);
        CodigoDeBarras();
    }

    /// <summary>
    /// IH-T07: el número del boleto como código de barras CODE128 (GS k 73), para buscar el
    /// pasaje. El módulo se ajusta al ancho del papel: 12 puntos por carácter de la fuente A.
    /// </summary>
    private void CodigoDeBarras()
    {
        if (string.IsNullOrWhiteSpace(_numero))
        {
            return;
        }

        var datos = Codificacion.GetBytes("{B" + _numero.Trim());
        var modulos = (11 * (datos.Length - 2)) + 35;
        var ancho = Math.Clamp(_ancho * 12 / modulos, 1, 3);

        Avance();
        Comando(0x1B, 0x61, 0x01);                 // centrado
        Comando(0x1D, 0x68, 0x40);                 // GS h 64: alto en puntos
        Comando(0x1D, 0x77, (byte)ancho);          // GS w: ancho del módulo
        Comando(0x1D, 0x48, 0x00);                 // GS H 0: sin texto (el número ya va arriba)
        Comando(0x1D, 0x6B, 0x49, (byte)datos.Length); // GS k 73 n: CODE128
        _bytes.AddRange(datos);
        Comando(0x0A);
        Comando(0x1B, 0x61, 0x00);
    }

    private void ImprimirLogo()
    {
        if (Logo is null)
        {
            return;
        }

        Comando(0x1B, 0x61, 0x01); // centrado
        _bytes.AddRange(Logo);
        Comando(0x0A);
        Comando(0x1B, 0x61, 0x00);
    }

    private void Linea(string texto)
    {
        foreach (var parte in Ajustar(texto, _ancho))
        {
            Texto(parte);
        }
    }

    private void Negrita(string texto)
    {
        Comando(0x1B, 0x45, 0x01);
        Linea(texto);
        Comando(0x1B, 0x45, 0x00);
    }

    private void Pequena(string texto)
    {
        Comando(0x1B, 0x4D, 0x01); // ESC M 1: fuente B
        foreach (var parte in Ajustar(texto, _anchoPequeno))
        {
            Texto(parte);
        }

        Comando(0x1B, 0x4D, 0x00);
    }

    private void Centrado(IEnumerable<string> lineas)
    {
        Comando(0x1B, 0x61, 0x01);
        foreach (var linea in lineas.Where(linea => linea.Length > 0))
        {
            Linea(linea);
        }

        Comando(0x1B, 0x61, 0x00);
    }

    private void Raya() => Texto(new string('-', _ancho));

    private void Avance() => Comando(0x0A);

    private byte[] Terminar()
    {
        Comando(0x1B, 0x64, 0x04);       // ESC d 4: avanza 4 líneas para cortar
        Comando(0x1D, 0x56, 0x42, 0x00); // GS V B 0: corte parcial (si la impresora tiene cuchilla)
        return [.. _bytes];
    }

    private void Texto(string texto)
    {
        _bytes.AddRange(Codificacion.GetBytes(texto));
        _bytes.Add(0x0A);
    }

    private void Comando(params byte[] comando) => _bytes.AddRange(comando);

    internal static IEnumerable<string> Ajustar(string texto, int ancho)
    {
        var linea = new StringBuilder();
        foreach (var palabra in texto.Split(' ', StringSplitOptions.None))
        {
            var resto = palabra;
            while (resto.Length > ancho)
            {
                if (linea.Length > 0)
                {
                    yield return linea.ToString();
                    linea.Clear();
                }

                yield return resto[..ancho];
                resto = resto[ancho..];
            }

            if (linea.Length > 0 && linea.Length + 1 + resto.Length > ancho)
            {
                yield return linea.ToString();
                linea.Clear();
            }

            if (linea.Length > 0)
            {
                linea.Append(' ');
            }

            linea.Append(resto);
        }

        if (linea.Length > 0)
        {
            yield return linea.ToString();
        }
    }

    private static string Fecha(DateTime fecha) => Local(fecha).ToString("dd/MM/yyyy HH:mm", Peru);

    private static string Salida(DateTime fecha) => Local(fecha).ToString("dddd dd/MM/yyyy HH:mm", Peru);

    private static DateTime Local(DateTime fecha) => fecha.Kind == DateTimeKind.Utc ? fecha.ToLocalTime() : fecha;

    private static string Soles(decimal importe) => "S/ " + importe.ToString("0.00", CultureInfo.InvariantCulture);

    private static string Documento(TipoDocumento tipo, string numero) => tipo switch
    {
        TipoDocumento.DNI => $"DNI {numero}",
        TipoDocumento.Pasaporte => $"Pasaporte {numero}",
        TipoDocumento.CarneExtranjeria => $"C.E. {numero}",
        _ => numero
    };

    // «Efectivo y Yape», sin los montos (punto 25 d). Las devoluciones no cuentan.
    internal static string MedioDePago(IEnumerable<DatosDePago> pagos)
    {
        var medios = pagos
            .Where(pago => !string.Equals(pago.Tipo, "Devolucion", StringComparison.OrdinalIgnoreCase))
            .Select(pago => pago.MedioDePago)
            .Distinct()
            .OrderBy(medio => medio)
            .Select(medio => medio switch
            {
                MedioPago.Efectivo => "Efectivo",
                MedioPago.Yape => "Yape",
                MedioPago.Plin => "Plin",
                MedioPago.Tarjeta => "Tarjeta",
                _ => medio.ToString()
            })
            .ToList();

        return medios.Count == 0 ? "-" : string.Join(" y ", medios);
    }

    private static byte[]? CargarLogo()
    {
        using var flujo = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("Kataleya.Escritorio.Resources.Boleto.logo_boleto.bin");
        if (flujo is null)
        {
            return null;
        }

        using var memoria = new MemoryStream();
        flujo.CopyTo(memoria);
        return memoria.ToArray();
    }
}
