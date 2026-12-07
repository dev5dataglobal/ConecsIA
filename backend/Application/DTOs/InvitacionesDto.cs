namespace ConecsIA.Application.DTOs;

// ---------- Preautorizaciones e invitaciones (RF-12, ADR-037) ----------

/// <summary>Resumen de la invitación en listados y detalle del registro. <c>Estado</c> es el efectivo (Vencida se deriva).</summary>
public sealed class InvitacionResumenDto
{
    public string Estado { get; set; } = "";
    public string EstadoTexto { get; set; } = "";
    public DateTime? EnviadaEn { get; set; }
    public int Envios { get; set; }
    public DateTime? RespondidaEn { get; set; }
    public int InconsistenciasPendientes { get; set; }
    /// <summary>Motivo por el que la invitación impide hoy el ingreso; null = la invitación no lo impide.</summary>
    public string? MotivoBloqueo { get; set; }
}

public sealed class DatoInvitacionDto
{
    public string Campo { get; set; } = "";
    public string Etiqueta { get; set; } = "";
    public string Valor { get; set; } = "";
}

public sealed class InconsistenciaInvitacionDto
{
    public int IdInconsistencia { get; set; }
    public string Campo { get; set; } = "";
    public string CampoTexto { get; set; } = "";
    public string? ValorRegistrado { get; set; }
    public string? ValorSugerido { get; set; }
    public string? Comentario { get; set; }
    public string Estado { get; set; } = "";
    public DateTime ReportadaEn { get; set; }
    public DateTime? ResueltaEn { get; set; }
    public string? ResueltaPor { get; set; }
    public int? IdCorreccion { get; set; }
}

public sealed class CambioInvitacionDto
{
    public string Campo { get; set; } = "";
    public string Etiqueta { get; set; } = "";
    public string? Anterior { get; set; }
    public string? Nuevo { get; set; }
}

public sealed class CorreccionInvitacionDto
{
    public int IdCorreccion { get; set; }
    public string? Usuario { get; set; }
    public List<CambioInvitacionDto> Cambios { get; set; } = [];
    public string? Observacion { get; set; }
    public DateTime CorregidaEn { get; set; }
}

public sealed class TransicionInvitacionDto
{
    public string? EstadoAnterior { get; set; }
    public string EstadoNuevo { get; set; } = "";
    public string ActorTipo { get; set; } = "";
    public string? Actor { get; set; }
    public string? Observacion { get; set; }
    public DateTime OcurridoEn { get; set; }
}

/// <summary>Detalle de la invitación para los usuarios autorizados (Control de accesos).</summary>
public sealed class InvitacionDetalleDto
{
    public int IdAutorizacion { get; set; }
    public string Estado { get; set; } = "";
    public string EstadoTexto { get; set; } = "";
    public string? CorreoDestino { get; set; }
    public string? TelefonoDestino { get; set; }
    public DateTime? EnviadaEn { get; set; }
    public int Envios { get; set; }
    public DateTime? TokenExpiraEn { get; set; }
    public bool EnlaceActivo { get; set; }
    public string? Respuesta { get; set; }
    public DateTime? RespondidaEn { get; set; }
    public string? MotivoRechazo { get; set; }
    public string? MotivoBloqueo { get; set; }
    /// <summary>Datos actuales de la solicitud, en el orden de los campos reportables.</summary>
    public List<DatoInvitacionDto> Datos { get; set; } = [];
    public List<InconsistenciaInvitacionDto> Inconsistencias { get; set; } = [];
    public List<CorreccionInvitacionDto> Correcciones { get; set; } = [];
    public List<TransicionInvitacionDto> Historial { get; set; } = [];
    public List<NotificacionAccesoDto> Notificaciones { get; set; } = [];
    public bool PuedeReenviar { get; set; }
    public bool PuedeCorregir { get; set; }
    public bool PuedeIniciarCorreccion { get; set; }
}

/// <summary>Conteo por estado efectivo (indicadores de la pestaña de invitaciones).</summary>
public sealed class ResumenInvitacionesDto
{
    public Dictionary<string, int> PorEstado { get; set; } = [];
    public int Total { get; set; }
}

/// <summary>
/// Corrección de la solicitud. Solo se aplican los campos enviados (null = sin cambio). Los datos de la persona (nombre,
/// identificación, contacto) se corrigen en Personas; la corrección los toma en el «después» y los compara con lo enviado.
/// </summary>
public sealed class CorreccionInvitacionEntrada
{
    public int? IdSede { get; set; }
    public int? IdArea { get; set; }
    public int? IdMembresiaResponsable { get; set; }
    public DateOnly? FechaInicio { get; set; }
    public DateOnly? FechaFin { get; set; }
    public TimeOnly? HoraInicio { get; set; }
    public TimeOnly? HoraFin { get; set; }
    public string? Motivo { get; set; }
    /// <summary>Qué se corrigió o por qué (obligatorio si no cambia ningún dato).</summary>
    public string? Observacion { get; set; }
}

public sealed class ObservacionInvitacionEntrada
{
    public string? Observacion { get; set; }
}

// ---------- Vista pública del visitante ----------

/// <summary>
/// Lo que ve el visitante con su enlace. Sin identificadores internos, sin documento completo, sin correo ni teléfono del
/// personal. <c>Estado</c> es el efectivo; <c>PuedeResponder</c> solo con PendienteConfirmacion.
/// </summary>
public sealed class InvitacionPublicaDto
{
    public string Estado { get; set; } = "";
    public string EstadoTexto { get; set; } = "";
    public bool PuedeResponder { get; set; }
    public string? Mensaje { get; set; }
    public MarcaPublicaDto Marca { get; set; } = new();
    public string Organizacion { get; set; } = "";
    public string EtiquetaDestino { get; set; } = "Destino";
    public string ZonaHoraria { get; set; } = "UTC";
    public List<DatoInvitacionDto> Datos { get; set; } = [];
    public DateTime? RespondidaEn { get; set; }
    public DateTime ConsultadoEn { get; set; }
}

public sealed class RechazoInvitacionEntrada
{
    public string? Motivo { get; set; }
}

public sealed class InconsistenciaReportadaEntrada
{
    public string? Campo { get; set; }
    /// <summary>Dato correcto u observación sobre el campo.</summary>
    public string? ValorCorrecto { get; set; }
}

public sealed class ReporteInconsistenciasEntrada
{
    public List<InconsistenciaReportadaEntrada> Items { get; set; } = [];
    public string? Comentario { get; set; }
}
