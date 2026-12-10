using System.Text.Json;
using ConecsIA.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ApiConecsia.Services.Notificaciones;

/// <summary>Hecho de negocio que publica un módulo: solo referencias al registro original y una clave de deduplicación.</summary>
public sealed record EventoNegocio(int IdOrganizacion, string Codigo, string Clave)
{
    public int? IdSede { get; init; }
    public string? Entidad { get; init; }
    public string? IdEntidad { get; init; }
    public int? IdAutorizacion { get; init; }
    public int? IdPersona { get; init; }
    public int? IdVisita { get; init; }
    public long? IdMovimiento { get; init; }
    public int? IdUsuarioActor { get; init; }
    /// <summary>Detalle propio del hecho (motivos, etc.). Sin documentos ni datos de contacto.</summary>
    public object? Datos { get; init; }
    public DateTime? OcurridoEn { get; init; }
}

/// <summary>
/// Único punto de entrada de los módulos al motor de notificaciones (ADR-038). Inserta el evento y su mensaje de outbox en
/// una sola sentencia: dentro de la transacción de quien llama ambos quedan atómicos con el hecho (si la operación se
/// revierte, no hay evento). <c>ON CONFLICT DO NOTHING</c> sobre (organización, código, clave) hace la publicación idempotente
/// ante reintentos y dobles envíos, sin abortar la transacción del módulo. El módulo no decide destinatarios ni canales.
/// </summary>
public sealed class PublicadorEventos(ConecsiaDbContext db)
{
    public const string TipoOutboxEvento = "notificaciones.evento";
    public const string TipoOutboxCorreo = "notificaciones.correo";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Publica el evento. Devuelve true si es nuevo; false si ya existía (deduplicado).</summary>
    public async Task<bool> PublicarAsync(EventoNegocio e, CancellationToken ct)
    {
        var ahora = DateTime.UtcNow;
        var ocurrido = e.OcurridoEn ?? ahora;
        var datos = e.Datos is null ? null : JsonSerializer.Serialize(e.Datos, Json);
        var clave = e.Clave.Length > 200 ? e.Clave[..200] : e.Clave;
        var filas = await db.Database.ExecuteSqlInterpolatedAsync($"""
            WITH nuevo AS (
                INSERT INTO public.evento_notificacion
                    (id_organizacion, codigo_evento, clave_deduplicacion, id_sede, entidad, id_entidad, id_autorizacion, id_persona,
                     id_visita, id_movimiento, id_usuario_actor, datos, ocurrido_en, estado, destinatarios, recordatorios)
                VALUES ({e.IdOrganizacion}, {e.Codigo}, {clave}, CAST({e.IdSede} AS integer), CAST({e.Entidad} AS varchar), CAST({e.IdEntidad} AS varchar),
                        CAST({e.IdAutorizacion} AS integer), CAST({e.IdPersona} AS integer), CAST({e.IdVisita} AS integer), CAST({e.IdMovimiento} AS bigint),
                        CAST({e.IdUsuarioActor} AS integer), CAST(CAST({datos} AS text) AS jsonb), {ocurrido}, 'Pendiente', 0, 0)
                ON CONFLICT (id_organizacion, codigo_evento, clave_deduplicacion) DO NOTHING
                RETURNING id_evento)
            INSERT INTO public.outbox (id_organizacion, tipo, carga, estado, intentos, disponible_en, creado_en)
            SELECT {e.IdOrganizacion}, {TipoOutboxEvento}, json_build_object('IdEvento', id_evento)::text, 'Pendiente', 0, {ahora}, {ahora}
            FROM nuevo
            """, ct);
        return filas > 0;
    }

    /// <summary>Clave por ventana de tiempo: los intentos repetidos del mismo registro dentro de la ventana son un solo evento.</summary>
    public static string Ventana(DateTime instante, int minutos) =>
        new DateTime(instante.Ticks - instante.Ticks % TimeSpan.FromMinutes(minutos).Ticks, DateTimeKind.Utc).ToString("yyyyMMddHHmm");
}
