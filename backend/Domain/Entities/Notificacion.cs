namespace ConecsIA.Domain.Entities;

/// <summary>
/// Entrada del centro de notificaciones de un usuario (canal interno). Puede agrupar varios eventos del mismo tipo
/// (<see cref="Conteo"/>, vínculos en <see cref="NotificacionEvento"/>) sin perder cada evento individual. Leerla no
/// resuelve el evento ni cambia el estado de la alerta.
/// </summary>
public class Notificacion : OrganizacionEntity
{
    public long IdNotificacion { get; set; }
    public int IdUsuario { get; set; }
    public string CodigoEvento { get; set; } = "";
    public string ClaveGrupo { get; set; } = "";
    public string Prioridad { get; set; } = "Media";
    public string Titulo { get; set; } = "";
    public string Mensaje { get; set; } = "";
    public string? Enlace { get; set; }
    /// <summary>Alerta del último evento agrupado (la del único evento si no está agrupada).</summary>
    public int? IdAlerta { get; set; }
    public int Conteo { get; set; } = 1;
    public bool EsRecordatorio { get; set; }
    public DateTime CreadoEn { get; set; }
    public DateTime UltimoEventoEn { get; set; }
    public DateTime? LeidaEn { get; set; }
}
