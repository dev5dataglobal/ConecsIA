using System.Text.Json;
using ApiConecsia.Helpers;
using ConecsIA.Application.Interfaces;
using ConecsIA.Domain.Entities;
using ConecsIA.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ApiConecsia.Services;

public enum ResultadoRecuperacion { Ok, CorreoNoConfigurado, TokenInvalido, ContrasenaInvalida }

/// <summary>Estado de un enlace de recuperación al validarlo (al cargar el formulario y al enviar la nueva contraseña).</summary>
public enum EstadoEnlaceRecuperacion { Valido, Invalido, Vencido, Utilizado, Reemplazado }

/// <summary>
/// Restablecimiento de contraseña por correo. La solicitud responde igual exista o no la cuenta y el envío ocurre en
/// segundo plano (<see cref="ColaCorreoRecuperacion"/>); el token es de un solo uso, vence y solo se guarda su hash.
/// Restablecer cambia el sello de seguridad, lo que invalida los tokens de acceso y las sesiones renovables abiertas.
/// </summary>
public sealed class RecuperacionContrasenaService(
    ConecsiaDbContext db,
    IPasswordHasher<Usuario> passwordHasher,
    IEnviadorCorreo correo,
    ColaCorreoRecuperacion cola,
    IOptions<SesionOptions> opciones,
    IWebHostEnvironment entorno,
    IHttpContextAccessor httpContextAccessor,
    ILogger<RecuperacionContrasenaService> logger)
{
    private readonly SesionOptions _opciones = opciones.Value;

    /// <summary>Correo y URL pública configurados; fuera de Development la URL debe ser HTTPS.</summary>
    private bool Disponible =>
        correo.Configurado
        && Uri.TryCreate(_opciones.UrlFrontend, UriKind.Absolute, out var url)
        && (url.Scheme == Uri.UriSchemeHttps || (entorno.IsDevelopment() && url.Scheme == Uri.UriSchemeHttp));

    public async Task<ResultadoRecuperacion> SolicitarAsync(string correoIngresado, CancellationToken ct)
    {
        // Se comprueba antes de buscar la cuenta: la respuesta no depende de que el correo exista.
        if (!Disponible)
        {
            logger.LogWarning("Solicitud de recuperación de contraseña rechazada: el envío de correo o Sesion:UrlFrontend (HTTPS fuera de Development) no están configurados.");
            return ResultadoRecuperacion.CorreoNoConfigurado;
        }

        var normalizado = correoIngresado.Trim().ToUpperInvariant();
        var usuario = await db.Usuarios.IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.CorreoNormalizado == normalizado && x.Activo, ct);
        if (usuario is null) return ResultadoRecuperacion.Ok;

        var ahora = DateTime.UtcNow;
        // Límite por cuenta: frena el envío masivo de correos a un mismo buzón aunque cambie la IP. Responde igual.
        var desde = ahora.AddMinutes(-Math.Max(1, _opciones.VentanaSolicitudesRecuperacionMinutos));
        var recientes = await db.RecuperacionesContrasena.CountAsync(x => x.IdUsuario == usuario.IdUsuario && x.CreadoEn > desde, ct);
        if (recientes >= Math.Max(1, _opciones.MaximoSolicitudesRecuperacionPorUsuario))
        {
            logger.LogWarning("Solicitud de recuperación ignorada: el usuario {IdUsuario} superó el límite de solicitudes.", usuario.IdUsuario);
            Auditar(usuario.IdUsuario, "SolicitarRecuperacionContrasena", "Limitado");
            await db.SaveChangesAsync(ct);
            return ResultadoRecuperacion.Ok;
        }

        await using (var transaccion = await db.Database.BeginTransactionAsync(ct))
        {
            // Un enlace nuevo anula los pendientes: solo el último sirve.
            await AnularPendientesAsync(usuario.IdUsuario, ahora, ct);
            var token = TokensSeguros.Generar();
            db.RecuperacionesContrasena.Add(new RecuperacionContrasena
            {
                IdUsuario = usuario.IdUsuario,
                TokenHash = TokensSeguros.Hash(token),
                CreadoEn = ahora,
                ExpiraEn = ahora.AddMinutes(_opciones.MinutosRecuperacion),
                Estado = RecuperacionContrasena.EstadoPendiente,
            });
            Auditar(usuario.IdUsuario, "SolicitarRecuperacionContrasena", "Exitoso");
            await db.SaveChangesAsync(ct);
            await transaccion.CommitAsync(ct);

            var mensaje = await ConstruirCorreoAsync(usuario, token, ct);
            if (!cola.Encolar(new ColaCorreoRecuperacion.Trabajo(usuario.IdUsuario, mensaje)))
                logger.LogError("Cola de correo de recuperación llena: no se envió el enlace al usuario {IdUsuario}.", usuario.IdUsuario);
        }
        return ResultadoRecuperacion.Ok;
    }

    /// <summary>Valida el enlace sin consumirlo (al abrir el formulario y antes de restablecer).</summary>
    public async Task<EstadoEnlaceRecuperacion> ValidarAsync(string token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token)) return EstadoEnlaceRecuperacion.Invalido;
        var hash = TokensSeguros.Hash(token.Trim());
        var solicitud = await db.RecuperacionesContrasena.AsNoTracking().SingleOrDefaultAsync(x => x.TokenHash == hash, ct);
        if (solicitud is null) return EstadoEnlaceRecuperacion.Invalido;
        var activo = await db.Usuarios.IgnoreQueryFilters().AnyAsync(x => x.IdUsuario == solicitud.IdUsuario && x.Activo, ct);
        return activo ? Clasificar(solicitud, DateTime.UtcNow) : EstadoEnlaceRecuperacion.Invalido;
    }

    public async Task<(ResultadoRecuperacion Resultado, EstadoEnlaceRecuperacion Enlace)> RestablecerAsync(
        string token, string nuevaContrasena, CancellationToken ct)
    {
        // El enlace se valida antes que la contraseña: con un enlace vencido no tiene sentido pedir corregirla.
        var estado = await ValidarAsync(token, ct);
        if (estado != EstadoEnlaceRecuperacion.Valido) return (ResultadoRecuperacion.TokenInvalido, estado);
        if (!PoliticaContrasena.Cumple(nuevaContrasena)) return (ResultadoRecuperacion.ContrasenaInvalida, estado);

        var ahora = DateTime.UtcNow;
        var hash = TokensSeguros.Hash(token.Trim());
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);

        // Consumo condicional: dos envíos simultáneos del mismo enlace no pueden usarlo dos veces.
        var consumidos = await db.RecuperacionesContrasena
            .Where(x => x.TokenHash == hash && x.Estado == RecuperacionContrasena.EstadoPendiente && x.ExpiraEn > ahora)
            .ExecuteUpdateAsync(x => x
                .SetProperty(r => r.Estado, RecuperacionContrasena.EstadoUtilizada)
                .SetProperty(r => r.UsadoEn, ahora), ct);
        if (consumidos == 0)
        {
            await transaccion.RollbackAsync(ct);
            return (ResultadoRecuperacion.TokenInvalido, await ValidarAsync(token, ct));
        }

        var idUsuario = await db.RecuperacionesContrasena.Where(x => x.TokenHash == hash).Select(x => x.IdUsuario).SingleAsync(ct);
        var usuario = await db.Usuarios.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.IdUsuario == idUsuario && x.Activo, ct);
        if (usuario is null)
        {
            await transaccion.RollbackAsync(ct);
            return (ResultadoRecuperacion.TokenInvalido, EstadoEnlaceRecuperacion.Invalido);
        }

        // Mismo hash seguro que el inicio de sesión y el cambio desde el perfil (PasswordHasher de ASP.NET Identity).
        usuario.PasswordHash = passwordHasher.HashPassword(usuario, nuevaContrasena);
        usuario.SelloSeguridad = Guid.NewGuid().ToString("N");
        usuario.IntentosFallidos = 0;
        usuario.BloqueadoHasta = null;
        await AnularPendientesAsync(usuario.IdUsuario, ahora, ct);
        await db.SesionesRefresco
            .Where(x => x.IdUsuario == usuario.IdUsuario && x.RevocadoEn == null)
            .ExecuteUpdateAsync(x => x.SetProperty(s => s.RevocadoEn, ahora), ct);
        Auditar(usuario.IdUsuario, "RestablecerContrasena", "Exitoso");
        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);
        return (ResultadoRecuperacion.Ok, EstadoEnlaceRecuperacion.Valido);
    }

    private static EstadoEnlaceRecuperacion Clasificar(RecuperacionContrasena solicitud, DateTime ahora) => solicitud.Estado switch
    {
        RecuperacionContrasena.EstadoUtilizada => EstadoEnlaceRecuperacion.Utilizado,
        RecuperacionContrasena.EstadoAnulada => EstadoEnlaceRecuperacion.Reemplazado,
        _ when solicitud.ExpiraEn <= ahora => EstadoEnlaceRecuperacion.Vencido,
        _ => EstadoEnlaceRecuperacion.Valido,
    };

    private Task<int> AnularPendientesAsync(int idUsuario, DateTime ahora, CancellationToken ct) =>
        db.RecuperacionesContrasena
            .Where(x => x.IdUsuario == idUsuario && x.Estado == RecuperacionContrasena.EstadoPendiente)
            .ExecuteUpdateAsync(x => x
                .SetProperty(r => r.Estado, RecuperacionContrasena.EstadoAnulada)
                .SetProperty(r => r.AnuladaEn, ahora), ct);

    private async Task<MensajeCorreo> ConstruirCorreoAsync(Usuario usuario, string token, CancellationToken ct)
    {
        // Nombre para el saludo: la persona vinculada a alguna membresía del usuario (si existe).
        var nombre = await db.MembresiasOrganizacion.IgnoreQueryFilters()
            .Where(m => m.IdUsuario == usuario.IdUsuario && m.IdPersona != null)
            .OrderBy(m => m.CreadoEn)
            .Join(db.Personas.IgnoreQueryFilters(), m => m.IdPersona, p => (int?)p.IdPersona, (m, p) => p.Nombres)
            .FirstOrDefaultAsync(ct);

        var enlace = $"{_opciones.UrlFrontend.TrimEnd('/')}/restablecer-contrasena#token={Uri.EscapeDataString(token)}";
        const string asunto = "Recuperación de contraseña";
        var modelo = new Dictionary<string, object?>
        {
            ["asunto"] = asunto,
            ["nombre"] = string.IsNullOrWhiteSpace(nombre) ? null : nombre.Trim(),
            ["enlace"] = enlace,
            ["minutos"] = _opciones.MinutosRecuperacion,
            ["anio"] = DateTime.UtcNow.Year,
        };
        return new MensajeCorreo(
            usuario.Correo, asunto,
            PlantillasCorreo.Renderizar("RecuperacionContrasena.txt.scriban", modelo),
            PlantillasCorreo.Renderizar("RecuperacionContrasena.html.scriban", modelo));
    }

    private void Auditar(int idUsuario, string accion, string resultado)
    {
        var http = httpContextAccessor.HttpContext;
        db.Auditorias.Add(new Auditoria
        {
            TipoActor = "Usuario",
            IdUsuario = idUsuario,
            Accion = accion,
            Entidad = "Usuario",
            IdRegistro = idUsuario.ToString(),
            Resultado = resultado,
            ValorNuevo = JsonSerializer.Serialize(new { canal = "correo" }),
            DireccionIp = http?.Connection.RemoteIpAddress?.ToString(),
            IdCorrelacion = http?.TraceIdentifier,
            OcurridoEn = DateTime.UtcNow,
        });
    }
}
