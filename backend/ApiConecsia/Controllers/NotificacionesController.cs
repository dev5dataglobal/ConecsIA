using ApiConecsia.Helpers;
using ApiConecsia.Services.Notificaciones;
using ConecsIA.Application.DTOs;
using ConecsIA.Application.Interfaces;
using ConecsIA.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiConecsia.Controllers;

/// <summary>
/// Centro de notificaciones del usuario autenticado (RF-21/RF-22, ADR-038). Cada usuario solo ve y marca sus propias
/// notificaciones en la organización activa; no requiere módulo porque la bandeja es personal. Marcar como leída registra la
/// consulta pero no resuelve el evento ni cambia el estado de la alerta.
/// </summary>
[Route("api/notificaciones")]
[Produces("application/json")]
public sealed class NotificacionesController(ConecsiaDbContext db, IOrganizationContext organizationContext, IModuloAccesoService accesos)
    : AdministracionControllerBase(db, organizationContext, accesos)
{
    /// <summary>Notificaciones propias, más recientes primero.</summary>
    [HttpGet]
    public async Task<ActionResult<PaginaNotificacionesDto>> Listar([FromQuery] bool soloNoLeidas = false, [FromQuery] int pagina = 1, [FromQuery] int tamano = 20, CancellationToken ct = default)
    {
        if (!HayOrganizacionActiva) return Ok(new PaginaNotificacionesDto());
        pagina = Math.Max(1, pagina);
        tamano = Math.Clamp(tamano, 1, 100);
        var idUsuario = User.IdUsuario()!.Value;
        var propias = Db.Notificaciones.AsNoTracking().Where(x => x.IdUsuario == idUsuario);
        var query = soloNoLeidas ? propias.Where(x => x.LeidaEn == null) : propias;
        var total = await query.CountAsync(ct);
        var items = await (from n in query
                           join c in Db.EventosCatalogo on n.CodigoEvento equals c.Codigo
                           orderby n.UltimoEventoEn descending, n.IdNotificacion descending
                           select new NotificacionDto
                           {
                               IdNotificacion = n.IdNotificacion, CodigoEvento = n.CodigoEvento, Evento = c.Nombre, Categoria = c.Categoria, Prioridad = n.Prioridad,
                               Titulo = n.Titulo, Mensaje = n.Mensaje, Enlace = n.Enlace, IdAlerta = n.IdAlerta, Conteo = n.Conteo, EsRecordatorio = n.EsRecordatorio,
                               CreadoEn = n.CreadoEn, UltimoEventoEn = n.UltimoEventoEn, LeidaEn = n.LeidaEn,
                           }).Skip((pagina - 1) * tamano).Take(tamano).ToListAsync(ct);
        return Ok(new PaginaNotificacionesDto { Items = items, Total = total, NoLeidas = await propias.CountAsync(x => x.LeidaEn == null, ct) });
    }

    /// <summary>Cantidad de no leídas (indicador de la campana).</summary>
    [HttpGet("resumen")]
    public async Task<ActionResult<object>> Resumen(CancellationToken ct)
    {
        if (!HayOrganizacionActiva) return Ok(new { noLeidas = 0 });
        var idUsuario = User.IdUsuario()!.Value;
        return Ok(new { noLeidas = await Db.Notificaciones.CountAsync(x => x.IdUsuario == idUsuario && x.LeidaEn == null, ct) });
    }

    /// <summary>Eventos individuales incluidos en la notificación (una agrupada conserva cada uno).</summary>
    [HttpGet("{id:long}/eventos")]
    public async Task<ActionResult<List<EventoIncluidoDto>>> Eventos(long id, CancellationToken ct)
    {
        if (!HayOrganizacionActiva) return NoEncontrado("La notificación no existe.");
        var idUsuario = User.IdUsuario()!.Value;
        if (!await Db.Notificaciones.AnyAsync(x => x.IdNotificacion == id && x.IdUsuario == idUsuario, ct)) return NoEncontrado("La notificación no existe.");
        return Ok(await EventosIncluidosAsync(Db, Db.NotificacionesEventos.Where(x => x.IdNotificacion == id && x.Canal == "Interna"), ct));
    }

    /// <summary>Marca una notificación propia como leída (idempotente).</summary>
    [HttpPost("{id:long}/leer")]
    public async Task<IActionResult> Leer(long id, CancellationToken ct)
    {
        if (!HayOrganizacionActiva) return NoEncontrado("La notificación no existe.");
        var idUsuario = User.IdUsuario()!.Value;
        var n = await Db.Notificaciones.SingleOrDefaultAsync(x => x.IdNotificacion == id && x.IdUsuario == idUsuario, ct);
        if (n is null) return NoEncontrado("La notificación no existe.");
        if (n.LeidaEn is null)
        {
            n.LeidaEn = DateTime.UtcNow;
            Auditar(OrganizacionActiva, "LeerNotificacion", "Notificacion", id.ToString(), null, new { n.CodigoEvento, n.IdAlerta, n.LeidaEn });
            await Db.SaveChangesAsync(ct);
        }
        return NoContent();
    }

    /// <summary>Marca todas las notificaciones propias como leídas.</summary>
    [HttpPost("leer-todas")]
    public async Task<ActionResult<object>> LeerTodas(CancellationToken ct)
    {
        if (!HayOrganizacionActiva) return Ok(new { marcadas = 0 });
        var idUsuario = User.IdUsuario()!.Value;
        var ahora = DateTime.UtcNow;
        var marcadas = await Db.Notificaciones.Where(x => x.IdUsuario == idUsuario && x.LeidaEn == null)
            .ExecuteUpdateAsync(x => x.SetProperty(n => n.LeidaEn, ahora), ct);
        if (marcadas > 0)
        {
            Auditar(OrganizacionActiva, "LeerTodasNotificaciones", "Notificacion", idUsuario.ToString(), null, new { marcadas, LeidaEn = ahora });
            await Db.SaveChangesAsync(ct);
        }
        return Ok(new { marcadas });
    }

    /// <summary>Proyección de los eventos de un conjunto de vínculos (orden cronológico).</summary>
    internal static async Task<List<EventoIncluidoDto>> EventosIncluidosAsync(ConecsiaDbContext db, IQueryable<ConecsIA.Domain.Entities.NotificacionEvento> vinculos, CancellationToken ct)
    {
        var filas = await (from v in vinculos.AsNoTracking()
                           join e in db.EventosNotificacion on v.IdEvento equals e.IdEvento
                           join c in db.EventosCatalogo on e.CodigoEvento equals c.Codigo
                           orderby e.OcurridoEn, v.Secuencia
                           select new
                           {
                               Evento = e, c.Nombre, v.Secuencia,
                               Alerta = db.Alertas.Where(a => a.IdAlerta == e.IdAlerta).Select(a => new { a.Estado, a.Descripcion }).FirstOrDefault(),
                           }).Take(200).ToListAsync(ct);
        return filas.Select(x => new EventoIncluidoDto
        {
            IdEvento = x.Evento.IdEvento, CodigoEvento = x.Evento.CodigoEvento, Evento = x.Nombre, OcurridoEn = x.Evento.OcurridoEn, IdAlerta = x.Evento.IdAlerta,
            EstadoAlerta = x.Alerta?.Estado, Descripcion = x.Alerta?.Descripcion, Secuencia = x.Secuencia,
            Enlace = x.Evento.IdAlerta is int a ? $"/alertas?alerta={a}" : ContextoEventos.Ruta(x.Evento),
        }).ToList();
    }
}
