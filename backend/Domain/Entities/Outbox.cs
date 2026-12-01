namespace ConecsIA.Domain.Entities;

/// <summary>
/// Mensaje durable escrito en la misma transacción del hecho que lo origina (ADR-012, propuesta). Estados: Pendiente,
/// Procesando (arrendado hasta DisponibleEn), Procesado y Fallido (agotó los intentos).
/// </summary>
public class Outbox : OrganizacionEntity
{
    public long IdMensaje { get; set; }
    public string Tipo { get; set; } = "";
    public string Carga { get; set; } = "";
    public string Estado { get; set; } = "Pendiente";
    public int Intentos { get; set; }
    public DateTime DisponibleEn { get; set; }
    public DateTime? ProcesadoEn { get; set; }
    public string? UltimoError { get; set; }
    public DateTime CreadoEn { get; set; }
}
