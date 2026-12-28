using System.Globalization;
using System.Text.Json;

namespace Kataleya.Escritorio.Features.Bitacora;

/// <summary>
/// Lo que guarda la bitácora es JSON: aquí se pasa a palabras. Con valor anterior y nuevo quedan
/// solo los campos que cambiaron; con uno solo, sus datos principales.
/// </summary>
public static class TextoDeBitacora
{
    private const int CamposSinComparar = 5;
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-PE");

    private static readonly Dictionary<string, string> Nombres = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Numero"] = "Número",
        ["Codigo"] = "Código",
        ["Telefono"] = "Teléfono",
        ["Comision"] = "Comisión",
        ["Duracion"] = "Duración",
        ["Descripcion"] = "Descripción",
        ["Dias"] = "Días",
        ["FinSuspension"] = "Fin de la suspensión",
        ["ContratoHasta"] = "Contrato hasta",
        ["FueraDeHora"] = "Fuera de hora",
        ["LicenciaNumero"] = "Licencia",
        ["NumeroDocumento"] = "Documento",
        ["NombreCompleto"] = "Nombre",
        ["NombrePersona"] = "Nombre",
        ["NombrePasajero"] = "Pasajero",
        ["NombreUsuario"] = "Usuario",
        ["NumeroAsiento"] = "Asiento",
        ["FechaHoraSalida"] = "Salida",
        ["FechaHoraSalidaReal"] = "Salió",
        ["FechaHoraLlegada"] = "Llegó",
        ["FechaHoraAutorizacion"] = "Autorizada",
        ["PasajerosAlSalir"] = "Pasajeros",
        ["PrecioAcordado"] = "Precio acordado",
        ["TotalCobrado"] = "Cobrado"
    };

    public static (string Anterior, string Nuevo) Leer(string? anterior, string? nuevo)
    {
        var antes = LeerCampos(anterior);
        var despues = LeerCampos(nuevo);
        if (antes is null || despues is null)
        {
            return (Mostrar(antes, anterior), Mostrar(despues, nuevo));
        }

        return (Mostrar(Distintos(antes, despues)), Mostrar(Distintos(despues, antes)));
    }

    private static List<(string Nombre, string Valor)> Distintos(
        List<(string Nombre, string Valor)> campos, List<(string Nombre, string Valor)> otros) =>
        campos.Where(campo => !otros.Contains(campo)).ToList();

    private static string Mostrar(List<(string Nombre, string Valor)>? campos, string? original) =>
        campos is not null
            ? Mostrar(campos.Take(CamposSinComparar).ToList())
            : string.IsNullOrWhiteSpace(original) ? "—" : original.Trim('"');

    private static string Mostrar(List<(string Nombre, string Valor)> campos) =>
        campos.Count == 0
            ? "—"
            : string.Join(" · ", campos.Select(campo => campo.Nombre.Length == 0 ? campo.Valor : $"{campo.Nombre}: {campo.Valor}"));

    private static List<(string Nombre, string Valor)>? LeerCampos(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto) || texto.TrimStart()[0] is not ('{' or '['))
        {
            return null;
        }

        try
        {
            using var documento = JsonDocument.Parse(texto);
            var campos = new List<(string, string)>();
            Agregar(campos, documento.RootElement);
            return campos.Distinct().ToList();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static void Agregar(List<(string, string)> campos, JsonElement elemento)
    {
        if (elemento.ValueKind == JsonValueKind.Array)
        {
            // Una lista de nombres (los destinos): cada uno es un dato. Los pagos se ven en el pasaje.
            foreach (var hijo in elemento.EnumerateArray())
            {
                if (hijo.ValueKind == JsonValueKind.Object && hijo.TryGetProperty("Nombre", out var nombre))
                {
                    campos.Add((string.Empty, nombre.ToString()));
                }
            }

            return;
        }

        // Primero el pasaje o el grupo, que dicen más que los importes sueltos.
        foreach (var campo in elemento.EnumerateObject().OrderBy(campo => campo.Value.ValueKind == JsonValueKind.Object ? 0 : 1))
        {
            if (campo.Value.ValueKind == JsonValueKind.Object)
            {
                Agregar(campos, campo.Value);
            }
            else if (LeerValor(campo.Name, campo.Value) is { } valor)
            {
                campos.Add((Nombres.GetValueOrDefault(campo.Name) ?? Separar(campo.Name), valor));
            }
        }
    }

    // Los números internos (Id, los estados guardados como número) no le dicen nada a quien lee.
    private static string? LeerValor(string nombre, JsonElement valor) => valor.ValueKind switch
    {
        JsonValueKind.String => LeerTexto(valor.GetString()!),
        JsonValueKind.True => "Sí",
        JsonValueKind.Number when nombre.EndsWith("Id", StringComparison.Ordinal) ||
            nombre is "Estado" or "Tipo" or "Medio" or "Ambito" or "Origen" or "Sentido" or "TipoDocumento" or "Orden" or "Titular" => null,
        JsonValueKind.Number when valor.TryGetDecimal(out var numero) && numero != 0 => numero.ToString("0.##", CultureInfo.InvariantCulture),
        _ => null
    };

    private static string? LeerTexto(string texto)
    {
        if (texto.Length == 0)
        {
            return null;
        }

        if (texto.Length >= 10 && texto[4] == '-' &&
            DateTime.TryParse(texto, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var fecha))
        {
            return fecha.Kind == DateTimeKind.Utc
                ? fecha.AddHours(-5).ToString("dd/MM/yyyy HH:mm", Cultura)
                : fecha.ToString(texto.Length == 10 ? "dd/MM/yyyy" : "dd/MM/yyyy HH:mm", Cultura);
        }

        return texto.All(char.IsLetter) && texto.Skip(1).Any(char.IsUpper) && texto.Any(char.IsLower) ? Separar(texto) : texto;
    }

    /// <summary>«EnViaje» → «En viaje».</summary>
    private static string Separar(string nombre)
    {
        var texto = string.Concat(nombre.Select((letra, i) =>
            i > 0 && char.IsUpper(letra) ? $" {char.ToLowerInvariant(letra)}" : letra.ToString()));
        return texto.Length == 0 ? texto : char.ToUpperInvariant(texto[0]) + texto[1..];
    }
}