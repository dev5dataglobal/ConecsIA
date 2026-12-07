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
    MarcaService marcas,
    AlmacenamientoArchivos archivos,
    ILogger<RecuperacionContrasenaService> logger)
{
    private readonly SesionOptions _opciones = opciones.Value;

    /// <summary>
    /// Correo y URL pública configurados. Fuera de Development la URL debe ser HTTPS y no puede ser una dirección local
    /// (localhost, 127.0.0.0/8, ::1): el enlace del correo siempre usa el dominio configurado (Sesion:UrlFrontend), nunca el
    /// host de la petición.
    /// </summary>
    private bool Disponible =>
        correo.Configurado
        && Uri.TryCreate(_opciones.UrlFrontend, UriKind.Absolute, out var url)
        && (entorno.IsDevelopment() ? url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp : url.Scheme == Uri.UriSchemeHttps && !EsLocal(url));

    /// <summary>Host de bucle local: un enlace así solo funciona en el equipo de quien lo abre.</summary>
    public static bool EsLocal(Uri url) =>
        url.IsLoopback || url.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || url.Host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
        || url.Host is "0.0.0.0" or "[::]";

    public async Task<ResultadoRecuperacion> SolicitarAsync(string correoIngresado, CancellationToken ct)
    {
        // Se comprueba antes de buscar la cuenta: la respuesta no depende de que el correo exista.
        if (!Disponible)
        {
            logger.LogWarning("Solicitud de recuperación de contraseña rechazada: el envío de correo o Sesion:UrlFrontend (HTTPS y no local fuera de Development) no están configurados.");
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

    /// <summary>
    /// Correo de restablecimiento con la identidad institucional: la marca general (Marca y correo) de la organización de la
    /// primera membresía activa del usuario (logo inline <c>cid:logo</c>, colores, nombre, pie y remitente); sin organización,
    /// la de ConecsIA. El enlace sale de Sesion:UrlFrontend y el token va en el fragmento (#), que el navegador no envía al servidor.
    /// </summary>
    private async Task<MensajeCorreo> ConstruirCorreoAsync(Usuario usuario, string token, CancellationToken ct)
    {
        var membresia = await db.MembresiasOrganizacion.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.IdUsuario == usuario.IdUsuario && (m.Estado == "Activa" || m.Estado == "Aceptada"))
            .OrderBy(m => m.CreadoEn)
            .Select(m => new { m.IdOrganizacion, m.IdPersona })
            .FirstOrDefaultAsync(ct);
        // Nombre para el saludo: la persona vinculada a alguna membresía del usuario (si existe).
        var nombre = await db.MembresiasOrganizacion.IgnoreQueryFilters()
            .Where(m => m.IdUsuario == usuario.IdUsuario && m.IdPersona != null)
            .OrderBy(m => m.CreadoEn)
            .Join(db.Personas.IgnoreQueryFilters(), m => m.IdPersona, p => (int?)p.IdPersona, (m, p) => p.Nombres)
            .FirstOrDefaultAsync(ct);

        var marca = membresia is null ? MarcaResuelta.ConecsIA : await marcas.ResolverAsync(membresia.IdOrganizacion, ct);
        var imagenes = new List<ImagenInline>();
        if (marca.IdArchivoLogo is Guid idLogo && await archivos.AbrirAsync(idLogo, ct) is { } logo)
        {
            await using var flujo = logo.Contenido;
            if (logo.Archivo.TamanoBytes <= AlmacenamientoArchivos.TamanoMaximoImagen)
            {
                using var memoria = new MemoryStream();
                await flujo.CopyToAsync(memoria, ct);
                imagenes.Add(new ImagenInline("logo", memoria.ToArray(), logo.Archivo.TipoContenido));
            }
        }
        string? contacto = null;
        if (membresia is not null)
        {
            var org = await db.Organizaciones.AsNoTracking().Where(x => x.IdOrganizacion == membresia.IdOrganizacion)
                .Select(x => new { x.Correo, x.Telefono }).SingleOrDefaultAsync(ct);
            contacto = org is null ? null : string.Join(" · ", new[] { org.Correo, org.Telefono }.Where(x => !string.IsNullOrWhiteSpace(x)));
        }

        var enlace = $"{_opciones.UrlFrontend.TrimEnd('/')}/restablecer-contrasena#token={Uri.EscapeDataString(token)}";
        var asunto = $"Restablece tu contraseña · {marca.Nombre}";
        var minutos = _opciones.MinutosRecuperacion;
        var modelo = new Dictionary<string, object?>
        {
            ["asunto"] = asunto,
            ["nombre"] = string.IsNullOrWhiteSpace(nombre) ? null : nombre.Trim(),
            ["enlace"] = enlace,
            ["minutos"] = minutos,
            ["vigencia"] = minutos % 60 == 0 && minutos >= 60 ? (minutos == 60 ? "1 hora" : $"{minutos / 60} horas") : $"{minutos} minutos",
            ["correo"] = usuario.Correo,
            ["organizacion"] = marca.Nombre,
            ["color_primario"] = marca.ColorPrimario,
            ["color_secundario"] = marca.ColorSecundario,
            ["tiene_logo"] = imagenes.Count > 0,
            ["pie"] = marca.PiePagina ?? $"{marca.Nombre} · Control de accesos",
            ["contacto"] = string.IsNullOrWhiteSpace(contacto) ? null : contacto,
            ["anio"] = DateTime.UtcNow.Year,
        };
        return new MensajeCorreo(
            usuario.Correo, asunto,
            PlantillasCorreo.Renderizar("RecuperacionContrasena.txt.scriban", modelo),
            PlantillasCorreo.Renderizar("RecuperacionContrasena.html.scriban", modelo),
            marca.RemitenteNombre ?? marca.Nombre, marca.RemitenteCorreo, imagenes);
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
