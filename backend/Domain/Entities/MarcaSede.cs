namespace ConecsIA.Domain.Entities;

/// <summary>
/// Personalización de la marca (correo de acceso y carnet) para una sede. Herencia campo a campo: cada valor null usa el de la
/// configuración general de la organización (<see cref="MarcaOrganizacion"/> y sus parámetros), así que la fila solo guarda lo
/// que cambia. Sin fila, la sede usa la configuración general completa. Una fila por sede.
/// </summary>
public class MarcaSede : OrganizacionEntity
{
    public int IdSede { get; set; }
    public string? NombreComercial { get; set; }
    public string? ColorPrimario { get; set; }
    public string? ColorSecundario { get; set; }
    public string? RemitenteNombre { get; set; }
    public string? RemitenteCorreo { get; set; }
    public string? PiePagina { get; set; }
    public string? TextoBienvenida { get; set; }
    public string? TextoInstrucciones { get; set; }
    /// <summary>Cómo se llama el destino en esta sede (Apartamento, Oficina…); null = el de la organización.</summary>
    public string? TerminologiaDestino { get; set; }
    /// <summary>Logo propio de la sede; null = el de la organización.</summary>
    public Guid? IdArchivoLogo { get; set; }
    public DateTime CreadoEn { get; set; }
    public DateTime ActualizadoEn { get; set; }
    public int? IdUsuarioActualiza { get; set; }
}
