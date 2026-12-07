using System.Text.RegularExpressions;
using ConecsIA.Domain.Entities;
using ConecsIA.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ApiConecsia.Services;

/// <summary>
/// Marca efectiva: la de la sede (si la personalizó) sobre la general de la organización o, si no hay ninguna, la de ConecsIA.
/// <see cref="Personalizada"/> indica si la organización guardó su configuración general; <see cref="IdSede"/> y
/// <see cref="SedePersonalizada"/>, si se resolvió para una sede y si esa sede tiene personalización propia.
/// </summary>
public sealed record MarcaResuelta(
    int? IdOrganizacion, string Nombre, string ColorPrimario, string ColorSecundario, Guid? IdArchivoLogo, string? PiePagina,
    string? Bienvenida, string? Instrucciones, string? RemitenteNombre, string? RemitenteCorreo, string Idioma, string EtiquetaDestino,
    string NotificarCambios, bool Personalizada)
{
    public static readonly MarcaResuelta ConecsIA = new(
        null, "ConecsIA", "#0B5FFF", "#0F172A", null, "ConecsIA · Control de accesos", null, null, null, null, "es-CO", "Destino", "Reenviar", false);

    public int? IdSede { get; init; }
    public bool SedePersonalizada { get; init; }
}

/// <summary>
/// Resuelve la marca y los parámetros de notificación sin depender del contexto de la petición (carnet público y proceso de
/// fondo). Herencia: ConecsIA → configuración general de la organización → personalización de la sede, campo a campo.
/// </summary>
public sealed partial class MarcaService(ConecsiaDbContext db)
{
    public const string ParametroTerminologiaDestino = "accesos.terminologia_destino";
    public const string ParametroNotificarCambios = "accesos.notificar_cambios";
    public const string NotificarNinguno = "Ninguno", NotificarReenviar = "Reenviar";

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex ColorHex();

    public static bool ColorValido(string? color) => color is not null && ColorHex().IsMatch(color);

    /// <summary>Marca de la organización para una sede: la general con los campos que la sede personalizó encima.</summary>
    public async Task<MarcaResuelta> ResolverAsync(int idOrganizacion, int? idSede, CancellationToken ct)
    {
        var general = await ResolverAsync(idOrganizacion, ct);
        if (idSede is not int sede || general.IdOrganizacion is null) return general;
        var propia = await db.MarcasSede.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(x => x.IdOrganizacion == idOrganizacion && x.IdSede == sede, ct);
        return Aplicar(general, propia) with { IdSede = sede };
    }

    /// <summary>Superpone la personalización de la sede (null = hereda) a la marca general. Sin personalización devuelve la general.</summary>
    public static MarcaResuelta Aplicar(MarcaResuelta general, MarcaSede? sede)
    {
        if (sede is null) return general;
        return general with
        {
            Nombre = Texto(sede.NombreComercial) ?? general.Nombre,
            ColorPrimario = ColorValido(sede.ColorPrimario) ? sede.ColorPrimario! : general.ColorPrimario,
            ColorSecundario = ColorValido(sede.ColorSecundario) ? sede.ColorSecundario! : general.ColorSecundario,
            IdArchivoLogo = sede.IdArchivoLogo ?? general.IdArchivoLogo,
            PiePagina = Texto(sede.PiePagina) ?? general.PiePagina,
            Bienvenida = Texto(sede.TextoBienvenida) ?? general.Bienvenida,
            Instrucciones = Texto(sede.TextoInstrucciones) ?? general.Instrucciones,
            RemitenteNombre = Texto(sede.RemitenteNombre) ?? general.RemitenteNombre,
            RemitenteCorreo = Texto(sede.RemitenteCorreo) ?? general.RemitenteCorreo,
            EtiquetaDestino = Texto(sede.TerminologiaDestino) ?? general.EtiquetaDestino,
            IdSede = sede.IdSede,
            SedePersonalizada = true,
        };
    }

    /// <summary>Configuración general de la organización (sin personalización de sede).</summary>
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

    private static string? Texto(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor;
}
