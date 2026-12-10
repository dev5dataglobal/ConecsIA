using System.Linq.Expressions;
using System.Text.Json;
using ApiConecsia.Helpers;
using ApiConecsia.Services;
using ApiConecsia.Services.Notificaciones;
using ConecsIA.Application.DTOs;
using ConecsIA.Application.Interfaces;
using ConecsIA.Application.Seguridad;
using ConecsIA.Domain.Entities;
using ConecsIA.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiConecsia.Controllers;

/// <summary>
/// Configuración de alertas y notificaciones por organización (RF-21/RF-22, ADR-038): catálogo de eventos con su configuración
/// (canales, prioridad, reglas de destinatarios, umbrales, recordatorios, agrupación y plantilla), plantillas de correo con
/// versiones y vista previa, historial de eventos y de envíos con reintento controlado. Consultar = Configuración de
/// notificaciones·Consultar; cambiar = ·Editar. Todo contra la organización activa validada en servidor; cada cambio auditado.
/// </summary>
[Route("api/notificaciones/configuracion")]
[Produces("application/json")]
public sealed class ConfiguracionNotificacionesController(
    ConecsiaDbContext db, IOrganizationContext organizationContext, IModuloAccesoService accesos, MarcaService marcas, IEnviadorCorreo correo)
    : AdministracionControllerBase(db, organizationContext, accesos)
{
    private const string Modulo = CodigosModulo.ConfigNotificaciones;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // ---------- Eventos ----------

    /// <summary>Catálogo con la configuración vigente de cada evento (propia o predeterminada).</summary>
    [HttpGet("eventos")]
    [RequiereModulo(Modulo, AccionModulo.Consultar)]
    public async Task<ActionResult<List<ConfiguracionEventoDto>>> Eventos(CancellationToken ct)
    {
        var catalogo = await Db.EventosCatalogo.AsNoTracking().Where(x => x.Activo).OrderBy(x => x.Orden).ToListAsync(ct);
        var propias = await Db.EventosConfiguracion.AsNoTracking().ToDictionaryAsync(x => x.CodigoEvento, ct);
        return Ok(catalogo.Select(c => Proyectar(c, propias.GetValueOrDefault(c.Codigo))).ToList());
    }

    /// <summary>
    /// Página del catálogo filtrada por categoría (vacía = todas), con el conteo de eventos por categoría. Solo se proyecta la
    /// página pedida; la configuración propia se consulta únicamente para esos eventos.
    /// </summary>
    [HttpGet("eventos/pagina")]
    [RequiereModulo(Modulo, AccionModulo.Consultar)]
    public async Task<ActionResult<PaginaEventosDto>> EventosPaginados([FromQuery] string? categoria, [FromQuery] int pagina = 1, [FromQuery] int tamano = 7, CancellationToken ct = default)
    {
        pagina = Math.Max(1, pagina);
        tamano = Math.Clamp(tamano, 1, 50);
        var activos = Db.EventosCatalogo.AsNoTracking().Where(x => x.Activo);
        var porCategoria = await activos.GroupBy(x => x.Categoria).Select(g => new { g.Key, Total = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Total, ct);
        var filtrados = string.IsNullOrWhiteSpace(categoria) ? activos : activos.Where(x => x.Categoria == categoria);
        var total = await filtrados.CountAsync(ct);
        var catalogo = await filtrados.OrderBy(x => x.Orden).ThenBy(x => x.Codigo).Skip((pagina - 1) * tamano).Take(tamano).ToListAsync(ct);
        var codigos = catalogo.Select(x => x.Codigo).ToList();
        var propias = await Db.EventosConfiguracion.AsNoTracking().Where(x => codigos.Contains(x.CodigoEvento)).ToDictionaryAsync(x => x.CodigoEvento, ct);
        return Ok(new PaginaEventosDto
        {
            Items = catalogo.Select(c => Proyectar(c, propias.GetValueOrDefault(c.Codigo))).ToList(),
            Total = total, Pagina = pagina, Tamano = tamano, PorCategoria = porCategoria,
        });
    }

    /// <summary>Guarda la configuración del evento (crea la fila propia si no existe). Versión optimista.</summary>
    [HttpPut("eventos/{codigo}")]
    [RequiereModulo(Modulo, AccionModulo.Editar)]
    public async Task<ActionResult<ConfiguracionEventoDto>> Guardar(string codigo, [FromBody] ConfiguracionEventoEntrada request, CancellationToken ct)
    {
        var catalogo = await Db.EventosCatalogo.AsNoTracking().SingleOrDefaultAsync(x => x.Codigo == codigo && x.Activo, ct);
        if (catalogo is null) return NoEncontrado("El evento no existe en el catálogo.");
        if (await ValidarAsync(catalogo, request, ct) is { } error) return Invalido(error);

        var fila = await Db.EventosConfiguracion.SingleOrDefaultAsync(x => x.CodigoEvento == codigo, ct);
        if ((fila?.Version ?? 0) != request.Version) return Conflicto("Otro usuario cambió esta configuración. Recarga para ver la versión actual.");
        var anterior = fila is null ? null : Proyectar(catalogo, fila);
        var nueva = fila is null;
        fila ??= new EventoConfiguracion { IdOrganizacion = OrganizacionActiva, CodigoEvento = codigo, Version = 0 };
        fila.Activo = request.Activo || catalogo.Obligatorio;
        fila.AlertaInterna = request.AlertaInterna || catalogo.Obligatorio;
        fila.Correo = request.Correo && catalogo.CorreoDisponible;
        fila.Prioridad = request.Prioridad!;
        fila.Reglas = Reglas(request.Reglas).Serializar();
        fila.UmbralMinutos = request.UmbralMinutos;
        fila.RecordatorioMinutos = catalogo.AdmiteRecordatorio ? request.RecordatorioMinutos : null;
        fila.MaximoRecordatorios = catalogo.AdmiteRecordatorio ? request.MaximoRecordatorios : null;
        fila.AgruparMinutos = request.AgruparMinutos is > 0 ? request.AgruparMinutos : null;
        fila.IdPlantilla = request.IdPlantilla;
        fila.ActualizadoEn = DateTime.UtcNow;
        fila.IdUsuarioActualiza = User.IdUsuario();
        fila.Version++;
        if (nueva) Db.EventosConfiguracion.Add(fila);
        Auditar(OrganizacionActiva, "ConfigurarEvento", "EventoConfiguracion", codigo, anterior, Proyectar(catalogo, fila));
        try
        {
            await Db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            Db.ChangeTracker.Clear();
            return Conflicto("Otro usuario cambió esta configuración al mismo tiempo. Recarga para ver la versión actual.");
        }
        return Ok(Proyectar(catalogo, fila));
    }

    /// <summary>Vuelve a los valores predeterminados del catálogo (elimina la fila propia; queda auditado).</summary>
    [HttpPost("eventos/{codigo}/restablecer")]
    [RequiereModulo(Modulo, AccionModulo.Editar)]
    public async Task<ActionResult<ConfiguracionEventoDto>> Restablecer(string codigo, CancellationToken ct)
    {
        var catalogo = await Db.EventosCatalogo.AsNoTracking().SingleOrDefaultAsync(x => x.Codigo == codigo && x.Activo, ct);
        if (catalogo is null) return NoEncontrado("El evento no existe en el catálogo.");
        var fila = await Db.EventosConfiguracion.SingleOrDefaultAsync(x => x.CodigoEvento == codigo, ct);
        if (fila is not null)
        {
            Auditar(OrganizacionActiva, "RestablecerEvento", "EventoConfiguracion", codigo, Proyectar(catalogo, fila), Proyectar(catalogo, null));
            Db.EventosConfiguracion.Remove(fila);
            await Db.SaveChangesAsync(ct);
        }
        return Ok(Proyectar(catalogo, null));
    }

    /// <summary>Opciones del formulario: módulos y acciones (para reglas por permiso), usuarios, prioridades y variables.</summary>
    [HttpGet("opciones")]
    [RequiereModulo(Modulo, AccionModulo.Consultar)]
    public async Task<ActionResult<OpcionesConfiguracionNotificacionesDto>> Opciones(CancellationToken ct) => Ok(new OpcionesConfiguracionNotificacionesDto
    {
        Modulos = await Db.AppModulos.AsNoTracking().Where(x => x.Activo).OrderBy(x => x.Orden).Select(x => new OpcionCodigoDto { Codigo = x.Codigo, Nombre = x.Nombre }).ToListAsync(ct),
        Acciones = [.. Enum.GetNames<AccionModulo>()],
        Usuarios = await (from m in Db.MembresiasOrganizacion.AsNoTracking()
                          join u in Db.Usuarios on m.IdUsuario equals u.IdUsuario
                          where (m.Estado == "Activa" || m.Estado == "Aceptada") && u.Activo
                          orderby u.Correo
                          select new OpcionSimpleDto { Id = u.IdUsuario, Nombre = u.Correo }).ToListAsync(ct),
        Prioridades = [.. Prioridades.Todas],
        Variables = PlantillasNotificacion.Todas.Select(x => new VariablePlantillaDto
        {
            Nombre = x.Nombre, Descripcion = x.Descripcion, Ejemplo = x.Ejemplo, Sensible = x.Sensible, Opcional = x.Opcional,
            Etiqueta = string.IsNullOrEmpty(x.Etiqueta) ? x.Descripcion : x.Etiqueta, Grupo = x.Grupo,
        }).ToList(),
        CorreoConfigurado = correo.Configurado,
    });

    private async Task<string?> ValidarAsync(EventoCatalogo catalogo, ConfiguracionEventoEntrada r, CancellationToken ct)
    {
        if (catalogo.Obligatorio && (!r.Activo || !r.AlertaInterna))
            return $"«{catalogo.Nombre}» es un evento obligatorio de seguridad: su alerta interna no puede desactivarse.";
        if (r.Correo && !catalogo.CorreoDisponible) return $"El correo de «{catalogo.Nombre}» lo envía otro proceso del sistema y no se configura aquí.";
        if (string.IsNullOrWhiteSpace(r.Prioridad) || !Prioridades.Todas.Contains(r.Prioridad)) return "La prioridad no es válida.";
        if (r.UmbralMinutos is < 1 or > 525600) return "El umbral o anticipación debe estar entre 1 minuto y 365 días.";
        if (!catalogo.RequiereUmbral && r.UmbralMinutos is not null) return "Este evento no usa umbral ni anticipación.";
        if (r.RecordatorioMinutos is < 5 or > 10080) return "La frecuencia de recordatorios debe estar entre 5 minutos y 7 días.";
        if (r.MaximoRecordatorios is < 1 or > 20) return "El máximo de recordatorios debe estar entre 1 y 20.";
        if (r.AgruparMinutos is < 0 or > 1440) return "La ventana de agrupación debe estar entre 0 y 1440 minutos.";
        var reglas = r.Reglas ?? new ReglasDestinatariosDto();
        if (reglas.Permisos.Count > 5) return "Se admiten hasta 5 requisitos de permiso.";
        var modulos = await Db.AppModulos.AsNoTracking().Where(x => x.Activo).Select(x => x.Codigo).ToListAsync(ct);
        foreach (var req in reglas.Permisos)
        {
            if (!modulos.Contains(req.Modulo)) return $"El módulo «{req.Modulo}» no existe o está inactivo.";
            if (!Enum.TryParse<AccionModulo>(req.Accion, true, out _)) return $"La acción «{req.Accion}» no es válida (Consultar, Anadir o Editar).";
        }
        var usuarios = reglas.Usuarios.Distinct().ToList();
        if (usuarios.Count > 50) return "Se admiten hasta 50 destinatarios adicionales.";
        if (usuarios.Count > 0)
        {
            var validos = await (from m in Db.MembresiasOrganizacion.AsNoTracking()
                                 join u in Db.Usuarios on m.IdUsuario equals u.IdUsuario
                                 where usuarios.Contains(u.IdUsuario) && (m.Estado == "Activa" || m.Estado == "Aceptada") && u.Activo
                                 select u.IdUsuario).Distinct().CountAsync(ct);
            if (validos != usuarios.Count) return "Algún destinatario adicional no es un usuario activo de tu organización.";
        }
        if (r.IdPlantilla is int idPlantilla && !await Db.PlantillasNotificacion.AnyAsync(x => x.IdPlantilla == idPlantilla && x.Evento == catalogo.Codigo && x.Activo, ct))
            return "La plantilla no existe, no está activa o es de otro evento.";
        if ((r.Activo || catalogo.Obligatorio) && Reglas(reglas).Vacia)
            return "Defina al menos un mecanismo de destinatarios (permiso, responsable, solicitante, responsables o usuarios adicionales).";
        return null;
    }

    private static ReglasDestinatarios Reglas(ReglasDestinatariosDto? d) => d is null ? new() : new()
    {
        Permisos = d.Permisos.Select(x => new RequisitoPermiso(x.Modulo.Trim(), Enum.TryParse<AccionModulo>(x.Accion, true, out var a) ? a.ToString() : x.Accion))
            .DistinctBy(x => (x.Modulo, x.Accion)).ToList(),
        Responsable = d.Responsable, Solicitante = d.Solicitante, ResponsablesArea = d.ResponsablesArea, ResponsableSede = d.ResponsableSede,
        Usuarios = d.Usuarios.Distinct().ToList(),
    };

    private static ConfiguracionEventoDto Proyectar(EventoCatalogo c, EventoConfiguracion? fila)
    {
        var e = ConfiguracionEfectiva.Desde(c, fila);
        return new ConfiguracionEventoDto
        {
            Evento = Dto(c), Personalizada = fila is not null, Activo = e.Activo, AlertaInterna = e.AlertaInterna, Correo = e.Correo, Prioridad = e.Prioridad,
            Reglas = new ReglasDestinatariosDto
            {
                Permisos = e.Reglas.Permisos.Select(x => new RequisitoPermisoDto { Modulo = x.Modulo, Accion = x.Accion }).ToList(), Responsable = e.Reglas.Responsable,
                Solicitante = e.Reglas.Solicitante, ResponsablesArea = e.Reglas.ResponsablesArea, ResponsableSede = e.Reglas.ResponsableSede, Usuarios = [.. e.Reglas.Usuarios],
            },
            UmbralMinutos = e.UmbralMinutos, RecordatorioMinutos = e.RecordatorioMinutos, MaximoRecordatorios = e.MaximoRecordatorios, AgruparMinutos = e.AgruparMinutos,
            IdPlantilla = e.IdPlantilla, Version = fila?.Version ?? 0,
        };
    }

    public static EventoCatalogoDto Dto(EventoCatalogo c) => new()
    {
        Codigo = c.Codigo, Categoria = c.Categoria, Nombre = c.Nombre, Descripcion = c.Descripcion, Obligatorio = c.Obligatorio, CorreoDisponible = c.CorreoDisponible,
        RequiereUmbral = c.RequiereUmbral, AdmiteRecordatorio = c.AdmiteRecordatorio, Variables = [.. PlantillasNotificacion.VariablesDe(c)],
        AsuntoDefecto = c.AsuntoDefecto, CuerpoDefecto = c.CuerpoDefecto,
    };

    // ---------- Plantillas ----------

    [HttpGet("plantillas")]
    [RequiereModulo(Modulo, AccionModulo.Consultar)]
    public async Task<ActionResult<List<PlantillaNotificacionDto>>> Plantillas([FromQuery] string? evento, CancellationToken ct)
    {
        var query = Db.PlantillasNotificacion.AsNoTracking();
        if (Limpiar(evento) is { } e) query = query.Where(x => x.Evento == e);
        var ids = await query.OrderBy(x => x.Evento).ThenBy(x => x.Nombre).Select(x => x.IdPlantilla).ToListAsync(ct);
        return Ok(await ProyectarPlantillasAsync(ids, versiones: false, ct));
    }

    [HttpGet("plantillas/{id:int}")]
    [RequiereModulo(Modulo, AccionModulo.Consultar)]
    public async Task<ActionResult<PlantillaNotificacionDto>> Plantilla(int id, CancellationToken ct) =>
        (await ProyectarPlantillasAsync([id], versiones: true, ct)).SingleOrDefault() is { } p ? Ok(p) : NoEncontrado("La plantilla no existe.");

    /// <summary>Crea una plantilla inactiva (versión 1). Para activarla hay que revisarla antes en la vista previa.</summary>
    [HttpPost("plantillas")]
    [RequiereModulo(Modulo, AccionModulo.Editar)]
    public async Task<ActionResult<PlantillaNotificacionDto>> CrearPlantilla([FromBody] PlantillaNotificacionEntrada request, CancellationToken ct)
    {
        var catalogo = await Db.EventosCatalogo.AsNoTracking().SingleOrDefaultAsync(x => x.Codigo == request.Evento && x.Activo, ct);
        if (catalogo is null) return Invalido("Seleccione un evento válido del catálogo.");
        if (!catalogo.CorreoDisponible) return Invalido($"El correo de «{catalogo.Nombre}» lo envía otro proceso del sistema: no admite plantilla aquí.");
        if (ValidarPlantilla(catalogo, request) is { } error) return Invalido(error);
        var ahora = DateTime.UtcNow;
        var p = new PlantillaNotificacion
        {
            IdOrganizacion = OrganizacionActiva, Nombre = request.Nombre!.Trim(), Evento = catalogo.Codigo, Canal = "Correo", Asunto = request.Asunto!.Trim(), Cuerpo = request.Cuerpo!.Trim(),
            Activo = false, VersionActual = 1, CreadoEn = ahora, IdUsuarioCrea = User.IdUsuario(), ActualizadoEn = ahora, IdUsuarioActualiza = User.IdUsuario(),
        };
        await using var transaccion = await Db.Database.BeginTransactionAsync(ct);
        Db.PlantillasNotificacion.Add(p);
        await Db.SaveChangesAsync(ct);
        AgregarVersion(p);
        Auditar(OrganizacionActiva, "CrearPlantilla", "PlantillaNotificacion", p.IdPlantilla.ToString(), null, new { p.Nombre, p.Evento, p.Asunto, Version = 1 });
        await Db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);
        return Created($"/api/notificaciones/configuracion/plantillas/{p.IdPlantilla}", (await ProyectarPlantillasAsync([p.IdPlantilla], true, ct)).Single());
    }

    /// <summary>Edita la plantilla: crea una versión nueva y la deja inactiva hasta revisarla en la vista previa y activarla.</summary>
    [HttpPut("plantillas/{id:int}")]
    [RequiereModulo(Modulo, AccionModulo.Editar)]
    public async Task<ActionResult<PlantillaNotificacionDto>> EditarPlantilla(int id, [FromBody] PlantillaNotificacionEntrada request, CancellationToken ct)
    {
        var p = await Db.PlantillasNotificacion.SingleOrDefaultAsync(x => x.IdPlantilla == id, ct);
        if (p is null) return NoEncontrado("La plantilla no existe.");
        if (request.Evento is { Length: > 0 } evento && evento != p.Evento) return Invalido("El evento de una plantilla no se cambia: crea una plantilla para el otro evento.");
        var catalogo = await Db.EventosCatalogo.AsNoTracking().SingleAsync(x => x.Codigo == p.Evento, ct);
        if (ValidarPlantilla(catalogo, request) is { } error) return Invalido(error);
        if (request.Version != p.VersionActual) return Conflicto("Otro usuario cambió esta plantilla. Recarga para ver la versión actual.");
        var anterior = new { p.Nombre, p.Asunto, p.Activo, Version = p.VersionActual };
        var cambiaContenido = p.Asunto != request.Asunto!.Trim() || p.Cuerpo != request.Cuerpo!.Trim();
        p.Nombre = request.Nombre!.Trim();
        p.ActualizadoEn = DateTime.UtcNow;
        p.IdUsuarioActualiza = User.IdUsuario();
        if (cambiaContenido)
        {
            p.Asunto = request.Asunto!.Trim();
            p.Cuerpo = request.Cuerpo!.Trim();
            p.VersionActual++;
            p.VersionPrevisualizada = null;
            // Mientras no se revise y active la nueva versión, los envíos usan la plantilla predeterminada del evento.
            p.Activo = false;
            AgregarVersion(p);
        }
        Auditar(OrganizacionActiva, "EditarPlantilla", "PlantillaNotificacion", id.ToString(), anterior, new { p.Nombre, p.Asunto, p.Activo, Version = p.VersionActual });
        try
        {
            await Db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            Db.ChangeTracker.Clear();
            return Conflicto("Otro usuario cambió esta plantilla al mismo tiempo. Recarga para ver la versión actual.");
        }
        return Ok((await ProyectarPlantillasAsync([id], true, ct)).Single());
    }

    /// <summary>Vista previa de un borrador (sin guardar) con valores de ejemplo y su validación.</summary>
    [HttpPost("plantillas/vista-previa")]
    [RequiereModulo(Modulo, AccionModulo.Consultar)]
    public async Task<ActionResult<VistaPreviaPlantillaDto>> VistaPreviaBorrador([FromBody] PlantillaNotificacionEntrada request, CancellationToken ct)
    {
        var catalogo = await Db.EventosCatalogo.AsNoTracking().SingleOrDefaultAsync(x => x.Codigo == request.Evento, ct);
        if (catalogo is null) return Invalido("Seleccione un evento válido del catálogo.");
        return Ok(await RenderizarAsync(catalogo, request.Asunto ?? "", request.Cuerpo ?? "", ct));
    }

    /// <summary>Vista previa de la versión actual guardada: la marca como revisada (requisito para activarla).</summary>
    [HttpPost("plantillas/{id:int}/vista-previa")]
    [RequiereModulo(Modulo, AccionModulo.Editar)]
    public async Task<ActionResult<VistaPreviaPlantillaDto>> VistaPrevia(int id, CancellationToken ct)
    {
        var p = await Db.PlantillasNotificacion.SingleOrDefaultAsync(x => x.IdPlantilla == id, ct);
        if (p is null) return NoEncontrado("La plantilla no existe.");
        var catalogo = await Db.EventosCatalogo.AsNoTracking().SingleAsync(x => x.Codigo == p.Evento, ct);
        var vista = await RenderizarAsync(catalogo, p.Asunto, p.Cuerpo, ct);
        if (vista.Errores.Count == 0 && p.VersionPrevisualizada != p.VersionActual)
        {
            p.VersionPrevisualizada = p.VersionActual;
            Auditar(OrganizacionActiva, "PrevisualizarPlantilla", "PlantillaNotificacion", id.ToString(), null, new { Version = p.VersionActual });
            await Db.SaveChangesAsync(ct);
        }
        return Ok(vista);
    }

    [HttpPost("plantillas/{id:int}/activar")]
    [RequiereModulo(Modulo, AccionModulo.Editar)]
    public Task<ActionResult<PlantillaNotificacionDto>> Activar(int id, CancellationToken ct) => CambiarEstadoPlantillaAsync(id, true, ct);

    [HttpPost("plantillas/{id:int}/inactivar")]
    [RequiereModulo(Modulo, AccionModulo.Editar)]
    public Task<ActionResult<PlantillaNotificacionDto>> Inactivar(int id, CancellationToken ct) => CambiarEstadoPlantillaAsync(id, false, ct);

    private async Task<ActionResult<PlantillaNotificacionDto>> CambiarEstadoPlantillaAsync(int id, bool activo, CancellationToken ct)
    {
        var p = await Db.PlantillasNotificacion.SingleOrDefaultAsync(x => x.IdPlantilla == id, ct);
        if (p is null) return NoEncontrado("La plantilla no existe.");
        if (activo)
        {
            if (p.VersionPrevisualizada != p.VersionActual) return Conflicto("Revisa la vista previa de la versión actual antes de activar la plantilla.");
            var catalogo = await Db.EventosCatalogo.AsNoTracking().SingleAsync(x => x.Codigo == p.Evento, ct);
            if (PlantillasNotificacion.Validar(catalogo, p.Asunto, p.Cuerpo) is { Count: > 0 } errores) return Invalido(string.Join(" ", errores));
        }
        if (p.Activo != activo)
        {
            p.Activo = activo;
            Auditar(OrganizacionActiva, activo ? "ActivarPlantilla" : "InactivarPlantilla", "PlantillaNotificacion", id.ToString(), new { Activo = !activo }, new { Activo = activo, Version = p.VersionActual });
            await Db.SaveChangesAsync(ct);
        }
        return Ok((await ProyectarPlantillasAsync([id], true, ct)).Single());
    }

    private static string? ValidarPlantilla(EventoCatalogo catalogo, PlantillaNotificacionEntrada r)
    {
        if (string.IsNullOrWhiteSpace(r.Nombre) || r.Nombre.Trim().Length > 120) return "El nombre es obligatorio (máximo 120 caracteres).";
        if ((r.Asunto?.Trim().Length ?? 0) > 200) return "El asunto no puede superar 200 caracteres.";
        if ((r.Cuerpo?.Trim().Length ?? 0) > 10000) return "El contenido no puede superar 10 000 caracteres.";
        var errores = PlantillasNotificacion.Validar(catalogo, r.Asunto ?? "", r.Cuerpo ?? "");
        return errores.Count > 0 ? string.Join(" ", errores) : null;
    }

    private void AgregarVersion(PlantillaNotificacion p) => Db.PlantillasNotificacionVersiones.Add(new PlantillaNotificacionVersion
    {
        IdOrganizacion = p.IdOrganizacion, IdPlantilla = p.IdPlantilla, Version = p.VersionActual, Asunto = p.Asunto, Cuerpo = p.Cuerpo, CreadoEn = DateTime.UtcNow, IdUsuario = User.IdUsuario(),
    });

    private async Task<VistaPreviaPlantillaDto> RenderizarAsync(EventoCatalogo catalogo, string asunto, string cuerpo, CancellationToken ct)
    {
        var errores = PlantillasNotificacion.Validar(catalogo, asunto, cuerpo);
        var marca = await marcas.ResolverAsync(OrganizacionActiva, ct);
        var valores = PlantillasNotificacion.Ejemplos();
        valores["organizacion"] = marca.Nombre;
        valores["evento"] = catalogo.Nombre;
        var (asuntoR, _) = PlantillasNotificacion.Renderizar(asunto, valores);
        var (cuerpoR, _) = PlantillasNotificacion.Renderizar(cuerpo, valores);
        var modelo = new Dictionary<string, object?>
        {
            ["asunto"] = asuntoR, ["organizacion"] = marca.Nombre, ["color_primario"] = marca.ColorPrimario, ["color_secundario"] = marca.ColorSecundario, ["tiene_logo"] = false,
            ["evento"] = catalogo.Nombre, ["prioridad"] = "Alta", ["parrafos"] = EnvioNotificacionesService.Parrafos(cuerpoR), ["items"] = new List<string>(), ["tiene_items"] = false,
            ["enlace"] = valores["enlace"], ["pie"] = marca.PiePagina is { Length: > 0 } pie ? pie : $"{marca.Nombre} · Control de accesos con ConecsIA",
        };
        return new VistaPreviaPlantillaDto
        {
            Asunto = asuntoR, Html = PlantillasCorreo.Renderizar("Notificacion.html.scriban", modelo), Texto = PlantillasCorreo.Renderizar("Notificacion.txt.scriban", modelo), Errores = errores,
        };
    }

    private async Task<List<PlantillaNotificacionDto>> ProyectarPlantillasAsync(List<int> ids, bool versiones, CancellationToken ct)
    {
        var filas = await (from p in Db.PlantillasNotificacion.AsNoTracking()
                           join c in Db.EventosCatalogo on p.Evento equals c.Codigo
                           where ids.Contains(p.IdPlantilla)
                           select new PlantillaNotificacionDto
                           {
                               IdPlantilla = p.IdPlantilla, Nombre = p.Nombre, Evento = p.Evento, NombreEvento = c.Nombre, Asunto = p.Asunto, Cuerpo = p.Cuerpo, Activo = p.Activo,
                               VersionActual = p.VersionActual, Previsualizada = p.VersionPrevisualizada == p.VersionActual, ActualizadoEn = p.ActualizadoEn,
                               ActualizadoPor = Db.Usuarios.Where(u => u.IdUsuario == p.IdUsuarioActualiza).Select(u => u.Correo).FirstOrDefault(),
                               EventosQueLaUsan = Db.EventosConfiguracion.Where(x => x.IdPlantilla == p.IdPlantilla).Select(x => x.CodigoEvento).ToList(),
                           }).ToListAsync(ct);
        if (versiones)
            foreach (var f in filas)
                f.Versiones = await (from v in Db.PlantillasNotificacionVersiones.AsNoTracking()
                                     where v.IdPlantilla == f.IdPlantilla
                                     orderby v.Version descending
                                     select new VersionPlantillaDto
                                     {
                                         Version = v.Version, Asunto = v.Asunto, CreadoEn = v.CreadoEn,
                                         CreadoPor = Db.Usuarios.Where(u => u.IdUsuario == v.IdUsuario).Select(u => u.Correo).FirstOrDefault(),
                                     }).ToListAsync(ct);
        var orden = ids.Select((x, i) => (x, i)).ToDictionary(x => x.x, x => x.i);
        return filas.OrderBy(x => orden[x.IdPlantilla]).ToList();
    }

    // ---------- Historial de eventos y envíos ----------

    /// <summary>Eventos generados (auditoría del motor): resultado, destinatarios y recordatorios.</summary>
    [HttpGet("historial")]
    [RequiereModulo(Modulo, AccionModulo.Consultar)]
    public async Task<ActionResult<PaginaEventosNotificacionDto>> Historial([FromQuery] string? evento, [FromQuery] string? estado, [FromQuery] int pagina = 1, [FromQuery] int tamano = 50, CancellationToken ct = default)
    {
        pagina = Math.Max(1, pagina);
        tamano = Math.Clamp(tamano, 1, 100);
        var query = Db.EventosNotificacion.AsNoTracking();
        if (Limpiar(evento) is { } e) query = query.Where(x => x.CodigoEvento == e);
        if (Limpiar(estado) is { } s) query = query.Where(x => x.Estado == s);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(x => x.IdEvento).Skip((pagina - 1) * tamano).Take(tamano).Select(x => new EventoResumenDto
        {
            IdEvento = x.IdEvento, CodigoEvento = x.CodigoEvento, ClaveDeduplicacion = x.ClaveDeduplicacion, OcurridoEn = x.OcurridoEn, Estado = x.Estado, ProcesadoEn = x.ProcesadoEn,
            Resultado = x.Resultado, Destinatarios = x.Destinatarios, Recordatorios = x.Recordatorios, Entidad = x.Entidad, IdEntidad = x.IdEntidad,
            Actor = x.IdUsuarioActor == null ? MotorNotificaciones.ActorSistema : Db.Usuarios.Where(u => u.IdUsuario == x.IdUsuarioActor).Select(u => u.Correo).FirstOrDefault(),
        }).ToListAsync(ct);
        return Ok(new PaginaEventosNotificacionDto { Items = items, Total = total });
    }

    /// <summary>Historial de correos con su estado, plantilla y versión aplicadas, intentos y respuesta del proveedor.</summary>
    [HttpGet("envios")]
    [RequiereModulo(Modulo, AccionModulo.Consultar)]
    public async Task<ActionResult<PaginaEnviosDto>> Envios([FromQuery] string? estado, [FromQuery] string? evento, [FromQuery] int pagina = 1, [FromQuery] int tamano = 50, CancellationToken ct = default)
    {
        pagina = Math.Max(1, pagina);
        tamano = Math.Clamp(tamano, 1, 100);
        var query = Db.EnviosCorreo.AsNoTracking();
        if (Limpiar(evento) is { } e) query = query.Where(x => x.CodigoEvento == e);
        var porEstado = await query.GroupBy(x => x.Estado).Select(g => new { g.Key, Total = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Total, ct);
        if (Limpiar(estado) is { } s) query = query.Where(x => x.Estado == s);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(x => x.IdEnvio).Skip((pagina - 1) * tamano).Take(tamano).Select(ProyeccionEnvio(Db)).ToListAsync(ct);
        return Ok(new PaginaEnviosDto { Items = items, Total = total, PorEstado = porEstado });
    }

    [HttpGet("envios/{id:long}")]
    [RequiereModulo(Modulo, AccionModulo.Consultar)]
    public async Task<ActionResult<EnvioDetalleDto>> Envio(long id, CancellationToken ct)
    {
        var envio = await Db.EnviosCorreo.AsNoTracking().Where(x => x.IdEnvio == id).Select(ProyeccionEnvio(Db)).SingleOrDefaultAsync(ct);
        if (envio is null) return NoEncontrado("El envío no existe.");
        return Ok(new EnvioDetalleDto
        {
            Envio = envio,
            Intentos = await Db.EnviosCorreoIntentos.AsNoTracking().Where(x => x.IdEnvio == id).OrderBy(x => x.Intento).Select(x => new IntentoEnvioDto
            {
                Intento = x.Intento, IniciadoEn = x.IniciadoEn, FinalizadoEn = x.FinalizadoEn, Resultado = x.Resultado, RespuestaProveedor = x.RespuestaProveedor, Error = x.Error,
            }).ToListAsync(ct),
            Eventos = await NotificacionesController.EventosIncluidosAsync(Db, Db.NotificacionesEventos.Where(x => x.IdEnvio == id && x.Canal == "Correo"), ct),
        });
    }

    /// <summary>
    /// Reintento controlado de un correo en Error: vuelve a Pendiente con un mensaje nuevo de outbox. Es el mismo envío (no se crea
    /// otro), así que no hay duplicados; solo aplica a Error (un envío Enviado u Omitido no se reenvía).
    /// </summary>
    [HttpPost("envios/{id:long}/reintentar")]
    [RequiereModulo(Modulo, AccionModulo.Editar)]
    public async Task<ActionResult<EnvioResumenDto>> Reintentar(long id, CancellationToken ct)
    {
        await using var transaccion = await Db.Database.BeginTransactionAsync(ct);
        var idUsuario = User.IdUsuario();
        var filas = await Db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE public.envio_correo SET estado = 'Pendiente', id_usuario_reintenta = {idUsuario}, programado_para = now() WHERE id_organizacion = {OrganizacionActiva} AND id_envio = {id} AND estado = 'Error'", ct);
        if (filas == 0)
            return await Db.EnviosCorreo.AnyAsync(x => x.IdEnvio == id, ct) ? Conflicto("Solo se reintentan correos en estado Error.") : NoEncontrado("El envío no existe.");
        var ahora = DateTime.UtcNow;
        Db.Outbox.Add(new Outbox
        {
            IdOrganizacion = OrganizacionActiva, Tipo = PublicadorEventos.TipoOutboxCorreo, Estado = "Pendiente", DisponibleEn = ahora, CreadoEn = ahora,
            Carga = JsonSerializer.Serialize(new MotorNotificaciones.CargaEnvio(id)),
        });
        Auditar(OrganizacionActiva, "ReintentarCorreo", "EnvioCorreo", id.ToString(), new { Estado = EstadosEnvio.Error }, new { Estado = EstadosEnvio.Pendiente });
        await Db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);
        return Ok(await Db.EnviosCorreo.AsNoTracking().Where(x => x.IdEnvio == id).Select(ProyeccionEnvio(Db)).SingleAsync(ct));
    }

    public static Expression<Func<EnvioCorreo, EnvioResumenDto>> ProyeccionEnvio(ConecsiaDbContext db) => x => new EnvioResumenDto
    {
        IdEnvio = x.IdEnvio, IdUsuario = x.IdUsuario, Destino = x.Destino, CodigoEvento = x.CodigoEvento,
        Evento = db.EventosCatalogo.Where(c => c.Codigo == x.CodigoEvento).Select(c => c.Nombre).FirstOrDefault() ?? x.CodigoEvento,
        Estado = x.Estado, Intentos = x.Intentos, Conteo = x.Conteo, EsRecordatorio = x.EsRecordatorio, Asunto = x.Asunto, IdPlantilla = x.IdPlantilla,
        VersionPlantilla = x.VersionPlantilla, RespuestaProveedor = x.RespuestaProveedor, UltimoError = x.UltimoError, CreadoEn = x.CreadoEn,
        ProgramadoPara = x.ProgramadoPara, EnviadoEn = x.EnviadoEn,
    };
}
