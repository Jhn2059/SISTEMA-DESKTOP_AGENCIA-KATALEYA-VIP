using System.Globalization;
using System.Reflection;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Security;

namespace Kataleya.Aplicacion.Services;

public sealed record DatosDeEmpresa(string RazonSocial, string Ruc);

internal static class GeneradorPdfReporteAnual
{
    private const double MargenIzquierdo = 36;
    private const double MargenDerecho = 36;
    private const double InicioContenidoY = 104;
    private const double FinContenidoY = 786;

    private static readonly XColor ColorNegro = XColor.FromArgb(17, 24, 39);
    private static readonly XColor ColorRojoLogo = XColor.FromArgb(180, 20, 26);
    private static readonly XColor ColorGrisTexto = XColor.FromArgb(85, 91, 101);
    private static readonly XColor ColorFondoCabeceraTabla = XColor.FromArgb(243, 244, 246);
    private static readonly XColor ColorBorde = XColor.FromArgb(209, 213, 219);
    private static readonly XColor ColorVerde = XColor.FromArgb(21, 128, 61);
    private static readonly XColor ColorAzul = XColor.FromArgb(37, 99, 235);
    private static readonly XColor ColorAmbar = XColor.FromArgb(180, 83, 9);

    private static readonly object BloqueoFuentes = new();
    private static bool _fuentesInicializadas;

    public static ArchivoProtegido Generar(
        int anio,
        IReadOnlyList<Pasaje> pasajes,
        IReadOnlyList<RegistroDeBitacora> historia,
        string contrasenaPdf,
        DateTime fechaGeneracionLocal,
        string nombreUsuario,
        DatosDeEmpresa? empresa = null)
    {
        AsegurarFuentes();

        var datosEmpresa = empresa ?? new DatosDeEmpresa("Agencia Kataleya VIP", string.Empty);
        var documento = new PdfDocument();
        documento.Info.Title = $"Reporte anual de pasajes {anio}";
        documento.Info.Author = datosEmpresa.RazonSocial;
        documento.Info.Creator = "Sistema Kataleya VIP";

        var fuenteTitulo = new XFont("Inter", 14, XFontStyleEx.Bold);
        var fuenteSeccion = new XFont("Inter", 12, XFontStyleEx.Bold);
        var fuenteSubtitulo = new XFont("Inter", 9.5, XFontStyleEx.Bold);
        var fuenteNormal = new XFont("Inter", 8.5, XFontStyleEx.Regular);
        var fuenteNegrita = new XFont("Inter", 8.5, XFontStyleEx.Bold);
        var fuentePequena = new XFont("Inter", 7.5, XFontStyleEx.Regular);

        var paginas = new List<PdfPage>();
        PdfPage? paginaActual = null;
        XGraphics? gfx = null;
        double y = InicioContenidoY;

        void NuevaPagina()
        {
            gfx?.Dispose();
            paginaActual = documento.AddPage();
            paginaActual.Size = PdfSharp.PageSize.A4;
            paginaActual.Orientation = PdfSharp.PageOrientation.Portrait;
            paginas.Add(paginaActual);
            gfx = XGraphics.FromPdfPage(paginaActual);
            y = InicioContenidoY;
        }

        void AsegurarEspacio(double altoNecesario)
        {
            if (paginaActual is null || y + altoNecesario > FinContenidoY)
            {
                NuevaPagina();
            }
        }

        void EscribirTituloSeccion(string titulo, string marcador)
        {
            NuevaPagina();
            documento.Outlines.Add(marcador, paginaActual!, true);
            gfx!.DrawString(titulo, fuenteSeccion, new XSolidBrush(ColorRojoLogo), MargenIzquierdo, y);
            y += 6;
            gfx.DrawLine(new XPen(ColorRojoLogo, 1.2), MargenIzquierdo, y, 595 - MargenDerecho, y);
            y += 14;
        }

        void EscribirLinea(string texto, XFont fuente, XColor color, double salto = 13, double indent = 0)
        {
            AsegurarEspacio(salto);
            gfx!.DrawString(texto, fuente, new XSolidBrush(color), MargenIzquierdo + indent, y);
            y += salto;
        }

        // 1. Resumen del año
        EscribirTituloSeccion($"1. Resumen del año {anio}", "1. Resumen del año");

        var individuales = pasajes.Where(p => p.TipoRegistro == TipoDeRegistroDePasaje.Individual).ToList();
        var deGrupo = pasajes.Where(p => p.TipoRegistro == TipoDeRegistroDePasaje.Grupo).ToList();
        var pagados = pasajes.Count(p => p.Estado == EstadoPasaje.Pagado);
        var reservados = pasajes.Count(p => p.Estado == EstadoPasaje.Reservado);
        var anulados = pasajes.Count(p => p.Estado == EstadoPasaje.Anulado);
        var noSePresento = pasajes.Count(p => p.Estado == EstadoPasaje.NoSePresento);
        var totalImporteVigente = pasajes
            .Where(p => p.Estado is EstadoPasaje.Pagado or EstadoPasaje.Reservado)
            .Sum(p => p.Importe);

        var incidentesBitacora = historia
            .Where(h => h.Operacion.Contains("Anular", StringComparison.OrdinalIgnoreCase) ||
                        h.Operacion.Contains("No se presentó", StringComparison.OrdinalIgnoreCase) ||
                        h.Operacion.Contains("Modificar", StringComparison.OrdinalIgnoreCase) ||
                        h.Operacion.Contains("Cambiar", StringComparison.OrdinalIgnoreCase))
            .ToList();

        DibujarFilaTabla(gfx!, ref y, ["Indicador", "Valor"], fuenteNegrita, ColorRojoLogo, ColorFondoCabeceraTabla);
        DibujarFilaTabla(gfx!, ref y, ["Total de pasajes registrados", pasajes.Count.ToString(CultureInfo.InvariantCulture)], fuenteNormal, ColorNegro, null);
        DibujarFilaTabla(gfx!, ref y, ["Pasajes individuales", individuales.Count.ToString(CultureInfo.InvariantCulture)], fuenteNormal, ColorNegro, null);
        DibujarFilaTabla(gfx!, ref y, ["Pasajes en grupo", deGrupo.Count.ToString(CultureInfo.InvariantCulture)], fuenteNormal, ColorNegro, null);
        DibujarFilaTabla(gfx!, ref y, ["Pagados", pagados.ToString(CultureInfo.InvariantCulture)], fuenteNormal, ColorVerde, null);
        DibujarFilaTabla(gfx!, ref y, ["Reservados", reservados.ToString(CultureInfo.InvariantCulture)], fuenteNormal, ColorAzul, null);
        DibujarFilaTabla(gfx!, ref y, ["Anulados", anulados.ToString(CultureInfo.InvariantCulture)], fuenteNormal, ColorRojoLogo, null);
        DibujarFilaTabla(gfx!, ref y, ["No se presentó", noSePresento.ToString(CultureInfo.InvariantCulture)], fuenteNormal, ColorAmbar, null);
        DibujarFilaTabla(gfx!, ref y, ["Importe acumulado vigente", $"S/ {totalImporteVigente:0.00}"], fuenteNegrita, ColorNegro, null);
        DibujarFilaTabla(gfx!, ref y, ["Incidentes registrados", (anulados + noSePresento + incidentesBitacora.Count).ToString(CultureInfo.InvariantCulture)], fuenteNormal, ColorNegro, null);

        y += 10;
        EscribirLinea("Contenido del documento:", fuenteSubtitulo, ColorNegro, 14);
        EscribirLinea("• Sección 1: Resumen del año (pasajes, cobros e incidentes).", fuenteNormal, ColorGrisTexto, 12, 8);
        EscribirLinea("• Sección 2: Incidentes (anulaciones con motivo, no se presentó y modificaciones).", fuenteNormal, ColorGrisTexto, 12, 8);
        EscribirLinea("• Sección 3: Pasajes individuales ordenados por fecha y hora de salida.", fuenteNormal, ColorGrisTexto, 12, 8);
        EscribirLinea("• Sección 4: Grupos, responsables, integrantes e historia.", fuenteNormal, ColorGrisTexto, 12, 8);

        // 2. Incidentes
        EscribirTituloSeccion("2. Incidentes", "2. Incidentes");

        var pasajesIncidentes = pasajes
            .Where(p => p.Estado is EstadoPasaje.Anulado or EstadoPasaje.NoSePresento)
            .OrderBy(p => p.FechaHoraSalida)
            .ToList();

        if (pasajesIncidentes.Count == 0 && incidentesBitacora.Count == 0)
        {
            EscribirLinea("No se registraron incidentes en este año.", fuenteNormal, ColorGrisTexto);
        }
        else
        {
            foreach (var p in pasajesIncidentes)
            {
                var estadoTexto = p.Estado == EstadoPasaje.Anulado ? "Anulado" : "No se presentó";
                var colorEstado = p.Estado == EstadoPasaje.Anulado ? ColorRojoLogo : ColorAmbar;
                var motivo = string.IsNullOrWhiteSpace(p.MotivoDeAnulacion) ? "-" : p.MotivoDeAnulacion;
                EscribirLinea(
                    $"P-{p.Id:D4} | {estadoTexto} | {p.NombrePasajero} ({p.NumeroDocumento}) | Salida: {p.FechaHoraSalida:dd/MM/yyyy HH:mm}",
                    fuenteNegrita,
                    colorEstado,
                    12);
                EscribirLinea($"Motivo: {motivo}", fuentePequena, ColorGrisTexto, 11, 10);
            }

            if (incidentesBitacora.Count > 0)
            {
                y += 6;
                EscribirLinea("Modificaciones y cambios en bitácora:", fuenteSubtitulo, ColorNegro, 13);
                foreach (var reg in incidentesBitacora.OrderBy(r => r.FechaHora))
                {
                    EscribirLinea(
                        $"{reg.FechaHora:dd/MM/yyyy HH:mm} | {reg.Operacion} | Pasaje: {(reg.PasajeId is null ? "-" : $"P-{reg.PasajeId:D4}")} | Por: {reg.Usuario.NombreUsuario}",
                        fuentePequena,
                        ColorNegro,
                        11,
                        6);
                }
            }
        }

        // 3. Pasajes
        EscribirTituloSeccion("3. Pasajes", "3. Pasajes");

        var pasajesOrdenados = individuales.OrderBy(p => p.FechaHoraSalida).ThenBy(p => p.Id).ToList();
        if (pasajesOrdenados.Count == 0)
        {
            EscribirLinea("No hay pasajes individuales registrados en este año.", fuenteNormal, ColorGrisTexto);
        }
        else
        {
            var historiaPorPasaje = historia
                .Where(h => h.PasajeId is not null)
                .GroupBy(h => h.PasajeId!.Value)
                .ToDictionary(g => g.Key, g => g.OrderBy(x => x.FechaHora).ToList());

            foreach (var p in pasajesOrdenados)
            {
                var colorEstado = p.Estado switch
                {
                    EstadoPasaje.Pagado => ColorVerde,
                    EstadoPasaje.Reservado => ColorAzul,
                    EstadoPasaje.Anulado => ColorRojoLogo,
                    _ => ColorAmbar
                };

                AsegurarEspacio(34);
                EscribirLinea(
                    $"P-{p.Id:D4} | {p.FechaHoraSalida:dd/MM/yyyy HH:mm} | {p.Origen} -> {p.Destino} | Asiento: {p.NumeroAsiento?.ToString(CultureInfo.InvariantCulture) ?? "-"} | S/ {p.Importe:0.00} | {p.Estado}",
                    fuenteNegrita,
                    colorEstado,
                    12);
                EscribirLinea(
                    $"Pasajero: {p.NombrePasajero} ({p.TipoDocumento} {p.NumeroDocumento}) | Emisor: {p.Emisor}",
                    fuentePequena,
                    ColorNegro,
                    10,
                    8);

                if (p.Pagos.Count > 0)
                {
                    var resumenPagos = string.Join(", ", p.Pagos.Select(pg => $"{pg.MedioDePago}: S/ {pg.Monto:0.00} ({pg.Tipo})"));
                    EscribirLinea($"Pagos: {resumenPagos}", fuentePequena, ColorGrisTexto, 10, 8);
                }

                if (historiaPorPasaje.TryGetValue(p.Id, out var eventos) && eventos.Count > 0)
                {
                    foreach (var ev in eventos)
                    {
                        EscribirLinea(
                            $"• {ev.FechaHora:dd/MM/yyyy HH:mm} - {ev.Operacion} ({ev.Usuario.NombreUsuario})",
                            fuentePequena,
                            ColorGrisTexto,
                            10,
                            14);
                    }
                }

                y += 3;
            }
        }

        // 4. Grupos
        EscribirTituloSeccion("4. Grupos", "4. Grupos");

        var grupos = deGrupo
            .GroupBy(p => p.CodigoDeGrupo ?? $"G-{p.GrupoId ?? 0:D4}")
            .OrderBy(g => g.Min(p => p.FechaHoraSalida))
            .ToList();

        if (grupos.Count == 0)
        {
            EscribirLinea("No hay grupos registrados en este año.", fuenteNormal, ColorGrisTexto);
        }
        else
        {
            foreach (var grupo in grupos)
            {
                var primero = grupo.First();
                var responsable = grupo.FirstOrDefault(p => p.EsResponsable) ?? primero;
                AsegurarEspacio(30);
                EscribirLinea(
                    $"Grupo {grupo.Key} | Salida: {primero.FechaHoraSalida:dd/MM/yyyy HH:mm} | {primero.Origen} -> {primero.Destino} | Integrantes: {grupo.Count()}",
                    fuenteNegrita,
                    ColorNegro,
                    12);
                EscribirLinea(
                    $"Responsable: {responsable.NombrePasajero} ({responsable.NumeroDocumento})",
                    fuentePequena,
                    ColorGrisTexto,
                    10,
                    8);

                foreach (var integrante in grupo)
                {
                    EscribirLinea(
                        $"- {integrante.NombrePasajero} ({integrante.TipoDocumento} {integrante.NumeroDocumento}) | {integrante.Estado}",
                        fuentePequena,
                        ColorNegro,
                        10,
                        12);
                }

                y += 4;
            }
        }

        gfx?.Dispose();

        // Segunda pasada: encabezado y pie en cada página con el total N
        var logo = CargarLogo();
        var totalPaginas = paginas.Count;
        for (var i = 0; i < totalPaginas; i++)
        {
            using var g = XGraphics.FromPdfPage(paginas[i], XGraphicsPdfPageOptions.Append);

            if (logo is not null)
            {
                g.DrawImage(logo, MargenIzquierdo, 22, 42, 42);
            }

            var xTexto = logo is not null ? MargenIzquierdo + 50 : MargenIzquierdo;
            g.DrawString(datosEmpresa.RazonSocial, fuenteNegrita, new XSolidBrush(ColorNegro), xTexto, 32);
            if (!string.IsNullOrWhiteSpace(datosEmpresa.Ruc))
            {
                g.DrawString($"RUC: {datosEmpresa.Ruc}", fuentePequena, new XSolidBrush(ColorGrisTexto), xTexto, 44);
            }

            g.DrawString($"Reporte anual de pasajes {anio}", fuenteTitulo, new XSolidBrush(ColorRojoLogo), xTexto, 60);
            g.DrawString(
                $"Generado el {fechaGeneracionLocal:dd/MM/yyyy} a las {fechaGeneracionLocal:HH:mm} por {nombreUsuario}",
                fuentePequena,
                new XSolidBrush(ColorGrisTexto),
                MargenIzquierdo,
                82);

            g.DrawLine(new XPen(ColorBorde, 0.75), MargenIzquierdo, 90, 595 - MargenDerecho, 90);

            // Pie de página
            g.DrawLine(new XPen(ColorBorde, 0.75), MargenIzquierdo, 804, 595 - MargenDerecho, 804);
            g.DrawString(
                "Contiene datos personales (Ley N.º 29733): no lo comparta ni lo deje a la vista.",
                fuentePequena,
                new XSolidBrush(ColorGrisTexto),
                MargenIzquierdo,
                818);
            g.DrawString(
                $"Página {i + 1} de {totalPaginas}",
                fuentePequena,
                new XSolidBrush(ColorNegro),
                new XRect(MargenIzquierdo, 808, 595 - MargenIzquierdo - MargenDerecho, 14),
                XStringFormats.CenterRight);
        }

        documento.SecuritySettings.UserPassword = contrasenaPdf;
        documento.SecuritySettings.OwnerPassword = $"{contrasenaPdf}-kataleya";
        documento.SecuritySettings.PermitPrint = true;
        documento.SecuritySettings.PermitExtractContent = false;
        documento.SecuritySettings.PermitModifyDocument = false;

        using var memoria = new MemoryStream();
        documento.Save(memoria, false);

        return new ArchivoProtegido(
            $"Reporte anual de pasajes {anio}.pdf",
            memoria.ToArray());
    }

    private static void DibujarFilaTabla(
        XGraphics gfx,
        ref double y,
        string[] columnas,
        XFont fuente,
        XColor colorTexto,
        XColor? fondo)
    {
        var anchoTotal = 595 - MargenIzquierdo - MargenDerecho;
        if (fondo is not null)
        {
            gfx.DrawRectangle(new XSolidBrush(fondo.Value), MargenIzquierdo, y - 10, anchoTotal, 15);
        }

        gfx.DrawRectangle(new XPen(ColorBorde, 0.5), MargenIzquierdo, y - 10, anchoTotal, 15);
        gfx.DrawString(columnas[0], fuente, new XSolidBrush(colorTexto), MargenIzquierdo + 6, y);
        gfx.DrawString(columnas[1], fuente, new XSolidBrush(colorTexto), MargenIzquierdo + 340, y);
        y += 15;
    }

    private static XImage? CargarLogo()
    {
        var ensamblado = typeof(GeneradorPdfReporteAnual).Assembly;
        var nombre = ensamblado.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith("logo_kataleya.png", StringComparison.OrdinalIgnoreCase));
        if (nombre is null)
        {
            return null;
        }

        using var stream = ensamblado.GetManifestResourceStream(nombre);
        return stream is null ? null : XImage.FromStream(stream);
    }

    private static void AsegurarFuentes()
    {
        if (_fuentesInicializadas)
        {
            return;
        }

        lock (BloqueoFuentes)
        {
            if (_fuentesInicializadas)
            {
                return;
            }

            GlobalFontSettings.FontResolver ??= new FuenteInterResolver();
            _fuentesInicializadas = true;
        }
    }

    private sealed class FuenteInterResolver : IFontResolver
    {
        public byte[]? GetFont(string faceName)
        {
            var ensamblado = typeof(FuenteInterResolver).Assembly;
            var recurso = ensamblado.GetManifestResourceNames()
                .FirstOrDefault(n => n.EndsWith(faceName, StringComparison.OrdinalIgnoreCase));
            if (recurso is null)
            {
                return null;
            }

            using var stream = ensamblado.GetManifestResourceStream(recurso);
            if (stream is null)
            {
                return null;
            }

            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            return ms.ToArray();
        }

        public FontResolverInfo? ResolveTypeface(string familyName, bool isBold, bool isItalic)
        {
            var archivo = isBold ? "Inter-Bold.ttf" : "Inter-Regular.ttf";
            return new FontResolverInfo(archivo);
        }
    }
}
