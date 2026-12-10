using System.Text.Json;
using ApiConecsia.Services.Notificaciones;
using ConecsIA.Domain.Entities;
using ConecsIA.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ApiConecsia.Services;

/// <summary>Sección «Outbox». Backoff exponencial: espera = BaseSegundos · 2^(intentos−1), tope MaximoSegundos; tras MaximoIntentos queda Fallido.</summary>
public sealed class OutboxOptions
{
    public bool Habilitado { get; set; } = true;
    public int IntervaloMs { get; set; } = 2000;
    public int Lote { get; set; } = 10;
    public int MaximoIntentos { get; set; } = 6;
    public int BaseSegundos { get; set; } = 30;
    public int MaximoSegundos { get; set; } = 3600;
    /// <summary>Tiempo que un mensaje reclamado permanece reservado antes de poder reclamarse de nuevo (proceso caído).</summary>
    public int ArriendoSegundos { get; set; } = 300;
}

/// <summary>Reclama lotes del outbox con <c>FOR UPDATE SKIP LOCKED</c> (varias instancias no duplican envíos) y los procesa.</summary>
public sealed class ProcesadorOutboxLote(
    ConecsiaDbContext db, EnvioAccesoService envio, MotorNotificaciones motor, EnvioNotificacionesService envioNotificaciones,
    IOptions<OutboxOptions> opciones, ILogger<ProcesadorOutboxLote> logger)
{
    private readonly OutboxOptions _o = opciones.Value;

    public static TimeSpan Espera(OutboxOptions o, int intentos) =>
        TimeSpan.FromSeconds(Math.Min(o.MaximoSegundos, o.BaseSegundos * Math.Pow(2, Math.Max(0, intentos - 1))));

    public async Task<int> ProcesarAsync(CancellationToken ct)
    {
        var ahora = DateTime.UtcNow;
        var arriendo = ahora.AddSeconds(_o.ArriendoSegundos);
        var ids = await db.Database.SqlQuery<long>($"""
            UPDATE public.outbox SET estado = 'Procesando', disponible_en = {arriendo}
            WHERE id_mensaje IN (
                SELECT id_mensaje FROM public.outbox
                WHERE estado IN ('Pendiente', 'Procesando') AND disponible_en <= {ahora}
                ORDER BY id_mensaje LIMIT {_o.Lote} FOR UPDATE SKIP LOCKED)
            RETURNING id_mensaje AS "Value"
            """).ToListAsync(ct);
        foreach (var id in ids) await ProcesarMensajeAsync(id, ct);
        return ids.Count;
    }

    /// <summary>
    /// Mensajes del motor: <c>notificaciones.evento</c> (distribuir) y <c>notificaciones.correo</c> (enviar). Un fallo reintenta con
    /// el mismo backoff; al agotar los intentos el mensaje queda Fallido (y el envío en Error, reintentable a mano).
    /// </summary>
    private static long? TryLeer(string carga, string propiedad)
    {
        try
        {
            using var doc = JsonDocument.Parse(carga);
            return doc.RootElement.TryGetProperty(propiedad, out var v) && v.TryGetInt64(out var n) ? n : null;
        }
        catch (JsonException) { return null; }
    }

    private async Task ProcesarNotificacionAsync(Outbox mensaje, CancellationToken ct)
    {
        var org = mensaje.IdOrganizacion;
        var idMensaje = mensaje.IdMensaje;
        try
        {
            using (var doc = JsonDocument.Parse(mensaje.Carga))
            {
                if (mensaje.Tipo == PublicadorEventos.TipoOutboxEvento)
                    await motor.ProcesarEventoAsync(org, doc.RootElement.GetProperty("IdEvento").GetInt64(), ct);
                else
                    await envioNotificaciones.EnviarAsync(org, doc.RootElement.GetProperty("IdEnvio").GetInt64(), mensaje.Intentos + 1 >= _o.MaximoIntentos, ct);
            }
            db.ChangeTracker.Clear();
            using var ambito = db.PermitirEscrituraEn([org]);
            mensaje = await db.Outbox.IgnoreQueryFilters().SingleAsync(x => x.IdMensaje == idMensaje, ct);
            mensaje.Intentos++;
            mensaje.Estado = "Procesado";
            mensaje.ProcesadoEn = DateTime.UtcNow;
            mensaje.UltimoError = null;
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            db.ChangeTracker.Clear();
            using var ambito = db.PermitirEscrituraEn([org]);
            mensaje = await db.Outbox.IgnoreQueryFilters().SingleAsync(x => x.IdMensaje == idMensaje, ct);
            mensaje.Intentos++;
            mensaje.UltimoError = ex.Message.Length > 500 ? ex.Message[..500] : ex.Message;
            if (mensaje.Intentos >= _o.MaximoIntentos || ex is JsonException or KeyNotFoundException) mensaje.Estado = "Fallido";
            else
            {
                mensaje.Estado = "Pendiente";
                mensaje.DisponibleEn = DateTime.UtcNow + Espera(_o, mensaje.Intentos);
            }
            logger.LogWarning("Falló el mensaje {Tipo} {IdMensaje} (intento {Intentos}): {Error}", mensaje.Tipo, idMensaje, mensaje.Intentos, mensaje.UltimoError);
            await db.SaveChangesAsync(ct);
            if (mensaje.Estado == "Fallido" && mensaje.Tipo == PublicadorEventos.TipoOutboxEvento && TryLeer(mensaje.Carga, "IdEvento") is long idEvento)
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE public.evento_notificacion SET estado = 'Error', procesado_en = now(), resultado = {mensaje.UltimoError} WHERE id_organizacion = {org} AND id_evento = {idEvento} AND estado = 'Pendiente'", ct);
        }
    }

    private async Task ProcesarMensajeAsync(long idMensaje, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        var mensaje = await db.Outbox.IgnoreQueryFilters().SingleAsync(x => x.IdMensaje == idMensaje, ct);
        // Motor de notificaciones (ADR-038): eventos y correos propios, con su propio registro de estado.
        if (mensaje.Tipo is PublicadorEventos.TipoOutboxEvento or PublicadorEventos.TipoOutboxCorreo) { await ProcesarNotificacionAsync(mensaje, ct); return; }
        using var ambito = db.PermitirEscrituraEn([mensaje.IdOrganizacion]);
        var carga = JsonSerializer.Deserialize<NotificadorAcceso.CargaOutbox>(mensaje.Carga);
        var notificacion = carga is null ? null : await db.NotificacionesAcceso.IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.IdOrganizacion == mensaje.IdOrganizacion && x.IdNotificacionAcceso == carga.IdNotificacionAcceso, ct);
        if (notificacion is null)
        {
            mensaje.Estado = "Fallido";
            mensaje.UltimoError = "La notificación del mensaje no existe.";
            await db.SaveChangesAsync(ct);
            return;
        }

        try
        {
            await envio.EnviarAsync(notificacion, ct);
            mensaje.Intentos++;
            notificacion.Intentos = mensaje.Intentos;
            mensaje.Estado = "Procesado";
            mensaje.ProcesadoEn = DateTime.UtcNow;
            mensaje.UltimoError = null;
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Lo que el intento dejó en el contexto (token nuevo, estados) se descarta: solo se registra el fallo.
            db.ChangeTracker.Clear();
            mensaje = await db.Outbox.IgnoreQueryFilters().SingleAsync(x => x.IdMensaje == idMensaje, ct);
            notificacion = await db.NotificacionesAcceso.IgnoreQueryFilters().SingleAsync(x => x.IdOrganizacion == mensaje.IdOrganizacion && x.IdNotificacionAcceso == carga!.IdNotificacionAcceso, ct);
            mensaje.Intentos++;
            notificacion.Intentos = mensaje.Intentos;
            var error = ex.Message.Length > 500 ? ex.Message[..500] : ex.Message;
            mensaje.UltimoError = notificacion.UltimoError = error;
            if (mensaje.Intentos >= _o.MaximoIntentos)
            {
                mensaje.Estado = notificacion.Estado = "Fallido";
            }
            else
            {
                mensaje.Estado = notificacion.Estado = "Pendiente";
                mensaje.DisponibleEn = DateTime.UtcNow + Espera(_o, mensaje.Intentos);
            }
            logger.LogWarning("Falló el envío del mensaje {IdMensaje} (intento {Intentos}): {Error}", idMensaje, mensaje.Intentos, error);
            await db.SaveChangesAsync(ct);
        }
    }
}

/// <summary>Proceso de fondo que vacía el outbox de correo de acceso. Un fallo del correo nunca afecta la aprobación que lo originó.</summary>
public sealed class ProcesadorOutbox(IServiceScopeFactory scopes, IOptions<OutboxOptions> opciones, ILogger<ProcesadorOutbox> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!opciones.Value.Habilitado) return;
        while (!stoppingToken.IsCancellationRequested)
        {
            var procesados = 0;
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                procesados = await scope.ServiceProvider.GetRequiredService<ProcesadorOutboxLote>().ProcesarAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Error al procesar el outbox.");
            }
            try { await Task.Delay(procesados > 0 ? 200 : opciones.Value.IntervaloMs, stoppingToken); }
            catch (OperationCanceledException) { }
        }
    }
}
