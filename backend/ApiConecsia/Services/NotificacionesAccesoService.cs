using System.Net.Mail;
using System.Text.Json;
using ConecsIA.Domain.Entities;
using ConecsIA.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ApiConecsia.Services;

/// <summary>Credenciales QR: emitir (revoca las anteriores) y revocar. El token en claro solo existe en memoria al emitirlo.</summary>
public sealed class CredencialesQrService(ConecsiaDbContext db, TokenQrFirmado firmador)
{
    public const string MotivoReemplazado = "Reemplazado", MotivoAccesoRevocado = "AccesoRevocado", MotivoAccesoCancelado = "AccesoCancelado", MotivoManual = "Manual";

    /// <summary>Marca como Revocado todo token activo del registro (la persiste quien llama). Devuelve cuántos revocó.</summary>
    public async Task<int> RevocarActivosAsync(int idOrganizacion, int idAutorizacion, string motivo, CancellationToken ct)
    {
        var activos = await db.TokensQr.IgnoreQueryFilters()
            .Where(x => x.IdOrganizacion == idOrganizacion && x.IdAutorizacion == idAutorizacion && x.Estado == "Activo").ToListAsync(ct);
        var ahora = DateTime.UtcNow;
        foreach (var t in activos)
        {
            t.Estado = "Revocado";
            t.RevocadoEn = ahora;
            t.MotivoRevocacion = motivo;
        }
        return activos.Count;
    }

    /// <summary>Emite un token nuevo y revoca los anteriores en el mismo guardado. Devuelve el token en claro.</summary>
    public async Task<string> EmitirAsync(int idOrganizacion, int idAutorizacion, CancellationToken ct)
    {
        await RevocarActivosAsync(idOrganizacion, idAutorizacion, MotivoReemplazado, ct);
        var ahora = DateTime.UtcNow;
        var jti = Guid.NewGuid();
        var token = firmador.Firmar(new TokenQrFirmado.Carga(idAutorizacion, idOrganizacion, jti, ahora));
        db.TokensQr.Add(new TokenQr
        {
            IdOrganizacion = idOrganizacion, IdAutorizacion = idAutorizacion, HashSha256 = TokenQrFirmado.Hash(token), Estado = "Activo",
            EmitidoEn = ahora, Jti = jti,
        });
        return token;
    }
}

/// <summary>
/// Encola correos de acceso con el patrón Outbox (ADR-012, propuesta). Debe llamarse dentro de la transacción del hecho que lo
/// origina (aprobar, reenviar, modificar, revocar): guarda la notificación para obtener su id y deja el mensaje en <c>outbox</c>;
/// el proceso de fondo lo envía, así que el correo nunca bloquea ni revierte la operación.
/// </summary>
public sealed class NotificadorAcceso(ConecsiaDbContext db, MarcaService marcas, CredencialesQrService credenciales)
{
    public const string TipoOutbox = "acceso.correo";
    public const string Aprobado = "Aprobado", Reenvio = "Reenvio", Modificado = "Modificado", Revocado = "Revocado";

    public sealed record CargaOutbox(long IdNotificacionAcceso);

    /// <summary>
    /// Encola el correo. Aprobado y Reenvio siempre; Modificado y Revocado solo si la organización no desactivó
    /// «accesos.notificar_cambios». Si la persona no tiene correo válido la notificación queda Fallida con el motivo (D-59).
    /// Devuelve la notificación creada o null si no corresponde notificar.
    /// </summary>
    public async Task<NotificacionAcceso?> EncolarAsync(Autorizacion registro, string tipo, int? idUsuarioSolicita, CancellationToken ct)
    {
        var marca = await marcas.ResolverAsync(registro.IdOrganizacion, ct);
        if (tipo is Modificado or Revocado && marca.NotificarCambios == MarcaService.NotificarNinguno) return null;

        var correo = await db.Personas.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.IdOrganizacion == registro.IdOrganizacion && x.IdPersona == registro.IdPersona).Select(x => x.Correo).SingleOrDefaultAsync(ct);
        var ahora = DateTime.UtcNow;
        var notificacion = new NotificacionAcceso
        {
            IdOrganizacion = registro.IdOrganizacion, IdAutorizacion = registro.IdAutorizacion, Tipo = tipo, Destino = correo?.Trim(),
            IdUsuarioSolicita = idUsuarioSolicita, CreadoEn = ahora,
        };
        if (!CorreoValido(correo))
        {
            notificacion.Estado = "Fallido";
            notificacion.UltimoError = "La persona no tiene un correo válido registrado.";
            db.NotificacionesAcceso.Add(notificacion);
            return notificacion;
        }

        db.NotificacionesAcceso.Add(notificacion);
        await db.SaveChangesAsync(ct); // obtiene el id para el mensaje; la transacción abierta lo mantiene atómico
        db.Outbox.Add(new Outbox
        {
            IdOrganizacion = registro.IdOrganizacion, Tipo = TipoOutbox, Estado = "Pendiente", DisponibleEn = ahora, CreadoEn = ahora,
            Carga = JsonSerializer.Serialize(new CargaOutbox(notificacion.IdNotificacionAcceso)),
        });
        return notificacion;
    }

    /// <summary>Revoca los tokens activos del registro (al modificar, reenviar, revocar o cancelar).</summary>
    public Task<int> RevocarCredencialesAsync(Autorizacion registro, string motivo, CancellationToken ct) =>
        credenciales.RevocarActivosAsync(registro.IdOrganizacion, registro.IdAutorizacion, motivo, ct);

    /// <summary>
    /// Un acceso aprobado cambió (fechas, destino u horario). Según «accesos.notificar_cambios»: Reenviar revoca el QR anterior y
    /// encola uno nuevo; Ninguno no toca nada (el QR vigente ya muestra lo nuevo porque la vigencia se evalúa en cada lectura).
    /// </summary>
    public async Task ProcesarCambioAsync(Autorizacion registro, int? idUsuario, CancellationToken ct)
    {
        if (registro.Estado != ReglasAcceso.Aprobada) return;
        var marca = await marcas.ResolverAsync(registro.IdOrganizacion, ct);
        if (marca.NotificarCambios == MarcaService.NotificarNinguno) return;
        await credenciales.RevocarActivosAsync(registro.IdOrganizacion, registro.IdAutorizacion, CredencialesQrService.MotivoReemplazado, ct);
        await EncolarAsync(registro, Modificado, idUsuario, ct);
    }

    /// <summary>
    /// Revocar o cancelar un acceso: el QR queda inactivo de inmediato y, si ya se había enviado un código a la persona, se le avisa
    /// (sin QR) salvo que la organización haya desactivado las notificaciones de cambios.
    /// </summary>
    public async Task ProcesarBajaAsync(Autorizacion registro, string accion, int? idUsuario, CancellationToken ct)
    {
        await credenciales.RevocarActivosAsync(registro.IdOrganizacion, registro.IdAutorizacion,
            accion == "Cancelar" ? CredencialesQrService.MotivoAccesoCancelado : CredencialesQrService.MotivoAccesoRevocado, ct);
        var recibioCodigo = await db.NotificacionesAcceso.IgnoreQueryFilters().AnyAsync(x =>
            x.IdOrganizacion == registro.IdOrganizacion && x.IdAutorizacion == registro.IdAutorizacion && x.Estado == "Enviado" && x.Tipo != Revocado, ct);
        if (recibioCodigo) await EncolarAsync(registro, Revocado, idUsuario, ct);
    }

    private static bool CorreoValido(string? correo) =>
        !string.IsNullOrWhiteSpace(correo) && MailAddress.TryCreate(correo.Trim(), out var m) && m.Address == correo.Trim();
}
