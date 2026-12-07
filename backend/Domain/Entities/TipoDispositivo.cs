namespace ConecsIA.Domain.Entities;

/// <summary>
/// Tipo de dispositivo (catálogo por organización). <see cref="NombreNormalizado"/> lo calcula PostgreSQL (columna generada:
/// sin espacios sobrantes y en mayúsculas) y es único por organización: «Portátil», « portátil » y «PORTÁTIL» son el mismo tipo.
/// </summary>
public class TipoDispositivo : OrganizacionEntity { public int IdTipoDispositivo { get; set; } public string Nombre { get; set; } = ""; public string NombreNormalizado { get; private set; } = ""; public string? Descripcion { get; set; } public bool Activo { get; set; } = true; }

