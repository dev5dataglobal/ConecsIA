using System.Text.Json;
using ApiConecsia.Extensions;
using ApiConecsia.Services;
using ConecsIA.Application.DTOs;
using ConecsIA.Domain.Entities;
using ConecsIA.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using static ApiConecsia.Services.ReglasInvitacion;

namespace ApiConecsia.Controllers;

/// <summary>
/// Página pública de la invitación (RF-12, ADR-037): el visitante consulta y responde sin cuenta. El token opaco del enlace es la
/// única credencial (solo su hash está en la base); token inexistente, rotado o vencido responde siempre igual (404 genérico),
/// así no se pueden enumerar invitaciones. Nunca expone identificadores internos, documento completo ni datos del personal.
/// Cada respuesta bloquea la fila de la invitación y exige el estado Pendiente de confirmación: un doble envío o una respuesta
/// repetida responde 409 sin cambiar nada. Todo queda en la transición de la invitación y en la auditoría (actor Visitante).
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/publico/invitaciones")]
[EnableRateLimiting(RateLimitingExtensions.PoliticaInvitacion)]
public sealed class InvitacionPublicaController(ConecsiaDbContext db, InvitacionesService invitaciones, MarcaService marcas, AlmacenamientoArchivos archivos) : ControllerBase
{
    private const string NoDisponible = "La invitación no existe o el enlace ya no es válido. Si la necesitas, pide a quien te invitó que la reenvíe.";

    [HttpGet("{token}")]
    [ProducesResponseType(typeof(InvitacionPublicaDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<InvitacionPublicaDto>> Obtener(string token, CancellationToken ct)
    {
        SinCache();
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        var (invitacion, registro, error) = await CargarAsync(token, ct);
        if (error is not null) return error;
        await transaccion.CommitAsync(ct);
        return Ok(await ProyectarAsync(invitacion!, registro!, ct));
    }

    /// <summary>Logo de la marca de la sede de la invitación (solo con un token válido y vigente).</summary>
    [HttpGet("{token}/logo")]
    public async Task<IActionResult> Logo(string token, CancellationToken ct)
    {
        var invitacion = await invitaciones.PorTokenAsync(token, bloquear: false, ct);
        if (invitacion is null || invitacion.TokenExpiraEn is not DateTime expira || expira <= DateTime.UtcNow) return NotFound();
        var idSede = await db.Autorizaciones.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.IdOrganizacion == invitacion.IdOrganizacion && x.IdAutorizacion == invitacion.IdAutorizacion).Select(x => (int?)x.IdSede).SingleOrDefaultAsync(ct);
        var marca = await marcas.ResolverAsync(invitacion.IdOrganizacion, idSede, ct);
        if (marca.IdArchivoLogo is not Guid id || await archivos.AbrirAsync(id, ct) is not { } archivo) return NotFound();
        Response.Headers.CacheControl = "private, max-age=300";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        return File(archivo.Contenido, archivo.Archivo.TipoContenido);
    }

    /// <summary>El visitante acepta la visita. Habilita el ingreso si el acceso está aprobado y vigente; el QR llega por correo.</summary>
    [HttpPost("{token}/aceptar")]
    public Task<ActionResult<InvitacionPublicaDto>> Aceptar(string token, CancellationToken ct) =>
        ResponderAsync(token, "AceptarInvitacion", (inv, reg) => invitaciones.AceptarAsync(inv, reg, ct), null, ct);

    /// <summary>El visitante rechaza la visita (motivo opcional, máx. 500).</summary>
    [HttpPost("{token}/rechazar")]
    public Task<ActionResult<InvitacionPublicaDto>> Rechazar(string token, [FromBody] RechazoInvitacionEntrada request, CancellationToken ct)
    {
        var motivo = string.IsNullOrWhiteSpace(request.Motivo) ? null : request.Motivo.Trim();
        return ResponderAsync(token, "RechazarInvitacion", (inv, reg) => invitaciones.RechazarAsync(inv, reg, motivo, ct), new { Motivo = motivo }, ct);
    }

    /// <summary>El visitante reporta uno o varios datos incorrectos (campo + dato correcto u observación) y un comentario opcional.</summary>
    [HttpPost("{token}/inconsistencias")]
    public Task<ActionResult<InvitacionPublicaDto>> Reportar(string token, [FromBody] ReporteInconsistenciasEntrada request, CancellationToken ct)
    {
        var items = request.Items.Select(i => (Campo: i.Campo!, Valor: string.IsNullOrWhiteSpace(i.ValorCorrecto) ? null : i.ValorCorrecto.Trim())).ToList();
        var comentario = string.IsNullOrWhiteSpace(request.Comentario) ? null : request.Comentario.Trim();
        return ResponderAsync(token, "ReportarInconsistencia", (inv, reg) => invitaciones.ReportarAsync(inv, reg, items, comentario, ct),
            new { Campos = items.Select(i => i.Campo).ToList() }, ct);
    }

    private async Task<ActionResult<InvitacionPublicaDto>> ResponderAsync(
        string token, string accion, Func<InvitacionAcceso, Autorizacion, Task<string?>> responder, object? detalle, CancellationToken ct)
    {
        SinCache();
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        var (invitacion, registro, error) = await CargarAsync(token, ct, bloquear: true);
        if (error is not null) return error;
        if (!AdmiteRespuesta(invitacion!.Estado))
        {
            await transaccion.CommitAsync(ct); // conserva una Vencida recién persistida
            return Conflict(Problema(StatusCodes.Status409Conflict, invitacion.Estado == Vencida
                ? "La invitación venció: ya no admite respuestas."
                : $"Esta invitación ya no espera respuesta: está {Texto(invitacion.Estado).ToLowerInvariant()}."));
        }
        using var ambito = db.PermitirEscrituraEn([invitacion.IdOrganizacion]); // sin sesión: escribe solo en la organización del token
        var anterior = invitacion.Estado;
        if (await responder(invitacion, registro!) is { } invalida) return Conflict(Problema(StatusCodes.Status409Conflict, invalida));
        Auditar(invitacion, accion, new { Estado = anterior }, new { invitacion.Estado, Detalle = detalle });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(Problema(StatusCodes.Status409Conflict, "La invitación cambió mientras respondías. Vuelve a cargarla."));
        }
        await transaccion.CommitAsync(ct);
        return Ok(await ProyectarAsync(invitacion, registro!, ct));
    }

    /// <summary>Invitación del token (no vencido) y su registro; persiste Vencida si la visita ya pasó. Errores siempre genéricos.</summary>
    private async Task<(InvitacionAcceso?, Autorizacion?, ActionResult?)> CargarAsync(string token, CancellationToken ct, bool bloquear = false)
    {
        var invitacion = await invitaciones.PorTokenAsync(token, bloquear, ct);
        if (invitacion is null || invitacion.TokenExpiraEn is not DateTime expira || expira <= DateTime.UtcNow)
            return (null, null, NotFound(Problema(StatusCodes.Status404NotFound, NoDisponible)));
        var org = invitacion.IdOrganizacion;
        if (!await db.Organizaciones.AsNoTracking().AnyAsync(x => x.IdOrganizacion == org && x.Estado == "Activa", ct))
            return (null, null, NotFound(Problema(StatusCodes.Status404NotFound, NoDisponible)));
        var registro = await db.Autorizaciones.IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.IdOrganizacion == org && x.IdAutorizacion == invitacion.IdAutorizacion, ct);
        var zona = await db.Sedes.IgnoreQueryFilters().AsNoTracking().Where(x => x.IdOrganizacion == org && x.IdSede == registro.IdSede).Select(x => x.ZonaHoraria).SingleAsync(ct);
        if (invitaciones.VencerSiCorresponde(invitacion, registro, ReglasAutorizacion.HoraLocal(DateTime.UtcNow, zona)))
        {
            using var ambito = db.PermitirEscrituraEn([org]);
            // El token se anula al vencer, pero esta consulta aún muestra el estado final.
            Auditar(invitacion, "VencerInvitacion", null, new { invitacion.Estado }, "Sistema");
            await db.SaveChangesAsync(ct);
        }
        return (invitacion, registro, null);
    }

    private async Task<InvitacionPublicaDto> ProyectarAsync(InvitacionAcceso invitacion, Autorizacion registro, CancellationToken ct)
    {
        var marca = await marcas.ResolverAsync(invitacion.IdOrganizacion, registro.IdSede, ct);
        var datos = await invitaciones.DatosAsync(registro, ct);
        var zona = await db.Sedes.IgnoreQueryFilters().AsNoTracking().Where(x => x.IdOrganizacion == invitacion.IdOrganizacion && x.IdSede == registro.IdSede).Select(x => x.ZonaHoraria).SingleAsync(ct);
        return new InvitacionPublicaDto
        {
            Estado = invitacion.Estado, EstadoTexto = Texto(invitacion.Estado), PuedeResponder = AdmiteRespuesta(invitacion.Estado),
            Mensaje = invitacion.Estado switch
            {
                PendienteConfirmacion => "Revisa los datos de tu visita y confírmanos si asistirás.",
                Aceptada => registro.Estado == ReglasAcceso.Aprobada
                    ? "Confirmaste la visita. Te enviamos por correo tu código QR de ingreso. Lleva tu documento de identidad."
                    : "Confirmaste la visita. Cuando la organización la apruebe recibirás por correo tu código QR de ingreso.",
                Rechazada => "Rechazaste la invitación. Avisamos a quien te invitó.",
                ConInconsistencias or EnCorreccion => "Reportaste datos por corregir. Te enviaremos la invitación corregida para que la confirmes.",
                IngresoRegistrado => "Tu ingreso ya quedó registrado.",
                Vencida => "La invitación venció.",
                Cancelada => "La invitación fue cancelada.",
                _ => null,
            },
            Marca = CarnetService.ProyectarMarca(marca), Organizacion = marca.Nombre, EtiquetaDestino = marca.EtiquetaDestino, ZonaHoraria = zona,
            Datos = Campos.Select(c => new DatoInvitacionDto
            {
                Campo = c, Etiqueta = c == CampoUnidad ? marca.EtiquetaDestino : c == CampoUbicacion ? "Sede" : TextoCampo(c), Valor = datos.Valor(c) ?? "",
            }).ToList(),
            RespondidaEn = invitacion.RespondidaEn, ConsultadoEn = DateTime.UtcNow,
        };
    }

    private void Auditar(InvitacionAcceso invitacion, string accion, object? anterior, object? nuevo, string actor = "Visitante") =>
        db.Auditorias.Add(new Auditoria
        {
            IdOrganizacion = invitacion.IdOrganizacion, TipoActor = actor, IdUsuario = null, Accion = accion, Entidad = "InvitacionAcceso",
            IdRegistro = invitacion.IdAutorizacion.ToString(), Resultado = "Exitoso",
            ValorAnterior = anterior is null ? null : JsonSerializer.Serialize(anterior), ValorNuevo = nuevo is null ? null : JsonSerializer.Serialize(nuevo),
            DireccionIp = HttpContext.Connection.RemoteIpAddress?.ToString(), IdCorrelacion = HttpContext.TraceIdentifier,
            AgenteUsuario = Request.Headers.UserAgent.ToString() is { Length: > 0 } ua ? ua[..Math.Min(ua.Length, 300)] : null, OcurridoEn = DateTime.UtcNow,
        });

    private static ProblemDetails Problema(int estado, string detalle) => new()
    {
        Status = estado, Title = estado == StatusCodes.Status404NotFound ? "No disponible" : "Conflicto", Detail = detalle,
    };

    private void SinCache()
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";
    }
}
