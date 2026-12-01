namespace ConecsIA.Domain.Entities;

/// <summary>
/// Marca de la organizacion para correo y carnet digital. Una fila por organizacion; sin fila rige la marca de ConecsIA.
/// El logo es organizacion.id_archivo_logo.
/// </summary>
public class MarcaOrganizacion : OrganizacionEntity
{
    public string? NombreComercial { get; set; }
    public string ColorPrimario { get; set; } = "#0B5FFF";
    public string ColorSecundario { get; set; } = "#0F172A";
    public string? RemitenteNombre { get; set; }
    public string? RemitenteCorreo { get; set; }
    public string? PiePagina { get; set; }
    public string? TextoBienvenida { get; set; }
    public string? TextoInstrucciones { get; set; }
    public string Idioma { get; set; } = "es-CO";
    public DateTime ActualizadoEn { get; set; }
    public int? IdUsuarioActualiza { get; set; }
}
