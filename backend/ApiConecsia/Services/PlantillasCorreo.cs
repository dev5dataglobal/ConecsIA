using System.Collections.Concurrent;
using System.Reflection;
using Scriban;
using Scriban.Runtime;

namespace ApiConecsia.Services;

/// <summary>
/// Renderiza las plantillas del correo (recursos embebidos <c>Plantillas/*.scriban</c>, motor Scriban). Los textos de cada
/// organización entran como datos, nunca como código de plantilla, y las plantillas los escapan con <c>html.escape</c>.
/// </summary>
public static class PlantillasCorreo
{
    private static readonly ConcurrentDictionary<string, Template> Cache = new();

    public static string Renderizar(string plantilla, IReadOnlyDictionary<string, object?> modelo)
    {
        var template = Cache.GetOrAdd(plantilla, nombre =>
        {
            var parsed = Template.Parse(Leer(nombre), nombre);
            if (parsed.HasErrors) throw new InvalidOperationException($"La plantilla {nombre} no es válida: {string.Join("; ", parsed.Messages)}");
            return parsed;
        });
        var script = new ScriptObject();
        foreach (var (clave, valor) in modelo) script[clave] = valor;
        var contexto = new TemplateContext { LoopLimit = 200, RecursiveLimit = 20 };
        contexto.PushGlobal(script);
        return template.Render(contexto);
    }

    private static string Leer(string nombre)
    {
        var ensamblado = typeof(PlantillasCorreo).Assembly;
        var recurso = ensamblado.GetManifestResourceNames().SingleOrDefault(x => x.EndsWith("." + nombre, StringComparison.Ordinal))
            ?? throw new InvalidOperationException($"No existe la plantilla {nombre}.");
        using var flujo = ensamblado.GetManifestResourceStream(recurso)!;
        using var lector = new StreamReader(flujo);
        return lector.ReadToEnd();
    }
}
