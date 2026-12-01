namespace ConecsIA.Application.Interfaces;

/// <summary>Imagen incrustada en el HTML (se referencia con <c>cid:ContentId</c>).</summary>
public sealed record ImagenInline(string ContentId, byte[] Contenido, string TipoContenido);

/// <summary>Correo completo. Remitente nulo = el configurado en el servidor; el nombre puede personalizarse por organización.</summary>
public sealed record MensajeCorreo(
    string Destinatario, string Asunto, string CuerpoTexto, string CuerpoHtml,
    string? RemitenteNombre = null, string? RemitenteCorreo = null, IReadOnlyList<ImagenInline>? Imagenes = null);

/// <summary>Envío de correo transaccional. Si no hay servidor configurado, <see cref="Configurado"/> es false y no se envía nada.</summary>
public interface IEnviadorCorreo
{
    bool Configurado { get; }

    /// <summary>Envía el mensaje; lanza una excepción si el servidor lo rechaza o no está configurado.</summary>
    Task EnviarAsync(string destinatario, string asunto, string cuerpoTexto, string cuerpoHtml, CancellationToken cancellationToken = default);

    /// <summary>Envía un mensaje con imágenes inline y remitente opcional. Por defecto delega en la forma simple (sin imágenes).</summary>
    Task EnviarAsync(MensajeCorreo mensaje, CancellationToken cancellationToken = default) =>
        EnviarAsync(mensaje.Destinatario, mensaje.Asunto, mensaje.CuerpoTexto, mensaje.CuerpoHtml, cancellationToken);
}
