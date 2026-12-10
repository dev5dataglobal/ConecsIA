using System.Net.Mail;
using System.Text.Json;
using ConecsIA.Application.Seguridad;
using ConecsIA.Domain.Entities;
using ConecsIA.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ApiConecsia.Services.Notificaciones;

/// <summary>Destinatario resuelto: usuario activo de la organización (correo = su usuario).</summary>
public sealed record Destinatario(int IdUsuario, string Correo, IReadOnlySet<string> Motivos);

/// <summary>
/// Motor central (ADR-038). Lo invoca el proceso de fondo con el evento ya confirmado: lee el catálogo y la configuración de
/// la organización, resuelve destinatarios por permisos y responsabilidades, crea la alerta interna, las notificaciones de
/// cada usuario (agrupadas si corresponde) y los correos (cada uno con su mensaje de outbox). Todo en una transacción: un
/// reintento tras una caída no duplica nada (el evento procesado se salta y los vínculos son únicos por evento·canal·usuario).
/// </summary>
public sealed class MotorNotificaciones(ConecsiaDbContext db, ContextoEventos contextos, ILogger<MotorNotificaciones> logger)
{
    public const string ActorSistema = "Sistema";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // ---------- Configuración ----------

    public async Task<ConfiguracionEfectiva?> ConfiguracionAsync(int org, string codigo, CancellationToken ct)
    {
        var catalogo = await db.EventosCatalogo.AsNoTracking().SingleOrDefaultAsync(x => x.Codigo == codigo, ct);
        if (catalogo is null) return null;
        var fila = await db.EventosConfiguracion.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.IdOrganizacion == org && x.CodigoEvento == codigo, ct);
        return ConfiguracionEfectiva.Desde(catalogo, fila);
    }

    // ---------- Procesamiento ----------

    /// <summary>Procesa un evento Pendiente. Devuelve el resultado textual (también queda en el evento).</summary>
    public async Task<string> ProcesarEventoAsync(int org, long idEvento, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        using var ambito = db.PermitirEscrituraEn([org]);
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM public.evento_notificacion WHERE id_organizacion = {org} AND id_evento = {idEvento} FOR UPDATE", ct);
        var evento = await db.EventosNotificacion.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.IdOrganizacion == org && x.IdEvento == idEvento, ct);
        if (evento is null) return "El evento no existe.";
        if (evento.Estado != "Pendiente") return $"El evento ya estaba {evento.Estado}.";

        var config = await ConfiguracionAsync(org, evento.CodigoEvento, ct);
        if (config is null || !config.Catalogo.Activo) return await CerrarAsync(transaccion, evento, "Omitido", "El evento no existe o está inactivo en el catálogo.", ct);
        if (!config.Activo) return await CerrarAsync(transaccion, evento, "Omitido", "El evento está desactivado en la configuración de la organización.", ct);
        if (!config.AlertaInterna && !config.Correo) return await CerrarAsync(transaccion, evento, "Omitido", "La organización no tiene canales activos para este evento.", ct);

        var contexto = await contextos.CargarAsync(evento, config.Catalogo, ct);
        var destinatarios = await ResolverAsync(org, config.Reglas, contexto, ct);
        var ahora = DateTime.UtcNow;
        var descripcion = ContextoEventos.Describir(contexto);

        Alerta? alerta = null;
        if (config.AlertaInterna)
        {
            alerta = new Alerta
            {
                IdOrganizacion = org, IdEvento = evento.IdEvento, IdSede = contexto.IdSede, TipoAlerta = evento.CodigoEvento, Prioridad = config.Prioridad,
                Titulo = config.Catalogo.Nombre, Descripcion = ContextoEventos.Recortar(descripcion, 2000), Entidad = evento.Entidad, IdEntidad = evento.IdEntidad,
                IdPersona = evento.IdPersona, IdVisita = evento.IdVisita, IdAutorizacion = evento.IdAutorizacion, IdMovimiento = evento.IdMovimiento,
                Enlace = ContextoEventos.Ruta(evento), ClaveDeduplicacion = Truncar($"{evento.CodigoEvento}:{evento.ClaveDeduplicacion}", 200),
                Estado = EstadosAlerta.Nueva, GeneradaEn = ahora,
            };
            db.Alertas.Add(alerta);
            await db.SaveChangesAsync(ct);
            db.AlertasTransiciones.Add(new AlertaTransicion
            {
                IdOrganizacion = org, IdAlerta = alerta.IdAlerta, EstadoAnterior = "", EstadoNuevo = EstadosAlerta.Nueva, OcurridoEn = ahora,
                Observacion = destinatarios.Count == 0 ? "Generada por el sistema sin destinatarios: visible en la bandeja de alertas." : $"Generada por el sistema para {destinatarios.Count} destinatario(s).",
            });
            evento.IdAlerta = alerta.IdAlerta;
        }

        var correos = await DistribuirAsync(evento, config, contexto, destinatarios, alerta, secuencia: 0, ahora, ct);
        evento.Destinatarios = destinatarios.Count;
        var resultado = destinatarios.Count == 0
            ? "Sin destinatarios según las reglas configuradas" + (alerta is null ? "." : "; la alerta queda en la bandeja.")
            : $"{destinatarios.Count} destinatario(s){(alerta is null ? "" : ", alerta interna")}{(config.Correo ? $", {correos} correo(s)" : "")}.";
        db.Auditorias.Add(Auditoria(org, "ProcesarEvento", "EventoNotificacion", evento.IdEvento.ToString(), new
        {
            evento.CodigoEvento, evento.Entidad, evento.IdEntidad, Alerta = alerta?.IdAlerta, Canales = new { config.AlertaInterna, config.Correo },
            Destinatarios = destinatarios.Select(x => x.IdUsuario), Correos = correos,
        }));
        return await CerrarAsync(transaccion, evento, "Procesado", resultado, ct);
    }

    /// <summary>Recordatorio de un evento aún sin gestionar (secuencia = recordatorio n). No toca la alerta.</summary>
    public async Task<bool> RecordarAsync(int org, long idEvento, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        using var ambito = db.PermitirEscrituraEn([org]);
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM public.evento_notificacion WHERE id_organizacion = {org} AND id_evento = {idEvento} FOR UPDATE", ct);
        var evento = await db.EventosNotificacion.IgnoreQueryFilters().SingleAsync(x => x.IdOrganizacion == org && x.IdEvento == idEvento, ct);
        var config = await ConfiguracionAsync(org, evento.CodigoEvento, ct);
        if (config is null || !config.Activo || config.RecordatorioMinutos is not int frecuencia || evento.Estado != "Procesado") return false;
        var ahora = DateTime.UtcNow;
        if (evento.Recordatorios >= config.MaximoRecordatorios || (evento.UltimoRecordatorioEn ?? evento.ProcesadoEn ?? evento.OcurridoEn).AddMinutes(frecuencia) > ahora) return false;
        var contexto = await contextos.CargarAsync(evento, config.Catalogo, ct);
        // No se recuerda lo ya gestionado (aprobado, rechazado, salida registrada...).
        if (contexto.SigueSinGestionar != true)
        {
            evento.Recordatorios = config.MaximoRecordatorios;
            evento.Resultado = ContextoEventos.Recortar($"{evento.Resultado} Recordatorios detenidos: el registro ya fue gestionado.", 500);
            await db.SaveChangesAsync(ct);
            await transaccion.CommitAsync(ct);
            return false;
        }
        var destinatarios = await ResolverAsync(org, config.Reglas, contexto, ct);
        var alerta = evento.IdAlerta is int id ? await db.Alertas.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.IdOrganizacion == org && x.IdAlerta == id, ct) : null;
        evento.Recordatorios++;
        evento.UltimoRecordatorioEn = ahora;
        var correos = await DistribuirAsync(evento, config, contexto, destinatarios, alerta, evento.Recordatorios, ahora, ct);
        db.Auditorias.Add(Auditoria(org, "RecordarEvento", "EventoNotificacion", evento.IdEvento.ToString(), new
        {
            evento.CodigoEvento, Recordatorio = evento.Recordatorios, Destinatarios = destinatarios.Select(x => x.IdUsuario), Correos = correos,
        }));
        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);
        return true;
    }

    private async Task<string> CerrarAsync(Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaccion, EventoNotificacion evento, string estado, string resultado, CancellationToken ct)
    {
        evento.Estado = estado;
        evento.ProcesadoEn = DateTime.UtcNow;
        evento.Resultado = ContextoEventos.Recortar(resultado, 500);
        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);
        return resultado;
    }

    /// <summary>Crea las notificaciones internas y los correos de cada destinatario. Devuelve los correos nuevos o agrupados.</summary>
    private async Task<int> DistribuirAsync(EventoNotificacion evento, ConfiguracionEfectiva config, ContextoEvento contexto, IReadOnlyList<Destinatario> destinatarios,
        Alerta? alerta, int secuencia, DateTime ahora, CancellationToken ct)
    {
        var org = evento.IdOrganizacion;
        var recordatorio = secuencia > 0;
        var clave = ClaveGrupo(evento, recordatorio);
        var ventana = recordatorio ? 0 : config.AgruparMinutos;
        var descripcion = ContextoEventos.Describir(contexto);
        var titulo = recordatorio ? $"Recordatorio: {config.Catalogo.Nombre}" : config.Catalogo.Nombre;
        var correos = 0;
        foreach (var d in destinatarios)
        {
            if (config.AlertaInterna)
            {
                Notificacion? grupo = null;
                if (ventana > 0)
                    grupo = await db.Notificaciones.IgnoreQueryFilters()
                        .Where(x => x.IdOrganizacion == org && x.IdUsuario == d.IdUsuario && x.ClaveGrupo == clave && x.LeidaEn == null && x.CreadoEn >= ahora.AddMinutes(-ventana))
                        .OrderByDescending(x => x.IdNotificacion).FirstOrDefaultAsync(ct);
                if (grupo is null)
                {
                    grupo = new Notificacion
                    {
                        IdOrganizacion = org, IdUsuario = d.IdUsuario, CodigoEvento = evento.CodigoEvento, ClaveGrupo = clave, Prioridad = config.Prioridad,
                        Titulo = titulo, Mensaje = ContextoEventos.Recortar(descripcion, 1000), Enlace = alerta is null ? ContextoEventos.Ruta(evento) : $"/alertas?alerta={alerta.IdAlerta}",
                        IdAlerta = alerta?.IdAlerta, Conteo = 1, EsRecordatorio = recordatorio, CreadoEn = ahora, UltimoEventoEn = ahora,
                    };
                    db.Notificaciones.Add(grupo);
                }
                else
                {
                    // Agrupada: conserva cada evento en notificacion_evento; el texto resume la cantidad.
                    grupo.Conteo++;
                    grupo.UltimoEventoEn = ahora;
                    grupo.IdAlerta = alerta?.IdAlerta ?? grupo.IdAlerta;
                    grupo.Titulo = ContextoEventos.Recortar($"{grupo.Conteo} eventos: {config.Catalogo.Nombre}", 200);
                    grupo.Mensaje = $"Tienes {grupo.Conteo} eventos «{config.Catalogo.Nombre}». Último: {ContextoEventos.Recortar(descripcion, 700)}";
                    grupo.Enlace = ContextoEventos.RutaGrupo(evento.CodigoEvento);
                }
                await db.SaveChangesAsync(ct);
                db.NotificacionesEventos.Add(new NotificacionEvento
                {
                    IdOrganizacion = org, IdEvento = evento.IdEvento, Canal = "Interna", IdUsuario = d.IdUsuario, Secuencia = secuencia, IdNotificacion = grupo.IdNotificacion, CreadoEn = ahora,
                });
            }

            if (config.Correo)
            {
                if (!CorreoValido(d.Correo)) continue;
                EnvioCorreo? envio = null;
                if (ventana > 0)
                {
                    // Solo se suma a un correo que aún no sale (bloqueado: el emisor no puede tomarlo a la vez).
                    var idGrupo = await db.Database.SqlQuery<long>($"""
                        SELECT id_envio AS "Value" FROM public.envio_correo
                        WHERE id_organizacion = {org} AND id_usuario = {d.IdUsuario} AND clave_grupo = {clave} AND estado = 'Pendiente'
                          AND programado_para > {ahora.AddSeconds(5)}
                        ORDER BY id_envio DESC LIMIT 1 FOR UPDATE
                        """).ToListAsync(ct);
                    if (idGrupo.Count == 1)
                    {
                        envio = await db.EnviosCorreo.IgnoreQueryFilters().SingleAsync(x => x.IdOrganizacion == org && x.IdEnvio == idGrupo[0], ct);
                        envio.Conteo++;
                    }
                }
                if (envio is null)
                {
                    envio = new EnvioCorreo
                    {
                        IdOrganizacion = org, IdUsuario = d.IdUsuario, Destino = d.Correo.Trim(), CodigoEvento = evento.CodigoEvento, ClaveGrupo = clave,
                        EsRecordatorio = recordatorio, Estado = EstadosEnvio.Pendiente, CreadoEn = ahora, ProgramadoPara = ahora.AddMinutes(ventana),
                    };
                    db.EnviosCorreo.Add(envio);
                    await db.SaveChangesAsync(ct);
                    db.Outbox.Add(new Outbox
                    {
                        IdOrganizacion = org, Tipo = PublicadorEventos.TipoOutboxCorreo, Estado = "Pendiente", DisponibleEn = envio.ProgramadoPara, CreadoEn = ahora,
                        Carga = JsonSerializer.Serialize(new CargaEnvio(envio.IdEnvio)),
                    });
                }
                db.NotificacionesEventos.Add(new NotificacionEvento
                {
                    IdOrganizacion = org, IdEvento = evento.IdEvento, Canal = "Correo", IdUsuario = d.IdUsuario, Secuencia = secuencia, IdEnvio = envio.IdEnvio, CreadoEn = ahora,
                });
                correos++;
            }
        }
        await db.SaveChangesAsync(ct);
        return correos;
    }

    /// <summary>Clave de agrupación: mismo tipo de evento y sede para el mismo usuario (los recordatorios no se agrupan con avisos).</summary>
    public static string ClaveGrupo(EventoNotificacion e, bool recordatorio) => $"{e.CodigoEvento}|{e.IdSede?.ToString() ?? "-"}{(recordatorio ? "|r" : "")}";

    public sealed record CargaEvento(long IdEvento);
    public sealed record CargaEnvio(long IdEnvio);

    // ---------- Destinatarios ----------

    /// <summary>
    /// Resuelve destinatarios dinámicamente: usuarios activos con membresía activa en la organización que cumplen todos los
    /// requisitos de permiso (unión de sus roles activos) y tienen la sede del evento en su alcance; más responsable, solicitante,
    /// responsables del área, responsable de la sede y adicionales. Se excluye al usuario que realizó la acción.
    /// </summary>
    public async Task<List<Destinatario>> ResolverAsync(int org, ReglasDestinatarios reglas, ContextoEvento contexto, CancellationToken ct)
    {
        var motivos = new Dictionary<int, HashSet<string>>();
        void Agregar(int? id, string motivo)
        {
            if (id is not int u) return;
            if (!motivos.TryGetValue(u, out var set)) motivos[u] = set = [];
            set.Add(motivo);
        }

        if (reglas.Permisos.Count > 0)
            foreach (var u in await UsuariosConPermisosAsync(org, reglas.Permisos, contexto.IdSede, ct)) Agregar(u, "Permiso");
        if (reglas.Responsable) Agregar(contexto.IdUsuarioResponsable, "Responsable");
        if (reglas.Solicitante) Agregar(contexto.IdUsuarioSolicitante, "Solicitante");
        if (reglas.ResponsableSede) Agregar(contexto.IdUsuarioResponsableSede, "ResponsableSede");
        if (reglas.ResponsablesArea && contexto.IdArea is int area)
            foreach (var u in await (from r in db.AreasResponsables.IgnoreQueryFilters().AsNoTracking()
                                     join m in db.MembresiasOrganizacion.IgnoreQueryFilters().AsNoTracking() on new { r.IdOrganizacion, r.IdMembresia } equals new { m.IdOrganizacion, m.IdMembresia }
                                     where r.IdOrganizacion == org && r.IdArea == area && r.Activo
                                     select m.IdUsuario).ToListAsync(ct))
                Agregar(u, "ResponsableArea");
        foreach (var u in reglas.Usuarios) Agregar(u, "Adicional");
        if (contexto.Evento.IdUsuarioActor is int actor) motivos.Remove(actor);
        if (motivos.Count == 0) return [];

        // Solo usuarios activos con membresía activa en esta organización (nunca de otra).
        var ids = motivos.Keys.ToList();
        var validos = await (from m in db.MembresiasOrganizacion.IgnoreQueryFilters().AsNoTracking()
                             join u in db.Usuarios.AsNoTracking() on m.IdUsuario equals u.IdUsuario
                             where m.IdOrganizacion == org && ids.Contains(m.IdUsuario) && (m.Estado == "Activa" || m.Estado == "Aceptada") && u.Activo
                             select new { u.IdUsuario, u.Correo }).Distinct().ToListAsync(ct);
        return validos.OrderBy(x => x.IdUsuario).Select(x => new Destinatario(x.IdUsuario, x.Correo, motivos[x.IdUsuario])).ToList();
    }

    /// <summary>Usuarios cuyos roles activos conceden todas las acciones pedidas y cuya membresía alcanza la sede (sin sedes asignadas = todas).</summary>
    public async Task<List<int>> UsuariosConPermisosAsync(int org, IReadOnlyList<RequisitoPermiso> requisitos, int? idSede, CancellationToken ct)
    {
        HashSet<int>? membresias = null;
        foreach (var requisito in requisitos)
        {
            if (!Enum.TryParse<AccionModulo>(requisito.Accion, true, out var accion)) return [];
            var codigo = requisito.Modulo;
            var query = from mr in db.MembresiasRoles.IgnoreQueryFilters().AsNoTracking()
                        join r in db.Roles.IgnoreQueryFilters().AsNoTracking() on new { mr.IdOrganizacion, mr.IdRol } equals new { r.IdOrganizacion, r.IdRol }
                        join mp in db.ModulosPermisos.IgnoreQueryFilters().AsNoTracking() on new { r.IdOrganizacion, r.IdRol } equals new { mp.IdOrganizacion, mp.IdRol }
                        join am in db.AppModulos.AsNoTracking() on mp.IdAppModulo equals am.IdAppModulo
                        where mr.IdOrganizacion == org && r.Activo && am.Activo && am.Codigo == codigo
                              && (accion == AccionModulo.Consultar ? mp.PuedeConsultar : accion == AccionModulo.Anadir ? mp.PuedeAnadir : mp.PuedeEditar)
                        select mr.IdMembresia;
            var conjunto = (await query.Distinct().ToListAsync(ct)).ToHashSet();
            membresias = membresias is null ? conjunto : [.. membresias.Intersect(conjunto)];
            if (membresias.Count == 0) return [];
        }
        if (membresias is null) return [];
        var lista = membresias.ToList();
        var filas = await (from m in db.MembresiasOrganizacion.IgnoreQueryFilters().AsNoTracking()
                           join o in db.Organizaciones.AsNoTracking() on m.IdOrganizacion equals o.IdOrganizacion
                           where m.IdOrganizacion == org && lista.Contains(m.IdMembresia) && (m.Estado == "Activa" || m.Estado == "Aceptada") && o.Estado == "Activa"
                           select new
                           {
                               m.IdUsuario,
                               Sedes = db.MembresiasSedes.IgnoreQueryFilters().Where(s => s.IdOrganizacion == org && s.IdMembresia == m.IdMembresia).Select(s => s.IdSede).ToList(),
                           }).ToListAsync(ct);
        return filas.Where(x => idSede is null || x.Sedes.Count == 0 || x.Sedes.Contains(idSede.Value)).Select(x => x.IdUsuario).Distinct().ToList();
    }

    private static string Truncar(string texto, int maximo) => texto.Length <= maximo ? texto : texto[..maximo];

    public static bool CorreoValido(string? correo) =>
        !string.IsNullOrWhiteSpace(correo) && MailAddress.TryCreate(correo.Trim(), out var m) && m.Address == correo.Trim();

    public static Auditoria Auditoria(int org, string accion, string entidad, string id, object? nuevo, string resultado = "Exitoso") => new()
    {
        IdOrganizacion = org, TipoActor = ActorSistema, Accion = accion, Entidad = entidad, IdRegistro = id, Resultado = resultado,
        ValorNuevo = nuevo is null ? null : JsonSerializer.Serialize(nuevo, Json), OcurridoEn = DateTime.UtcNow,
    };

    public void Registrar(string mensaje, params object[] args) => logger.LogInformation(mensaje, args);
}
