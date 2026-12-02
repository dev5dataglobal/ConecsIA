namespace ConecsIA.Domain.Entities;

/// <summary>
/// Solicitud de restablecimiento de contraseña: token de un solo uso (se guarda solo su hash SHA-256) con vencimiento.
/// El vencimiento no se persiste como estado: una solicitud «Pendiente» con <see cref="ExpiraEn"/> pasado está vencida.
/// </summary>
public class RecuperacionContrasena
{
    public const string EstadoPendiente = "Pendiente";
    public const string EstadoUtilizada = "Utilizada";
    public const string EstadoAnulada = "Anulada";

    public long IdRecuperacionContrasena { get; set; }
    public int IdUsuario { get; set; }
    public string TokenHash { get; set; } = "";
    public DateTime CreadoEn { get; set; }
    public DateTime ExpiraEn { get; set; }
    /// <summary>Instante en que el token se consumió para cambiar la contraseña (solo estado Utilizada).</summary>
    public DateTime? UsadoEn { get; set; }
    /// <summary>Pendiente · Utilizada · Anulada (reemplazada por una solicitud más reciente o por un restablecimiento).</summary>
    public string Estado { get; set; } = EstadoPendiente;
    public DateTime? AnuladaEn { get; set; }
}
