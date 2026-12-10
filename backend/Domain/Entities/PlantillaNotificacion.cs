namespace ConecsIA.Domain.Entities;

/// <summary>
/// Plantilla de correo de una organización para un evento. El contenido usa variables <c>{{nombre}}</c> de una lista
/// cerrada (nunca código de plantilla). Cada cambio crea una versión inmutable; solo se activa una versión previsualizada.
/// </summary>
public class PlantillaNotificacion : OrganizacionEntity
{
    public int IdPlantilla { get; set; }
    public string Nombre { get; set; } = "";
    public string Evento { get; set; } = "";
    public string Canal { get; set; } = "Correo";
    public string Asunto { get; set; } = "";
    public string Cuerpo { get; set; } = "";
    public bool Activo { get; set; }
    public int VersionActual { get; set; } = 1;
    /// <summary>Última versión revisada en vista previa; activar exige que sea la actual.</summary>
    public int? VersionPrevisualizada { get; set; }
    public DateTime CreadoEn { get; set; }
    public int? IdUsuarioCrea { get; set; }
    public DateTime ActualizadoEn { get; set; }
    public int? IdUsuarioActualiza { get; set; }
}

/// <summary>Versión inmutable del contenido de una plantilla (la usa cada envío para su trazabilidad).</summary>
public class PlantillaNotificacionVersion : OrganizacionEntity
{
    public long IdVersion { get; set; }
    public int IdPlantilla { get; set; }
    public int Version { get; set; }
    public string Asunto { get; set; } = "";
    public string Cuerpo { get; set; } = "";
    public DateTime CreadoEn { get; set; }
    public int? IdUsuario { get; set; }
}
