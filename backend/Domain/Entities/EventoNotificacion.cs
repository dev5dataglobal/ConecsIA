namespace ConecsIA.Domain.Entities;

/// <summary>
/// Definición global de un tipo de evento (catálogo del sistema, no por organización). Agregar un evento = una fila más y
/// su publicación desde el módulo que lo origina: el motor no cambia (ADR-038).
/// </summary>
public class EventoCatalogo
{
    public string Codigo { get; set; } = "";
    /// <summary>Autorizaciones | Visitas | Objetos | Seguridad.</summary>
    public string Categoria { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string PrioridadDefecto { get; set; } = "Media";
    /// <summary>Evento obligatorio de seguridad: la alerta interna no puede desactivarse.</summary>
    public bool Obligatorio { get; set; }
    public bool ActivoDefecto { get; set; } = true;
    public bool AlertaDefecto { get; set; } = true;
    public bool CorreoDefecto { get; set; }
    /// <summary>false = el correo de este evento lo envía otro canal ya existente (evita duplicados).</summary>
    public bool CorreoDisponible { get; set; } = true;
    /// <summary>Reglas de destinatarios por defecto (JSON de <c>ReglasDestinatarios</c>).</summary>
    public string ReglasDefecto { get; set; } = "{}";
    /// <summary>Variables disponibles para las plantillas (separadas por coma).</summary>
    public string Variables { get; set; } = "";
    public string AsuntoDefecto { get; set; } = "";
    public string CuerpoDefecto { get; set; } = "";
    /// <summary>Evento programado que necesita un umbral/anticipación configurado para generarse.</summary>
    public bool RequiereUmbral { get; set; }
    /// <summary>Admite recordatorios mientras el registro siga sin gestionar.</summary>
    public bool AdmiteRecordatorio { get; set; }
    public int Orden { get; set; }
    public bool Activo { get; set; } = true;
}

/// <summary>Configuración de un evento en una organización. Sin fila rige el valor por defecto del catálogo.</summary>
public class EventoConfiguracion : OrganizacionEntity
{
    public string CodigoEvento { get; set; } = "";
    public bool Activo { get; set; } = true;
    public bool AlertaInterna { get; set; } = true;
    public bool Correo { get; set; }
    public string Prioridad { get; set; } = "Media";
    /// <summary>JSON de <c>ReglasDestinatarios</c>.</summary>
    public string Reglas { get; set; } = "{}";
    /// <summary>Anticipación o umbral en minutos (próximo vencimiento, permanencia prolongada, sin salida).</summary>
    public int? UmbralMinutos { get; set; }
    /// <summary>Frecuencia de recordatorios en minutos; nulo = sin recordatorios.</summary>
    public int? RecordatorioMinutos { get; set; }
    public int? MaximoRecordatorios { get; set; }
    /// <summary>Ventana de agrupación en minutos; nulo o 0 = sin agrupar.</summary>
    public int? AgruparMinutos { get; set; }
    public int? IdPlantilla { get; set; }
    public DateTime ActualizadoEn { get; set; }
    public int? IdUsuarioActualiza { get; set; }
    public int Version { get; set; } = 1;
}

/// <summary>
/// Hecho de negocio publicado por un módulo (ADR-038). Solo referencias al registro original; los datos se leen al procesar.
/// Estados: Pendiente → Procesado | Omitido (evento desactivado o sin destinatarios) | Error.
/// </summary>
public class EventoNotificacion : OrganizacionEntity
{
    public long IdEvento { get; set; }
    public string CodigoEvento { get; set; } = "";
    public string ClaveDeduplicacion { get; set; } = "";
    public int? IdSede { get; set; }
    public string? Entidad { get; set; }
    public string? IdEntidad { get; set; }
    public int? IdAutorizacion { get; set; }
    public int? IdPersona { get; set; }
    public int? IdVisita { get; set; }
    public long? IdMovimiento { get; set; }
    public int? IdUsuarioActor { get; set; }
    /// <summary>Detalle propio del hecho (p. ej. motivos de una denegación), JSON pequeño sin datos personales.</summary>
    public string? Datos { get; set; }
    public DateTime OcurridoEn { get; set; }
    public string Estado { get; set; } = "Pendiente";
    public DateTime? ProcesadoEn { get; set; }
    public string? Resultado { get; set; }
    public int? IdAlerta { get; set; }
    public int Destinatarios { get; set; }
    public int Recordatorios { get; set; }
    public DateTime? UltimoRecordatorioEn { get; set; }
}

/// <summary>
/// Vínculo entre una entrega (notificación interna o correo) y cada evento que incluye. Único por evento, canal, usuario y
/// secuencia (0 = aviso original, n = recordatorio n): no hay comunicaciones duplicadas por evento y canal.
/// </summary>
public class NotificacionEvento : OrganizacionEntity
{
    public long IdVinculo { get; set; }
    public long IdEvento { get; set; }
    public string Canal { get; set; } = "Interna";
    public int IdUsuario { get; set; }
    public int Secuencia { get; set; }
    public long? IdNotificacion { get; set; }
    public long? IdEnvio { get; set; }
    public DateTime CreadoEn { get; set; }
}

/// <summary>
/// Correo a un destinatario (puede agrupar eventos). Estados: Pendiente, EnProceso, Enviado, Reintentando, Error y Omitido
/// (ya no corresponde: registro gestionado o información incompleta). Guarda la plantilla y versión aplicadas.
/// </summary>
public class EnvioCorreo : OrganizacionEntity
{
    public long IdEnvio { get; set; }
    public int IdUsuario { get; set; }
    public string Destino { get; set; } = "";
    public string CodigoEvento { get; set; } = "";
    public string ClaveGrupo { get; set; } = "";
    public int Conteo { get; set; } = 1;
    public bool EsRecordatorio { get; set; }
    public string Estado { get; set; } = "Pendiente";
    public int Intentos { get; set; }
    public int? IdPlantilla { get; set; }
    public int? VersionPlantilla { get; set; }
    public string? Asunto { get; set; }
    public string? RespuestaProveedor { get; set; }
    public string? UltimoError { get; set; }
    public DateTime CreadoEn { get; set; }
    /// <summary>Momento a partir del cual sale (fin de la ventana de agrupación).</summary>
    public DateTime ProgramadoPara { get; set; }
    public DateTime? EnviadoEn { get; set; }
    public int? IdUsuarioReintenta { get; set; }
}

/// <summary>Intento de envío (solo inserción): resultado, respuesta del proveedor y error.</summary>
public class EnvioCorreoIntento : OrganizacionEntity
{
    public long IdIntento { get; set; }
    public long IdEnvio { get; set; }
    public int Intento { get; set; }
    public DateTime IniciadoEn { get; set; }
    public DateTime FinalizadoEn { get; set; }
    public string Resultado { get; set; } = "";
    public string? RespuestaProveedor { get; set; }
    public string? Error { get; set; }
}
