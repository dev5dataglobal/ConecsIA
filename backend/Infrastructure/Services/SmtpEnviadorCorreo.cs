using ConecsIA.Application.Interfaces;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace ConecsIA.Infrastructure.Services;

/// <summary>Sección de configuración «Correo». Sin Host ni Remitente el envío se considera no configurado.</summary>
public sealed class CorreoOptions
{
    public string Host { get; set; } = string.Empty;
    public int Puerto { get; set; } = 587;
    public bool UsarSsl { get; set; } = true;
    public string? Usuario { get; set; }
    public string? Contrasena { get; set; }
    public string Remitente { get; set; } = string.Empty;
    public string NombreRemitente { get; set; } = "ConecsIA";
}

/// <summary>Implementación SMTP con MailKit. Otros proveedores (SendGrid, Amazon SES) se agregan como otra <see cref="IEnviadorCorreo"/>.</summary>
public sealed class SmtpEnviadorCorreo(IOptions<CorreoOptions> opciones) : IEnviadorCorreo
{
    private readonly CorreoOptions _opciones = opciones.Value;

    public bool Configurado => !string.IsNullOrWhiteSpace(_opciones.Host) && !string.IsNullOrWhiteSpace(_opciones.Remitente);

    public Task EnviarAsync(string destinatario, string asunto, string cuerpoTexto, string cuerpoHtml, CancellationToken cancellationToken = default) =>
        EnviarAsync(new MensajeCorreo(destinatario, asunto, cuerpoTexto, cuerpoHtml), cancellationToken);

    public async Task EnviarAsync(MensajeCorreo mensaje, CancellationToken cancellationToken = default) =>
        await EnviarConRespuestaAsync(mensaje, cancellationToken);

    /// <summary>Envía y devuelve la respuesta del servidor SMTP (p. ej. «250 2.0.0 OK id=...») para la trazabilidad.</summary>
    public async Task<string?> EnviarConRespuestaAsync(MensajeCorreo mensaje, CancellationToken cancellationToken = default)
    {
        if (!Configurado) throw new InvalidOperationException("El envío de correo no está configurado (sección «Correo»).");

        var mime = new MimeMessage();
        // Con dirección propia de la organización se usa solo si el servidor la acepta; si no, rige la del servidor.
        mime.From.Add(new MailboxAddress(
            string.IsNullOrWhiteSpace(mensaje.RemitenteNombre) ? _opciones.NombreRemitente : mensaje.RemitenteNombre,
            string.IsNullOrWhiteSpace(mensaje.RemitenteCorreo) ? _opciones.Remitente : mensaje.RemitenteCorreo));
        mime.To.Add(MailboxAddress.Parse(mensaje.Destinatario));
        mime.Subject = mensaje.Asunto;

        var cuerpo = new BodyBuilder { TextBody = mensaje.CuerpoTexto, HtmlBody = mensaje.CuerpoHtml };
        foreach (var imagen in mensaje.Imagenes ?? [])
        {
            var recurso = cuerpo.LinkedResources.Add(imagen.ContentId, imagen.Contenido, ContentType.Parse(imagen.TipoContenido));
            recurso.ContentId = imagen.ContentId;
            recurso.ContentDisposition = new ContentDisposition(ContentDisposition.Inline);
        }
        mime.Body = cuerpo.ToMessageBody();

        using var cliente = new SmtpClient();
        var seguridad = !_opciones.UsarSsl ? SecureSocketOptions.None
            : _opciones.Puerto == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
        await cliente.ConnectAsync(_opciones.Host, _opciones.Puerto, seguridad, cancellationToken);
        if (!string.IsNullOrWhiteSpace(_opciones.Usuario))
            await cliente.AuthenticateAsync(_opciones.Usuario, _opciones.Contrasena ?? string.Empty, cancellationToken);
        var respuesta = await cliente.SendAsync(mime, cancellationToken);
        await cliente.DisconnectAsync(true, cancellationToken);
        return respuesta;
    }
}
