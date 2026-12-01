namespace ConecsIA.Domain.Entities;

/// <summary>Escaneo operativo de un QR en porteria. IdAutorizacion es nulo si el token no era valido. Solo insercion.</summary>
public class ValidacionAcceso : OrganizacionEntity
{
    public long IdValidacionAcceso { get; set; }
    public int? IdAutorizacion { get; set; }
    public int IdUsuario { get; set; }
    public int? IdSede { get; set; }
    public int? IdPuntoAcceso { get; set; }
    /// <summary>Activo | Inactivo.</summary>
    public string Resultado { get; set; } = "";
    public string? Motivo { get; set; }
    public DateTime EscaneadoEn { get; set; }
    public string? Dispositivo { get; set; }
}
