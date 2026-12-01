using ConecsIA.Application.DTOs;
using ConecsIA.Application.Interfaces;
using ConecsIA.Domain.Entities;
using ConecsIA.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ApiConecsia.Helpers;
using static ApiConecsia.Services.NotificadorAcceso;

namespace ApiConecsia.Services;

/// <summary>
/// Arma y envía el correo de un registro de acceso: carnet vigente, token QR nuevo (que revoca los anteriores), QR como imagen
/// inline (CID), enlace al carnet y marca de la organización. Lo invoca el proceso de fondo con la fila ya reclamada; si lanza,
/// el procesador reintenta con backoff. Cambia el estado de la notificación pero no guarda: guarda quien llama (así el token
/// nuevo solo queda persistido si el correo se envió).
/// </summary>
public sealed class EnvioAccesoService(
    ConecsiaDbContext db, CarnetService carnets, MarcaService marcas, CredencialesQrService credenciales, IEnviadorCorreo correo,
    AlmacenamientoArchivos archivos, IOptions<SesionOptions> sesion)
{
    private const int MaximoLogoBytes = 2 * 1024 * 1024;

    public async Task EnviarAsync(NotificacionAcceso notificacion, CancellationToken ct)
    {
        var org = notificacion.IdOrganizacion;
        var registro = await db.Autorizaciones.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(x => x.IdOrganizacion == org && x.IdAutorizacion == notificacion.IdAutorizacion, ct);
        if (registro is null) { Omitir(notificacion, "El registro de acceso ya no existe."); return; }
        var aviso = notificacion.Tipo == Revocado;
        if (!aviso && registro.Estado != ReglasAcceso.Aprobada) { Omitir(notificacion, "El acceso ya no está aprobado: no se envió el código QR."); return; }
        if (string.IsNullOrWhiteSpace(notificacion.Destino)) { Omitir(notificacion, "La persona no tiene un correo válido registrado."); return; }

        var marca = await marcas.ResolverAsync(org, ct);
        var resultado = await carnets.ConstruirAsync(registro, marca, ct);
        var carnet = resultado.Carnet;
        if (carnet.Nombre is null) { Omitir(notificacion, "La persona del acceso está inactiva."); return; }

        var organizacion = await db.Organizaciones.AsNoTracking().Where(x => x.IdOrganizacion == org)
            .Select(x => new { x.Correo, x.Telefono }).SingleAsync(ct);
        var contacto = string.Join(" · ", new[] { organizacion.Correo, organizacion.Telefono }.Where(x => !string.IsNullOrWhiteSpace(x)));

        var modelo = ArmarModelo(notificacion.Tipo, marca, carnet, contacto);
        var asunto = (string)modelo["asunto"]!;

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

        if (!aviso)
        {
            var baseUrl = sesion.Value.UrlFrontend.TrimEnd('/');
            if (baseUrl.Length == 0) throw new InvalidOperationException("Sesion:UrlFrontend no está configurada: no se puede armar el enlace del carnet.");
            var token = await credenciales.EmitirAsync(org, registro.IdAutorizacion, ct);
            var enlace = $"{baseUrl}/acceso/v/{token}";
            modelo["enlace"] = enlace;
            imagenes.Add(new ImagenInline("qr", GeneradorQr.Png(enlace), "image/png"));
        }

        var plantilla = aviso ? "AccesoRevocado" : "AccesoAprobado";
        await correo.EnviarAsync(new MensajeCorreo(
            notificacion.Destino!, asunto,
            PlantillasCorreo.Renderizar($"{plantilla}.txt.scriban", modelo), PlantillasCorreo.Renderizar($"{plantilla}.html.scriban", modelo),
            marca.RemitenteNombre ?? marca.Nombre, marca.RemitenteCorreo, imagenes), ct);

        notificacion.Estado = "Enviado";
        notificacion.EnviadoEn = DateTime.UtcNow;
        notificacion.UltimoError = null;
    }

    /// <summary>Datos que consumen las plantillas del correo (claves en snake_case). También los usa la vista previa de la marca.</summary>
    public static Dictionary<string, object?> ArmarModelo(string tipo, MarcaResuelta marca, CarnetDto carnet, string? contacto)
    {
        var aviso = tipo == Revocado;
        var titulo = tipo switch
        {
            Modificado => "Tu acceso fue actualizado", Revocado => "Tu acceso fue revocado", Reenvio => "Tu código de acceso", _ => "Tu acceso fue aprobado",
        };
        var vigencia = carnet.Vigencia ?? new VigenciaCarnetDto();
        return new Dictionary<string, object?>
        {
            ["asunto"] = $"{titulo} · {marca.Nombre}", ["titulo"] = titulo, ["color_primario"] = marca.ColorPrimario, ["color_secundario"] = marca.ColorSecundario,
            ["tiene_logo"] = false, ["organizacion"] = marca.Nombre, ["nombre"] = carnet.Nombre, ["tipo_persona"] = carnet.TipoPersona,
            ["documento"] = carnet.DocumentoEnmascarado, ["sede"] = carnet.Sede, ["etiqueta_destino"] = marca.EtiquetaDestino, ["destino"] = carnet.Destino,
            ["autorizador"] = carnet.Autorizador, ["modalidad"] = vigencia.Modalidad,
            ["desde"] = vigencia.Desde.ToString("dd/MM/yyyy"), ["hasta"] = vigencia.Hasta?.ToString("dd/MM/yyyy") ?? "sin fecha final",
            ["hora_inicio"] = vigencia.HoraInicio, ["hora_fin"] = vigencia.HoraFin,
            ["franjas"] = vigencia.Franjas.Select(f => $"{f.Dia}: {f.HoraInicio}–{f.HoraFin}").ToList(),
            ["zona_horaria"] = carnet.ZonaHoraria, ["contacto"] = string.IsNullOrWhiteSpace(contacto) ? null : contacto,
            ["bienvenida"] = aviso ? "te informamos que tu acceso fue revocado."
                : marca.Bienvenida is { Length: > 0 } b ? b : tipo == Modificado ? "las condiciones de tu acceso cambiaron; usa este nuevo código." : "te compartimos los datos de tu acceso.",
            ["instrucciones"] = marca.Instrucciones is { Length: > 0 } i ? i
                : "Muestra el código QR en la entrada. Si no se ve en tu correo, abre «Ver mi carnet de acceso». Lleva tu documento de identidad.",
            ["pie"] = marca.PiePagina is { Length: > 0 } p ? p : $"{marca.Nombre} · Control de accesos con ConecsIA",
            ["enlace"] = null,
        };
    }

    /// <summary>Motivo definitivo por el que no corresponde enviar: la notificación queda Fallida y el mensaje no se reintenta.</summary>
    private static void Omitir(NotificacionAcceso notificacion, string motivo)
    {
        notificacion.Estado = "Fallido";
        notificacion.UltimoError = motivo;
    }
}
