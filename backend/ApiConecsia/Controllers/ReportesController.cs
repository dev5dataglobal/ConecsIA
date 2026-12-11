using ApiConecsia.Helpers;
using ApiConecsia.Services;
using ConecsIA.Application.DTOs;
using ConecsIA.Application.Interfaces;
using ConecsIA.Application.Reportes;
using ConecsIA.Application.Seguridad;
using ConecsIA.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiConecsia.Controllers;

/// <summary>
/// Gestión → Reportes (RF-24). Exige Reportes·Consultar y, por reporte, Consultar en el módulo de su fuente
/// (<see cref="DefinicionReporte.ModulosFuente"/>). La organización y las sedes salen del contexto autenticado
/// (<see cref="AdministracionControllerBase.SedesAlcanceAsync"/>); la consulta, Excel y PDF usan exactamente la misma consulta
/// y el mismo ámbito. Cada exportación queda auditada.
/// </summary>
[Route("api/reportes")]
[Produces("application/json")]
[RequiereModulo(CodigosModulo.Reportes, AccionModulo.Consultar)]
public sealed class ReportesController(
    ConecsiaDbContext db,
    IOrganizationContext organizationContext,
    IModuloAccesoService accesos,
    IReportesService reportes,
    IExportadorReportes exportador,
    MarcaService marcas,
    AlmacenamientoArchivos archivos,
    IConfiguration configuracion) : AdministracionControllerBase(db, organizationContext, accesos)
{
    private const string TipoExcel = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private int MaximoExcel => Math.Max(1, configuracion.GetValue("Reportes:MaximoFilasExcel", 50_000));
    private int MaximoPdf => Math.Max(1, configuracion.GetValue("Reportes:MaximoFilasPdf", 5_000));

    /// <summary>Catálogo de reportes que el usuario puede consultar (según sus módulos y su alcance).</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<ReporteCatalogoDto>>> Catalogo(CancellationToken ct)
    {
        var propios = await AccesosPropiosAsync(ct);
        var alcance = await SedesAlcanceAsync(ct);
        return Ok(CatalogoReportes.Todos.Where(x => Permitido(x, propios, alcance) is null).Select(x => new ReporteCatalogoDto
        {
            Codigo = x.Codigo, Nombre = x.Nombre, Descripcion = x.Descripcion, Categoria = x.Categoria, Icono = x.Icono,
            Filtros = x.Filtros, TieneGrafico = x.TieneGrafico,
        }));
    }

    /// <summary>Opciones de los filtros del reporte (sedes y destinos del alcance, tipos y estados presentes en los datos).</summary>
    [HttpGet("{codigo}/filtros")]
    public async Task<ActionResult<OpcionesFiltroReporteDto>> Filtros(string codigo, CancellationToken ct)
    {
        var (ambito, error) = await PrepararAsync(codigo, null, ct);
        if (error is not null) return error;
        var opciones = await reportes.OpcionesAsync(codigo, ambito!, ct);
        opciones.MaximoFilasExcel = MaximoExcel;
        opciones.MaximoFilasPdf = MaximoPdf;
        return Ok(opciones);
    }

    /// <summary>Consulta paginada y ordenada en el servidor.</summary>
    /// <response code="400">Filtros no válidos (p. ej. fecha inicial posterior a la final).</response>
    /// <response code="403">Sin permiso sobre la fuente del reporte o sede/destino fuera del alcance.</response>
    [HttpGet("{codigo}")]
    public async Task<ActionResult<ResultadoReporteDto>> Consultar(string codigo, [FromQuery] FiltroReporte filtro, CancellationToken ct)
    {
        var (ambito, error) = await PrepararAsync(codigo, filtro, ct);
        if (error is not null) return error;
        try
        {
            return Ok(await reportes.ConsultarAsync(codigo, filtro, ambito!, null, ct));
        }
        catch (FiltroReporteInvalidoException ex)
        {
            return Invalido(ex.Message);
        }
    }

    /// <summary>Exporta a Excel (.xlsx) todas las filas de los filtros (no solo la página visible).</summary>
    /// <response code="422">El resultado supera el máximo exportable.</response>
    [HttpGet("{codigo}/excel")]
    public Task<IActionResult> Excel(string codigo, [FromQuery] FiltroReporte filtro, CancellationToken ct) =>
        ExportarAsync(codigo, filtro, "Excel", ct);

    /// <summary>Exporta a PDF todas las filas de los filtros (no solo la página visible).</summary>
    /// <response code="422">El resultado supera el máximo exportable.</response>
    [HttpGet("{codigo}/pdf")]
    public Task<IActionResult> Pdf(string codigo, [FromQuery] FiltroReporte filtro, CancellationToken ct) =>
        ExportarAsync(codigo, filtro, "PDF", ct);

    private async Task<IActionResult> ExportarAsync(string codigo, FiltroReporte filtro, string formato, CancellationToken ct)
    {
        var (ambito, error) = await PrepararAsync(codigo, filtro, ct);
        if (error is not null) return error;
        ResultadoReporteDto resultado;
        try
        {
            resultado = await reportes.ConsultarAsync(codigo, filtro, ambito!, formato == "PDF" ? MaximoPdf : MaximoExcel, ct);
        }
        catch (FiltroReporteInvalidoException ex)
        {
            return Invalido(ex.Message);
        }
        catch (LimiteReporteExcedidoException ex)
        {
            return Problem(statusCode: StatusCodes.Status422UnprocessableEntity, title: "Límite de exportación superado", detail: ex.Message);
        }

        var encabezado = await EncabezadoAsync(codigo, filtro, ambito!, resultado, ct);
        var contenido = formato == "PDF" ? exportador.GenerarPdf(encabezado, resultado) : exportador.GenerarExcel(encabezado, resultado);
        Auditar(OrganizacionActiva, "ExportarReporte", "Reporte", codigo, null, new
        {
            Formato = formato, Reporte = codigo, Filtros = encabezado.Filtros.Select(x => $"{x.Etiqueta}: {x.Valor}"), Filas = resultado.Total,
        });
        await Db.SaveChangesAsync(ct);
        var sello = encabezado.GeneradoEnLocal.ToString("yyyyMMdd-HHmm", System.Globalization.CultureInfo.InvariantCulture);
        return formato == "PDF"
            ? File(contenido, "application/pdf", $"{codigo}-{sello}.pdf")
            : File(contenido, TipoExcel, $"{codigo}-{sello}.xlsx");
    }

    /// <summary>
    /// Valida el reporte, el permiso sobre su fuente y que la sede o el destino pedidos estén en el alcance; devuelve el ámbito
    /// que se aplicará a la consulta (nunca el que diga el cliente).
    /// </summary>
    private async Task<(AmbitoReporte? Ambito, ActionResult? Error)> PrepararAsync(string codigo, FiltroReporte? filtro, CancellationToken ct)
    {
        var definicion = CatalogoReportes.Buscar(codigo);
        if (definicion is null) return (null, NoEncontrado("El reporte no existe."));
        var alcance = await SedesAlcanceAsync(ct);
        if (Permitido(definicion, await AccesosPropiosAsync(ct), alcance) is { } motivo) return (null, Prohibido(motivo));
        if (filtro is not null)
        {
            if (filtro.Desde is DateOnly d && filtro.Hasta is DateOnly h && d > h)
                return (null, Invalido("La fecha inicial no puede ser posterior a la fecha final."));
            if (filtro.IdSede is int s && (!await Db.Sedes.AnyAsync(x => x.IdSede == s, ct) || !EnAlcance(alcance, s)))
                return (null, Prohibido("La sede no existe en tu organización o no está en tu alcance."));
            if (filtro.IdArea is int a)
            {
                var sedeArea = await Db.Areas.AsNoTracking().Where(x => x.IdArea == a).Select(x => (int?)x.IdSede).SingleOrDefaultAsync(ct);
                if (sedeArea is null || !EnAlcance(alcance, sedeArea.Value))
                    return (null, Prohibido("El destino no existe en tu organización o no está en tu alcance."));
            }
        }
        return (new AmbitoReporte(OrganizacionActiva, alcance), null);
    }

    /// <summary>null = permitido; si no, el motivo de la denegación.</summary>
    private static string? Permitido(DefinicionReporte definicion, IReadOnlyDictionary<string, AccionesModulo> propios, List<int>? alcance)
    {
        if (!definicion.ModulosFuente.Any(m => propios.TryGetValue(m, out var acciones) && acciones.Consultar))
            return "Tu perfil no puede consultar la información de este reporte.";
        if (definicion.SoloAlcanceOrganizacion && alcance is not null)
            return "Este reporte no se puede limitar por sede: requiere alcance sobre toda la organización.";
        return null;
    }

    /// <summary>Encabezado corporativo: marca de la sede filtrada (si está en el alcance) o la general, con su logo (ADR-032).</summary>
    private async Task<EncabezadoReporte> EncabezadoAsync(string codigo, FiltroReporte filtro, AmbitoReporte ambito, ResultadoReporteDto resultado, CancellationToken ct)
    {
        var definicion = CatalogoReportes.Buscar(codigo)!;
        var marca = await marcas.ResolverAsync(ambito.IdOrganizacion, filtro.IdSede, ct);
        byte[]? logo = null;
        if (marca.IdArchivoLogo is Guid idLogo && await archivos.AbrirAsync(idLogo, ct) is { } abierto)
        {
            await using var flujo = abierto.Contenido;
            if (abierto.Archivo.TamanoBytes <= AlmacenamientoArchivos.TamanoMaximoImagen)
            {
                using var memoria = new MemoryStream();
                await flujo.CopyToAsync(memoria, ct);
                logo = exportador.NormalizarLogo(memoria.ToArray());
            }
        }
        var organizacion = await Db.Organizaciones.AsNoTracking().Where(x => x.IdOrganizacion == ambito.IdOrganizacion)
            .Select(x => new { x.Identificacion, x.Correo, x.Telefono, x.ZonaHoraria }).SingleAsync(ct);
        var idUsuario = User.IdUsuario();
        var usuario = await Db.Usuarios.AsNoTracking().Where(x => x.IdUsuario == idUsuario).Select(x => x.Correo).SingleOrDefaultAsync(ct);
        return new EncabezadoReporte
        {
            Organizacion = marca.Nombre,
            Identificacion = organizacion.Identificacion is { Length: > 0 } nit ? $"NIT/ID {nit}" : null,
            Contacto = string.Join(" · ", new[] { organizacion.Correo, organizacion.Telefono }.Where(x => !string.IsNullOrWhiteSpace(x))),
            PiePagina = marca.PiePagina,
            ColorPrimario = marca.Personalizada || marca.SedePersonalizada ? marca.ColorPrimario : "#6953DA",
            Logo = logo,
            NombreReporte = definicion.Nombre,
            Descripcion = definicion.Descripcion,
            GeneradoEnLocal = ReglasVisita.HoraLocal(resultado.GeneradoEn, organizacion.ZonaHoraria),
            ZonaHoraria = organizacion.ZonaHoraria,
            GeneradoPor = usuario ?? "Usuario",
            Periodo = Services.Reportes.ReportesService.Periodo(filtro),
            Filtros = await reportes.DescribirFiltrosAsync(codigo, filtro, ct),
        };
    }
}
