using ApiConecsia.Helpers;
using ApiConecsia.Services;
using ApiConecsia.Services.Notificaciones;
using ConecsIA.Application.DTOs;
using ConecsIA.Application.Seguridad;
using ConecsIA.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiConecsia.Controllers;

/// <summary>
/// Correo de acceso y validación operativa del QR. Reenviar el correo emite un QR nuevo y revoca los anteriores; validar un QR
/// no consume el acceso ni registra la entrada (eso lo hace el endpoint de entrada, con su idempotencia). Cada escaneo queda en
/// <c>validacion_acceso</c> y en la auditoría: quién, cuándo, sede y punto, dispositivo y resultado.
/// </summary>
public sealed partial class AccesosController
{
    /// <summary>Consulta los envíos de correo del registro (más recientes primero).</summary>
    [HttpGet("{id:int}/notificaciones")]
    [RequiereModulo(CodigosModulo.ControlAccesos, AccionModulo.Consultar)]
    public async Task<ActionResult<IEnumerable<NotificacionAccesoDto>>> Notificaciones(int id, CancellationToken ct)
    {
        var sede = await Db.Autorizaciones.AsNoTracking().Where(x => x.IdAutorizacion == id).Select(x => (int?)x.IdSede).SingleOrDefaultAsync(ct);
        if (sede is null || !EnAlcance(await SedesAlcanceAsync(ct), sede.Value)) return NoEncontrado("El registro de acceso no existe o no está en tu alcance.");
        var filas = await Db.NotificacionesAcceso.AsNoTracking().Where(x => x.IdAutorizacion == id && !x.Tipo.StartsWith("Invitacion"))
            .OrderByDescending(x => x.IdNotificacionAcceso).Take(20).ToListAsync(ct);
        return Ok(filas.Select(Proyectar));
    }

    /// <summary>Reenvía el correo de acceso: revoca los QR anteriores, encola uno nuevo y lo audita. Solo registros aprobados y no vencidos.</summary>
    /// <response code="409">El registro no está aprobado, venció o ya hay un envío en curso.</response>
    [HttpPost("{id:int}/reenviar-correo")]
    [RequiereModulo(CodigosModulo.ControlAccesos, AccionModulo.Editar)]
    public async Task<ActionResult<NotificacionAccesoDto>> ReenviarCorreo(int id, CancellationToken ct)
    {
        await using var transaccion = await Db.Database.BeginTransactionAsync(ct);
        var registro = await BloquearRegistroAsync(id, ct);
        if (registro is null || !EnAlcance(await SedesAlcanceAsync(ct), registro.IdSede)) return NoEncontrado("El registro de acceso no existe o no está en tu alcance.");
        if (registro.Estado != ReglasAcceso.Aprobada) return Conflicto($"Solo se reenvía el correo de accesos aprobados; este está {registro.Estado.ToLowerInvariant()}.");
        var zona = await Db.Sedes.Where(x => x.IdSede == registro.IdSede).Select(x => x.ZonaHoraria).SingleAsync(ct);
        if (ReglasAutorizacion.Vencio(registro, ReglasAutorizacion.HoraLocal(DateTime.UtcNow, zona))) return Conflicto("El acceso ya venció: no tiene sentido reenviar su código.");
        if (!await notificador.InvitacionHabilitaAsync(registro, ct)) return Conflicto("El visitante aún no ha aceptado la invitación: el código QR se envía cuando la acepte.");
        if (await Db.NotificacionesAcceso.AnyAsync(x => x.IdAutorizacion == id && x.Estado == "Pendiente" && !x.Tipo.StartsWith("Invitacion"), ct))
            return Conflicto("Ya hay un envío de correo en curso para este acceso. Espera a que termine.");

        await notificador.RevocarCredencialesAsync(registro, CredencialesQrService.MotivoReemplazado, ct);
        var notificacion = (await notificador.EncolarAsync(registro, NotificadorAcceso.Reenvio, User.IdUsuario(), ct))!;
        await Db.SaveChangesAsync(ct);
        Auditar(OrganizacionActiva, "ReenviarCorreoAcceso", Entidad, id.ToString(), null,
            new { notificacion.IdNotificacionAcceso, notificacion.Estado, QrAnteriorRevocado = true }, notificacion.Estado == "Fallido" ? "Fallido" : "Exitoso");
        await Db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);
        return Ok(Proyectar(notificacion));
    }

    /// <summary>
    /// Valida un QR para portería (no consume ni registra entrada). Responde estado, motivo, datos del acceso, la permanencia
    /// abierta (si la hay) y los últimos movimientos. Un token de otra organización responde igual que uno inválido.
    /// </summary>
    /// <response code="200">Resultado de la validación (ACTIVO o INACTIVO con motivo).</response>
    /// <response code="403">El acceso es de una sede fuera de tu alcance.</response>
    [HttpPost("validar-qr")]
    [RequiereModulo(AccionModulo.Anadir, CodigosModulo.Registro)]
    public async Task<ActionResult<ValidacionQrDto>> ValidarQr([FromBody] ValidacionQrEntrada request, CancellationToken ct)
    {
        var dispositivo = Request.Headers.UserAgent.ToString() is { Length: > 0 } ua ? ua[..Math.Min(ua.Length, 300)] : null;
        var evaluacion = await carnets.EvaluarAsync(request.Token, ct);
        var mismoTenant = evaluacion.IdOrganizacion == OrganizacionActiva;
        var carnet = evaluacion.Carnet;
        int? idSede = null;

        if (!mismoTenant)
        {
            // Otra organización o token inválido: misma respuesta genérica; el intento queda registrado en la organización de quien escanea.
            carnet = new CarnetDto { Estado = "INACTIVO", Motivo = CarnetService.TokenInvalido, MotivoTexto = CarnetService.TextoMotivo(CarnetService.TokenInvalido), ConsultadoEn = DateTime.UtcNow, Marca = CarnetService.ProyectarMarca(MarcaResuelta.ConecsIA) };
            await RegistrarValidacionAsync(null, null, request.IdPuntoAcceso, carnet, dispositivo, evaluacion.IdOrganizacion is not null ? "OtraOrganizacion" : "TokenInvalido", ct);
            return Ok(new ValidacionQrDto { Carnet = carnet });
        }

        idSede = evaluacion.IdSede;
        if (idSede is int sede && !EnAlcance(await SedesAlcanceAsync(ct), sede))
        {
            await RegistrarValidacionAsync(evaluacion.IdAutorizacion, null, request.IdPuntoAcceso, carnet, dispositivo, "SedeFueraDeAlcance", ct, resultado: "Denegado");
            return Prohibido("El acceso pertenece a una sede que no está en tu alcance.");
        }
        int? idPunto = null;
        if (request.IdPuntoAcceso is int solicitado && idSede is int s)
        {
            if (!await Db.PuntosAcceso.AnyAsync(x => x.IdPuntoAcceso == solicitado && x.IdSede == s && x.Activo, ct))
                return Invalido("El punto de acceso no existe en la sede del acceso o está inactivo.");
            idPunto = solicitado;
        }

        var respuesta = new ValidacionQrDto { Carnet = carnet, IdAutorizacion = evaluacion.IdAutorizacion, IdSede = idSede };
        if (evaluacion.IdAutorizacion is int idAut)
        {
            respuesta.IdPermanenciaAbierta = await (from p in Db.Permanencias.AsNoTracking()
                                                     join v in Db.Visitas.AsNoTracking() on p.IdVisita equals v.IdVisita
                                                     where v.IdAutorizacion == idAut && p.Estado == "Abierta"
                                                     select (int?)p.IdPermanencia).FirstOrDefaultAsync(ct);
            respuesta.UltimosMovimientos = await (from m in Db.MovimientosAcceso.AsNoTracking()
                                                   where m.IdAutorizacion == idAut
                                                   join pa in Db.PuntosAcceso.AsNoTracking() on m.IdPuntoAcceso equals pa.IdPuntoAcceso
                                                   orderby m.IdMovimiento descending
                                                   select new MovimientoResumenDto
                                                   {
                                                       IdMovimiento = m.IdMovimiento, TipoMovimiento = m.TipoMovimiento, Resultado = m.Resultado,
                                                       PuntoAcceso = pa.Nombre, OcurridoEn = m.OcurridoEn,
                                                   }).Take(5).ToListAsync(ct);
        }
        await RegistrarValidacionAsync(evaluacion.IdAutorizacion, idSede, idPunto, carnet, dispositivo, null, ct);
        await PublicarEscaneoAsync(evaluacion.IdAutorizacion, carnet, idPunto, ct);
        return Ok(respuesta);
    }

    /// <summary>
    /// Evento del escaneo (ADR-038): QR activo de una visita = el visitante llegó a recepción (uno por día); QR inactivo = intento
    /// de ingreso con su clasificación (revocado, ya utilizado, fuera de horario o sin autorización vigente).
    /// </summary>
    private async Task PublicarEscaneoAsync(int? idAutorizacion, CarnetDto carnet, int? idPunto, CancellationToken ct)
    {
        if (idAutorizacion is not int id) return;
        var registro = await Db.Autorizaciones.AsNoTracking().SingleOrDefaultAsync(x => x.IdAutorizacion == id, ct);
        if (registro is null) return;
        var punto = idPunto is int p ? await Db.PuntosAcceso.AsNoTracking().Where(x => x.IdPuntoAcceso == p).Select(x => x.Nombre).SingleOrDefaultAsync(ct) : null;
        if (carnet.Estado == "ACTIVO")
        {
            if (!await EsVisitaAsync(registro, ct)) return;
            var zona = await Db.Sedes.AsNoTracking().Where(x => x.IdSede == registro.IdSede).Select(x => x.ZonaHoraria).SingleAsync(ct);
            await PublicarRegistroAsync(CodigosEvento.VisitaLlegada, registro, $"{id}:{ReglasAutorizacion.HoraLocal(DateTime.UtcNow, zona):yyyyMMdd}", ct, new { punto });
        }
        else if (ClasificarQr(carnet.Motivo) is { } codigo)
            await PublicarIntentoAsync(codigo, registro, [carnet.MotivoTexto ?? CarnetService.TextoMotivo(carnet.Motivo ?? "")], punto, ct);
    }

    private async Task RegistrarValidacionAsync(int? idAutorizacion, int? idSede, int? idPunto, CarnetDto carnet, string? dispositivo, string? nota, CancellationToken ct, string? resultado = null)
    {
        Db.ValidacionesAcceso.Add(new ValidacionAcceso
        {
            IdOrganizacion = OrganizacionActiva, IdAutorizacion = idAutorizacion, IdUsuario = User.IdUsuario()!.Value, IdSede = idSede, IdPuntoAcceso = idPunto,
            Resultado = resultado is "Denegado" ? "Inactivo" : carnet.Estado == "ACTIVO" ? "Activo" : "Inactivo",
            Motivo = nota ?? carnet.Motivo, EscaneadoEn = DateTime.UtcNow, Dispositivo = dispositivo,
        });
        Auditar(OrganizacionActiva, "ValidarQr", Entidad, (idAutorizacion ?? 0).ToString(), null,
            new { Resultado = carnet.Estado, Motivo = nota ?? carnet.Motivo, idSede, idPunto }, resultado ?? "Exitoso");
        await Db.SaveChangesAsync(ct);
    }

    private static NotificacionAccesoDto Proyectar(NotificacionAcceso n) => new()
    {
        IdNotificacionAcceso = n.IdNotificacionAcceso, Tipo = n.Tipo, Estado = n.Estado, Destino = EnmascararCorreo(n.Destino), RolDestinatario = n.RolDestinatario, Intentos = n.Intentos,
        UltimoError = n.UltimoError, CreadoEn = n.CreadoEn, EnviadoEn = n.EnviadoEn,
    };

    private static string? EnmascararCorreo(string? correo)
    {
        if (string.IsNullOrWhiteSpace(correo)) return null;
        var arroba = correo.IndexOf('@');
        return arroba <= 1 ? correo : correo[0] + "***" + correo[arroba..];
    }
}
