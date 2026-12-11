using ApiConecsia.Helpers;
using ApiConecsia.Services;
using ConecsIA.Application.Seguridad;
using ConecsIA.Application.DTOs;
using ConecsIA.Application.Interfaces;
using ConecsIA.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiConecsia.Controllers;

/// <summary>
/// Dashboard operativo (RF-23, CA-18). Respeta la organización activa (filtro global) y el alcance por sede de la membresía (D-34).
/// «Activa» = aprobada y vigente según <see cref="ReglasAutorizacion.Vigencia"/>; el estado persistido «Activa» ya no existe (ADR-029).
/// </summary>
[Route("api/dashboard")]
[RequiereModulo(CodigosModulo.Dashboard)]
public sealed class DashboardController(ConecsiaDbContext db, IOrganizationContext organizationContext) : BaseApiController
{
    private const int MaximoListado = 8;

    [HttpGet]
    [ProducesResponseType(typeof(DashboardDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<DashboardDto>> Get([FromQuery] string periodo = "7d", [FromQuery] int? sedeId = null, CancellationToken cancellationToken = default)
    {
        if (organizationContext.OrganizationId is null)
            return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Organización no disponible", detail: "El usuario autenticado no tiene una organización válida asociada.");
        if (periodo is not ("hoy" or "7d")) return BadRequest("El periodo debe ser hoy o 7d.");

        var alcance = await SedesAlcanceAsync(cancellationToken);
        if (sedeId.HasValue && (!await db.Sedes.AnyAsync(x => x.IdSede == sedeId.Value, cancellationToken) || (alcance is not null && !alcance.Contains(sedeId.Value))))
            return BadRequest("La sede no pertenece a la organización autenticada.");
        bool EnSede(int idSede) => (alcance is null || alcance.Contains(idSede)) && (!sedeId.HasValue || idSede == sedeId.Value);

        var now = DateTime.UtcNow;
        var fromDate = periodo == "hoy" ? now.Date : now.Date.AddDays(-6);
        var org = await db.Organizaciones.Where(x => x.IdOrganizacion == organizationContext.OrganizationId.Value)
            .Select(x => new DashboardOrganizationDto { IdOrganizacion = x.IdOrganizacion, Nombre = x.Nombre }).SingleOrDefaultAsync(cancellationToken);
        if (org is null) return Problem(statusCode: StatusCodes.Status403Forbidden, title: "Organización no disponible", detail: "La organización del usuario no está activa o no existe.");

        // Sedes del alcance con su zona horaria: el selector solo ofrece las visibles; las horas se calculan en la hora local de cada sede.
        var todasSedes = (await db.Sedes.Select(x => new { x.IdSede, x.Nombre, x.ZonaHoraria }).ToListAsync(cancellationToken))
            .Where(x => alcance is null || alcance.Contains(x.IdSede)).ToList();
        var zonas = todasSedes.ToDictionary(x => x.IdSede, x => x.ZonaHoraria);
        var nombres = todasSedes.ToDictionary(x => x.IdSede, x => x.Nombre);
        var sedes = todasSedes.Where(x => !sedeId.HasValue || x.IdSede == sedeId.Value).OrderBy(x => x.Nombre)
            .Select(x => new DashboardSedeDto { IdSede = x.IdSede, Nombre = x.Nombre }).ToList();
        DateTime Local(DateTime utc, int idSede) => ReglasAutorizacion.HoraLocal(utc, zonas.GetValueOrDefault(idSede, "UTC"));

        var ids = todasSedes.Select(x => x.IdSede).Where(EnSede).ToList();
        var permanencias = db.Permanencias.Where(x => x.Estado == "Abierta" && ids.Contains(x.IdSede));
        var visitas = db.Visitas.Where(x => x.CreadoEn >= fromDate && x.CreadoEn <= now && ids.Contains(x.IdSede));
        var alertas = db.Alertas.Where(x => x.Estado != "Resuelta" && x.Estado != "Cerrada" && (x.IdSede == null ? alcance == null && !sedeId.HasValue : ids.Contains(x.IdSede.Value)));

        // Autorizaciones: pendientes y rechazadas se cuentan en SQL; las vigentes y por vencer dependen de la hora local de cada sede.
        var pendientes = await db.Autorizaciones.CountAsync(x => x.Estado == ReglasAutorizacion.Pendiente && ids.Contains(x.IdSede), cancellationToken);
        var rechazadas = await db.Autorizaciones.CountAsync(x => x.Estado == ReglasAutorizacion.Rechazada && x.DecididoEn >= fromDate && ids.Contains(x.IdSede), cancellationToken);
        var hoyUtc = DateOnly.FromDateTime(now);
        var aprobadas = await (from a in db.Autorizaciones
                               join p in db.Personas on a.IdPersona equals p.IdPersona
                               where a.Estado == ReglasAutorizacion.Aprobada && ids.Contains(a.IdSede)
                                     && a.FechaInicio <= hoyUtc.AddDays(1) && (a.FechaFin == null || a.FechaFin >= hoyUtc.AddDays(-1))
                               select new
                               {
                                   a.IdAutorizacion, a.IdSede, a.Modalidad, a.FechaInicio, a.FechaFin, a.HoraInicio, a.HoraFin, a.CupoIngresos, a.IngresosConsumidos,
                                   Persona = p.Nombres + " " + p.Apellidos,
                               }).ToListAsync(cancellationToken);
        var vigentes = aprobadas
            .Select(a => (a, local: Local(now, a.IdSede)))
            .Where(x => ReglasAutorizacion.Vigencia(ReglasAutorizacion.Aprobada, x.a.Modalidad, x.a.FechaInicio, x.a.FechaFin, x.a.HoraInicio, x.a.HoraFin, x.a.CupoIngresos, x.a.IngresosConsumidos, x.local) == "Vigente")
            .ToList();
        var porVencer = vigentes.Where(x => ReglasDashboard.PorVencer(x.a.Modalidad, x.a.FechaFin, x.a.HoraFin, x.local))
            .Select(x => new DashboardPorVencerDto
            {
                IdAutorizacion = x.a.IdAutorizacion, Persona = x.a.Persona, Sede = nombres[x.a.IdSede], Modalidad = x.a.Modalidad,
                VenceLocal = ReglasDashboard.FinLocal(x.a.Modalidad, x.a.FechaFin, x.a.HoraFin)!.Value,
            }).OrderBy(x => x.VenceLocal).ToList();

        // Permanencias abiertas cuyo horario autorizado del día de ingreso ya terminó.
        var abiertas = await (from pe in permanencias
                              join pr in db.Personas on pe.IdPersona equals pr.IdPersona
                              join v in db.Visitas on new { pe.IdOrganizacion, pe.IdVisita } equals new { v.IdOrganizacion, v.IdVisita }
                              select new
                              {
                                  pe.IdPermanencia, pe.IdPersona, pe.IdSede, pe.AbiertaEn, Persona = pr.Nombres + " " + pr.Apellidos,
                                  HoraFin = db.Autorizaciones.Where(a => a.IdAutorizacion == v.IdAutorizacion).Select(a => a.HoraFin).FirstOrDefault(),
                              }).ToListAsync(cancellationToken);
        var sinSalida = abiertas
            .Where(x => ReglasDashboard.SinSalida(Local(x.AbiertaEn, x.IdSede), x.HoraFin, Local(now, x.IdSede)))
            .OrderBy(x => x.AbiertaEn)
            .Select(x => new DashboardSinSalidaDto { IdPermanencia = x.IdPermanencia, IdPersona = x.IdPersona, Persona = x.Persona, Sede = nombres[x.IdSede], EntradaEn = x.AbiertaEn })
            .ToList();

        var resumen = new DashboardResumenDto
        {
            PersonasDentro = await permanencias.CountAsync(cancellationToken),
            Visitas = await visitas.CountAsync(cancellationToken),
            AutorizacionesActivas = vigentes.Count,
            AutorizacionesPendientes = pendientes,
            AutorizacionesRechazadas = rechazadas,
            AutorizacionesPorVencer = porVencer.Count,
            PersonasSinSalida = sinSalida.Count,
            AlertasPendientes = await alertas.CountAsync(cancellationToken),
        };
        var visitasPorDia = (await visitas.Select(x => x.CreadoEn).ToListAsync(cancellationToken)).GroupBy(DateOnly.FromDateTime).Select(x => new DashboardSerieDto { Fecha = x.Key, Total = x.Count() }).OrderBy(x => x.Fecha).ToList();

        var entradas = await db.MovimientosAcceso
            .Where(m => m.TipoMovimiento == "Entrada" && m.Resultado == "Confirmado" && m.OcurridoEn >= fromDate && m.OcurridoEn <= now && ids.Contains(m.IdSede))
            .Select(m => new { m.IdSede, m.OcurridoEn }).ToListAsync(cancellationToken);
        var porHora = new int[24];
        foreach (var e in entradas) porHora[Local(e.OcurridoEn, e.IdSede).Hour]++;
        var franjas = porHora.Select((total, hora) => new DashboardFranjaDto { Hora = hora, Total = total }).ToList();

        var distribucion = await (from movimiento in db.MovimientosAcceso
                                  join persona in db.Personas on movimiento.IdPersona equals persona.IdPersona
                                  join tipo in db.TiposPersona on persona.IdTipoPersona equals tipo.IdTipoPersona
                                  where movimiento.TipoMovimiento == "Entrada" && movimiento.Resultado == "Confirmado" && movimiento.OcurridoEn >= fromDate && movimiento.OcurridoEn <= now && ids.Contains(movimiento.IdSede)
                                  group tipo by tipo.Nombre into grupo
                                  select new DashboardDistribucionDto { Tipo = grupo.Key, Total = grupo.Count() }).OrderByDescending(x => x.Total).ToListAsync(cancellationToken);
        var personasDentro = await (from permanencia in permanencias
                                    join persona in db.Personas on permanencia.IdPersona equals persona.IdPersona
                                    join tipo in db.TiposPersona on persona.IdTipoPersona equals tipo.IdTipoPersona into tipos
                                    from tipo in tipos.DefaultIfEmpty()
                                    orderby permanencia.AbiertaEn descending
                                    select new DashboardPersonaDentroDto { IdPersona = persona.IdPersona, Persona = persona.Nombres + " " + persona.Apellidos, Tipo = tipo == null ? "Sin tipo" : tipo.Nombre, EntradaEn = permanencia.AbiertaEn, Estado = permanencia.Estado }).Take(10).ToListAsync(cancellationToken);
        var actividadesMovimiento = await (from movimiento in db.MovimientosAcceso
                                           join persona in db.Personas on movimiento.IdPersona equals persona.IdPersona
                                           where movimiento.OcurridoEn >= fromDate && movimiento.OcurridoEn <= now && ids.Contains(movimiento.IdSede)
                                           select new DashboardActividadDto { Tipo = movimiento.TipoMovimiento == "Entrada" ? "entrada" : "salida", Titulo = movimiento.TipoMovimiento == "Entrada" ? "Entrada registrada" : "Salida registrada", Detalle = persona.Nombres + " " + persona.Apellidos, OcurrioEn = movimiento.OcurridoEn })
                                           .OrderByDescending(x => x.OcurrioEn).Take(8).ToListAsync(cancellationToken);
        var actividadesAlertas = await alertas.Select(x => new DashboardActividadDto { Tipo = "alerta", Titulo = "Alerta pendiente", Detalle = x.Descripcion, OcurrioEn = x.GeneradaEn }).ToListAsync(cancellationToken);
        var actividad = actividadesMovimiento.Concat(actividadesAlertas).OrderByDescending(x => x.OcurrioEn).Take(8).ToList();
        return Ok(new DashboardDto
        {
            Organizacion = org, Sedes = sedes, Resumen = resumen, VisitasPorDia = visitasPorDia, DistribucionPorTipo = distribucion, PersonasDentro = personasDentro, ActividadReciente = actividad,
            EntradasPorHora = franjas, PorVencer = porVencer.Take(MaximoListado).ToList(), SinSalida = sinSalida.Take(MaximoListado).ToList(), VentanaPorVencerHoras = ReglasDashboard.VentanaPorVencerHoras,
        });
    }

    /// <summary>Sedes asignadas a la membresía; null = todas (sin asignaciones o administrador general).</summary>
    private async Task<List<int>?> SedesAlcanceAsync(CancellationToken ct)
    {
        var idUsuario = User.IdUsuario()!.Value;
        var membresia = await db.MembresiasOrganizacion.AsNoTracking()
            .Where(x => x.IdUsuario == idUsuario && (x.Estado == "Activa" || x.Estado == "Aceptada"))
            .Select(x => (int?)x.IdMembresia).FirstOrDefaultAsync(ct);
        if (membresia is null) return User.EsAdministradorGeneral() ? null : [];
        var sedes = await db.MembresiasSedes.AsNoTracking().Where(x => x.IdMembresia == membresia).Select(x => x.IdSede).ToListAsync(ct);
        return sedes.Count == 0 ? null : sedes;
    }
}
