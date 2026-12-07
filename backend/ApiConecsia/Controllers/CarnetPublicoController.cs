using ApiConecsia.Extensions;
using ApiConecsia.Services;
using ConecsIA.Application.DTOs;
using ConecsIA.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace ApiConecsia.Controllers;

/// <summary>
/// Carnet digital público: la ruta del QR abierta desde el celular de la persona. Anónimo, con límite por IP y sin caché.
/// El token es la única credencial: firma válida, hash activo en <c>token_qr</c> y organización firmada en él. Cualquier defecto
/// responde igual (INACTIVO · TokenInvalido), así que no hay forma de enumerar identificadores. Nunca devuelve documento completo,
/// teléfono ni correo; los datos personales solo salen con el token activo y el acceso aprobado.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/publico/carnet")]
[EnableRateLimiting(RateLimitingExtensions.PoliticaCarnet)]
public sealed class CarnetPublicoController(CarnetService carnets, MarcaService marcas, AlmacenamientoArchivos archivos, ConecsiaDbContext db) : ControllerBase
{
    [HttpGet("{token}")]
    [ProducesResponseType(typeof(CarnetDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CarnetDto>> Obtener(string token, CancellationToken ct)
    {
        SinCache();
        return Ok((await carnets.EvaluarAsync(token, ct)).Carnet);
    }

    /// <summary>Logo de la organización del carnet (solo si el token firmado es de una organización con logo).</summary>
    [HttpGet("{token}/logo")]
    public async Task<IActionResult> Logo(string token, CancellationToken ct)
    {
        var (carga, credencial) = await carnets.BuscarCredencialAsync(token, ct);
        if (carga is null || credencial is null) return NotFound();
        // Logo de la sede del acceso si lo personalizó; si no, el de la organización.
        var idSede = await db.Autorizaciones.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.IdOrganizacion == carga.IdOrganizacion && x.IdAutorizacion == carga.IdAutorizacion).Select(x => (int?)x.IdSede).SingleOrDefaultAsync(ct);
        var marca = await marcas.ResolverAsync(carga.IdOrganizacion, idSede, ct);
        if (marca.IdArchivoLogo is not Guid id || await archivos.AbrirAsync(id, ct) is not { } archivo) return NotFound();
        Response.Headers.CacheControl = "public, max-age=300";
        return File(archivo.Contenido, archivo.Archivo.TipoContenido);
    }

    /// <summary>Foto de la persona, solo con el token activo y el acceso aprobado.</summary>
    [HttpGet("{token}/foto")]
    public async Task<IActionResult> Foto(string token, CancellationToken ct)
    {
        SinCache();
        var resultado = await carnets.EvaluarAsync(token, ct);
        if (!resultado.Carnet.TieneFoto || resultado.IdPersona is not int idPersona || resultado.IdOrganizacion is not int org) return NotFound();
        var idArchivo = await db.Personas.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.IdOrganizacion == org && x.IdPersona == idPersona).Select(x => x.IdArchivoFoto).SingleOrDefaultAsync(ct);
        if (idArchivo is not Guid id || await archivos.AbrirAsync(id, ct) is not { } archivo) return NotFound();
        return File(archivo.Contenido, archivo.Archivo.TipoContenido);
    }

    private void SinCache()
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";
    }
}
