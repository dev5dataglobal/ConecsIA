using ApiConecsia.Helpers;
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
/// Bandeja de alertas (RF-21, ADR-038). Visibilidad (Propuesta, D-89): quien tiene Alertas·Consultar ve las alertas de las sedes
/// de su alcance; cualquier usuario ve las alertas de las que es destinatario. Revisar y cerrar = Alertas·Editar en el alcance,
/// con versión optimista: Nueva → Revisada → Cerrada, cada paso con actor, fecha y observación (seguimiento inmutable y
/// auditoría). Cerrar una alerta no modifica la autorización ni la permanencia relacionadas.
/// </summary>
[Route("api/alertas")]
[Produces("application/json")]
public sealed class AlertasController(ConecsiaDbContext db, IOrganizationContext organizationContext, IModuloAccesoService accesos)
    : AdministracionControllerBase(db, organizationContext, accesos)
{
    private sealed record Permisos(bool VerTodas, bool Gestionar, List<int>? Alcance, int IdUsuario);

    private async Task<Permisos> PermisosAsync(CancellationToken ct)
    {
        var propios = await AccesosPropiosAsync(ct);
        var acciones = propios.GetValueOrDefault(CodigosModulo.Alertas);
        return new(acciones.Consultar, acciones.Editar, await SedesAlcanceAsync(ct), User.IdUsuario()!.Value);
    }

    /// <summary>Alertas visibles: en el alcance (con Alertas·Consultar) o recibidas por el usuario.</summary>
    private IQueryable<Alerta> Visibles(Permisos p)
    {
        var recibidas = Db.Notificaciones.Where(n => n.IdUsuario == p.IdUsuario && n.IdAlerta != null).Select(n => n.IdAlerta!.Value);
        var recibidasPorEvento = from v in Db.NotificacionesEventos
                                 join e in Db.EventosNotificacion on v.IdEvento equals e.IdEvento
                                 where v.IdUsuario == p.IdUsuario && e.IdAlerta != null
                                 select e.IdAlerta!.Value;
        var query = Db.Alertas.AsNoTracking();
        if (!p.VerTodas) return query.Where(a => recibidas.Contains(a.IdAlerta) || recibidasPorEvento.Contains(a.IdAlerta));
        var alcance = p.Alcance;
        return alcance is null ? query
            : query.Where(a => a.IdSede == null || alcance.Contains(a.IdSede.Value) || recibidasPorEvento.Contains(a.IdAlerta));
    }

    /// <summary>Lista alertas con filtros y paginación en servidor.</summary>
    [HttpGet]
    public async Task<ActionResult<PaginaAlertasDto>> Listar(
        [FromQuery] string? estado, [FromQuery] string? prioridad, [FromQuery] string? evento, [FromQuery] string? categoria, [FromQuery] int? idSede,
        [FromQuery] DateOnly? desde, [FromQuery] DateOnly? hasta, [FromQuery] string? buscar, [FromQuery] bool soloMias = false,
        [FromQuery] int pagina = 1, [FromQuery] int tamano = 20, CancellationToken ct = default)
    {
        if (!HayOrganizacionActiva) return Ok(new PaginaAlertasDto());
        pagina = Math.Max(1, pagina);
        tamano = Math.Clamp(tamano, 1, 100);
        var p = await PermisosAsync(ct);
        var baseQuery = Visibles(soloMias ? p with { VerTodas = false } : p);
        var query = baseQuery;
        if (Limpiar(prioridad) is { } pr) query = query.Where(a => a.Prioridad == pr);
        if (Limpiar(evento) is { } ev) query = query.Where(a => a.TipoAlerta == ev);
        if (Limpiar(categoria) is { } ca) query = query.Where(a => Db.EventosCatalogo.Any(c => c.Codigo == a.TipoAlerta && c.Categoria == ca));
        if (idSede is int s) query = query.Where(a => a.IdSede == s);
        if (desde is DateOnly d) { var inicio = d.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc); query = query.Where(a => a.GeneradaEn >= inicio); }
        if (hasta is DateOnly h) { var fin = h.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc); query = query.Where(a => a.GeneradaEn < fin); }
        if (Limpiar(buscar) is { } texto) { var patron = $"%{texto}%"; query = query.Where(a => EF.Functions.ILike(a.Descripcion, patron) || EF.Functions.ILike(a.Titulo, patron)); }
        var porEstado = await query.GroupBy(a => a.Estado).Select(g => new { g.Key, Total = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Total, ct);
        if (Limpiar(estado) is { } es) query = query.Where(a => a.Estado == es);
        var total = await query.CountAsync(ct);
        var ids = await query.OrderBy(a => a.Estado == EstadosAlerta.Cerrada).ThenByDescending(a => a.GeneradaEn).ThenByDescending(a => a.IdAlerta)
            .Skip((pagina - 1) * tamano).Take(tamano).Select(a => a.IdAlerta).ToListAsync(ct);
        return Ok(new PaginaAlertasDto { Items = await ProyectarAsync(ids, p, ct), Total = total, PorEstado = porEstado, PuedeVerTodas = p.VerTodas });
    }

    /// <summary>Catálogo de eventos, sedes del alcance y prioridades para los filtros.</summary>
    [HttpGet("opciones")]
    public async Task<ActionResult<OpcionesAlertasDto>> Opciones(CancellationToken ct)
    {
        if (!HayOrganizacionActiva) return Ok(new OpcionesAlertasDto());
        var alcance = await SedesAlcanceAsync(ct);
        return Ok(new OpcionesAlertasDto
        {
            Eventos = (await Db.EventosCatalogo.AsNoTracking().Where(x => x.Activo).OrderBy(x => x.Orden).ToListAsync(ct)).Select(ConfiguracionNotificacionesController.Dto).ToList(),
            Sedes = await Db.Sedes.AsNoTracking().Where(x => alcance == null || alcance.Contains(x.IdSede)).OrderBy(x => x.Nombre)
                .Select(x => new OpcionSimpleDto { Id = x.IdSede, Nombre = x.Nombre }).ToListAsync(ct),
            Prioridades = [.. Prioridades.Todas],
        });
    }

    /// <summary>Detalle: seguimiento, destinatarios con su lectura, correos, evento de origen y estado actual del registro.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<AlertaDetalleDto>> Obtener(int id, CancellationToken ct)
    {
        if (!HayOrganizacionActiva) return NoEncontrado("La alerta no existe.");
        var p = await PermisosAsync(ct);
        if (!await Visibles(p).AnyAsync(a => a.IdAlerta == id, ct)) return NoEncontrado("La alerta no existe o no está en tu alcance.");
        // Abrir la alerta cuenta como consulta de las notificaciones propias que la refieren (no la resuelve).
        var ahora = DateTime.UtcNow;
        var propias = await Db.Notificaciones.Where(x => x.IdUsuario == p.IdUsuario && x.IdAlerta == id && x.Conteo == 1 && x.LeidaEn == null).ToListAsync(ct);
        if (propias.Count > 0)
        {
            foreach (var n in propias) n.LeidaEn = ahora;
            Auditar(OrganizacionActiva, "ConsultarAlerta", "Alerta", id.ToString(), null, new { NotificacionesLeidas = propias.Select(x => x.IdNotificacion) });
            await Db.SaveChangesAsync(ct);
        }

        var alerta = (await ProyectarAsync([id], p, ct)).Single();
        var entidad = await Db.Alertas.AsNoTracking().SingleAsync(x => x.IdAlerta == id, ct);
        var detalle = new AlertaDetalleDto { Alerta = alerta };
        detalle.Seguimiento = await (from t in Db.AlertasTransiciones.AsNoTracking()
                                     where t.IdAlerta == id
                                     orderby t.OcurridoEn, t.IdTransicion
                                     select new TransicionAlertaDto
                                     {
                                         EstadoAnterior = t.EstadoAnterior, EstadoNuevo = t.EstadoNuevo, Observacion = t.Observacion, OcurridoEn = t.OcurridoEn,
                                         Actor = t.IdUsuarioActor == null ? MotorNotificaciones.ActorSistema : Db.Usuarios.Where(u => u.IdUsuario == t.IdUsuarioActor).Select(u => u.Correo).FirstOrDefault() ?? "",
                                     }).ToListAsync(ct);
        if (entidad.IdEvento is long idEvento)
        {
            var e = await Db.EventosNotificacion.AsNoTracking().SingleOrDefaultAsync(x => x.IdEvento == idEvento, ct);
            if (e is not null)
            {
                detalle.Evento = new EventoResumenDto
                {
                    IdEvento = e.IdEvento, CodigoEvento = e.CodigoEvento, ClaveDeduplicacion = e.ClaveDeduplicacion, OcurridoEn = e.OcurridoEn, Estado = e.Estado,
                    ProcesadoEn = e.ProcesadoEn, Resultado = e.Resultado, Destinatarios = e.Destinatarios, Recordatorios = e.Recordatorios, Entidad = e.Entidad, IdEntidad = e.IdEntidad,
                    Actor = e.IdUsuarioActor is int a ? await Db.Usuarios.AsNoTracking().Where(u => u.IdUsuario == a).Select(u => u.Correo).FirstOrDefaultAsync(ct) : MotorNotificaciones.ActorSistema,
                };
                // Destinatarios: lectura de cada uno (la consulta de uno no elimina la visibilidad de los demás).
                detalle.Destinatarios = await (from v in Db.NotificacionesEventos.AsNoTracking()
                                               join n in Db.Notificaciones on v.IdNotificacion equals n.IdNotificacion
                                               join u in Db.Usuarios on v.IdUsuario equals u.IdUsuario
                                               where v.IdEvento == idEvento && v.Canal == "Interna"
                                               orderby v.Secuencia, u.Correo
                                               select new DestinatarioAlertaDto { IdUsuario = u.IdUsuario, Usuario = u.Correo, NotificadoEn = v.CreadoEn, LeidaEn = n.LeidaEn, Secuencia = v.Secuencia })
                    .ToListAsync(ct);
                detalle.Correos = await (from v in Db.NotificacionesEventos.AsNoTracking()
                                         join s in Db.EnviosCorreo on v.IdEnvio equals s.IdEnvio
                                         where v.IdEvento == idEvento && v.Canal == "Correo"
                                         orderby s.IdEnvio
                                         select s).Select(ConfiguracionNotificacionesController.ProyeccionEnvio(Db)).ToListAsync(ct);
            }
        }
        detalle.EstadoRegistro = entidad.Entidad switch
        {
            "AutorizacionObjeto" when int.TryParse(entidad.IdEntidad, out var o) => await Db.AutorizacionesObjeto.AsNoTracking().Where(x => x.IdAutorizacionObjeto == o).Select(x => x.Estado).FirstOrDefaultAsync(ct),
            "Permanencia" when int.TryParse(entidad.IdEntidad, out var pe) => await Db.Permanencias.AsNoTracking().Where(x => x.IdPermanencia == pe).Select(x => x.Estado == "Abierta" ? "Dentro (sin salida)" : "Salida registrada").FirstOrDefaultAsync(ct),
            _ when entidad.IdAutorizacion is int au => await Db.Autorizaciones.AsNoTracking().Where(x => x.IdAutorizacion == au).Select(x => x.Estado).FirstOrDefaultAsync(ct),
            _ => null,
        };
        return Ok(detalle);
    }

    /// <summary>Nueva → Revisada (observación opcional).</summary>
    [HttpPost("{id:int}/revisar")]
    [RequiereModulo(CodigosModulo.Alertas, AccionModulo.Editar)]
    public Task<ActionResult<AlertaDto>> Revisar(int id, [FromBody] TransicionAlertaEntrada request, CancellationToken ct) =>
        TransicionarAsync(id, EstadosAlerta.Revisada, request, ct);

    /// <summary>Nueva o Revisada → Cerrada (observación obligatoria: resultado de la atención).</summary>
    [HttpPost("{id:int}/cerrar")]
    [RequiereModulo(CodigosModulo.Alertas, AccionModulo.Editar)]
    public Task<ActionResult<AlertaDto>> Cerrar(int id, [FromBody] TransicionAlertaEntrada request, CancellationToken ct) =>
        TransicionarAsync(id, EstadosAlerta.Cerrada, request, ct);

    private async Task<ActionResult<AlertaDto>> TransicionarAsync(int id, string hacia, TransicionAlertaEntrada request, CancellationToken ct)
    {
        var observacion = Limpiar(request.Observacion);
        if (hacia == EstadosAlerta.Cerrada && observacion is null) return Invalido("Indique la observación o el resultado de la atención para cerrar la alerta.");
        if (observacion is { Length: > 1000 }) return Invalido("La observación no puede superar 1000 caracteres.");
        var p = await PermisosAsync(ct);
        var alerta = await Db.Alertas.SingleOrDefaultAsync(x => x.IdAlerta == id, ct);
        if (alerta is null || (alerta.IdSede is int s && !EnAlcance(p.Alcance, s))) return NoEncontrado("La alerta no existe o no está en tu alcance.");
        if (alerta.Version != request.Version) return Conflicto("Otro usuario cambió esta alerta. Consulta su estado actual.");
        if (EstadosAlerta.Validar(alerta.Estado, hacia) is { } invalida) return Conflicto(invalida);

        var anterior = new { alerta.Estado, alerta.Version };
        var ahora = DateTime.UtcNow;
        var estadoAnterior = alerta.Estado;
        alerta.Estado = hacia;
        alerta.Version++;
        if (hacia == EstadosAlerta.Revisada) { alerta.RevisadaEn = ahora; alerta.IdUsuarioRevisa = p.IdUsuario; }
        else
        {
            alerta.CerradaEn = ahora;
            alerta.IdUsuarioCierra = p.IdUsuario;
            if (alerta.RevisadaEn is null) { alerta.RevisadaEn = ahora; alerta.IdUsuarioRevisa = p.IdUsuario; }
        }
        Db.AlertasTransiciones.Add(new AlertaTransicion
        {
            IdOrganizacion = OrganizacionActiva, IdAlerta = id, EstadoAnterior = estadoAnterior, EstadoNuevo = hacia, IdUsuarioActor = p.IdUsuario, Observacion = observacion, OcurridoEn = ahora,
        });
        Auditar(OrganizacionActiva, hacia == EstadosAlerta.Revisada ? "RevisarAlerta" : "CerrarAlerta", "Alerta", id.ToString(), anterior, new { alerta.Estado, alerta.Version, Observacion = observacion });
        try
        {
            await Db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            Db.ChangeTracker.Clear();
            return Conflicto("Otro usuario cambió esta alerta al mismo tiempo. Consulta su estado actual.");
        }
        return Ok((await ProyectarAsync([id], p, ct)).Single());
    }

    private async Task<List<AlertaDto>> ProyectarAsync(List<int> ids, Permisos p, CancellationToken ct)
    {
        if (ids.Count == 0) return [];
        var filas = await (from a in Db.Alertas.AsNoTracking()
                           join c in Db.EventosCatalogo on a.TipoAlerta equals c.Codigo into cs
                           from c in cs.DefaultIfEmpty()
                           where ids.Contains(a.IdAlerta)
                           select new AlertaDto
                           {
                               IdAlerta = a.IdAlerta, IdEvento = a.IdEvento, CodigoEvento = a.TipoAlerta, Evento = c == null ? a.TipoAlerta : c.Nombre, Categoria = c == null ? "" : c.Categoria,
                               Prioridad = a.Prioridad, Titulo = a.Titulo, Descripcion = a.Descripcion, Estado = a.Estado, IdSede = a.IdSede,
                               Sede = Db.Sedes.Where(s => s.IdSede == a.IdSede).Select(s => s.Nombre).FirstOrDefault(), Entidad = a.Entidad, IdEntidad = a.IdEntidad,
                               IdAutorizacion = a.IdAutorizacion, Enlace = a.Enlace, GeneradaEn = a.GeneradaEn, RevisadaEn = a.RevisadaEn, CerradaEn = a.CerradaEn, Version = a.Version,
                               RevisadaPor = Db.Usuarios.Where(u => u.IdUsuario == a.IdUsuarioRevisa).Select(u => u.Correo).FirstOrDefault(),
                               CerradaPor = Db.Usuarios.Where(u => u.IdUsuario == a.IdUsuarioCierra).Select(u => u.Correo).FirstOrDefault(),
                               SoyDestinatario = Db.NotificacionesEventos.Any(v => v.IdEvento == a.IdEvento && v.IdUsuario == p.IdUsuario),
                               LeidaPorMi = Db.NotificacionesEventos.Any(v => v.IdEvento == a.IdEvento && v.IdUsuario == p.IdUsuario && v.Canal == "Interna"
                                   && Db.Notificaciones.Any(n => n.IdNotificacion == v.IdNotificacion && n.LeidaEn != null)),
                           }).ToListAsync(ct);
        foreach (var f in filas) f.PuedeGestionar = p.Gestionar && f.Estado != EstadosAlerta.Cerrada && (f.IdSede is not int s || EnAlcance(p.Alcance, s));
        var orden = ids.Select((x, i) => (x, i)).ToDictionary(x => x.x, x => x.i);
        return filas.OrderBy(x => orden[x.IdAlerta]).ToList();
    }
}
