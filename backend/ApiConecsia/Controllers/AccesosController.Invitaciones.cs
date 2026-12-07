using ApiConecsia.Helpers;
using ApiConecsia.Services;
using ConecsIA.Application.DTOs;
using ConecsIA.Application.Seguridad;
using ConecsIA.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using static ApiConecsia.Services.ReglasInvitacion;

namespace ApiConecsia.Controllers;

/// <summary>
/// Gestión de las invitaciones de preautorización (RF-12, ADR-037) dentro de Control de accesos: detalle con inconsistencias,
/// correcciones, historial y correos; reenviar; iniciar la corrección; corregir y reenviar; resumen por estado. Alcance por sede
/// como el resto del módulo. Permisos (Propuesta, D-77): consultar = Control de accesos·Consultar; reenviar, revisar y corregir =
/// Control de accesos·Editar; corregir fecha, horario, sede o destino de un registro ya aprobado exige además Autorizaciones·Editar.
/// La cancelación usa el endpoint de cancelar el registro (cierra la invitación y avisa).
/// </summary>
public sealed partial class AccesosController
{
    /// <summary>Detalle de la invitación del registro. Si ya venció sin completarse, la deja Vencida.</summary>
    [HttpGet("{id:int}/invitacion")]
    [RequiereModulo(CodigosModulo.ControlAccesos, AccionModulo.Consultar)]
    public async Task<ActionResult<InvitacionDetalleDto>> ObtenerInvitacion(int id, CancellationToken ct)
    {
        var registro = await Db.Autorizaciones.SingleOrDefaultAsync(x => x.IdAutorizacion == id, ct);
        if (registro is null || !EnAlcance(await SedesAlcanceAsync(ct), registro.IdSede)) return NoEncontrado("El registro de acceso no existe o no está en tu alcance.");
        var invitacion = await invitaciones.BuscarAsync(OrganizacionActiva, id, ct);
        if (invitacion is null) return NoEncontrado("El registro de acceso no tiene invitación.");
        if (invitaciones.VencerSiCorresponde(invitacion, registro, await HoraLocalSedeAsync(registro.IdSede, ct))) await Db.SaveChangesAsync(ct);
        return Ok(await DetalleInvitacionAsync(registro, invitacion, ct));
    }

    /// <summary>Conteo de invitaciones por estado en el alcance del usuario (indicadores). Antes deja Vencidas las que ya vencieron.</summary>
    [HttpGet("invitaciones/resumen")]
    [RequiereModulo(CodigosModulo.ControlAccesos, AccionModulo.Consultar)]
    public async Task<ActionResult<ResumenInvitacionesDto>> ResumenInvitaciones(CancellationToken ct)
    {
        await SincronizarVencidasAsync(ct);
        var registros = await EnAlcanceAsync(ct);
        var conteo = await Db.InvitacionesAcceso.AsNoTracking().Where(i => registros.Any(a => a.IdAutorizacion == i.IdAutorizacion))
            .GroupBy(i => i.Estado).Select(g => new { g.Key, Total = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Total, ct);
        return Ok(new ResumenInvitacionesDto { PorEstado = Todos.ToDictionary(e => e, e => conteo.GetValueOrDefault(e)), Total = conteo.Values.Sum() });
    }

    /// <summary>Reenvía la invitación: invalida el enlace anterior y encola uno nuevo. Solo pendiente de envío o de confirmación.</summary>
    /// <response code="409">La invitación ya fue respondida, venció o hay un envío en curso.</response>
    [HttpPost("{id:int}/invitacion/reenviar")]
    [RequiereModulo(CodigosModulo.ControlAccesos, AccionModulo.Editar)]
    public async Task<ActionResult<InvitacionDetalleDto>> ReenviarInvitacion(int id, CancellationToken ct)
    {
        await using var transaccion = await Db.Database.BeginTransactionAsync(ct);
        var (registro, invitacion, error) = await CargarInvitacionAsync(id, transaccion, ct);
        if (error is not null) return error;
        if (!AdmiteReenvio(invitacion!.Estado)) return Conflicto($"No se reenvía una invitación {Texto(invitacion.Estado).ToLowerInvariant()}.");
        if (await EnvioInvitacionEnCursoAsync(id, ct)) return Conflicto("Ya hay un envío de la invitación en curso. Espera a que termine.");

        invitacion.TokenHash = null; // el enlace anterior deja de servir de inmediato; el nuevo se emite al enviar
        invitacion.ActualizadoEn = DateTime.UtcNow;
        invitacion.Version++;
        await invitaciones.EncolarVisitanteAsync(registro!, invitacion, TipoReenvio, User.IdUsuario(), ct);
        Auditar(OrganizacionActiva, "ReenviarInvitacion", EntidadInvitacion, id.ToString(), null, new { invitacion.Estado, EnlaceAnteriorInvalidado = true });
        if (!await GuardarInvitacionAsync(ct)) return Conflicto("Otro usuario o el visitante cambiaron la invitación al mismo tiempo. Consulta su estado actual.");
        await transaccion.CommitAsync(ct);
        return Ok(await DetalleInvitacionAsync(registro!, invitacion, ct));
    }

    /// <summary>Marca que el responsable está revisando las inconsistencias (Con inconsistencias → En corrección).</summary>
    [HttpPost("{id:int}/invitacion/revisar")]
    [RequiereModulo(CodigosModulo.ControlAccesos, AccionModulo.Editar)]
    public async Task<ActionResult<InvitacionDetalleDto>> RevisarInvitacion(int id, [FromBody] ObservacionInvitacionEntrada request, CancellationToken ct)
    {
        await using var transaccion = await Db.Database.BeginTransactionAsync(ct);
        var (registro, invitacion, error) = await CargarInvitacionAsync(id, transaccion, ct);
        if (error is not null) return error;
        if (invitacion!.Estado != ConInconsistencias) return Conflicto($"Solo se pasa a corrección una invitación con inconsistencias; esta está {Texto(invitacion.Estado).ToLowerInvariant()}.");
        invitaciones.Cambiar(invitacion, EnCorreccion, ActorUsuario, User.IdUsuario(), Limpiar(request.Observacion) ?? "El responsable está revisando los datos reportados.");
        Auditar(OrganizacionActiva, "RevisarInvitacion", EntidadInvitacion, id.ToString(), new { Estado = ConInconsistencias }, new { invitacion.Estado });
        if (!await GuardarInvitacionAsync(ct)) return Conflicto("Otro usuario cambió la invitación al mismo tiempo. Consulta su estado actual.");
        await transaccion.CommitAsync(ct);
        return Ok(await DetalleInvitacionAsync(registro!, invitacion, ct));
    }

    /// <summary>
    /// Corrige la solicitud y reenvía la invitación para que el visitante la confirme de nuevo. Aplica solo los campos enviados,
    /// revalida con las mismas reglas de la creación, registra la corrección (valores que vio el visitante y nuevos), resuelve
    /// las inconsistencias pendientes sin borrarlas, deja la invitación Pendiente de confirmación e invalida el enlace anterior.
    /// Nombre e identificación se corrigen en Personas: aquí se reflejan en el «después».
    /// </summary>
    /// <response code="400">Datos no válidos o sin cambios ni observación.</response>
    /// <response code="409">La invitación no admite corrección, venció o el cambio choca con otro registro.</response>
    [HttpPut("{id:int}/invitacion/correccion")]
    [RequiereModulo(CodigosModulo.ControlAccesos, AccionModulo.Editar)]
    public async Task<ActionResult<InvitacionDetalleDto>> CorregirInvitacion(int id, [FromBody] CorreccionInvitacionEntrada request, CancellationToken ct)
    {
        await using var transaccion = await Db.Database.BeginTransactionAsync(ct);
        var (registro, invitacion, error) = await CargarInvitacionAsync(id, transaccion, ct);
        if (error is not null) return error;
        var a = registro!;
        if (!AdmiteCorreccion(invitacion!.Estado)) return Conflicto($"No se corrige una invitación {Texto(invitacion.Estado).ToLowerInvariant()}.");
        if (a.Estado is not (ReglasAcceso.Pendiente or ReglasAcceso.Aprobada)) return Conflicto($"No se corrige la invitación de un registro {a.Estado.ToLowerInvariant()}.");
        if (await EnvioInvitacionEnCursoAsync(id, ct)) return Conflicto("Hay un envío de la invitación en curso. Espera a que termine.");

        var idSede = request.IdSede ?? a.IdSede;
        var idArea = request.IdArea ?? a.IdArea;
        var idResponsable = request.IdMembresiaResponsable ?? a.IdMembresiaResponsable;
        var unDia = a.Modalidad is ReglasAutorizacion.Unica or ReglasAutorizacion.Diaria;
        var fechaInicio = request.FechaInicio ?? a.FechaInicio;
        var fechaFin = unDia ? null : request.FechaFin ?? a.FechaFin;
        var horaInicio = request.HoraInicio ?? a.HoraInicio;
        var horaFin = request.HoraFin ?? a.HoraFin;
        var cambiaLugar = idSede != a.IdSede || idArea != a.IdArea;
        var cambiaTiempo = fechaInicio != a.FechaInicio || (!unDia && fechaFin != a.FechaFin) || horaInicio != a.HoraInicio || horaFin != a.HoraFin;
        if (a.Estado == ReglasAcceso.Aprobada && (cambiaLugar || cambiaTiempo)
            && !((await AccesosPropiosAsync(ct)).TryGetValue(CodigosModulo.Autorizaciones, out var aut) && aut.Editar))
            return Prohibido("Cambiar fecha, horario, sede o destino de un acceso aprobado requiere permiso para aprobar autorizaciones.");

        var sede = await Db.Sedes.AsNoTracking().SingleOrDefaultAsync(x => x.IdSede == idSede && x.Activo, ct);
        if (sede is null) return Invalido("La sede no existe en tu organización o está inactiva.");
        if (cambiaLugar)
        {
            if (!EnAlcance(await SedesAlcanceAsync(ct), idSede)) return Prohibido("La sede no está en tu alcance.");
            if (!await Db.Areas.AnyAsync(x => x.IdArea == idArea && x.IdSede == idSede && x.Activo, ct)) return Invalido("El destino no pertenece a la sede o está inactivo.");
            if (await Db.AutorizacionesObjeto.AnyAsync(x => x.IdAutorizacion == id, ct))
                return Conflicto("El registro tiene vehículos o dispositivos: no se cambia su sede ni destino. Cancélalo y crea uno nuevo.");
        }
        if ((cambiaLugar || idResponsable != a.IdMembresiaResponsable) && await ValidarResponsableAsync(idArea, idResponsable, ct) is { } responsable) return Invalido(responsable);
        string? motivo = a.Motivo;
        if (request.Motivo is not null)
        {
            motivo = Limpiar(request.Motivo);
            if (motivo is null) return Invalido("El motivo de la visita no puede quedar vacío.");
            if (motivo.Length > 500) return Invalido("El motivo admite máximo 500 caracteres.");
        }
        var local = ReglasAutorizacion.HoraLocal(DateTime.UtcNow, sede.ZonaHoraria);
        if (cambiaTiempo)
        {
            if (unDia && (horaInicio is null || horaFin is null)) return Invalido("Indique la hora de inicio y de finalización de la visita.");
            var franjas = (await Db.AutorizacionesHorarios.AsNoTracking().Where(x => x.IdAutorizacion == id).ToListAsync(ct))
                .Select(x => new ReglasAcceso.Franja(x.DiaSemana, x.HoraInicio, x.HoraFin)).ToList();
            var (condiciones, invalida) = ReglasAcceso.Normalizar(a.Modalidad, fechaInicio, fechaFin, horaInicio, horaFin, franjas, a.UsaHorarioBase, local);
            if (invalida is not null) return Invalido(invalida);
            (fechaInicio, fechaFin, horaInicio, horaFin) = (condiciones!.FechaInicio, condiciones.FechaFin, condiciones.HoraInicio, condiciones.HoraFin);
        }
        if (cambiaLugar || cambiaTiempo)
        {
            await Db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({-OrganizacionActiva}, {a.IdPersona})", ct);
            var hoy = DateOnly.FromDateTime(local);
            var cruce = await Db.Autorizaciones.AsNoTracking()
                .Where(x => x.IdAutorizacion != id && x.IdPersona == a.IdPersona && x.IdSede == idSede && x.IdArea == idArea
                    && (x.Estado == ReglasAcceso.Pendiente || x.Estado == ReglasAcceso.Aprobada)
                    && (x.FechaFin == null || x.FechaFin >= hoy) && (x.CupoIngresos == null || x.IngresosConsumidos < x.CupoIngresos)
                    && (fechaFin == null || x.FechaInicio <= fechaFin) && (x.FechaFin == null || x.FechaFin >= fechaInicio))
                .Select(x => (int?)x.IdAutorizacion).FirstOrDefaultAsync(ct);
            if (cruce is int otro) return Conflicto($"La persona ya tiene el registro de acceso #{otro} para esa sede y destino en un periodo que se cruza.");
        }

        // Lo que vio el visitante (foto del último envío) frente a lo que verá tras la corrección.
        var anteriores = InvitacionesService.LeerFoto(invitacion.DatosEnviados);
        if (anteriores.Count == 0) anteriores = InvitacionesService.LeerFoto(await invitaciones.FotoAsync(a, ct));
        var resumenAnterior = Resumen(a);
        a.IdSede = idSede; a.IdArea = idArea; a.IdMembresiaResponsable = idResponsable; a.FechaInicio = fechaInicio; a.FechaFin = unDia ? fechaInicio : fechaFin;
        a.HoraInicio = horaInicio; a.HoraFin = horaFin; a.Motivo = motivo;
        var nuevos = InvitacionesService.LeerFoto(await invitaciones.FotoAsync(a, ct));
        var cambios = Campos.Where(c => anteriores.GetValueOrDefault(c) != nuevos.GetValueOrDefault(c)).ToList();
        if (anteriores.GetValueOrDefault(InvitacionesService.ClaveHuellaDocumento) is { } huella && huella != nuevos.GetValueOrDefault(InvitacionesService.ClaveHuellaDocumento)
            && !cambios.Contains(CampoIdentificacion))
            cambios.Add(CampoIdentificacion);
        var observacion = Limpiar(request.Observacion);
        if (observacion is { Length: > 1000 }) return Invalido("La observación admite máximo 1000 caracteres.");
        if (cambios.Count == 0 && observacion is null)
            return Invalido("No hay cambios frente a lo que vio el visitante. Corrige algún dato (o sus datos en Personas) o indica una observación.");

        a.Version++; // token de concurrencia del registro: una decisión simultánea hace fallar la corrección
        var idUsuario = User.IdUsuario()!.Value;
        var correccion = new InvitacionCorreccion
        {
            IdOrganizacion = OrganizacionActiva, IdInvitacion = invitacion.IdInvitacion, IdUsuario = idUsuario, Observacion = observacion, CorregidaEn = DateTime.UtcNow,
            ValoresAnteriores = System.Text.Json.JsonSerializer.Serialize(cambios.ToDictionary(c => c, c => anteriores.GetValueOrDefault(c) ?? ""), Json),
            ValoresNuevos = System.Text.Json.JsonSerializer.Serialize(cambios.ToDictionary(c => c, c => nuevos.GetValueOrDefault(c) ?? ""), Json),
        };
        Db.InvitacionesCorrecciones.Add(correccion);
        if (!await GuardarInvitacionAsync(ct)) return Conflicto("Otro usuario o el visitante cambiaron este registro al mismo tiempo. Consulta su estado actual.");
        var pendientes = await Db.InvitacionesInconsistencias.Where(x => x.IdInvitacion == invitacion.IdInvitacion && x.Estado == "Pendiente").ToListAsync(ct);
        foreach (var i in pendientes)
        {
            i.Estado = "Resuelta";
            i.ResueltaEn = correccion.CorregidaEn;
            i.IdUsuarioResuelve = idUsuario;
            i.IdCorreccion = correccion.IdCorreccion;
        }
        invitacion.TokenHash = null; // el visitante confirma con el enlace nuevo, sobre los datos corregidos
        invitaciones.Cambiar(invitacion, PendienteConfirmacion, ActorUsuario, idUsuario,
            cambios.Count == 0 ? $"Datos verificados sin cambios: {observacion}" : $"Información corregida ({string.Join(", ", cambios.Select(TextoCampo))}).{(observacion is null ? "" : " " + observacion)}");
        await invitaciones.EncolarVisitanteAsync(a, invitacion, TipoCorregida, idUsuario, ct);
        Auditar(OrganizacionActiva, "CorregirInvitacion", EntidadInvitacion, id.ToString(),
            new { Registro = resumenAnterior, Datos = cambios.ToDictionary(c => c, c => anteriores.GetValueOrDefault(c)) },
            new { Registro = Resumen(a), Datos = cambios.ToDictionary(c => c, c => nuevos.GetValueOrDefault(c)), correccion.IdCorreccion, InconsistenciasResueltas = pendientes.Count, observacion });
        if (!await GuardarInvitacionAsync(ct)) return Conflicto("Otro usuario o el visitante cambiaron este registro al mismo tiempo. Consulta su estado actual.");
        await transaccion.CommitAsync(ct);
        return Ok(await DetalleInvitacionAsync(a, invitacion, ct));
    }

    // ---------- Apoyo ----------

    /// <summary>Bloquea el registro y carga su invitación; persiste Vencida si corresponde (y responde 409).</summary>
    private async Task<(Autorizacion? Registro, InvitacionAcceso? Invitacion, ObjectResult? Error)> CargarInvitacionAsync(
        int id, Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaccion, CancellationToken ct)
    {
        var registro = await BloquearRegistroAsync(id, ct);
        if (registro is null || !EnAlcance(await SedesAlcanceAsync(ct), registro.IdSede)) return (null, null, NoEncontrado("El registro de acceso no existe o no está en tu alcance."));
        var invitacion = await invitaciones.BuscarAsync(OrganizacionActiva, id, ct);
        if (invitacion is null) return (registro, null, NoEncontrado("El registro de acceso no tiene invitación."));
        if (invitaciones.VencerSiCorresponde(invitacion, registro, await HoraLocalSedeAsync(registro.IdSede, ct)))
        {
            await Db.SaveChangesAsync(ct);
            await transaccion.CommitAsync(ct);
            return (registro, invitacion, Conflicto("La visita ya venció: la invitación quedó vencida. Crea un registro nuevo con fechas vigentes."));
        }
        return (registro, invitacion, null);
    }

    private async Task<bool> GuardarInvitacionAsync(CancellationToken ct)
    {
        try
        {
            await Db.SaveChangesAsync(ct); // version de la invitación y del registro son tokens de concurrencia
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            Db.ChangeTracker.Clear();
            return false;
        }
    }

    private Task<bool> EnvioInvitacionEnCursoAsync(int id, CancellationToken ct) =>
        Db.NotificacionesAcceso.AnyAsync(x => x.IdAutorizacion == id && x.Estado == "Pendiente"
            && (x.Tipo == TipoInvitacion || x.Tipo == TipoReenvio || x.Tipo == TipoCorregida), ct);

    private async Task<DateTime> HoraLocalSedeAsync(int idSede, CancellationToken ct) =>
        ReglasAutorizacion.HoraLocal(DateTime.UtcNow, await Db.Sedes.Where(x => x.IdSede == idSede).Select(x => x.ZonaHoraria).SingleAsync(ct));

    /// <summary>
    /// Deja Vencidas las invitaciones sin terminar cuyo registro ya venció (hora local de cada sede). Acotado y sin proceso de
    /// fondo (ADR-009): corre al consultar el resumen o filtrar por estado de invitación.
    /// </summary>
    private async Task SincronizarVencidasAsync(CancellationToken ct)
    {
        var manana = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);
        var candidatas = await (from i in Db.InvitacionesAcceso
                                join a in Db.Autorizaciones on i.IdAutorizacion equals a.IdAutorizacion
                                where i.Estado != Rechazada && i.Estado != Vencida && i.Estado != Cancelada && i.Estado != IngresoRegistrado
                                    && a.FechaFin != null && a.FechaFin <= manana
                                select new { i, a }).Take(200).ToListAsync(ct);
        if (candidatas.Count == 0) return;
        var ids = candidatas.Select(x => x.a.IdSede).Distinct().ToList();
        var zonas = await Db.Sedes.AsNoTracking().Where(x => ids.Contains(x.IdSede)).ToDictionaryAsync(x => x.IdSede, x => x.ZonaHoraria, ct);
        var ahora = DateTime.UtcNow;
        var cambiadas = candidatas.Count(x => invitaciones.VencerSiCorresponde(x.i, x.a, ReglasAutorizacion.HoraLocal(ahora, zonas[x.a.IdSede])));
        if (cambiadas > 0 && !await GuardarInvitacionAsync(ct)) return; // otro proceso las cambió: se reintenta en la próxima consulta
    }

    private async Task<InvitacionDetalleDto> DetalleInvitacionAsync(Autorizacion registro, InvitacionAcceso invitacion, CancellationToken ct)
    {
        var local = await HoraLocalSedeAsync(registro.IdSede, ct);
        var efectivo = EstadoEfectivo(invitacion, registro, local);
        var control = (await AccesosPropiosAsync(ct)).TryGetValue(CodigosModulo.ControlAccesos, out var c) && c.Editar;
        var activo = registro.Estado is ReglasAcceso.Pendiente or ReglasAcceso.Aprobada;
        var datos = await invitaciones.DatosAsync(registro, ct);
        var usuarios = Db.Usuarios.AsNoTracking();
        var inconsistencias = await Db.InvitacionesInconsistencias.AsNoTracking().Where(x => x.IdInvitacion == invitacion.IdInvitacion)
            .OrderByDescending(x => x.ReportadaEn).ThenBy(x => x.IdInconsistencia)
            .Select(x => new InconsistenciaInvitacionDto
            {
                IdInconsistencia = x.IdInconsistencia, Campo = x.Campo, ValorRegistrado = x.ValorRegistrado, ValorSugerido = x.ValorSugerido, Comentario = x.Comentario,
                Estado = x.Estado, ReportadaEn = x.ReportadaEn, ResueltaEn = x.ResueltaEn, IdCorreccion = x.IdCorreccion,
                ResueltaPor = usuarios.Where(u => u.IdUsuario == x.IdUsuarioResuelve).Select(u => u.Correo).FirstOrDefault(),
            }).ToListAsync(ct);
        inconsistencias.ForEach(x => x.CampoTexto = TextoCampo(x.Campo));
        var correcciones = await Db.InvitacionesCorrecciones.AsNoTracking().Where(x => x.IdInvitacion == invitacion.IdInvitacion).OrderByDescending(x => x.CorregidaEn)
            .Select(x => new { x.IdCorreccion, x.ValoresAnteriores, x.ValoresNuevos, x.Observacion, x.CorregidaEn, Usuario = usuarios.Where(u => u.IdUsuario == x.IdUsuario).Select(u => u.Correo).FirstOrDefault() })
            .ToListAsync(ct);
        return new InvitacionDetalleDto
        {
            IdAutorizacion = registro.IdAutorizacion, Estado = efectivo, EstadoTexto = Texto(efectivo), CorreoDestino = EnmascararCorreo(invitacion.CorreoDestino),
            TelefonoDestino = invitacion.TelefonoDestino, EnviadaEn = invitacion.EnviadaEn, Envios = invitacion.Envios, TokenExpiraEn = invitacion.TokenExpiraEn,
            EnlaceActivo = invitacion.TokenHash is not null && invitacion.TokenExpiraEn > DateTime.UtcNow && AdmiteRespuesta(efectivo),
            Respuesta = invitacion.Respuesta, RespondidaEn = invitacion.RespondidaEn, MotivoRechazo = invitacion.MotivoRechazo, MotivoBloqueo = MotivoBloqueo(efectivo),
            Datos = Campos.Select(x => new DatoInvitacionDto { Campo = x, Etiqueta = TextoCampo(x), Valor = datos.Valor(x) ?? "" }).ToList(),
            Inconsistencias = inconsistencias,
            Correcciones = correcciones.Select(x =>
            {
                var antes = InvitacionesService.LeerFoto(x.ValoresAnteriores);
                var despues = InvitacionesService.LeerFoto(x.ValoresNuevos);
                return new CorreccionInvitacionDto
                {
                    IdCorreccion = x.IdCorreccion, Usuario = x.Usuario, Observacion = x.Observacion, CorregidaEn = x.CorregidaEn,
                    Cambios = antes.Keys.Union(despues.Keys).Select(k => new CambioInvitacionDto { Campo = k, Etiqueta = TextoCampo(k), Anterior = antes.GetValueOrDefault(k), Nuevo = despues.GetValueOrDefault(k) }).ToList(),
                };
            }).ToList(),
            Historial = await Db.InvitacionesAccesoTransiciones.AsNoTracking().Where(x => x.IdInvitacion == invitacion.IdInvitacion).OrderBy(x => x.OcurridoEn).ThenBy(x => x.IdTransicion)
                .Select(x => new TransicionInvitacionDto
                {
                    EstadoAnterior = x.EstadoAnterior, EstadoNuevo = x.EstadoNuevo, ActorTipo = x.ActorTipo, Observacion = x.Observacion, OcurridoEn = x.OcurridoEn,
                    Actor = usuarios.Where(u => u.IdUsuario == x.IdUsuarioActor).Select(u => u.Correo).FirstOrDefault(),
                }).ToListAsync(ct),
            Notificaciones = (await Db.NotificacionesAcceso.AsNoTracking().Where(x => x.IdAutorizacion == registro.IdAutorizacion && x.Tipo.StartsWith("Invitacion"))
                .OrderByDescending(x => x.IdNotificacionAcceso).Take(30).ToListAsync(ct)).Select(Proyectar).ToList(),
            PuedeReenviar = control && activo && AdmiteReenvio(efectivo),
            PuedeCorregir = control && activo && AdmiteCorreccion(efectivo),
            PuedeIniciarCorreccion = control && activo && efectivo == ConInconsistencias,
        };
    }
}
