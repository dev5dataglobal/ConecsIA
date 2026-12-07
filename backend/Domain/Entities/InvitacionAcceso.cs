namespace ConecsIA.Domain.Entities;

/// <summary>
/// Invitación de una preautorización (RF-12): capa del registro de acceso (<c>autorizacion</c>) cuya categoría exige que el
/// visitante confirme la visita. Una por registro. El enlace público usa un token opaco de 256 bits del que solo se guarda el
/// hash SHA-256; se rota en cada envío con enlace (el anterior deja de servir). <c>DatosEnviados</c> es la foto JSON de lo que
/// vio el visitante en el último envío: de ahí salen el «valor registrado» de las inconsistencias y el antes de las correcciones.
/// Estados: ver <c>ReglasInvitacion</c>. <c>Version</c> es token de concurrencia (dos respuestas simultáneas dejan una).
/// </summary>
public class InvitacionAcceso : OrganizacionEntity
{
    public int IdInvitacion { get; set; }
    public int IdAutorizacion { get; set; }
    public string Estado { get; set; } = "PendienteEnvio";
    public string? TokenHash { get; set; }
    public DateTime? TokenExpiraEn { get; set; }
    public string? CorreoDestino { get; set; }
    public string? TelefonoDestino { get; set; }
    public DateTime? EnviadaEn { get; set; }
    public int Envios { get; set; }
    public string? DatosEnviados { get; set; }
    /// <summary>Aceptada | Rechazada | Inconsistencia: la última respuesta del visitante.</summary>
    public string? Respuesta { get; set; }
    public DateTime? RespondidaEn { get; set; }
    public string? MotivoRechazo { get; set; }
    public int IdUsuarioCrea { get; set; }
    public DateTime CreadoEn { get; set; }
    public DateTime? ActualizadoEn { get; set; }
    public long Version { get; set; }
}

/// <summary>Historial de estados de la invitación (append-only). ActorTipo: Usuario | Visitante | Sistema.</summary>
public class InvitacionAccesoTransicion : OrganizacionEntity
{
    public long IdTransicion { get; set; }
    public int IdInvitacion { get; set; }
    public string? EstadoAnterior { get; set; }
    public string EstadoNuevo { get; set; } = "";
    public string ActorTipo { get; set; } = "Usuario";
    public int? IdUsuarioActor { get; set; }
    public string? Observacion { get; set; }
    public DateTime OcurridoEn { get; set; }
}

/// <summary>
/// Dato de la invitación que el visitante reportó como incorrecto. Nunca se borra: al corregir queda Resuelta con la corrección
/// que la atendió, así el historial conserva todos los reportes.
/// </summary>
public class InvitacionInconsistencia : OrganizacionEntity
{
    public int IdInconsistencia { get; set; }
    public int IdInvitacion { get; set; }
    public string Campo { get; set; } = "";
    public string? ValorRegistrado { get; set; }
    public string? ValorSugerido { get; set; }
    public string? Comentario { get; set; }
    public string Estado { get; set; } = "Pendiente";
    public DateTime ReportadaEn { get; set; }
    public DateTime? ResueltaEn { get; set; }
    public int? IdUsuarioResuelve { get; set; }
    public int? IdCorreccion { get; set; }
}

/// <summary>Corrección hecha por un usuario autorizado: valores anteriores (lo que vio el visitante) y nuevos, en JSON.</summary>
public class InvitacionCorreccion : OrganizacionEntity
{
    public int IdCorreccion { get; set; }
    public int IdInvitacion { get; set; }
    public int IdUsuario { get; set; }
    public string ValoresAnteriores { get; set; } = "{}";
    public string ValoresNuevos { get; set; } = "{}";
    public string? Observacion { get; set; }
    public DateTime CorregidaEn { get; set; }
}
