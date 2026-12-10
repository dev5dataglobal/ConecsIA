using ConecsIA.Domain.Entities;
using ConecsIA.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ApiConecsia.Services.Notificaciones;

/// <summary>Sección «Notificaciones» del proceso programado.</summary>
public sealed class ProgramadorNotificacionesOptions
{
    public bool Habilitado { get; set; } = true;
    public int IntervaloSegundos { get; set; } = 60;
    /// <summary>Días hacia atrás en que una autorización vencida aún genera su evento (evita avisar vencimientos antiguos).</summary>
    public int DiasVencidas { get; set; } = 2;
    public int LoteRecordatorios { get; set; } = 200;
}

/// <summary>
/// Genera los eventos por tiempo (próxima a vencer, vencida, permanencia prolongada, sin salida) y los recordatorios. Un candado
/// consultivo evita que dos instancias corran a la vez; además cada evento tiene clave de deduplicación, así que repetir una
/// pasada nunca duplica. Los eventos con umbral solo se generan si la organización lo configuró (D-12: sin valor por defecto).
/// </summary>
public sealed class ProgramadorNotificacionesLote(ConecsiaDbContext db, PublicadorEventos publicador, MotorNotificaciones motor, IOptions<ProgramadorNotificacionesOptions> opciones)
{
    private const long Candado = 0x4E4F5449; // «NOTI»

    public async Task<int> EjecutarAsync(DateTime ahora, CancellationToken ct)
    {
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            var obtenido = await db.Database.SqlQuery<bool>($"SELECT pg_try_advisory_lock({Candado}) AS \"Value\"").SingleAsync(ct);
            if (!obtenido) return 0;
            try
            {
                var generados = 0;
                var catalogo = await db.EventosCatalogo.AsNoTracking().ToDictionaryAsync(x => x.Codigo, ct);
                var configs = (await db.EventosConfiguracion.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct)).ToLookup(x => x.IdOrganizacion);
                var organizaciones = await db.Organizaciones.AsNoTracking().Where(x => x.Estado == "Activa").Select(x => x.IdOrganizacion).ToListAsync(ct);
                foreach (var org in organizaciones)
                {
                    ConfiguracionEfectiva? Config(string codigo) =>
                        catalogo.TryGetValue(codigo, out var c) && c.Activo ? ConfiguracionEfectiva.Desde(c, configs[org].SingleOrDefault(x => x.CodigoEvento == codigo)) : null;
                    generados += await VencimientosAsync(org, Config(CodigosEvento.AutorizacionProximaVencer), Config(CodigosEvento.AutorizacionVencida), ahora, ct);
                    generados += await PermanenciasAsync(org, Config(CodigosEvento.PermanenciaProlongada), Config(CodigosEvento.VisitaSinSalida), ahora, ct);
                }
                generados += await RecordatoriosAsync(ahora, ct);
                return generados;
            }
            finally
            {
                await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_unlock({Candado})", ct);
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    private async Task<int> VencimientosAsync(int org, ConfiguracionEfectiva? proxima, ConfiguracionEfectiva? vencida, DateTime ahora, CancellationToken ct)
    {
        var umbral = proxima is { Activo: true, UmbralMinutos: int u } ? u : (int?)null;
        var conVencida = vencida?.Activo == true;
        if (umbral is null && !conVencida) return 0;
        var hoy = DateOnly.FromDateTime(ahora);
        var desde = hoy.AddDays(-opciones.Value.DiasVencidas - 1);
        var hasta = hoy.AddDays((umbral ?? 0) / 1440 + 2);
        var candidatas = await (from a in db.Autorizaciones.IgnoreQueryFilters().AsNoTracking()
                                join s in db.Sedes.IgnoreQueryFilters().AsNoTracking() on new { a.IdOrganizacion, a.IdSede } equals new { s.IdOrganizacion, s.IdSede }
                                where a.IdOrganizacion == org && a.Estado == ReglasAcceso.Aprobada && a.FechaFin != null && a.FechaFin >= desde && a.FechaFin <= hasta
                                select new { a.IdAutorizacion, a.IdSede, a.IdPersona, FechaFin = a.FechaFin!.Value, a.HoraFin, s.ZonaHoraria }).ToListAsync(ct);
        var n = 0;
        foreach (var a in candidatas)
        {
            var local = ReglasAutorizacion.HoraLocal(ahora, a.ZonaHoraria);
            var fin = a.FechaFin.ToDateTime(a.HoraFin ?? new TimeOnly(23, 59, 59));
            var evento = new EventoNegocio(org, "", $"{a.IdAutorizacion}:{a.FechaFin:yyyyMMdd}")
            {
                IdSede = a.IdSede, Entidad = "Autorizacion", IdEntidad = a.IdAutorizacion.ToString(), IdAutorizacion = a.IdAutorizacion, IdPersona = a.IdPersona,
            };
            if (local >= fin)
            {
                if (conVencida && local < fin.AddDays(opciones.Value.DiasVencidas + 1) && await publicador.PublicarAsync(evento with { Codigo = CodigosEvento.AutorizacionVencida }, ct)) n++;
            }
            else if (umbral is int minutos && fin.AddMinutes(-minutos) <= local && await publicador.PublicarAsync(evento with { Codigo = CodigosEvento.AutorizacionProximaVencer }, ct)) n++;
        }
        return n;
    }

    private async Task<int> PermanenciasAsync(int org, ConfiguracionEfectiva? prolongada, ConfiguracionEfectiva? sinSalida, DateTime ahora, CancellationToken ct)
    {
        var umbralProlongada = prolongada is { Activo: true, UmbralMinutos: int u1 } ? u1 : (int?)null;
        var margenSinSalida = sinSalida is { Activo: true, UmbralMinutos: int u2 } ? u2 : (int?)null;
        if (umbralProlongada is null && margenSinSalida is null) return 0;
        var abiertas = await (from p in db.Permanencias.IgnoreQueryFilters().AsNoTracking()
                              join v in db.Visitas.IgnoreQueryFilters().AsNoTracking() on new { p.IdOrganizacion, p.IdVisita } equals new { v.IdOrganizacion, v.IdVisita }
                              join s in db.Sedes.IgnoreQueryFilters().AsNoTracking() on new { p.IdOrganizacion, p.IdSede } equals new { s.IdOrganizacion, s.IdSede }
                              where p.IdOrganizacion == org && p.Estado == "Abierta"
                              select new
                              {
                                  p.IdPermanencia, p.IdSede, p.IdPersona, p.AbiertaEn, p.IdMovimientoEntrada, v.IdVisita, v.IdAutorizacion, s.ZonaHoraria,
                                  HoraFin = db.Autorizaciones.IgnoreQueryFilters().Where(a => a.IdOrganizacion == org && a.IdAutorizacion == v.IdAutorizacion).Select(a => a.HoraFin).FirstOrDefault(),
                                  EsVisita = (from a in db.Autorizaciones.IgnoreQueryFilters()
                                              join c in db.CategoriasAcceso.IgnoreQueryFilters() on new { a.IdOrganizacion, IdCategoriaAcceso = a.IdCategoriaAcceso ?? 0 } equals new { c.IdOrganizacion, c.IdCategoriaAcceso }
                                              where a.IdOrganizacion == org && a.IdAutorizacion == v.IdAutorizacion
                                              select c.ExigeInvitacion).FirstOrDefault(),
                              }).ToListAsync(ct);
        var n = 0;
        foreach (var p in abiertas)
        {
            var evento = new EventoNegocio(org, "", p.IdPermanencia.ToString())
            {
                IdSede = p.IdSede, Entidad = "Permanencia", IdEntidad = p.IdPermanencia.ToString(), IdAutorizacion = p.IdAutorizacion, IdPersona = p.IdPersona,
                IdVisita = p.IdVisita, IdMovimiento = p.IdMovimientoEntrada,
            };
            if (umbralProlongada is int minutos && p.AbiertaEn.AddMinutes(minutos) <= ahora
                && await publicador.PublicarAsync(evento with { Codigo = CodigosEvento.PermanenciaProlongada }, ct)) n++;
            // Sin salida (D-87, Propuesta): visita que sigue abierta pasado el fin del horario autorizado del día de ingreso + margen.
            if (margenSinSalida is int margen && p.EsVisita)
            {
                var entradaLocal = ReglasAutorizacion.HoraLocal(p.AbiertaEn, p.ZonaHoraria);
                var fin = DateOnly.FromDateTime(entradaLocal).ToDateTime(p.HoraFin ?? new TimeOnly(23, 59, 59));
                if (fin.AddMinutes(margen) <= ReglasAutorizacion.HoraLocal(ahora, p.ZonaHoraria)
                    && await publicador.PublicarAsync(evento with { Codigo = CodigosEvento.VisitaSinSalida }, ct)) n++;
            }
        }
        return n;
    }

    private async Task<int> RecordatoriosAsync(DateTime ahora, CancellationToken ct)
    {
        var candidatos = await (from e in db.EventosNotificacion.IgnoreQueryFilters().AsNoTracking()
                                join c in db.EventosConfiguracion.IgnoreQueryFilters().AsNoTracking() on new { e.IdOrganizacion, e.CodigoEvento } equals new { c.IdOrganizacion, c.CodigoEvento }
                                join k in db.EventosCatalogo.AsNoTracking() on e.CodigoEvento equals k.Codigo
                                where e.Estado == "Procesado" && k.AdmiteRecordatorio && c.Activo && c.RecordatorioMinutos != null
                                      && e.Recordatorios < (c.MaximoRecordatorios ?? ConfiguracionEfectiva.MaximoRecordatoriosDefecto)
                                      && (e.UltimoRecordatorioEn ?? e.ProcesadoEn ?? e.OcurridoEn) <= ahora.AddMinutes(-(double)c.RecordatorioMinutos!)
                                orderby e.IdEvento
                                select new { e.IdOrganizacion, e.IdEvento }).Take(opciones.Value.LoteRecordatorios).ToListAsync(ct);
        var n = 0;
        foreach (var c in candidatos)
            if (await motor.RecordarAsync(c.IdOrganizacion, c.IdEvento, ct)) n++;
        return n;
    }
}

/// <summary>Proceso de fondo del programador. Un fallo se registra y se reintenta en la siguiente pasada.</summary>
public sealed class ProgramadorNotificaciones(IServiceScopeFactory scopes, IOptions<ProgramadorNotificacionesOptions> opciones, ILogger<ProgramadorNotificaciones> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!opciones.Value.Habilitado) return;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<ProgramadorNotificacionesLote>().EjecutarAsync(DateTime.UtcNow, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Error en el programador de notificaciones.");
            }
            try { await Task.Delay(TimeSpan.FromSeconds(Math.Max(10, opciones.Value.IntervaloSegundos)), stoppingToken); }
            catch (OperationCanceledException) { }
        }
    }
}
