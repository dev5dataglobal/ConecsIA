using System.Text.Json;
using ApiConecsia.Helpers;
using ConecsIA.Domain.Entities;
using ConecsIA.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using static ApiConecsia.Services.ReglasInvitacion;

namespace ApiConecsia.Services;

/// <summary>
/// Operaciones de la invitación de preautorización (RF-12, ADR-037) que comparten Control de accesos, la vista pública del
/// visitante, la entrada y el envío de correos. Trabaja dentro de la transacción de quien llama y no guarda salvo para obtener
/// identificadores. Lee sin filtro global pero siempre acotado por la organización del registro (la vista pública no tiene sesión).
/// Todo cambio de estado pasa por <see cref="Cambiar"/>, que valida con <see cref="ReglasInvitacion"/> y deja la transición.
/// </summary>
public sealed class InvitacionesService(ConecsiaDbContext db, NotificadorAcceso notificador, CredencialesQrService credenciales)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Clave de <c>datos_enviados</c> con la huella del documento (detecta cambios sin guardar el número).</summary>
    public const string ClaveHuellaDocumento = "_huellaDocumento";

    public Task<InvitacionAcceso?> BuscarAsync(int idOrganizacion, int idAutorizacion, CancellationToken ct) =>
        db.InvitacionesAcceso.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.IdOrganizacion == idOrganizacion && x.IdAutorizacion == idAutorizacion, ct);

    /// <summary>Busca la invitación por el token del enlace (solo su hash). Con <paramref name="bloquear"/> toma la fila FOR UPDATE (requiere transacción).</summary>
    public async Task<InvitacionAcceso?> PorTokenAsync(string? token, bool bloquear, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length is < 20 or > 128) return null;
        var hash = TokensSeguros.Hash(token);
        if (bloquear)
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM public.invitacion_acceso WHERE token_hash = {hash} FOR UPDATE", ct);
        return await db.InvitacionesAcceso.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.TokenHash == hash, ct);
    }

    /// <summary>Crea la invitación (Pendiente de envío) y encola el correo al visitante en la transacción de la creación del registro.</summary>
    public async Task<InvitacionAcceso> CrearAsync(Autorizacion registro, Persona persona, int idUsuario, CancellationToken ct)
    {
        var telefono = await db.PersonasTelefonos.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.IdOrganizacion == registro.IdOrganizacion && x.IdPersona == persona.IdPersona && x.Activo)
            .OrderByDescending(x => x.Principal).Select(x => x.CodigoPais + " " + x.Numero).FirstOrDefaultAsync(ct);
        var ahora = DateTime.UtcNow;
        var invitacion = new InvitacionAcceso
        {
            IdOrganizacion = registro.IdOrganizacion, IdAutorizacion = registro.IdAutorizacion, Estado = PendienteEnvio,
            CorreoDestino = persona.Correo?.Trim(), TelefonoDestino = telefono, IdUsuarioCrea = idUsuario, CreadoEn = ahora, Version = 1,
        };
        db.InvitacionesAcceso.Add(invitacion);
        await db.SaveChangesAsync(ct);
        RegistrarTransicion(invitacion, null, ActorUsuario, idUsuario, "Preautorización registrada: invitación pendiente de envío.");
        await EncolarVisitanteAsync(registro, invitacion, TipoInvitacion, idUsuario, ct);
        return invitacion;
    }

    public void RegistrarTransicion(InvitacionAcceso invitacion, string? anterior, string actor, int? idUsuario, string? observacion) =>
        db.InvitacionesAccesoTransiciones.Add(new InvitacionAccesoTransicion
        {
            IdOrganizacion = invitacion.IdOrganizacion, IdInvitacion = invitacion.IdInvitacion, EstadoAnterior = anterior, EstadoNuevo = invitacion.Estado,
            ActorTipo = actor, IdUsuarioActor = idUsuario, Observacion = observacion is { Length: > 1000 } o ? o[..1000] : observacion, OcurridoEn = DateTime.UtcNow,
        });

    /// <summary>Cambia el estado si la regla lo permite y deja la transición. Devuelve el error o null.</summary>
    public string? Cambiar(InvitacionAcceso invitacion, string hacia, string actor, int? idUsuario, string? observacion)
    {
        if (ReglasInvitacion.Transicion(invitacion.Estado, hacia) is { } error) return error;
        var anterior = invitacion.Estado;
        invitacion.Estado = hacia;
        invitacion.ActualizadoEn = DateTime.UtcNow;
        invitacion.Version++;
        RegistrarTransicion(invitacion, anterior, actor, idUsuario, observacion);
        return null;
    }

    /// <summary>Si el registro ya venció sin completar el proceso, persiste Vencida (actor Sistema). Devuelve si cambió.</summary>
    public bool VencerSiCorresponde(InvitacionAcceso invitacion, Autorizacion registro, DateTime local)
    {
        if (EstadoEfectivo(invitacion, registro, local) != Vencida || invitacion.Estado == Vencida) return false;
        invitacion.TokenHash = null;
        return Cambiar(invitacion, Vencida, ActorSistema, null, "La vigencia de la visita terminó sin completar el proceso.") is null;
    }

    /// <summary>Motivo por el que la invitación impide hoy el ingreso (null si no hay invitación o la habilita).</summary>
    public async Task<string?> MotivoBloqueoAsync(Autorizacion registro, DateTime local, CancellationToken ct)
    {
        var invitacion = await db.InvitacionesAcceso.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(x => x.IdOrganizacion == registro.IdOrganizacion && x.IdAutorizacion == registro.IdAutorizacion, ct);
        return invitacion is null ? null : MotivoBloqueo(EstadoEfectivo(invitacion, registro, local));
    }

    /// <summary>Primera entrada confirmada con invitación aceptada: pasa a Ingreso registrado (misma transacción de la entrada).</summary>
    public async Task RegistrarIngresoAsync(Autorizacion registro, int idUsuario, long idMovimiento, CancellationToken ct)
    {
        var invitacion = await BuscarAsync(registro.IdOrganizacion, registro.IdAutorizacion, ct);
        if (invitacion?.Estado == Aceptada) Cambiar(invitacion, IngresoRegistrado, ActorUsuario, idUsuario, $"Entrada registrada (movimiento #{idMovimiento}).");
    }

    /// <summary>
    /// El registro se rechazó, revocó o canceló: la invitación pendiente o aceptada queda Cancelada, su enlace deja de servir y se
    /// avisa al visitante y al responsable. Devuelve true si había invitación (quien llama no envía además el aviso de revocación).
    /// </summary>
    public async Task<bool> CancelarPorRegistroAsync(Autorizacion registro, string accion, string? motivo, int idUsuario, CancellationToken ct)
    {
        var invitacion = await BuscarAsync(registro.IdOrganizacion, registro.IdAutorizacion, ct);
        if (invitacion is null) return false;
        if (EsFinal(invitacion.Estado)) return true;
        var verbo = accion switch { "Rechazar" => "rechazado", "Revocar" => "revocado", _ => "cancelado" };
        invitacion.TokenHash = null;
        Cambiar(invitacion, Cancelada, ActorUsuario, idUsuario, $"Registro de acceso {verbo}.{(motivo is null ? "" : " " + motivo)}");
        await EncolarVisitanteAsync(registro, invitacion, TipoCancelada, idUsuario, ct);
        await EncolarEquipoAsync(registro, TipoCancelada, idUsuario, ct, soloResponsable: true);
        return true;
    }

    /// <summary>
    /// Respuesta del visitante: aceptar. Si el acceso ya está aprobado se encola el correo con el QR (el código nunca sale antes de
    /// la aceptación). Avisa al responsable y a quien registró.
    /// </summary>
    public async Task<string?> AceptarAsync(InvitacionAcceso invitacion, Autorizacion registro, CancellationToken ct)
    {
        if (Cambiar(invitacion, Aceptada, ActorVisitante, null, "El visitante aceptó la visita.") is { } error) return error;
        invitacion.Respuesta = "Aceptada";
        invitacion.RespondidaEn = DateTime.UtcNow;
        invitacion.MotivoRechazo = null;
        await db.SaveChangesAsync(ct);
        if (registro.Estado == ReglasAcceso.Aprobada) await notificador.EncolarAsync(registro, NotificadorAcceso.Aprobado, null, ct);
        await EncolarEquipoAsync(registro, TipoAceptada, null, ct);
        return null;
    }

    /// <summary>Respuesta del visitante: rechazar (motivo opcional). Invalida cualquier QR emitido y avisa al equipo.</summary>
    public async Task<string?> RechazarAsync(InvitacionAcceso invitacion, Autorizacion registro, string? motivo, CancellationToken ct)
    {
        if (Cambiar(invitacion, Rechazada, ActorVisitante, null, motivo is null ? "El visitante rechazó la visita." : $"El visitante rechazó la visita: {motivo}") is { } error) return error;
        invitacion.Respuesta = "Rechazada";
        invitacion.RespondidaEn = DateTime.UtcNow;
        invitacion.MotivoRechazo = motivo;
        await credenciales.RevocarActivosAsync(registro.IdOrganizacion, registro.IdAutorizacion, CredencialesQrService.MotivoAccesoCancelado, ct);
        await EncolarEquipoAsync(registro, TipoRechazada, null, ct);
        return null;
    }

    /// <summary>Respuesta del visitante: reportar datos incorrectos. Registra cada campo con el valor que vio y deja la invitación Con inconsistencias.</summary>
    public async Task<string?> ReportarAsync(InvitacionAcceso invitacion, Autorizacion registro, IReadOnlyList<(string Campo, string? Valor)> items, string? comentario, CancellationToken ct)
    {
        var datos = await DatosAsync(registro, ct);
        if (Cambiar(invitacion, ConInconsistencias, ActorVisitante, null,
                $"El visitante reportó {items.Count} dato{(items.Count == 1 ? "" : "s")} incorrecto{(items.Count == 1 ? "" : "s")}: {string.Join(", ", items.Select(i => TextoCampo(i.Campo)))}.") is { } error)
            return error;
        var ahora = DateTime.UtcNow;
        invitacion.Respuesta = "Inconsistencia";
        invitacion.RespondidaEn = ahora;
        foreach (var (campo, valor) in items)
            db.InvitacionesInconsistencias.Add(new InvitacionInconsistencia
            {
                IdOrganizacion = invitacion.IdOrganizacion, IdInvitacion = invitacion.IdInvitacion, Campo = campo, ValorRegistrado = Recortar(datos.Valor(campo), 500),
                ValorSugerido = valor, Comentario = comentario, Estado = "Pendiente", ReportadaEn = ahora,
            });
        await EncolarEquipoAsync(registro, TipoInconsistencia, null, ct);
        return null;
    }

    // ---------- Correos ----------

    /// <summary>Encola un correo al visitante con el correo actual de la persona (pudo corregirse en Personas).</summary>
    public async Task EncolarVisitanteAsync(Autorizacion registro, InvitacionAcceso invitacion, string tipo, int? idUsuario, CancellationToken ct)
    {
        var correo = await db.Personas.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.IdOrganizacion == registro.IdOrganizacion && x.IdPersona == registro.IdPersona).Select(x => x.Correo).SingleOrDefaultAsync(ct);
        if (!string.IsNullOrWhiteSpace(correo)) invitacion.CorreoDestino = correo.Trim();
        await notificador.EncolarCorreoAsync(registro.IdOrganizacion, registro.IdAutorizacion, tipo, correo, RolVisitante, idUsuario, ct);
    }

    /// <summary>Encola el aviso al responsable (anfitrión) y a quien registró la solicitud; uno solo si son el mismo usuario.</summary>
    public async Task EncolarEquipoAsync(Autorizacion registro, string tipo, int? idUsuario, CancellationToken ct, bool soloResponsable = false)
    {
        var org = registro.IdOrganizacion;
        var responsable = await (from m in db.MembresiasOrganizacion.IgnoreQueryFilters().AsNoTracking()
                                 join u in db.Usuarios.AsNoTracking() on m.IdUsuario equals u.IdUsuario
                                 where m.IdOrganizacion == org && m.IdMembresia == registro.IdMembresiaResponsable
                                 select new { u.IdUsuario, u.Correo }).SingleOrDefaultAsync(ct);
        if (responsable is not null)
            await notificador.EncolarCorreoAsync(org, registro.IdAutorizacion, tipo, responsable.Correo, RolResponsable, idUsuario, ct);
        if (soloResponsable || responsable?.IdUsuario == registro.IdUsuarioCrea) return;
        var solicitante = await db.Usuarios.AsNoTracking().Where(x => x.IdUsuario == registro.IdUsuarioCrea).Select(x => x.Correo).SingleOrDefaultAsync(ct);
        await notificador.EncolarCorreoAsync(org, registro.IdAutorizacion, tipo, solicitante, RolSolicitante, idUsuario, ct);
    }

    // ---------- Datos que ve el visitante ----------

    /// <summary>Datos actuales de la solicitud tal como los ve el visitante (documento enmascarado, responsable por su nombre).</summary>
    public async Task<Datos> DatosAsync(Autorizacion a, CancellationToken ct)
    {
        var org = a.IdOrganizacion;
        var persona = await db.Personas.IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.IdOrganizacion == org && x.IdPersona == a.IdPersona, ct);
        var tipoDocumento = await db.TiposDocumento.AsNoTracking().Where(x => x.IdTipoDocumento == persona.IdTipoDocumento).Select(x => x.Codigo).SingleOrDefaultAsync(ct);
        var sede = await db.Sedes.IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.IdOrganizacion == org && x.IdSede == a.IdSede, ct);
        var area = await db.Areas.IgnoreQueryFilters().AsNoTracking().Where(x => x.IdOrganizacion == org && x.IdArea == a.IdArea).Select(x => x.Nombre).SingleAsync(ct);
        var horario = ReglasAcceso.HorarioEfectivo(a,
            (await db.AutorizacionesHorarios.IgnoreQueryFilters().AsNoTracking().Where(x => x.IdOrganizacion == org && x.IdAutorizacion == a.IdAutorizacion).ToListAsync(ct))
                .Select(x => new ReglasAcceso.Franja(x.DiaSemana, x.HoraInicio, x.HoraFin)),
            await db.HorariosBase.IgnoreQueryFilters().AsNoTracking().Where(x => x.IdOrganizacion == org && (x.IdSede == null || x.IdSede == a.IdSede)).ToListAsync(ct));
        return new Datos(
            $"{persona.Nombres} {persona.Apellidos}".Trim(),
            $"{tipoDocumento} {CarnetService.EnmascararDocumento(persona.NumeroDocumento)}".Trim(),
            TextoFecha(a), TextoHorario(a, horario), sede.Nombre, area, await NombreResponsableAsync(a, ct), a.Motivo ?? "");
    }

    /// <summary>Foto JSON de lo enviado (más la huella del documento para detectar su corrección sin guardarlo).</summary>
    public async Task<string> FotoAsync(Autorizacion a, CancellationToken ct)
    {
        var datos = (await DatosAsync(a, ct)).ComoDiccionario();
        datos[ClaveHuellaDocumento] = await HuellaDocumentoAsync(a, ct);
        return JsonSerializer.Serialize(datos, Json);
    }

    public async Task<string> HuellaDocumentoAsync(Autorizacion a, CancellationToken ct)
    {
        var doc = await db.Personas.IgnoreQueryFilters().AsNoTracking().Where(x => x.IdOrganizacion == a.IdOrganizacion && x.IdPersona == a.IdPersona)
            .Select(x => x.IdTipoDocumento + "|" + x.NumeroDocumentoNormalizado).SingleAsync(ct);
        return TokensSeguros.Hash(doc)[..16];
    }

    public static Dictionary<string, string> LeerFoto(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<Dictionary<string, string>>(json, Json) ?? []; }
        catch (JsonException) { return []; }
    }

    /// <summary>Nombre de la persona de la membresía responsable; sin persona vinculada, un texto genérico (nunca el correo del usuario).</summary>
    public async Task<string> NombreResponsableAsync(Autorizacion a, CancellationToken ct)
    {
        var idPersona = await db.MembresiasOrganizacion.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.IdOrganizacion == a.IdOrganizacion && x.IdMembresia == a.IdMembresiaResponsable).Select(x => x.IdPersona).SingleOrDefaultAsync(ct);
        if (idPersona is int id)
        {
            var p = await db.Personas.IgnoreQueryFilters().AsNoTracking().Where(x => x.IdOrganizacion == a.IdOrganizacion && x.IdPersona == id)
                .Select(x => new { x.Nombres, x.Apellidos }).SingleOrDefaultAsync(ct);
            if (p is not null) return $"{p.Nombres} {p.Apellidos}".Trim();
        }
        return "Anfitrión asignado por la organización";
    }

    private static string? Recortar(string? texto, int max) => texto is null ? null : texto.Length > max ? texto[..max] : texto;
}
