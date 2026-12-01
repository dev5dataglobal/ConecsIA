using ApiConecsia.Helpers;
using ApiConecsia.Services;
using ConecsIA.Application.DTOs;
using ConecsIA.Application.Interfaces;
using ConecsIA.Application.Seguridad;
using ConecsIA.Domain.Entities;
using ConecsIA.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiConecsia.Controllers;

/// <summary>
/// Marca de la organización activa para el correo de acceso y el carnet digital (logo, colores, nombre comercial, remitente,
/// textos). Siempre opera sobre la organización activa validada en servidor; sin configuración rige la marca de ConecsIA.
/// El logo es el de la organización (se carga en Organizaciones). Permisos: Organizaciones·Consultar / ·Editar.
/// </summary>
[Route("api/administracion/marca")]
public sealed class MarcaOrganizacionController(
    ConecsiaDbContext db,
    IOrganizationContext organizationContext,
    IModuloAccesoService accesos,
    MarcaService marcas,
    AlmacenamientoArchivos archivos) : AdministracionControllerBase(db, organizationContext, accesos)
{
    [HttpGet]
    [RequiereModulo(CodigosModulo.Organizaciones, AccionModulo.Consultar)]
    public async Task<ActionResult<MarcaOrganizacionDto>> Obtener(CancellationToken ct) => Ok(Proyectar(await marcas.ResolverAsync(OrganizacionActiva, ct)));

    /// <summary>Guarda la marca (crea o actualiza) y los parámetros de terminología y notificación. Auditado con valor anterior y nuevo.</summary>
    [HttpPut]
    [RequiereModulo(CodigosModulo.Organizaciones, AccionModulo.Editar)]
    public async Task<ActionResult<MarcaOrganizacionDto>> Guardar([FromBody] MarcaOrganizacionDto request, CancellationToken ct)
    {
        var anterior = Proyectar(await marcas.ResolverAsync(OrganizacionActiva, ct));
        var marca = await Db.MarcasOrganizacion.SingleOrDefaultAsync(ct);
        if (marca is null)
        {
            marca = new MarcaOrganizacion { IdOrganizacion = OrganizacionActiva };
            Db.MarcasOrganizacion.Add(marca);
        }
        marca.NombreComercial = Limpiar(request.NombreComercial);
        marca.ColorPrimario = request.ColorPrimario.ToUpperInvariant();
        marca.ColorSecundario = request.ColorSecundario.ToUpperInvariant();
        marca.RemitenteNombre = Limpiar(request.RemitenteNombre);
        marca.RemitenteCorreo = Limpiar(request.RemitenteCorreo);
        marca.PiePagina = Limpiar(request.PiePagina);
        marca.TextoBienvenida = Limpiar(request.TextoBienvenida);
        marca.TextoInstrucciones = Limpiar(request.TextoInstrucciones);
        marca.Idioma = request.Idioma;
        marca.ActualizadoEn = DateTime.UtcNow;
        marca.IdUsuarioActualiza = User.IdUsuario();
        await FijarParametroAsync(MarcaService.ParametroTerminologiaDestino, request.TerminologiaDestino.Trim(), ct);
        await FijarParametroAsync(MarcaService.ParametroNotificarCambios, request.NotificarCambios, ct);
        var actual = Proyectar(await ResolverTrasGuardarAsync(marca, request, ct));
        Auditar(OrganizacionActiva, "ModificarMarca", "MarcaOrganizacion", OrganizacionActiva.ToString(), anterior, actual);
        await Db.SaveChangesAsync(ct);
        return Ok(actual);
    }

    /// <summary>Vista previa del correo y del carnet con la marca enviada (sin guardarla) y datos de muestra.</summary>
    [HttpPost("vista-previa")]
    [RequiereModulo(CodigosModulo.Organizaciones, AccionModulo.Editar)]
    public async Task<ActionResult<VistaPreviaMarcaDto>> VistaPrevia([FromBody] MarcaOrganizacionDto request, CancellationToken ct)
    {
        var organizacion = await Db.Organizaciones.AsNoTracking().Where(x => x.IdOrganizacion == OrganizacionActiva)
            .Select(x => new { x.Nombre, x.IdArchivoLogo, x.Correo, x.Telefono }).SingleAsync(ct);
        var marca = new MarcaResuelta(
            OrganizacionActiva, Limpiar(request.NombreComercial) ?? organizacion.Nombre, request.ColorPrimario, request.ColorSecundario, organizacion.IdArchivoLogo,
            Limpiar(request.PiePagina), Limpiar(request.TextoBienvenida), Limpiar(request.TextoInstrucciones), Limpiar(request.RemitenteNombre),
            Limpiar(request.RemitenteCorreo), request.Idioma, request.TerminologiaDestino.Trim(), request.NotificarCambios, true);

        string? logo = null;
        if (marca.IdArchivoLogo is Guid id && await archivos.AbrirAsync(id, ct) is { } abierto)
        {
            await using var flujo = abierto.Contenido;
            using var memoria = new MemoryStream();
            await flujo.CopyToAsync(memoria, ct);
            logo = $"data:{abierto.Archivo.TipoContenido};base64,{Convert.ToBase64String(memoria.ToArray())}";
        }

        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
        var carnet = new CarnetDto
        {
            Estado = "ACTIVO", ConsultadoEn = DateTime.UtcNow, ZonaHoraria = "America/Bogota", ConsultadoLocal = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"),
            Marca = CarnetService.ProyectarMarca(marca), Nombre = "María Pérez", TipoPersona = "Visitante", DocumentoEnmascarado = "****5678",
            Organizacion = marca.Nombre, Sede = "Sede principal", EtiquetaDestino = marca.EtiquetaDestino, Destino = "101", Autorizador = "Carlos Gómez",
            Vigencia = new VigenciaCarnetDto
            {
                Modalidad = "recurrente", Desde = hoy, Hasta = hoy.AddDays(30),
                Franjas = [new FranjaCarnetDto { DiaSemana = 1, Dia = "Lunes", HoraInicio = "08:00", HoraFin = "17:00" }],
            },
        };
        var modelo = EnvioAccesoService.ArmarModelo(NotificadorAcceso.Aprobado, marca, carnet,
            string.Join(" · ", new[] { organizacion.Correo, organizacion.Telefono }.Where(x => !string.IsNullOrWhiteSpace(x))));
        modelo["tiene_logo"] = logo is not null;
        modelo["enlace"] = "#";
        var html = PlantillasCorreo.Renderizar("AccesoAprobado.html.scriban", modelo)
            .Replace("cid:qr", "data:image/png;base64," + Convert.ToBase64String(GeneradorQr.Png("https://ejemplo.conecsia.co/acceso/v/muestra")))
            .Replace("cid:logo", logo ?? "");
        return Ok(new VistaPreviaMarcaDto { Asunto = (string)modelo["asunto"]!, CorreoHtml = html, Carnet = carnet, LogoDataUri = logo });
    }

    private static MarcaOrganizacionDto Proyectar(MarcaResuelta m) => new()
    {
        NombreComercial = m.Personalizada ? m.Nombre : null, ColorPrimario = m.ColorPrimario, ColorSecundario = m.ColorSecundario,
        RemitenteNombre = m.RemitenteNombre, RemitenteCorreo = m.RemitenteCorreo, PiePagina = m.PiePagina, TextoBienvenida = m.Bienvenida,
        TextoInstrucciones = m.Instrucciones, Idioma = m.Idioma, TerminologiaDestino = m.EtiquetaDestino, NotificarCambios = m.NotificarCambios,
        TieneLogo = m.IdArchivoLogo is not null, Personalizada = m.Personalizada,
    };

    /// <summary>Lo que quedará efectivo tras guardar, sin otra consulta: la marca recién asignada más los parámetros enviados.</summary>
    private async Task<MarcaResuelta> ResolverTrasGuardarAsync(MarcaOrganizacion marca, MarcaOrganizacionDto request, CancellationToken ct)
    {
        var organizacion = await Db.Organizaciones.AsNoTracking().Where(x => x.IdOrganizacion == OrganizacionActiva)
            .Select(x => new { x.Nombre, x.IdArchivoLogo }).SingleAsync(ct);
        return new MarcaResuelta(
            OrganizacionActiva, marca.NombreComercial ?? organizacion.Nombre, marca.ColorPrimario, marca.ColorSecundario, organizacion.IdArchivoLogo, marca.PiePagina,
            marca.TextoBienvenida, marca.TextoInstrucciones, marca.RemitenteNombre, marca.RemitenteCorreo, marca.Idioma,
            request.TerminologiaDestino.Trim(), request.NotificarCambios, true);
    }

    private async Task FijarParametroAsync(string clave, string valor, CancellationToken ct)
    {
        var parametro = await Db.ParametrosOrganizacion.SingleOrDefaultAsync(x => x.Clave == clave, ct);
        if (parametro is null) Db.ParametrosOrganizacion.Add(new ParametroOrganizacion { IdOrganizacion = OrganizacionActiva, Clave = clave, Valor = valor, ActualizadoEn = DateTime.UtcNow });
        else { parametro.Valor = valor; parametro.ActualizadoEn = DateTime.UtcNow; }
    }
}
