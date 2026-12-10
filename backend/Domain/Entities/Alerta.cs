namespace ConecsIA.Domain.Entities;

/// <summary>
/// Alerta interna de un evento (RF-21, ADR-038). Una por evento (clave de deduplicación única por organización). Su estado
/// (Nueva → Revisada → Cerrada) es de la organización y no depende de la lectura de cada destinatario (eso vive en
/// <see cref="Notificacion"/>). Cerrarla no cambia la autorización ni la permanencia relacionadas.
/// </summary>
public class Alerta : OrganizacionEntity
{
    public int IdAlerta { get; set; }
    public long? IdEvento { get; set; }
    public int? IdSede { get; set; }
    /// <summary>Código del evento del catálogo (p. ej. <c>autorizacion.solicitada</c>).</summary>
    public string TipoAlerta { get; set; } = "";
    public string Prioridad { get; set; } = "Media";
    public string Titulo { get; set; } = "";
    public string Descripcion { get; set; } = "";
    /// <summary>Registro operativo relacionado (referencia, sin copiar sus datos).</summary>
    public string? Entidad { get; set; }
    public string? IdEntidad { get; set; }
    public int? IdPersona { get; set; }
    public int? IdVisita { get; set; }
    public int? IdAutorizacion { get; set; }
    public long? IdMovimiento { get; set; }
    /// <summary>Ruta interna (requiere sesión) para gestionar el registro.</summary>
    public string? Enlace { get; set; }
    public string ClaveDeduplicacion { get; set; } = "";
    public string Estado { get; set; } = "Nueva";
    public DateTime GeneradaEn { get; set; }
    public DateTime? RevisadaEn { get; set; }
    public int? IdUsuarioRevisa { get; set; }
    public DateTime? CerradaEn { get; set; }
    public int? IdUsuarioCierra { get; set; }
    public int Version { get; set; } = 1;
}
