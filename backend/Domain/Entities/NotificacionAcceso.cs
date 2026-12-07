namespace ConecsIA.Domain.Entities;

/// <summary>
/// Envío de correo asociado a un registro de acceso. Estados: Pendiente (incluye reintentos), Enviado y Fallido.
/// Tipo: Aprobado | Reenvio | Modificado | Revocado (aviso sin QR) | Invitacion* (RF-12, ver ReglasInvitacion).
/// RolDestinatario: Visitante (la persona del registro), Responsable (anfitrión) o Solicitante (quien registró); nulo = Visitante.
/// </summary>
public class NotificacionAcceso : OrganizacionEntity
{
    public long IdNotificacionAcceso { get; set; }
    public int IdAutorizacion { get; set; }
    public string Canal { get; set; } = "Correo";
    public string Tipo { get; set; } = "Aprobado";
    public string? Destino { get; set; }
    public string? RolDestinatario { get; set; }
    public string Estado { get; set; } = "Pendiente";
    public int Intentos { get; set; }
    public string? UltimoError { get; set; }
    public int? IdUsuarioSolicita { get; set; }
    public DateTime CreadoEn { get; set; }
    public DateTime? EnviadoEn { get; set; }
}
