using System.Text.RegularExpressions;
using ConecsIA.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ApiConecsia.Services;

/// <summary>Marca efectiva de una organización: la guardada o, si no tiene, la de ConecsIA.</summary>
public sealed record MarcaResuelta(
    int? IdOrganizacion, string Nombre, string ColorPrimario, string ColorSecundario, Guid? IdArchivoLogo, string? PiePagina,
    string? Bienvenida, string? Instrucciones, string? RemitenteNombre, string? RemitenteCorreo, string Idioma, string EtiquetaDestino,
    string NotificarCambios, bool Personalizada)
{
    public static readonly MarcaResuelta ConecsIA = new(
        null, "ConecsIA", "#0B5FFF", "#0F172A", null, "ConecsIA · Control de accesos", null, null, null, null, "es-CO", "Destino", "Reenviar", false);
}

/// <summary>Resuelve la marca y los parámetros de notificación de una organización sin depender del contexto de la petición (carnet público y proceso de fondo).</summary>
public sealed partial class MarcaService(ConecsiaDbContext db)
{
    public const string ParametroTerminologiaDestino = "accesos.terminologia_destino";
    public const string ParametroNotificarCambios = "accesos.notificar_cambios";
    public const string NotificarNinguno = "Ninguno", NotificarReenviar = "Reenviar";

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex ColorHex();

    public static bool ColorValido(string? color) => color is not null && ColorHex().IsMatch(color);

    public async Task<MarcaResuelta> ResolverAsync(int idOrganizacion, CancellationToken ct)
    {
        var organizacion = await db.Organizaciones.AsNoTracking().Where(x => x.IdOrganizacion == idOrganizacion)
            .Select(x => new { x.Nombre, x.IdArchivoLogo }).SingleOrDefaultAsync(ct);
        if (organizacion is null) return MarcaResuelta.ConecsIA;
        var marca = await db.MarcasOrganizacion.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.IdOrganizacion == idOrganizacion, ct);
        var parametros = await db.ParametrosOrganizacion.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.IdOrganizacion == idOrganizacion && (x.Clave == ParametroTerminologiaDestino || x.Clave == ParametroNotificarCambios))
            .ToDictionaryAsync(x => x.Clave, x => x.Valor, ct);
        var etiqueta = parametros.GetValueOrDefault(ParametroTerminologiaDestino) is { Length: > 0 } e ? e : "Destino";
        var notificar = parametros.GetValueOrDefault(ParametroNotificarCambios) == NotificarNinguno ? NotificarNinguno : NotificarReenviar;
        var porDefecto = MarcaResuelta.ConecsIA;
        if (marca is null)
            return porDefecto with { IdOrganizacion = idOrganizacion, Nombre = organizacion.Nombre, IdArchivoLogo = organizacion.IdArchivoLogo, PiePagina = null, EtiquetaDestino = etiqueta, NotificarCambios = notificar };
        return new MarcaResuelta(
            idOrganizacion, marca.NombreComercial is { Length: > 0 } n ? n : organizacion.Nombre,
            ColorValido(marca.ColorPrimario) ? marca.ColorPrimario : porDefecto.ColorPrimario,
            ColorValido(marca.ColorSecundario) ? marca.ColorSecundario : porDefecto.ColorSecundario,
            organizacion.IdArchivoLogo, marca.PiePagina, marca.TextoBienvenida, marca.TextoInstrucciones,
            marca.RemitenteNombre, marca.RemitenteCorreo, marca.Idioma, etiqueta, notificar, true);
    }
}
