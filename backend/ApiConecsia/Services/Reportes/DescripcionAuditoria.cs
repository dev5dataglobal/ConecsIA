using System.Globalization;
using System.Text;
using System.Text.Json;
using Catalogo = ConecsIA.Application.Reportes.CatalogoReportes;

namespace ApiConecsia.Services.Reportes;

/// <summary>
/// Convierte un registro de auditoría (acción, entidad y valores anterior/nuevo en JSON) en texto legible para el reporte de
/// Auditoría. Solo presenta: la auditoría guardada no se modifica. Si el valor no es JSON se muestra tal cual.
/// </summary>
public static class DescripcionAuditoria
{
    public const int LargoMaximo = 300;

    /// <summary>«ExportarReporte» → «Exportar reporte»; «MovimientoAcceso» → «Movimiento acceso».</summary>
    public static string Humanizar(string? identificador)
    {
        if (string.IsNullOrWhiteSpace(identificador)) return "";
        var texto = new StringBuilder(identificador.Length + 8);
        for (var i = 0; i < identificador.Length; i++)
        {
            var c = identificador[i];
            if (c is '_' or '-') { texto.Append(' '); continue; }
            var nuevaPalabra = i > 0 && char.IsUpper(c) && (char.IsLower(identificador[i - 1])
                || (i + 1 < identificador.Length && char.IsLower(identificador[i + 1]) && char.IsUpper(identificador[i - 1])));
            if (nuevaPalabra) texto.Append(' ');
            texto.Append(texto.Length == 0 ? char.ToUpper(c, CultureInfo.InvariantCulture) : nuevaPalabra && !EsSigla(identificador, i) ? char.ToLower(c, CultureInfo.InvariantCulture) : c);
        }
        return texto.ToString().Replace("  ", " ").Trim();
    }

    // «IdQR», «URL»: conserva las siglas en mayúscula.
    private static bool EsSigla(string s, int i) => i + 1 < s.Length && char.IsUpper(s[i + 1]);

    /// <summary>Dirección IP legible: quita el prefijo IPv6 de las direcciones IPv4 («::ffff:172.18.0.5» → «172.18.0.5»).</summary>
    public static string? Ip(string? ip)
    {
        if (string.IsNullOrWhiteSpace(ip)) return null;
        return ip.StartsWith("::ffff:", StringComparison.OrdinalIgnoreCase) ? ip[7..] : ip;
    }

    /// <summary>Descripción legible del cambio registrado, recortada a <see cref="LargoMaximo"/> caracteres.</summary>
    public static string? Describir(string accion, string? anterior, string? nuevo)
    {
        var texto = accion == "ExportarReporte" && Objeto(nuevo) is { } exportacion
            ? Exportacion(exportacion)
            : Objeto(anterior) is { } antes && Objeto(nuevo) is { } despues
                ? Cambios(antes, despues)
                : Valor(nuevo) ?? Valor(anterior);
        if (string.IsNullOrWhiteSpace(texto)) return null;
        return texto.Length <= LargoMaximo ? texto : texto[..(LargoMaximo - 1)].TrimEnd() + "…";
    }

    private static string Exportacion(JsonElement e)
    {
        var codigo = Texto(e, "Reporte");
        var reporte = Catalogo.Buscar(codigo ?? "")?.Nombre ?? codigo ?? "reporte";
        var formato = Texto(e, "Formato") ?? "archivo";
        var filas = e.TryGetProperty("Filas", out var f) && f.ValueKind == JsonValueKind.Number ? f.GetInt32() : (int?)null;
        var texto = new StringBuilder($"Exportó «{reporte}» en {formato}");
        if (filas is int n) texto.Append(CultureInfo.InvariantCulture, $" con {n.ToString("N0", Cultura)} {(n == 1 ? "registro" : "registros")}");
        texto.Append('.');
        if (e.TryGetProperty("Filtros", out var filtros) && filtros.ValueKind == JsonValueKind.Array)
        {
            var lista = filtros.EnumerateArray().Select(x => x.ToString()).Where(x => !string.IsNullOrWhiteSpace(x) && !x.EndsWith(": Ninguno", StringComparison.Ordinal)).ToList();
            if (lista.Count > 0) texto.Append(' ').Append(string.Join(". ", lista)).Append('.');
        }
        return texto.ToString();
    }

    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-CO");

    /// <summary>Modificación: solo los campos que cambiaron, «Campo: antes → después».</summary>
    private static string Cambios(JsonElement antes, JsonElement despues)
    {
        var cambios = new List<string>();
        foreach (var p in despues.EnumerateObject())
        {
            var previo = antes.TryGetProperty(p.Name, out var a) ? Simple(a) : null;
            var actual = Simple(p.Value);
            if (previo != actual) cambios.Add($"{Humanizar(p.Name)}: {previo ?? "—"} → {actual ?? "—"}");
        }
        return cambios.Count == 0 ? "Sin cambios en los datos." : string.Join("; ", cambios);
    }

    private static string? Valor(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        if (Objeto(json) is { } o)
        {
            var partes = o.EnumerateObject().Select(p => (p.Name, Valor: Simple(p.Value))).Where(x => x.Valor is not null).Select(x => $"{Humanizar(x.Name)}: {x.Valor}").ToList();
            return partes.Count == 0 ? null : string.Join("; ", partes);
        }
        try
        {
            using var doc = JsonDocument.Parse(json);
            return Simple(doc.RootElement) ?? json;
        }
        catch (JsonException)
        {
            return json;
        }
    }

    private static string? Simple(JsonElement v) => v.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        JsonValueKind.True => "Sí",
        JsonValueKind.False => "No",
        JsonValueKind.String => string.IsNullOrWhiteSpace(v.GetString()) ? null : v.GetString(),
        JsonValueKind.Number => v.GetRawText(),
        JsonValueKind.Array => v.GetArrayLength() == 0 ? null : string.Join(", ", v.EnumerateArray().Select(Simple).Where(x => x is not null)),
        JsonValueKind.Object => string.Join(", ", v.EnumerateObject().Select(p => (p.Name, Valor: Simple(p.Value))).Where(x => x.Valor is not null).Select(x => $"{Humanizar(x.Name)} {x.Valor}")),
        _ => v.ToString(),
    };

    private static string? Texto(JsonElement e, string propiedad) =>
        e.TryGetProperty(propiedad, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static JsonElement? Objeto(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.TrimStart()[0] != '{') return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
