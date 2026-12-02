namespace ApiConecsia.Helpers;

/// <summary>
/// Sección «Sesion». La vigencia máxima sigue la política aprobada en ADR-006 (D-03c: 8 h); «Recordarme» solo decide
/// si la cookie sobrevive al cierre del navegador dentro de esa vigencia. Ampliarla requiere resolver D-29.
/// </summary>
public sealed class SesionOptions
{
    public const string Cookie = "conecsia_sesion";
    public const string RutaCookie = "/api/auth";

    /// <summary>Vigencia absoluta de una sesión desde el inicio de sesión (con o sin «Recordarme»).</summary>
    public int HorasMaximasSesion { get; set; } = 8;

    /// <summary>Vigencia del enlace de restablecimiento de contraseña.</summary>
    public int MinutosRecuperacion { get; set; } = 30;

    /// <summary>
    /// URL pública de la SPA para construir el enlace de recuperación (p. ej. https://app.conecsia.co).
    /// Fuera de Development debe ser HTTPS; si no, la recuperación se considera no configurada (503).
    /// </summary>
    public string UrlFrontend { get; set; } = string.Empty;

    /// <summary>Solicitudes de recuperación que se atienden por cuenta dentro de la ventana; las demás responden igual pero no envían correo.</summary>
    public int MaximoSolicitudesRecuperacionPorUsuario { get; set; } = 3;

    /// <summary>Ventana del límite por cuenta, en minutos.</summary>
    public int VentanaSolicitudesRecuperacionMinutos { get; set; } = 60;

    /// <summary>Solicitudes de recuperación por dirección IP dentro de <see cref="VentanaLimitePorIpMinutos"/> (política «recuperacion»).</summary>
    public int LimiteRecuperacionPorIp { get; set; } = 5;

    /// <summary>Validaciones de enlace y restablecimientos por dirección IP dentro de la ventana (política «restablecimiento»).</summary>
    public int LimiteRestablecimientoPorIp { get; set; } = 20;

    /// <summary>Ventana de los límites por IP, en minutos.</summary>
    public int VentanaLimitePorIpMinutos { get; set; } = 15;
}
