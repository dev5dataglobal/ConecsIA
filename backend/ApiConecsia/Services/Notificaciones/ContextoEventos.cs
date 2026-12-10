using System.Text.Json;
using ConecsIA.Domain.Entities;
using ConecsIA.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ApiConecsia.Services.Notificaciones;

/// <summary>Datos actuales del registro relacionado con un evento, leídos de las tablas originales (no se copian al evento).</summary>
public sealed class ContextoEvento
{
    public required EventoNotificacion Evento { get; init; }
    public required EventoCatalogo Catalogo { get; init; }
    public string Organizacion { get; set; } = "";
    public int? IdSede { get; set; }
    public string? Sede { get; set; }
    public string ZonaHoraria { get; set; } = "UTC";
    public int? IdArea { get; set; }
    public string? Destino { get; set; }
    public string? Persona { get; set; }
    public string? DocumentoEnmascarado { get; set; }
    public int? IdUsuarioResponsable { get; set; }
    public string? Responsable { get; set; }
    public int? IdUsuarioSolicitante { get; set; }
    public int? IdUsuarioResponsableSede { get; set; }
    public string? Actor { get; set; }
    public string? EstadoSolicitud { get; set; }
    public DateOnly? FechaInicio { get; set; }
    public DateOnly? FechaFin { get; set; }
    public DateTime? HoraLlegadaUtc { get; set; }
    public string? PuntoAcceso { get; set; }
    public string? Objeto { get; set; }
    public string? Motivo { get; set; }
    /// <summary>¿El registro sigue pendiente de gestión? (null = no aplica al evento).</summary>
    public bool? SigueSinGestionar { get; set; }

    public DateTime Local(DateTime utc) => ReglasAutorizacion.HoraLocal(utc, ZonaHoraria);
}

/// <summary>Carga el contexto, describe el evento y arma los valores de las variables de plantilla.</summary>
public sealed class ContextoEventos(ConecsiaDbContext db)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<ContextoEvento> CargarAsync(EventoNotificacion e, EventoCatalogo catalogo, CancellationToken ct)
    {
        var org = e.IdOrganizacion;
        var c = new ContextoEvento { Evento = e, Catalogo = catalogo, IdSede = e.IdSede };
        c.Organizacion = await db.Organizaciones.AsNoTracking().Where(x => x.IdOrganizacion == org).Select(x => x.Nombre).SingleAsync(ct);
        c.Motivo = LeerMotivo(e.Datos);
        if (e.IdUsuarioActor is int actor) c.Actor = await CorreoUsuarioAsync(actor, ct);

        AutorizacionObjeto? objeto = null;
        if (e.Entidad == "AutorizacionObjeto" && int.TryParse(e.IdEntidad, out var idObjeto))
        {
            objeto = await db.AutorizacionesObjeto.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.IdOrganizacion == org && x.IdAutorizacionObjeto == idObjeto, ct);
            if (objeto is not null)
            {
                c.IdSede ??= objeto.IdSede;
                c.IdArea = objeto.IdArea;
                c.EstadoSolicitud = objeto.Estado;
                c.FechaInicio = objeto.FechaInicio;
                c.FechaFin = objeto.FechaFin.Year == 9999 ? null : objeto.FechaFin;
                c.IdUsuarioSolicitante = objeto.IdUsuarioSolicita;
                c.SigueSinGestionar = objeto.Estado == ReglasAcceso.Pendiente;
                c.Objeto = await DescribirObjetoAsync(objeto, ct);
                await CargarPersonaAsync(c, org, objeto.IdPersona, ct);
            }
        }

        if (e.IdAutorizacion is int idAut)
        {
            var a = await db.Autorizaciones.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.IdOrganizacion == org && x.IdAutorizacion == idAut, ct);
            if (a is not null)
            {
                c.IdSede ??= a.IdSede;
                c.IdArea ??= a.IdArea;
                if (objeto is null)
                {
                    c.EstadoSolicitud = a.Estado;
                    c.FechaInicio = a.FechaInicio;
                    c.FechaFin = a.FechaFin;
                    c.IdUsuarioSolicitante = a.IdUsuarioCrea;
                    c.SigueSinGestionar = e.CodigoEvento == CodigosEvento.AutorizacionProximaVencer ? a.Estado == ReglasAcceso.Aprobada : a.Estado == ReglasAcceso.Pendiente;
                    await CargarPersonaAsync(c, org, a.IdPersona, ct);
                }
                var responsable = await (from m in db.MembresiasOrganizacion.IgnoreQueryFilters().AsNoTracking()
                                         join u in db.Usuarios.AsNoTracking() on m.IdUsuario equals u.IdUsuario
                                         where m.IdOrganizacion == org && m.IdMembresia == a.IdMembresiaResponsable
                                         select new { u.IdUsuario, u.Correo, m.IdPersona }).SingleOrDefaultAsync(ct);
                if (responsable is not null)
                {
                    c.IdUsuarioResponsable = responsable.IdUsuario;
                    c.Responsable = responsable.IdPersona is int p
                        ? await db.Personas.IgnoreQueryFilters().AsNoTracking().Where(x => x.IdOrganizacion == org && x.IdPersona == p).Select(x => x.Nombres + " " + x.Apellidos).SingleOrDefaultAsync(ct) ?? responsable.Correo
                        : responsable.Correo;
                }
            }
        }
        else if (e.IdPersona is int idPersona && c.Persona is null) await CargarPersonaAsync(c, org, idPersona, ct);

        if (e.Entidad == "Permanencia" && int.TryParse(e.IdEntidad, out var idPermanencia))
        {
            var abierta = await db.Permanencias.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.IdOrganizacion == org && x.IdPermanencia == idPermanencia).Select(x => new { x.Estado, x.AbiertaEn, x.IdMovimientoEntrada }).SingleOrDefaultAsync(ct);
            if (abierta is not null)
            {
                c.SigueSinGestionar = abierta.Estado == "Abierta";
                c.HoraLlegadaUtc = abierta.AbiertaEn;
                if (e.CodigoEvento is CodigosEvento.PermanenciaProlongada or CodigosEvento.VisitaSinSalida) c.EstadoSolicitud = abierta.Estado == "Abierta" ? "Dentro de la sede" : "Salida registrada";
            }
        }

        if (e.IdMovimiento is long idMov)
        {
            var mov = await (from m in db.MovimientosAcceso.IgnoreQueryFilters().AsNoTracking()
                             join p in db.PuntosAcceso.IgnoreQueryFilters().AsNoTracking() on new { m.IdOrganizacion, m.IdPuntoAcceso } equals new { p.IdOrganizacion, p.IdPuntoAcceso }
                             where m.IdOrganizacion == org && m.IdMovimiento == idMov
                             select new { m.OcurridoEn, p.Nombre, m.TipoMovimiento }).SingleOrDefaultAsync(ct);
            if (mov is not null)
            {
                c.PuntoAcceso = mov.Nombre;
                if (mov.TipoMovimiento == "Entrada") c.HoraLlegadaUtc ??= mov.OcurridoEn;
            }
        }
        if (Leer(e.Datos, "punto") is { } punto) c.PuntoAcceso ??= punto;

        if (c.IdSede is int sede)
        {
            var s = await db.Sedes.IgnoreQueryFilters().AsNoTracking().Where(x => x.IdOrganizacion == org && x.IdSede == sede)
                .Select(x => new { x.Nombre, x.ZonaHoraria, x.IdMembresiaResponsable }).SingleOrDefaultAsync(ct);
            if (s is not null)
            {
                c.Sede = s.Nombre;
                c.ZonaHoraria = s.ZonaHoraria;
                if (s.IdMembresiaResponsable is int mr)
                    c.IdUsuarioResponsableSede = await db.MembresiasOrganizacion.IgnoreQueryFilters().AsNoTracking()
                        .Where(x => x.IdOrganizacion == org && x.IdMembresia == mr).Select(x => (int?)x.IdUsuario).SingleOrDefaultAsync(ct);
            }
        }
        if (c.IdArea is int area)
            c.Destino = await db.Areas.IgnoreQueryFilters().AsNoTracking().Where(x => x.IdOrganizacion == org && x.IdArea == area).Select(x => x.Nombre).SingleOrDefaultAsync(ct);
        return c;
    }

    private async Task CargarPersonaAsync(ContextoEvento c, int org, int idPersona, CancellationToken ct)
    {
        var p = await (from x in db.Personas.IgnoreQueryFilters().AsNoTracking()
                       join t in db.TiposDocumento.AsNoTracking() on x.IdTipoDocumento equals t.IdTipoDocumento into tipos
                       from t in tipos.DefaultIfEmpty()
                       where x.IdOrganizacion == org && x.IdPersona == idPersona
                       select new { x.Nombres, x.Apellidos, x.NumeroDocumento, Tipo = t == null ? null : t.Codigo }).SingleOrDefaultAsync(ct);
        if (p is null) return;
        c.Persona = $"{p.Nombres} {p.Apellidos}".Trim();
        c.DocumentoEnmascarado = Enmascarar(p.Tipo, p.NumeroDocumento);
    }

    private async Task<string?> DescribirObjetoAsync(AutorizacionObjeto o, CancellationToken ct)
    {
        if (o.IdVehiculo is int v)
            return await db.Vehiculos.IgnoreQueryFilters().AsNoTracking().Where(x => x.IdOrganizacion == o.IdOrganizacion && x.IdVehiculo == v)
                .Select(x => "Vehículo " + x.Placa).SingleOrDefaultAsync(ct);
        if (o.IdDispositivo is int d)
            return await db.Dispositivos.IgnoreQueryFilters().AsNoTracking().Where(x => x.IdOrganizacion == o.IdOrganizacion && x.IdDispositivo == d)
                .Select(x => "Dispositivo " + x.CodigoIdentificador + (x.Marca == null ? "" : " · " + x.Marca)).SingleOrDefaultAsync(ct);
        return null;
    }

    private Task<string?> CorreoUsuarioAsync(int idUsuario, CancellationToken ct) =>
        db.Usuarios.AsNoTracking().Where(x => x.IdUsuario == idUsuario).Select(x => x.Correo).SingleOrDefaultAsync(ct);

    public static string? Enmascarar(string? tipo, string? numero)
    {
        if (string.IsNullOrWhiteSpace(numero)) return null;
        var n = numero.Trim();
        var visible = n.Length <= 4 ? n : n[^4..];
        return $"{tipo} ****{visible}".Trim();
    }

    private static string? LeerMotivo(string? datos) => Leer(datos, "motivo");

    private static string? Leer(string? datos, string propiedad)
    {
        if (string.IsNullOrWhiteSpace(datos)) return null;
        try
        {
            using var doc = JsonDocument.Parse(datos);
            return doc.RootElement.TryGetProperty(propiedad, out var valor) && valor.ValueKind == JsonValueKind.String ? valor.GetString() : null;
        }
        catch (JsonException) { return null; }
    }

    /// <summary>Texto de la situación (descripción de la alerta). Sin documentos ni datos de contacto.</summary>
    public static string Describir(ContextoEvento c)
    {
        var persona = c.Persona ?? "una persona";
        var lugar = c.Sede is null ? "" : $" en {c.Sede}{(c.Destino is null ? "" : " · " + c.Destino)}";
        var objeto = c.Objeto ?? "el objeto";
        var texto = c.Evento.CodigoEvento switch
        {
            CodigosEvento.AutorizacionSolicitada => $"Se registró una solicitud de acceso para {persona}{lugar} que requiere autorización.",
            CodigosEvento.AutorizacionAprobada => $"Se aprobó el acceso de {persona}{lugar}.",
            CodigosEvento.AutorizacionRechazada => $"Se rechazó el acceso de {persona}{lugar}.",
            CodigosEvento.AutorizacionProximaVencer => $"La autorización de {persona}{lugar} vence el {c.FechaFin:dd/MM/yyyy}.",
            CodigosEvento.AutorizacionVencida => $"La autorización de {persona}{lugar} venció el {c.FechaFin:dd/MM/yyyy}.",
            CodigosEvento.AutorizacionRevocada => $"Se revocó el acceso de {persona}{lugar}.",
            CodigosEvento.InvitacionCreada => $"Se envió una invitación a {persona} para una visita{lugar}.",
            CodigosEvento.VisitaPendiente => $"La visita de {persona}{lugar} está pendiente de autorización.",
            CodigosEvento.VisitaAprobada => $"Se aprobó la visita de {persona}{lugar}.",
            CodigosEvento.VisitaRechazada => $"Se rechazó la visita de {persona}{lugar}.",
            CodigosEvento.VisitaLlegada => $"{persona} llegó a recepción{lugar}.",
            CodigosEvento.VisitaIngreso => $"Se registró el ingreso de {persona}{lugar}.",
            CodigosEvento.VisitaFinalizada => $"Finalizó la visita de {persona}{lugar}: se registró su salida.",
            CodigosEvento.VisitaSinSalida => $"{persona} sigue dentro{lugar} después del horario autorizado y no tiene salida registrada.",
            CodigosEvento.VehiculoSolicitado or CodigosEvento.DispositivoSolicitado => $"Se solicitó el ingreso de {objeto} de {persona}{lugar}.",
            CodigosEvento.VehiculoAprobado or CodigosEvento.DispositivoAprobado => $"Se aprobó el ingreso de {objeto} de {persona}{lugar}.",
            CodigosEvento.VehiculoRechazado or CodigosEvento.DispositivoRechazado => $"Se rechazó el ingreso de {objeto} de {persona}{lugar}.",
            CodigosEvento.ObjetoRevocado => $"Se revocó la autorización de {objeto} de {persona}{lugar}.",
            CodigosEvento.IngresoSinAutorizacion => $"Se intentó registrar el ingreso de {persona}{lugar} sin una autorización vigente.",
            CodigosEvento.IngresoFueraHorario => $"Intento de ingreso de {persona}{lugar} fuera del horario autorizado.",
            CodigosEvento.AccesoRevocadoIntento => $"Se intentó ingresar con el acceso revocado de {persona}{lugar}.",
            CodigosEvento.QrReutilizado => $"Se intentó reutilizar el acceso de ingreso único de {persona}{lugar}.",
            CodigosEvento.PermanenciaProlongada => $"{persona} lleva más tiempo del permitido dentro{lugar}.",
            _ => $"{c.Catalogo.Nombre}{(c.Persona is null ? "" : " · " + persona)}{lugar}.",
        };
        return c.Motivo is { Length: > 0 } m && c.Evento.CodigoEvento is CodigosEvento.IngresoSinAutorizacion or CodigosEvento.IngresoFueraHorario
            or CodigosEvento.AccesoRevocadoIntento or CodigosEvento.QrReutilizado or CodigosEvento.AutorizacionRechazada or CodigosEvento.VisitaRechazada
            or CodigosEvento.AutorizacionRevocada or CodigosEvento.ObjetoRevocado
            ? $"{texto} Motivo: {Recortar(m, 300)}" : texto;
    }

    /// <summary>Ruta interna (SPA, con sesión) donde se gestiona el registro.</summary>
    public static string Ruta(EventoNotificacion e) => e.CodigoEvento switch
    {
        CodigosEvento.VehiculoSolicitado or CodigosEvento.VehiculoAprobado or CodigosEvento.VehiculoRechazado => "/vehiculos",
        CodigosEvento.DispositivoSolicitado or CodigosEvento.DispositivoAprobado or CodigosEvento.DispositivoRechazado => "/dispositivos",
        CodigosEvento.ObjetoRevocado => e.IdAutorizacion is int o ? $"/control-accesos?registro={o}" : "/control-accesos",
        CodigosEvento.PermanenciaProlongada or CodigosEvento.VisitaSinSalida => "/registro/ingresos",
        _ when e.IdAutorizacion is int id => $"/control-accesos?registro={id}",
        _ => "/alertas",
    };

    /// <summary>Ruta del listado del módulo para una notificación agrupada.</summary>
    public static string RutaGrupo(string codigo) => codigo switch
    {
        CodigosEvento.VehiculoSolicitado => "/vehiculos",
        CodigosEvento.DispositivoSolicitado => "/dispositivos",
        CodigosEvento.PermanenciaProlongada or CodigosEvento.VisitaSinSalida => "/registro/ingresos",
        CodigosEvento.AutorizacionSolicitada or CodigosEvento.VisitaPendiente => "/control-accesos?estado=Pendiente",
        _ => "/alertas",
    };

    /// <summary>Valores de las variables para la plantilla. <paramref name="enlace"/> es absoluto (o null si no hay dirección base).</summary>
    public static Dictionary<string, string?> Valores(ContextoEvento c, string prioridad, string? enlace)
    {
        var local = c.Local(c.Evento.OcurridoEn);
        return new Dictionary<string, string?>
        {
            ["organizacion"] = c.Organizacion, ["evento"] = c.Catalogo.Nombre, ["descripcion"] = Describir(c),
            ["fecha_evento"] = local.ToString("dd/MM/yyyy"), ["hora_evento"] = local.ToString("HH:mm"), ["prioridad"] = TextoPrioridad(prioridad),
            ["sede"] = c.Sede, ["destino"] = c.Destino, ["nombre_visitante"] = c.Persona, ["identificacion_visitante"] = c.DocumentoEnmascarado,
            ["anfitrion"] = c.Responsable, ["fecha_visita"] = c.FechaInicio?.ToString("dd/MM/yyyy"),
            ["hora_llegada"] = c.HoraLlegadaUtc is DateTime h ? c.Local(h).ToString("HH:mm") : null, ["punto_acceso"] = c.PuntoAcceso,
            ["fecha_vencimiento"] = c.FechaFin?.ToString("dd/MM/yyyy"), ["usuario_accion"] = c.Actor,
            ["estado_solicitud"] = c.EstadoSolicitud ?? "Sin estado", ["motivo"] = c.Motivo, ["objeto"] = c.Objeto, ["enlace"] = enlace,
        };
    }

    public static string TextoPrioridad(string p) => p == "Critica" ? "Crítica" : p;

    public static string Recortar(string texto, int maximo) => texto.Length <= maximo ? texto : texto[..(maximo - 1)] + "…";
}
