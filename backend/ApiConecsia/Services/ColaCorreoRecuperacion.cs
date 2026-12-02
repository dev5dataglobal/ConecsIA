using System.Threading.Channels;
using ConecsIA.Application.Interfaces;

namespace ApiConecsia.Services;

/// <summary>
/// Cola en memoria del correo de recuperación. La solicitud HTTP solo encola y responde: así el tiempo de respuesta no
/// depende de que la cuenta exista ni de la latencia del servidor SMTP (evita enumerar cuentas por tiempo).
/// El mensaje contiene el enlace con el token en claro, por eso no se guarda en el outbox de base de datos;
/// si la API se reinicia antes de enviarlo, el usuario solicita otro enlace.
/// </summary>
public sealed class ColaCorreoRecuperacion
{
    public sealed record Trabajo(int IdUsuario, MensajeCorreo Mensaje);

    private readonly Channel<Trabajo> _canal = Channel.CreateBounded<Trabajo>(
        new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

    /// <summary>Devuelve false si la cola está llena (el mensaje se descarta y se registra).</summary>
    public bool Encolar(Trabajo trabajo) => _canal.Writer.TryWrite(trabajo);

    public IAsyncEnumerable<Trabajo> LeerAsync(CancellationToken ct) => _canal.Reader.ReadAllAsync(ct);
}

/// <summary>Envía los correos encolados. Un fallo del proveedor se registra (sin destinatario ni enlace) y no se reintenta.</summary>
public sealed class ProcesadorCorreoRecuperacion(
    ColaCorreoRecuperacion cola,
    IEnviadorCorreo correo,
    ILogger<ProcesadorCorreoRecuperacion> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var trabajo in cola.LeerAsync(stoppingToken))
            {
                try
                {
                    await correo.EnviarAsync(trabajo.Mensaje, stoppingToken);
                    logger.LogInformation("Correo de recuperación de contraseña enviado al usuario {IdUsuario}.", trabajo.IdUsuario);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // Solo el tipo de error: el mensaje del proveedor puede incluir la dirección de correo.
                    logger.LogError("No se pudo enviar el correo de recuperación al usuario {IdUsuario}: {TipoError}.",
                        trabajo.IdUsuario, ex.GetType().Name);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Apagado de la API.
        }
    }
}
