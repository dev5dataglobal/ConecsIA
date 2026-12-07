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
/// Marca del correo de acceso y del carnet digital (logo, colores, nombre comercial, remitente, textos) de la organización activa
/// validada en servidor. Dos niveles con herencia campo a campo: la configuración <b>general</b> (base de todas las sedes; sin
/// ella rige la marca de ConecsIA) y la <b>personalización por sede</b>, que solo guarda lo que cambia y prevalece sobre la
/// general. El logo general es el de la organización (Organizaciones); una sede puede tener uno propio.
/// Permisos: Organizaciones·Consultar / ·Editar; por sede, además, la sede debe estar en el alcance de la membresía.
/// </summary>
[Route("api/administracion/marca")]
public sealed class MarcaOrganizacionController(
    ConecsiaDbContext db,
    IOrganizationContext organizationContext,
    IModuloAccesoService accesos,
    MarcaService marcas,
    AlmacenamientoArchivos archivos,
    EnlacesPublicos enlaces) : AdministracionControllerBase(db, organizationContext, accesos)
{
    private const string EntidadSede = "MarcaSede";

    // ---------- Configuración general ----------

    [HttpGet]
    [RequiereModulo(CodigosModulo.Organizaciones, AccionModulo.Consultar)]
    public async Task<ActionResult<MarcaOrganizacionDto>> Obtener(CancellationToken ct) => Ok(Proyectar(await marcas.ResolverAsync(OrganizacionActiva, ct)));

    /// <summary>Guarda la configuración general (crea o actualiza) y los parámetros de terminología y notificación. No toca las personalizaciones de las sedes.</summary>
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

    /// <summary>Vista previa del correo y del carnet con la configuración general enviada (sin guardarla) y datos de muestra.</summary>
    [HttpPost("vista-previa")]
    [RequiereModulo(CodigosModulo.Organizaciones, AccionModulo.Editar)]
    public async Task<ActionResult<VistaPreviaMarcaDto>> VistaPrevia([FromBody] MarcaOrganizacionDto request, CancellationToken ct)
    {
        var organizacion = await Db.Organizaciones.AsNoTracking().Where(x => x.IdOrganizacion == OrganizacionActiva)
            .Select(x => new { x.Nombre, x.IdArchivoLogo }).SingleAsync(ct);
        var marca = new MarcaResuelta(
            OrganizacionActiva, Limpiar(request.NombreComercial) ?? organizacion.Nombre, request.ColorPrimario, request.ColorSecundario, organizacion.IdArchivoLogo,
            Limpiar(request.PiePagina), Limpiar(request.TextoBienvenida), Limpiar(request.TextoInstrucciones), Limpiar(request.RemitenteNombre),
            Limpiar(request.RemitenteCorreo), request.Idioma, request.TerminologiaDestino.Trim(), request.NotificarCambios, true);
        return Ok(await ArmarVistaPreviaAsync(marca, "Sede principal", ct));
    }

    // ---------- Personalización por sede ----------

    /// <summary>Sedes de la organización (en el alcance del usuario) y si tienen personalización propia.</summary>
    [HttpGet("sedes")]
    [RequiereModulo(CodigosModulo.Organizaciones, AccionModulo.Consultar)]
    public async Task<ActionResult<IEnumerable<MarcaSedeResumenDto>>> ListarSedes(CancellationToken ct)
    {
        var alcance = await SedesAlcanceAsync(ct);
        var sedes = await Db.Sedes.AsNoTracking().Where(x => alcance == null || alcance.Contains(x.IdSede))
            .OrderByDescending(x => x.Activo).ThenBy(x => x.Nombre).Select(x => new { x.IdSede, x.Nombre, x.Activo }).ToListAsync(ct);
        var propias = await Db.MarcasSede.AsNoTracking().ToDictionaryAsync(x => x.IdSede, ct);
        return Ok(sedes
            // Una sede inactiva solo se lista si conserva una personalización (para consultarla o restablecerla).
            .Where(s => s.Activo || propias.ContainsKey(s.IdSede))
            .Select(s =>
            {
                var propia = propias.GetValueOrDefault(s.IdSede);
                return new MarcaSedeResumenDto
                {
                    IdSede = s.IdSede, Sede = s.Nombre, SedeActiva = s.Activo, Personalizada = propia is not null,
                    CamposPersonalizados = propia is null ? 0 : CamposPersonalizados(propia), TieneLogoPropio = propia?.IdArchivoLogo is not null,
                    ActualizadoEn = propia?.ActualizadoEn,
                };
            }));
    }

    /// <summary>Personalización de la sede, la configuración general de la que hereda y el resultado efectivo.</summary>
    [HttpGet("sedes/{idSede:int}")]
    [RequiereModulo(CodigosModulo.Organizaciones, AccionModulo.Consultar)]
    public async Task<ActionResult<MarcaSedeDto>> ObtenerSede(int idSede, CancellationToken ct)
    {
        if (await SedeAsync(idSede, ct) is not { } sede) return NoEncontrado("La sede no existe o no está en tu alcance.");
        return Ok(await ProyectarSedeAsync(sede.IdSede, sede.Nombre, ct));
    }

    /// <summary>
    /// Crea o actualiza la personalización de la sede. Cada campo vacío hereda de la configuración general. Si no queda ningún
    /// campo ni logo propio, la personalización se elimina (la sede vuelve a usar la general). Auditado con valor anterior y nuevo.
    /// </summary>
    [HttpPut("sedes/{idSede:int}")]
    [RequiereModulo(CodigosModulo.Organizaciones, AccionModulo.Editar)]
    public async Task<ActionResult<MarcaSedeDto>> GuardarSede(int idSede, [FromBody] MarcaSedeEntrada request, CancellationToken ct)
    {
        if (await SedeAsync(idSede, ct) is not { } sede) return NoEncontrado("La sede no existe o no está en tu alcance.");
        var propia = await Db.MarcasSede.SingleOrDefaultAsync(x => x.IdSede == idSede, ct);
        var anterior = propia is null ? null : Resumen(propia);
        var ahora = DateTime.UtcNow;
        if (propia is null)
        {
            propia = new MarcaSede { IdOrganizacion = OrganizacionActiva, IdSede = idSede, CreadoEn = ahora };
            Db.MarcasSede.Add(propia);
        }
        propia.NombreComercial = Limpiar(request.NombreComercial);
        propia.ColorPrimario = Limpiar(request.ColorPrimario)?.ToUpperInvariant();
        propia.ColorSecundario = Limpiar(request.ColorSecundario)?.ToUpperInvariant();
        propia.RemitenteNombre = Limpiar(request.RemitenteNombre);
        propia.RemitenteCorreo = Limpiar(request.RemitenteCorreo);
        propia.PiePagina = Limpiar(request.PiePagina);
        propia.TextoBienvenida = Limpiar(request.TextoBienvenida);
        propia.TextoInstrucciones = Limpiar(request.TextoInstrucciones);
        propia.TerminologiaDestino = Limpiar(request.TerminologiaDestino);
        propia.ActualizadoEn = ahora;
        propia.IdUsuarioActualiza = User.IdUsuario();

        if (CamposPersonalizados(propia) == 0 && propia.IdArchivoLogo is null)
        {
            // Nada propio: no se guarda una fila vacía; la sede hereda todo de la general.
            Db.MarcasSede.Remove(propia);
            if (anterior is not null) Auditar(OrganizacionActiva, "RestablecerMarcaSede", EntidadSede, idSede.ToString(), anterior, null);
        }
        else Auditar(OrganizacionActiva, anterior is null ? "CrearMarcaSede" : "ModificarMarcaSede", EntidadSede, idSede.ToString(), anterior, Resumen(propia));
        // Alta concurrente de la misma sede: la clave primaria (id_sede) rechaza la segunda.
        if (!await GuardarAsync(ct)) return Conflicto("Otro usuario personalizó esta sede al mismo tiempo. Vuelve a cargarla.");
        return Ok(await ProyectarSedeAsync(sede.IdSede, sede.Nombre, ct));
    }

    /// <summary>Elimina la personalización de la sede (incluido su logo propio): vuelve a usar la configuración general. Auditado.</summary>
    [HttpDelete("sedes/{idSede:int}")]
    [RequiereModulo(CodigosModulo.Organizaciones, AccionModulo.Editar)]
    public async Task<ActionResult<MarcaSedeDto>> RestablecerSede(int idSede, CancellationToken ct)
    {
        if (await SedeAsync(idSede, ct) is not { } sede) return NoEncontrado("La sede no existe o no está en tu alcance.");
        var propia = await Db.MarcasSede.SingleOrDefaultAsync(x => x.IdSede == idSede, ct);
        if (propia is not null)
        {
            Auditar(OrganizacionActiva, "RestablecerMarcaSede", EntidadSede, idSede.ToString(), Resumen(propia), null);
            Db.MarcasSede.Remove(propia);
            await Db.SaveChangesAsync(ct);
        }
        return Ok(await ProyectarSedeAsync(sede.IdSede, sede.Nombre, ct));
    }

    /// <summary>Carga o reemplaza el logo propio de la sede (PNG, JPEG o WebP, máximo 2 MB). El archivo anterior se conserva.</summary>
    [HttpPost("sedes/{idSede:int}/logo")]
    [RequiereModulo(CodigosModulo.Organizaciones, AccionModulo.Editar)]
    [RequestSizeLimit(AlmacenamientoArchivos.TamanoMaximoImagen + 64 * 1024)]
    public async Task<ActionResult<MarcaSedeDto>> CargarLogoSede(int idSede, IFormFile? archivo, CancellationToken ct)
    {
        if (await SedeAsync(idSede, ct) is not { } sede) return NoEncontrado("La sede no existe o no está en tu alcance.");
        if (archivo is null || archivo.Length == 0) return Invalido("Seleccione una imagen.");
        if (archivo.Length > AlmacenamientoArchivos.TamanoMaximoImagen) return Invalido("El logo no puede superar 2 MB.");
        using var memoria = new MemoryStream();
        await archivo.CopyToAsync(memoria, ct);
        var contenido = memoria.ToArray();
        var tipo = AlmacenamientoArchivos.TipoImagen(contenido);
        if (tipo is null) return Invalido("El logo debe ser una imagen PNG, JPEG o WebP.");

        var guardado = await archivos.GuardarAsync(contenido, tipo, OrganizacionActiva, User.IdUsuario()!.Value, ct);
        var ahora = DateTime.UtcNow;
        var propia = await Db.MarcasSede.SingleOrDefaultAsync(x => x.IdSede == idSede, ct);
        if (propia is null)
        {
            propia = new MarcaSede { IdOrganizacion = OrganizacionActiva, IdSede = idSede, CreadoEn = ahora };
            Db.MarcasSede.Add(propia);
        }
        var anterior = propia.IdArchivoLogo;
        propia.IdArchivoLogo = guardado.IdArchivo;
        propia.ActualizadoEn = ahora;
        propia.IdUsuarioActualiza = User.IdUsuario();
        Auditar(OrganizacionActiva, "CargarLogoSede", EntidadSede, idSede.ToString(), new { IdArchivoLogo = anterior }, new { propia.IdArchivoLogo });
        if (!await GuardarAsync(ct)) return Conflicto("Otro usuario personalizó esta sede al mismo tiempo. Vuelve a cargarla.");
        return Ok(await ProyectarSedeAsync(sede.IdSede, sede.Nombre, ct));
    }

    /// <summary>Quita el logo propio de la sede: vuelve a usar el de la organización.</summary>
    [HttpDelete("sedes/{idSede:int}/logo")]
    [RequiereModulo(CodigosModulo.Organizaciones, AccionModulo.Editar)]
    public async Task<ActionResult<MarcaSedeDto>> QuitarLogoSede(int idSede, CancellationToken ct)
    {
        if (await SedeAsync(idSede, ct) is not { } sede) return NoEncontrado("La sede no existe o no está en tu alcance.");
        var propia = await Db.MarcasSede.SingleOrDefaultAsync(x => x.IdSede == idSede, ct);
        if (propia?.IdArchivoLogo is not null)
        {
            Auditar(OrganizacionActiva, "QuitarLogoSede", EntidadSede, idSede.ToString(), new { propia.IdArchivoLogo }, null);
            propia.IdArchivoLogo = null;
            propia.ActualizadoEn = DateTime.UtcNow;
            propia.IdUsuarioActualiza = User.IdUsuario();
            if (CamposPersonalizados(propia) == 0) Db.MarcasSede.Remove(propia);
            await Db.SaveChangesAsync(ct);
        }
        return Ok(await ProyectarSedeAsync(sede.IdSede, sede.Nombre, ct));
    }

    /// <summary>Vista previa del correo y del carnet de la sede con la personalización enviada (sin guardarla) sobre la general guardada.</summary>
    [HttpPost("sedes/{idSede:int}/vista-previa")]
    [RequiereModulo(CodigosModulo.Organizaciones, AccionModulo.Editar)]
    public async Task<ActionResult<VistaPreviaMarcaDto>> VistaPreviaSede(int idSede, [FromBody] MarcaSedeEntrada request, CancellationToken ct)
    {
        if (await SedeAsync(idSede, ct) is not { } sede) return NoEncontrado("La sede no existe o no está en tu alcance.");
        var logo = await Db.MarcasSede.AsNoTracking().Where(x => x.IdSede == idSede).Select(x => x.IdArchivoLogo).SingleOrDefaultAsync(ct);
        var marca = MarcaService.Aplicar(await marcas.ResolverAsync(OrganizacionActiva, ct), AEntidad(idSede, request, logo));
        return Ok(await ArmarVistaPreviaAsync(marca, sede.Nombre, ct));
    }

    // ---------- Apoyo ----------

    private async Task<(int IdSede, string Nombre)?> SedeAsync(int idSede, CancellationToken ct)
    {
        var sede = await Db.Sedes.AsNoTracking().Where(x => x.IdSede == idSede).Select(x => new { x.IdSede, x.Nombre }).SingleOrDefaultAsync(ct);
        if (sede is null || !EnAlcance(await SedesAlcanceAsync(ct), sede.IdSede)) return null;
        return (sede.IdSede, sede.Nombre);
    }

    private async Task<MarcaSedeDto> ProyectarSedeAsync(int idSede, string nombre, CancellationToken ct)
    {
        var general = await marcas.ResolverAsync(OrganizacionActiva, ct);
        var propia = await Db.MarcasSede.AsNoTracking().SingleOrDefaultAsync(x => x.IdSede == idSede, ct);
        return new MarcaSedeDto
        {
            IdSede = idSede, Sede = nombre, Personalizada = propia is not null, TieneLogoPropio = propia?.IdArchivoLogo is not null, ActualizadoEn = propia?.ActualizadoEn,
            Personalizacion = propia is null ? new MarcaSedeEntrada() : new MarcaSedeEntrada
            {
                NombreComercial = propia.NombreComercial, ColorPrimario = propia.ColorPrimario, ColorSecundario = propia.ColorSecundario,
                RemitenteNombre = propia.RemitenteNombre, RemitenteCorreo = propia.RemitenteCorreo, PiePagina = propia.PiePagina,
                TextoBienvenida = propia.TextoBienvenida, TextoInstrucciones = propia.TextoInstrucciones, TerminologiaDestino = propia.TerminologiaDestino,
            },
            General = Proyectar(general),
            Efectiva = Proyectar(MarcaService.Aplicar(general, propia)),
        };
    }

    private MarcaSede AEntidad(int idSede, MarcaSedeEntrada x, Guid? logo) => new()
    {
        IdOrganizacion = OrganizacionActiva, IdSede = idSede, NombreComercial = Limpiar(x.NombreComercial), ColorPrimario = Limpiar(x.ColorPrimario)?.ToUpperInvariant(),
        ColorSecundario = Limpiar(x.ColorSecundario)?.ToUpperInvariant(), RemitenteNombre = Limpiar(x.RemitenteNombre), RemitenteCorreo = Limpiar(x.RemitenteCorreo),
        PiePagina = Limpiar(x.PiePagina), TextoBienvenida = Limpiar(x.TextoBienvenida), TextoInstrucciones = Limpiar(x.TextoInstrucciones),
        TerminologiaDestino = Limpiar(x.TerminologiaDestino), IdArchivoLogo = logo,
    };

    private static int CamposPersonalizados(MarcaSede x) =>
        new[] { x.NombreComercial, x.ColorPrimario, x.ColorSecundario, x.RemitenteNombre, x.RemitenteCorreo, x.PiePagina, x.TextoBienvenida, x.TextoInstrucciones, x.TerminologiaDestino }
            .Count(v => !string.IsNullOrWhiteSpace(v));

    private static object Resumen(MarcaSede x) => new
    {
        x.IdSede, x.NombreComercial, x.ColorPrimario, x.ColorSecundario, x.RemitenteNombre, x.RemitenteCorreo, x.PiePagina, x.TextoBienvenida,
        x.TextoInstrucciones, x.TerminologiaDestino, x.IdArchivoLogo,
    };

    /// <summary>
    /// Correo y carnet de muestra con la marca dada. El enlace «Ver mi carnet de acceso» se arma con la dirección base del entorno
    /// (Sesion:UrlFrontend), igual que en el correo real, con un token reservado que no es válido: la vista previa del panel
    /// intercepta el clic y muestra el carnet de muestra en lugar de navegar.
    /// </summary>
    private async Task<VistaPreviaMarcaDto> ArmarVistaPreviaAsync(MarcaResuelta marca, string sede, CancellationToken ct)
    {
        var organizacion = await Db.Organizaciones.AsNoTracking().Where(x => x.IdOrganizacion == OrganizacionActiva)
            .Select(x => new { x.Correo, x.Telefono }).SingleAsync(ct);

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
            Organizacion = marca.Nombre, Sede = sede, EtiquetaDestino = marca.EtiquetaDestino, Destino = "101", Autorizador = "Carlos Gómez",
            Vigencia = new VigenciaCarnetDto
            {
                Modalidad = "recurrente", Desde = hoy, Hasta = hoy.AddDays(30),
                Franjas = [new FranjaCarnetDto { DiaSemana = 1, Dia = "Lunes", HoraInicio = "08:00", HoraFin = "17:00" }],
            },
        };
        var modelo = EnvioAccesoService.ArmarModelo(NotificadorAcceso.Aprobado, marca, carnet,
            string.Join(" · ", new[] { organizacion.Correo, organizacion.Telefono }.Where(x => !string.IsNullOrWhiteSpace(x))));
        modelo["tiene_logo"] = logo is not null;
        var enlace = enlaces.UrlBase is null ? EnlacesPublicos.RutaCarnet + EnlacesPublicos.TokenVistaPrevia : enlaces.Carnet(EnlacesPublicos.TokenVistaPrevia);
        modelo["enlace"] = enlace;
        var html = PlantillasCorreo.Renderizar("AccesoAprobado.html.scriban", modelo)
            .Replace("cid:qr", "data:image/png;base64," + Convert.ToBase64String(GeneradorQr.Png(enlace)))
            .Replace("cid:logo", logo ?? "");
        return new VistaPreviaMarcaDto { Asunto = (string)modelo["asunto"]!, CorreoHtml = html, Carnet = carnet, LogoDataUri = logo, EnlaceCarnet = enlace };
    }

    private static MarcaOrganizacionDto Proyectar(MarcaResuelta m) => new()
    {
        NombreComercial = m.Personalizada || m.SedePersonalizada ? m.Nombre : null, ColorPrimario = m.ColorPrimario, ColorSecundario = m.ColorSecundario,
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
