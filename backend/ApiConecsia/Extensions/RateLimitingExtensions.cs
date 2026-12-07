using System.Net;
using System.Threading.RateLimiting;
using ApiConecsia.Helpers;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace ApiConecsia.Extensions;

public static class RateLimitingExtensions
{
    /// <summary>Solicitud de recuperación de contraseña: Sesion:LimiteRecuperacionPorIp (5) por IP cada Sesion:VentanaLimitePorIpMinutos (15), además del límite global.</summary>
    public const string PoliticaRecuperacion = "recuperacion";

    /// <summary>Validar el enlace y restablecer la contraseña: Sesion:LimiteRestablecimientoPorIp (20) por IP en la misma ventana.</summary>
    public const string PoliticaRestablecimiento = "restablecimiento";

    /// <summary>Formulario público de contacto: 5 envíos por IP cada hora (además del límite global).</summary>
    public const string PoliticaContacto = "contacto";

    /// <summary>Carnet digital público (lectura del QR): 30 consultas por IP por minuto, además del límite global.</summary>
    public const string PoliticaCarnet = "carnet";

    /// <summary>Invitación pública (RF-12): 20 consultas o respuestas por IP por minuto, además del límite global.</summary>
    public const string PoliticaInvitacion = "invitacion";

    public static IServiceCollection AddGlobalRateLimiting(
        this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(
                httpContext =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = 60,
                            Window = TimeSpan.FromMinutes(1),
                            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                            QueueLimit = 0
                        }));

            options.AddPolicy(PoliticaRecuperacion, httpContext => LimitePorIpRecuperacion(httpContext, o => o.LimiteRecuperacionPorIp));
            options.AddPolicy(PoliticaRestablecimiento, httpContext => LimitePorIpRecuperacion(httpContext, o => o.LimiteRestablecimientoPorIp));

            options.AddPolicy(PoliticaContacto, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 5,
                        Window = TimeSpan.FromHours(1),
                        QueueLimit = 0
                    }));

            options.AddPolicy(PoliticaInvitacion, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 20,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    }));

            options.AddPolicy(PoliticaCarnet, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 30,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    }));

            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        });

        return services;
    }

    /// <summary>Límite configurable (sección «Sesion»): se lee al crear la partición de cada IP.</summary>
    private static RateLimitPartition<string> LimitePorIpRecuperacion(HttpContext httpContext, Func<SesionOptions, int> limite) =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ =>
            {
                var o = httpContext.RequestServices.GetRequiredService<IOptions<SesionOptions>>().Value;
                return new FixedWindowRateLimiterOptions
                {
                    PermitLimit = Math.Max(1, limite(o)),
                    Window = TimeSpan.FromMinutes(Math.Max(1, o.VentanaLimitePorIpMinutos)),
                    QueueLimit = 0
                };
            });
}
