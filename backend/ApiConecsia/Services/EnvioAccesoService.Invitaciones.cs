using ApiConecsia.Helpers;
using ConecsIA.Application.Interfaces;
using ConecsIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Scriban.Runtime;
using static ApiConecsia.Services.ReglasInvitacion;

namespace ApiConecsia.Services;

/// <summary>
/// Correos de invitación (RF-12, ADR-037). Al visitante: invitación, reenvío y corrección (con enlace) y cancelación (sin enlace).
/// Al responsable y a quien registró: aceptada, rechazada, inconsistencia reportada y cancelada. El enlace lleva un token opaco
/// nuevo que se emite al enviar: el anterior deja de servir y el nuevo solo queda guardado si el correo salió (si falla, el
/// procesador descarta los cambios y reintenta). Misma plantilla para todos (<c>Invitacion.*.scriban</c>) con la marca de la sede.
/// </summary>
public sealed partial class EnvioAccesoService
{
    private async Task EnviarInvitacionAsync(NotificacionAcceso notificacion, CancellationToken ct)
    {
        var org = notificacion.IdOrganizacion;
        var registro = await db.Autorizaciones.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(x => x.IdOrganizacion == org && x.IdAutorizacion == notificacion.IdAutorizacion, ct);
        if (registro is null) { Omitir(notificacion, "El registro de acceso ya no existe."); return; }
        var invitacion = await invitaciones.BuscarAsync(org, registro.IdAutorizacion, ct);
        if (invitacion is null) { Omitir(notificacion, "El registro no tiene invitación."); return; }
        if (string.IsNullOrWhiteSpace(notificacion.Destino)) { Omitir(notificacion, "El destinatario no tiene un correo válido."); return; }

        var marca = await marcas.ResolverAsync(org, registro.IdSede, ct);
        var datos = await invitaciones.DatosAsync(registro, ct);
        var modelo = new Dictionary<string, object?>
        {
            ["color_primario"] = marca.ColorPrimario, ["color_secundario"] = marca.ColorSecundario, ["tiene_logo"] = false, ["organizacion"] = marca.Nombre,
            ["contacto"] = await ContactoAsync(org, ct) is { Length: > 0 } c ? c : null,
            ["pie"] = marca.PiePagina is { Length: > 0 } p ? p : $"{marca.Nombre} · Control de accesos con ConecsIA",
            ["enlace"] = null, ["boton"] = null, ["nota"] = null, ["detalle_titulo"] = null, ["detalle"] = new ScriptArray(),
        };
        var filas = new ScriptArray();
        foreach (var campo in Campos)
        {
            var valor = datos.Valor(campo);
            if (string.IsNullOrWhiteSpace(valor)) continue;
            var etiqueta = campo == CampoUnidad ? marca.EtiquetaDestino : campo == CampoUbicacion ? "Sede" : TextoCampo(campo);
            filas.Add(new ScriptObject { ["etiqueta"] = etiqueta, ["valor"] = valor });
        }
        modelo["filas"] = filas;

        var visitante = notificacion.RolDestinatario is null or RolVisitante;
        if (visitante && LlevaEnlace(notificacion.Tipo))
        {
            if (invitacion.Estado is not (PendienteEnvio or PendienteConfirmacion))
            { Omitir(notificacion, $"La invitación ya no espera respuesta ({Texto(invitacion.Estado).ToLowerInvariant()}): no se envió."); return; }
            if (registro.Estado is not (ReglasAcceso.Pendiente or ReglasAcceso.Aprobada))
            { Omitir(notificacion, $"El registro de acceso está {registro.Estado.ToLowerInvariant()}: no se envió la invitación."); return; }
            var zona = await db.Sedes.IgnoreQueryFilters().AsNoTracking().Where(x => x.IdOrganizacion == org && x.IdSede == registro.IdSede).Select(x => x.ZonaHoraria).SingleAsync(ct);
            var ahora = DateTime.UtcNow;
            if (ReglasAutorizacion.Vencio(registro, ReglasAutorizacion.HoraLocal(ahora, zona))) { Omitir(notificacion, "La visita ya venció: no se envió la invitación."); return; }
            if (enlaces.UrlBase is null) throw new InvalidOperationException("Sesion:UrlFrontend no está configurada: no se puede armar el enlace de la invitación.");

            var token = TokensSeguros.Generar();
            invitacion.TokenHash = TokensSeguros.Hash(token);
            invitacion.TokenExpiraEn = ExpiracionToken(registro, zona, ahora);
            invitacion.EnviadaEn = ahora;
            invitacion.Envios++;
            invitacion.CorreoDestino = notificacion.Destino;
            invitacion.DatosEnviados = await invitaciones.FotoAsync(registro, ct);
            invitacion.ActualizadoEn = ahora;
            if (invitacion.Estado == PendienteEnvio)
                invitaciones.Cambiar(invitacion, PendienteConfirmacion, ActorSistema, null, "Invitación enviada al visitante; esperando su respuesta.");
            else
                invitaciones.RegistrarTransicion(invitacion, invitacion.Estado, ActorSistema, null,
                    notificacion.Tipo == TipoCorregida ? "Invitación corregida enviada al visitante; enlace anterior invalidado." : "Invitación reenviada; enlace anterior invalidado.");
            modelo["enlace"] = enlaces.Invitacion(token);
            modelo["boton"] = "Consultar y responder la invitación";
        }
        else if (!visitante)
        {
            modelo["enlace"] = enlaces.Registro(registro.IdAutorizacion);
            modelo["boton"] = modelo["enlace"] is null ? null : "Ver la solicitud en ConecsIA";
            if (notificacion.Tipo == TipoInconsistencia)
            {
                var pendientes = await db.InvitacionesInconsistencias.IgnoreQueryFilters().AsNoTracking()
                    .Where(x => x.IdOrganizacion == org && x.IdInvitacion == invitacion.IdInvitacion && x.Estado == "Pendiente").OrderBy(x => x.IdInconsistencia).ToListAsync(ct);
                var detalle = new ScriptArray();
                foreach (var i in pendientes)
                    detalle.Add($"{TextoCampo(i.Campo)}: registrado «{i.ValorRegistrado}»{(string.IsNullOrWhiteSpace(i.ValorSugerido) ? "" : $" → indica «{i.ValorSugerido}»")}");
                var comentario = pendientes.Select(x => x.Comentario).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));
                if (comentario is not null) detalle.Add($"Comentario: {comentario}");
                modelo["detalle_titulo"] = "Datos reportados";
                modelo["detalle"] = detalle;
            }
            if (notificacion.Tipo == TipoRechazada && !string.IsNullOrWhiteSpace(invitacion.MotivoRechazo))
            {
                modelo["detalle_titulo"] = "Motivo indicado por el visitante";
                modelo["detalle"] = new ScriptArray { invitacion.MotivoRechazo };
            }
        }

        var (titulo, mensaje, nota) = Textos(notificacion.Tipo, visitante, datos.Nombre, marca.Nombre);
        modelo["asunto"] = $"{titulo} · {marca.Nombre}";
        modelo["titulo"] = titulo;
        modelo["mensaje"] = mensaje;
        modelo["nota"] = nota;

        var imagenes = new List<ImagenInline>();
        await AgregarLogoAsync(marca, imagenes, modelo, ct);
        await correo.EnviarAsync(new MensajeCorreo(
            notificacion.Destino!, (string)modelo["asunto"]!,
            PlantillasCorreo.Renderizar("Invitacion.txt.scriban", modelo), PlantillasCorreo.Renderizar("Invitacion.html.scriban", modelo),
            marca.RemitenteNombre ?? marca.Nombre, marca.RemitenteCorreo, imagenes), ct);

        notificacion.Estado = "Enviado";
        notificacion.EnviadoEn = DateTime.UtcNow;
        notificacion.UltimoError = null;
    }

    /// <summary>Título, mensaje y nota de cada correo. Sin datos sensibles: el detalle va en las filas.</summary>
    private static (string Titulo, string Mensaje, string? Nota) Textos(string tipo, bool visitante, string nombre, string organizacion) => (tipo, visitante) switch
    {
        (TipoInvitacion, true) => ("Tienes una invitación", $"Hola {nombre}, {organizacion} te invita a una visita. Revisa los datos y confirma si asistirás.",
            "Al aceptar, recibirás tu código QR de ingreso cuando la visita esté aprobada. El enlace es personal: no lo compartas."),
        (TipoReenvio, true) => ("Te recordamos tu invitación", $"Hola {nombre}, te reenviamos la invitación de {organizacion}. Los enlaces anteriores ya no funcionan.",
            "El enlace es personal: no lo compartas."),
        (TipoCorregida, true) => ("Corregimos los datos de tu invitación", $"Hola {nombre}, actualizamos la información que reportaste. Revísala y confirma de nuevo.",
            "Los enlaces anteriores ya no funcionan."),
        (TipoCancelada, true) => ("Tu invitación fue cancelada", $"Hola {nombre}, {organizacion} canceló la visita. El enlace y cualquier código recibido ya no son válidos.", null),
        (TipoAceptada, false) => ("Invitación aceptada", $"{nombre} aceptó la visita. El ingreso se valida en portería con su código y documento.", null),
        (TipoRechazada, false) => ("Invitación rechazada", $"{nombre} rechazó la visita. La invitación ya no habilita el ingreso.", null),
        (TipoInconsistencia, false) => ("Datos de la invitación por corregir", $"{nombre} reportó datos que no corresponden. Corrige la solicitud y reenvíala para que la confirme.",
            "Mientras haya inconsistencias pendientes la visita no se considera confirmada."),
        (TipoCancelada, false) => ("Invitación cancelada", $"La invitación de {nombre} quedó cancelada y ya no habilita el ingreso.", null),
        _ => ("Aviso de invitación", $"Hay novedades en la invitación de {nombre}.", null),
    };
}
