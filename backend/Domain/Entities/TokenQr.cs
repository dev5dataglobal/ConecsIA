namespace ConecsIA.Domain.Entities;

/// <summary>
/// Credencial QR de un registro de acceso (ADR-010, propuesta). Solo se guarda el hash SHA-256 del token firmado.
/// Un solo token activo por registro: emitir uno nuevo revoca los anteriores.
/// </summary>
public class TokenQr : OrganizacionEntity
{
    public int IdToken { get; set; }
    public int IdAutorizacion { get; set; }
    public string HashSha256 { get; set; } = "";
    public string Estado { get; set; } = "Activo";
    public DateTime EmitidoEn { get; set; }
    public DateTime? ExpiraEn { get; set; }
    public DateTime? RevocadoEn { get; set; }
    public Guid Jti { get; set; }
    /// <summary>Reemplazado | AccesoRevocado | AccesoCancelado | Manual.</summary>
    public string? MotivoRevocacion { get; set; }
}
