using ApiConecsia.Helpers;
using Microsoft.Extensions.Options;

namespace ApiConecsia.Services;

/// <summary>
/// Enlaces públicos hacia la SPA (carnet digital) armados con la dirección base del entorno: <c>Sesion:UrlFrontend</c>
/// (variable <c>Sesion__UrlFrontend</c>). Nunca se arman con el host de la petición ni con direcciones fijas: así el mismo
/// código sirve en desarrollo (Docker, Vite) y en producción con su dominio.
/// </summary>
public sealed class EnlacesPublicos(IOptions<SesionOptions> sesion)
{
    /// <summary>Ruta de la SPA que muestra el carnet de un token (debe coincidir con la ruta del frontend y con nginx).</summary>
    public const string RutaCarnet = "/acceso/v/";

    /// <summary>Ruta pública de la invitación (RF-12). Bajo /acceso/ para heredar en nginx no-referrer y no-store.</summary>
    public const string RutaInvitacion = "/acceso/invitacion/";

    /// <summary>Token reservado para el enlace de la vista previa de la marca: nunca es un token firmado válido.</summary>
    public const string TokenVistaPrevia = "vista-previa";

    /// <summary>Dirección base configurada, sin barra final; null si no está configurada.</summary>
    public string? UrlBase => sesion.Value.UrlFrontend.Trim().TrimEnd('/') is { Length: > 0 } url ? url : null;

    /// <summary>Enlace al carnet de un token. Lanza si la dirección base no está configurada (el correo no puede salir sin enlace).</summary>
    public string Carnet(string token) =>
        (UrlBase ?? throw new InvalidOperationException("Sesion:UrlFrontend no está configurada: no se puede armar el enlace del carnet."))
        + RutaCarnet + Uri.EscapeDataString(token);

    /// <summary>Enlace de confirmación de una invitación (token opaco, nunca identificadores internos).</summary>
    public string Invitacion(string token) =>
        (UrlBase ?? throw new InvalidOperationException("Sesion:UrlFrontend no está configurada: no se puede armar el enlace de la invitación."))
        + RutaInvitacion + Uri.EscapeDataString(token);

    /// <summary>Enlace interno (requiere sesión) al registro de acceso en Control de accesos; null sin dirección base.</summary>
    public string? Registro(int idAutorizacion) => UrlBase is null ? null : $"{UrlBase}/control-accesos?registro={idAutorizacion}";
}
