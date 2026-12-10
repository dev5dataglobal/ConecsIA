namespace ConecsIA.Application.DTOs;

// ---------- Centro de notificaciones (bandeja propia) ----------

public sealed class NotificacionDto
{
    public long IdNotificacion { get; set; }
    public string CodigoEvento { get; set; } = "";
    public string Evento { get; set; } = "";
    public string Categoria { get; set; } = "";
    public string Prioridad { get; set; } = "";
    public string Titulo { get; set; } = "";
    public string Mensaje { get; set; } = "";
    public string? Enlace { get; set; }
    public int? IdAlerta { get; set; }
    public int Conteo { get; set; }
    public bool EsRecordatorio { get; set; }
    public DateTime CreadoEn { get; set; }
    public DateTime UltimoEventoEn { get; set; }
    public DateTime? LeidaEn { get; set; }
}

public sealed class PaginaNotificacionesDto
{
    public List<NotificacionDto> Items { get; set; } = [];
    public int Total { get; set; }
    public int NoLeidas { get; set; }
}

/// <summary>Evento individual dentro de una notificación (agrupada o no): conserva su trazabilidad.</summary>
public sealed class EventoIncluidoDto
{
    public long IdEvento { get; set; }
    public string CodigoEvento { get; set; } = "";
    public string Evento { get; set; } = "";
    public DateTime OcurridoEn { get; set; }
    public int? IdAlerta { get; set; }
    public string? EstadoAlerta { get; set; }
    public string? Descripcion { get; set; }
    public string Enlace { get; set; } = "";
    public int Secuencia { get; set; }
}

// ---------- Alertas ----------

public sealed class AlertaDto
{
    public int IdAlerta { get; set; }
    public long? IdEvento { get; set; }
    public string CodigoEvento { get; set; } = "";
    public string Evento { get; set; } = "";
    public string Categoria { get; set; } = "";
    public string Prioridad { get; set; } = "";
    public string Titulo { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string Estado { get; set; } = "";
    public int? IdSede { get; set; }
    public string? Sede { get; set; }
    public string? Entidad { get; set; }
    public string? IdEntidad { get; set; }
    public int? IdAutorizacion { get; set; }
    public string? Enlace { get; set; }
    public DateTime GeneradaEn { get; set; }
    public DateTime? RevisadaEn { get; set; }
    public string? RevisadaPor { get; set; }
    public DateTime? CerradaEn { get; set; }
    public string? CerradaPor { get; set; }
    public int Version { get; set; }
    public bool SoyDestinatario { get; set; }
    public bool LeidaPorMi { get; set; }
    public bool PuedeGestionar { get; set; }
}

public sealed class AlertaDetalleDto
{
    public AlertaDto Alerta { get; set; } = new();
    public List<TransicionAlertaDto> Seguimiento { get; set; } = [];
    public List<DestinatarioAlertaDto> Destinatarios { get; set; } = [];
    public List<EnvioResumenDto> Correos { get; set; } = [];
    public EventoResumenDto? Evento { get; set; }
    /// <summary>Estado actual del registro operativo relacionado (la alerta no lo cambia).</summary>
    public string? EstadoRegistro { get; set; }
}

public sealed class TransicionAlertaDto
{
    public string EstadoAnterior { get; set; } = "";
    public string EstadoNuevo { get; set; } = "";
    public string Actor { get; set; } = "";
    public string? Observacion { get; set; }
    public DateTime OcurridoEn { get; set; }
}

public sealed class DestinatarioAlertaDto
{
    public int IdUsuario { get; set; }
    public string Usuario { get; set; } = "";
    public DateTime NotificadoEn { get; set; }
    public DateTime? LeidaEn { get; set; }
    public int Secuencia { get; set; }
}

public sealed class EventoResumenDto
{
    public long IdEvento { get; set; }
    public string CodigoEvento { get; set; } = "";
    public string ClaveDeduplicacion { get; set; } = "";
    public DateTime OcurridoEn { get; set; }
    public string? Actor { get; set; }
    public string Estado { get; set; } = "";
    public DateTime? ProcesadoEn { get; set; }
    public string? Resultado { get; set; }
    public int Destinatarios { get; set; }
    public int Recordatorios { get; set; }
    public string? Entidad { get; set; }
    public string? IdEntidad { get; set; }
}

public sealed class PaginaAlertasDto
{
    public List<AlertaDto> Items { get; set; } = [];
    public int Total { get; set; }
    public Dictionary<string, int> PorEstado { get; set; } = [];
    public bool PuedeVerTodas { get; set; }
}

public sealed class TransicionAlertaEntrada
{
    public string? Observacion { get; set; }
    public int Version { get; set; }
}

public sealed class OpcionesAlertasDto
{
    public List<EventoCatalogoDto> Eventos { get; set; } = [];
    public List<OpcionSimpleDto> Sedes { get; set; } = [];
    public List<string> Prioridades { get; set; } = [];
}

// ---------- Configuración ----------

public sealed class EventoCatalogoDto
{
    public string Codigo { get; set; } = "";
    public string Categoria { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public bool Obligatorio { get; set; }
    public bool CorreoDisponible { get; set; }
    public bool RequiereUmbral { get; set; }
    public bool AdmiteRecordatorio { get; set; }
    public List<string> Variables { get; set; } = [];
    /// <summary>Texto estándar del catálogo (se usa cuando la organización no asocia plantilla propia).</summary>
    public string AsuntoDefecto { get; set; } = "";
    public string CuerpoDefecto { get; set; } = "";
}

/// <summary>Página del catálogo de eventos con su configuración, filtrada por categoría, y conteo por categoría.</summary>
public sealed class PaginaEventosDto
{
    public List<ConfiguracionEventoDto> Items { get; set; } = [];
    public int Total { get; set; }
    public int Pagina { get; set; }
    public int Tamano { get; set; }
    public Dictionary<string, int> PorCategoria { get; set; } = [];
}

public sealed class RequisitoPermisoDto
{
    public string Modulo { get; set; } = "";
    public string Accion { get; set; } = "";
}

public sealed class ReglasDestinatariosDto
{
    public List<RequisitoPermisoDto> Permisos { get; set; } = [];
    public bool Responsable { get; set; }
    public bool Solicitante { get; set; }
    public bool ResponsablesArea { get; set; }
    public bool ResponsableSede { get; set; }
    public List<int> Usuarios { get; set; } = [];
}

public sealed class ConfiguracionEventoDto
{
    public EventoCatalogoDto Evento { get; set; } = new();
    public bool Personalizada { get; set; }
    public bool Activo { get; set; }
    public bool AlertaInterna { get; set; }
    public bool Correo { get; set; }
    public string Prioridad { get; set; } = "";
    public ReglasDestinatariosDto Reglas { get; set; } = new();
    public int? UmbralMinutos { get; set; }
    public int? RecordatorioMinutos { get; set; }
    public int MaximoRecordatorios { get; set; }
    public int AgruparMinutos { get; set; }
    public int? IdPlantilla { get; set; }
    public int Version { get; set; }
}

public sealed class ConfiguracionEventoEntrada
{
    public bool Activo { get; set; }
    public bool AlertaInterna { get; set; }
    public bool Correo { get; set; }
    public string? Prioridad { get; set; }
    public ReglasDestinatariosDto Reglas { get; set; } = new();
    public int? UmbralMinutos { get; set; }
    public int? RecordatorioMinutos { get; set; }
    public int? MaximoRecordatorios { get; set; }
    public int? AgruparMinutos { get; set; }
    public int? IdPlantilla { get; set; }
    /// <summary>Versión leída (0 = aún sin configuración propia).</summary>
    public int Version { get; set; }
}

public sealed class OpcionesConfiguracionNotificacionesDto
{
    public List<OpcionCodigoDto> Modulos { get; set; } = [];
    public List<string> Acciones { get; set; } = [];
    public List<OpcionSimpleDto> Usuarios { get; set; } = [];
    public List<string> Prioridades { get; set; } = [];
    public List<VariablePlantillaDto> Variables { get; set; } = [];
    public bool CorreoConfigurado { get; set; }
}

public sealed class OpcionCodigoDto
{
    public string Codigo { get; set; } = "";
    public string Nombre { get; set; } = "";
}

public sealed class VariablePlantillaDto
{
    public string Nombre { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string Ejemplo { get; set; } = "";
    public bool Sensible { get; set; }
    public bool Opcional { get; set; }
    public string Etiqueta { get; set; } = "";
    public string Grupo { get; set; } = "";
}

// ---------- Plantillas ----------

public sealed class PlantillaNotificacionDto
{
    public int IdPlantilla { get; set; }
    public string Nombre { get; set; } = "";
    public string Evento { get; set; } = "";
    public string NombreEvento { get; set; } = "";
    public string Asunto { get; set; } = "";
    public string Cuerpo { get; set; } = "";
    public bool Activo { get; set; }
    public int VersionActual { get; set; }
    public bool Previsualizada { get; set; }
    public DateTime ActualizadoEn { get; set; }
    public string? ActualizadoPor { get; set; }
    public List<string> EventosQueLaUsan { get; set; } = [];
    public List<VersionPlantillaDto> Versiones { get; set; } = [];
}

public sealed class VersionPlantillaDto
{
    public int Version { get; set; }
    public string Asunto { get; set; } = "";
    public DateTime CreadoEn { get; set; }
    public string? CreadoPor { get; set; }
}

public sealed class PlantillaNotificacionEntrada
{
    public string? Nombre { get; set; }
    public string? Evento { get; set; }
    public string? Asunto { get; set; }
    public string? Cuerpo { get; set; }
    /// <summary>Versión leída al editar (concurrencia optimista).</summary>
    public int Version { get; set; }
}

public sealed class VistaPreviaPlantillaDto
{
    public string Asunto { get; set; } = "";
    public string Html { get; set; } = "";
    public string Texto { get; set; } = "";
    public List<string> Errores { get; set; } = [];
}

// ---------- Envíos ----------

public sealed class EnvioResumenDto
{
    public long IdEnvio { get; set; }
    public int IdUsuario { get; set; }
    public string Destino { get; set; } = "";
    public string CodigoEvento { get; set; } = "";
    public string Evento { get; set; } = "";
    public string Estado { get; set; } = "";
    public int Intentos { get; set; }
    public int Conteo { get; set; }
    public bool EsRecordatorio { get; set; }
    public string? Asunto { get; set; }
    public int? IdPlantilla { get; set; }
    public int? VersionPlantilla { get; set; }
    public string? RespuestaProveedor { get; set; }
    public string? UltimoError { get; set; }
    public DateTime CreadoEn { get; set; }
    public DateTime ProgramadoPara { get; set; }
    public DateTime? EnviadoEn { get; set; }
}

public sealed class EnvioDetalleDto
{
    public EnvioResumenDto Envio { get; set; } = new();
    public List<IntentoEnvioDto> Intentos { get; set; } = [];
    public List<EventoIncluidoDto> Eventos { get; set; } = [];
}

public sealed class IntentoEnvioDto
{
    public int Intento { get; set; }
    public DateTime IniciadoEn { get; set; }
    public DateTime FinalizadoEn { get; set; }
    public string Resultado { get; set; } = "";
    public string? RespuestaProveedor { get; set; }
    public string? Error { get; set; }
}

public sealed class PaginaEnviosDto
{
    public List<EnvioResumenDto> Items { get; set; } = [];
    public int Total { get; set; }
    public Dictionary<string, int> PorEstado { get; set; } = [];
}

public sealed class PaginaEventosNotificacionDto
{
    public List<EventoResumenDto> Items { get; set; } = [];
    public int Total { get; set; }
}
