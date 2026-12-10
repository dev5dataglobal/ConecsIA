using ConecsIA.Application.Interfaces;
using ConecsIA.Domain.Entities;
using ConecsIA.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ApiConecsia.Services.Notificaciones;

/// <summary>Plantilla que se aplicará a un envío: la de la organización (versión actual) o la predeterminada del catálogo (versión 0).</summary>
public sealed record PlantillaAplicada(int? IdPlantilla, int Version, string Asunto, string Cuerpo);

/// <summary>
/// Envía un correo del motor (outbox <c>notificaciones.correo</c>). Toma el envío con una actualización condicional (Pendiente o
/// Reintentando → EnProceso): un mismo envío no sale dos veces aunque haya varias instancias. Si al enviarlo los eventos «por
/// gestionar» ya se gestionaron, se omite. Registra cada intento (resultado y respuesta del proveedor) y lanza ante un fallo
/// transitorio para que el outbox reintente con backoff; el último intento fallido deja el envío en Error.
/// </summary>
public sealed class EnvioNotificacionesService(
    ConecsiaDbContext db, ContextoEventos contextos, MarcaService marcas, AlmacenamientoArchivos archivos, EnlacesPublicos enlaces, IEnviadorCorreo correo)
{
    private const int MaximoLogoBytes = 2 * 1024 * 1024;
    private const int MaximoItems = 20;

    public async Task EnviarAsync(int org, long idEnvio, bool ultimoIntento, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        using var ambito = db.PermitirEscrituraEn([org]);
        var tomado = await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE public.envio_correo SET estado = 'EnProceso' WHERE id_organizacion = {org} AND id_envio = {idEnvio} AND estado IN ('Pendiente', 'Reintentando')", ct);
        if (tomado == 0) return; // ya enviado, omitido, en manos de otro proceso o en Error a la espera de reintento manual
        var envio = await db.EnviosCorreo.IgnoreQueryFilters().SingleAsync(x => x.IdOrganizacion == org && x.IdEnvio == idEnvio, ct);
        var inicio = DateTime.UtcNow;
        try
        {
            var mensaje = await ArmarAsync(envio, ct);
            if (mensaje.Omitir is { } motivo)
            {
                Finalizar(envio, EstadosEnvio.Omitido, inicio, null, motivo);
                db.Auditorias.Add(MotorNotificaciones.Auditoria(org, "OmitirCorreo", "EnvioCorreo", idEnvio.ToString(), new { motivo }, "Omitido"));
                await db.SaveChangesAsync(ct);
                return;
            }
            var respuesta = await correo.EnviarConRespuestaAsync(mensaje.Correo!, ct);
            envio.IdPlantilla = mensaje.Plantilla!.IdPlantilla;
            envio.VersionPlantilla = mensaje.Plantilla.Version;
            envio.Asunto = ContextoEventos.Recortar(mensaje.Correo!.Asunto, 200);
            envio.EnviadoEn = DateTime.UtcNow;
            Finalizar(envio, EstadosEnvio.Enviado, inicio, respuesta, null);
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            db.ChangeTracker.Clear();
            envio = await db.EnviosCorreo.IgnoreQueryFilters().SingleAsync(x => x.IdOrganizacion == org && x.IdEnvio == idEnvio, ct);
            var error = ContextoEventos.Recortar(ex.Message, 500);
            Finalizar(envio, ultimoIntento ? EstadosEnvio.Error : EstadosEnvio.Reintentando, inicio, null, error);
            await db.SaveChangesAsync(ct);
            throw;
        }
    }

    private void Finalizar(EnvioCorreo envio, string estado, DateTime inicio, string? respuesta, string? error)
    {
        envio.Intentos++;
        envio.Estado = estado;
        envio.UltimoError = error is null ? null : ContextoEventos.Recortar(error, 500);
        if (respuesta is not null) envio.RespuestaProveedor = ContextoEventos.Recortar(respuesta, 500);
        db.EnviosCorreoIntentos.Add(new EnvioCorreoIntento
        {
            IdOrganizacion = envio.IdOrganizacion, IdEnvio = envio.IdEnvio, Intento = envio.Intentos, IniciadoEn = inicio, FinalizadoEn = DateTime.UtcNow,
            Resultado = estado, RespuestaProveedor = respuesta is null ? null : ContextoEventos.Recortar(respuesta, 500), Error = envio.UltimoError,
        });
    }

    private sealed record Armado(MensajeCorreo? Correo, PlantillaAplicada? Plantilla, string? Omitir);

    private async Task<Armado> ArmarAsync(EnvioCorreo envio, CancellationToken ct)
    {
        var org = envio.IdOrganizacion;
        var ids = await db.NotificacionesEventos.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.IdOrganizacion == org && x.IdEnvio == envio.IdEnvio && x.Canal == "Correo").OrderBy(x => x.IdVinculo).Select(x => x.IdEvento).ToListAsync(ct);
        if (ids.Count == 0) return new(null, null, "El correo no tiene eventos asociados.");
        var eventos = await db.EventosNotificacion.IgnoreQueryFilters().AsNoTracking().Where(x => x.IdOrganizacion == org && ids.Contains(x.IdEvento)).ToListAsync(ct);
        var catalogo = await db.EventosCatalogo.AsNoTracking().SingleAsync(x => x.Codigo == envio.CodigoEvento, ct);
        var fila = await db.EventosConfiguracion.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.IdOrganizacion == org && x.CodigoEvento == envio.CodigoEvento, ct);
        var config = ConfiguracionEfectiva.Desde(catalogo, fila);
        if (!config.Activo || !config.Correo) return new(null, null, "El correo de este evento se desactivó antes del envío.");

        var contextosVigentes = new List<ContextoEvento>();
        foreach (var e in eventos.OrderBy(x => x.IdEvento))
        {
            var c = await contextos.CargarAsync(e, catalogo, ct);
            // Lo ya gestionado no se envía (incluidos los recordatorios); consultar una notificación no cuenta como gestión.
            if (CodigosEvento.EsPendienteDeGestion(e.CodigoEvento) && c.SigueSinGestionar == false) continue;
            contextosVigentes.Add(c);
        }
        if (contextosVigentes.Count == 0) return new(null, null, "Las solicitudes del correo ya fueron gestionadas.");

        var marca = await marcas.ResolverAsync(org, contextosVigentes[0].IdSede, ct);
        var plantilla = await PlantillaAsync(org, config, catalogo, ct);
        var principal = contextosVigentes[^1];
        string asunto;
        List<string> parrafos;
        var items = new List<string>();
        string? enlace;
        if (contextosVigentes.Count == 1)
        {
            var alerta = principal.Evento.IdAlerta;
            enlace = enlaces.UrlBase is null ? null : enlaces.UrlBase + (alerta is int a ? $"/alertas?alerta={a}" : ContextoEventos.Ruta(principal.Evento));
            var valores = ContextoEventos.Valores(principal, config.Prioridad, enlace);
            var (asuntoRender, faltanAsunto) = PlantillasNotificacion.Renderizar(plantilla.Asunto, valores);
            var (cuerpoRender, faltanCuerpo) = PlantillasNotificacion.Renderizar(plantilla.Cuerpo, valores);
            var faltantes = faltanAsunto.Concat(faltanCuerpo).Distinct().ToList();
            if (faltantes.Count > 0)
                return new(null, plantilla, $"Información incompleta: sin valor para {string.Join(", ", faltantes.Select(x => "{{" + x + "}}"))}. No se envió el correo.");
            asunto = asuntoRender;
            parrafos = Parrafos(cuerpoRender);
            // El enlace ya va en el botón; si la plantilla no lo usa igual se ofrece.
        }
        else
        {
            // Agrupado: un solo correo con la cantidad y cada evento identificado individualmente.
            enlace = enlaces.UrlBase is null ? null : enlaces.UrlBase + ContextoEventos.RutaGrupo(envio.CodigoEvento);
            asunto = $"{contextosVigentes.Count} eventos: {catalogo.Nombre} · {marca.Nombre}";
            parrafos = [$"Tienes {contextosVigentes.Count} eventos «{catalogo.Nombre}» en {marca.Nombre}.", "Ingresa al sistema para consultar y gestionar cada uno."];
            items = contextosVigentes.Take(MaximoItems).Select(c => $"{c.Local(c.Evento.OcurridoEn):dd/MM/yyyy HH:mm} · {ContextoEventos.Describir(c)}").ToList();
            if (contextosVigentes.Count > MaximoItems) items.Add($"… y {contextosVigentes.Count - MaximoItems} más.");
        }
        if (envio.EsRecordatorio) asunto = "Recordatorio: " + asunto;
        asunto = ContextoEventos.Recortar(asunto.Replace('\r', ' ').Replace('\n', ' '), 200);

        var modelo = new Dictionary<string, object?>
        {
            ["asunto"] = asunto, ["organizacion"] = marca.Nombre, ["color_primario"] = marca.ColorPrimario, ["color_secundario"] = marca.ColorSecundario,
            ["tiene_logo"] = false, ["evento"] = catalogo.Nombre, ["prioridad"] = ContextoEventos.TextoPrioridad(config.Prioridad), ["parrafos"] = parrafos,
            ["items"] = items, ["tiene_items"] = items.Count > 0, ["enlace"] = enlace,
            ["pie"] = marca.PiePagina is { Length: > 0 } p ? p : $"{marca.Nombre} · Control de accesos con ConecsIA",
        };
        var imagenes = new List<ImagenInline>();
        if (marca.IdArchivoLogo is Guid idLogo && await archivos.AbrirAsync(idLogo, ct) is { } logo)
        {
            await using var flujo = logo.Contenido;
            if (logo.Archivo.TamanoBytes <= MaximoLogoBytes)
            {
                using var memoria = new MemoryStream();
                await flujo.CopyToAsync(memoria, ct);
                imagenes.Add(new ImagenInline("logo", memoria.ToArray(), logo.Archivo.TipoContenido));
                modelo["tiene_logo"] = true;
            }
        }
        var mensaje = new MensajeCorreo(envio.Destino, asunto,
            PlantillasCorreo.Renderizar("Notificacion.txt.scriban", modelo), PlantillasCorreo.Renderizar("Notificacion.html.scriban", modelo),
            marca.RemitenteNombre ?? marca.Nombre, marca.RemitenteCorreo, imagenes);
        return new(mensaje, contextosVigentes.Count == 1 ? plantilla : new PlantillaAplicada(null, 0, asunto, "(correo agrupado)"), null);
    }

    /// <summary>Plantilla activa asociada en la configuración (mismo evento y organización) o la predeterminada del catálogo.</summary>
    public async Task<PlantillaAplicada> PlantillaAsync(int org, ConfiguracionEfectiva config, EventoCatalogo catalogo, CancellationToken ct)
    {
        if (config.IdPlantilla is int id)
        {
            var p = await db.PlantillasNotificacion.IgnoreQueryFilters().AsNoTracking()
                .SingleOrDefaultAsync(x => x.IdOrganizacion == org && x.IdPlantilla == id && x.Activo && x.Evento == catalogo.Codigo, ct);
            if (p is not null) return new(p.IdPlantilla, p.VersionActual, p.Asunto, p.Cuerpo);
        }
        return new(null, 0, catalogo.AsuntoDefecto, catalogo.CuerpoDefecto);
    }

    public static List<string> Parrafos(string texto) =>
        texto.Replace("\r\n", "\n").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
}
