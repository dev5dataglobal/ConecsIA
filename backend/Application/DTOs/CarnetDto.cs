namespace ConecsIA.Application.DTOs;

/// <summary>Marca visible en el carnet y el correo. El logo se pide aparte (no viaja en el JSON).</summary>
public sealed class MarcaPublicaDto
{
    public string NombreComercial { get; set; } = "ConecsIA";
    public string ColorPrimario { get; set; } = "#0B5FFF";
    public string ColorSecundario { get; set; } = "#0F172A";
    public bool TieneLogo { get; set; }
    public string? PiePagina { get; set; }
}

public sealed class FranjaCarnetDto
{
    public int DiaSemana { get; set; }
    public string Dia { get; set; } = string.Empty;
    public string HoraInicio { get; set; } = string.Empty;
    public string HoraFin { get; set; } = string.Empty;
}

public sealed class VigenciaCarnetDto
{
    public string Modalidad { get; set; } = string.Empty;
    public DateOnly Desde { get; set; }
    public DateOnly? Hasta { get; set; }
    public string? HoraInicio { get; set; }
    public string? HoraFin { get; set; }
    public List<FranjaCarnetDto> Franjas { get; set; } = [];
}

/// <summary>
/// Carnet digital de un acceso. Nunca incluye documento completo, teléfono ni correo. Estado: ACTIVO | INACTIVO.
/// Motivo (si INACTIVO): Vencido | AunNoInicia | FueraDeHorario | Revocado | TokenInvalido | Agotado.
/// </summary>
public sealed class CarnetDto
{
    public string Estado { get; set; } = "INACTIVO";
    public string? Motivo { get; set; }
    public string? MotivoTexto { get; set; }
    public DateTime ConsultadoEn { get; set; }
    public string? ZonaHoraria { get; set; }
    public string? ConsultadoLocal { get; set; }
    public MarcaPublicaDto Marca { get; set; } = new();
    public string? Nombre { get; set; }
    public string? TipoPersona { get; set; }
    public string? DocumentoEnmascarado { get; set; }
    public string? Organizacion { get; set; }
    public string? Sede { get; set; }
    public string? EtiquetaDestino { get; set; }
    public string? Destino { get; set; }
    public string? Autorizador { get; set; }
    public bool TieneFoto { get; set; }
    public VigenciaCarnetDto? Vigencia { get; set; }
}

public sealed class ValidacionQrEntrada
{
    public string Token { get; set; } = string.Empty;
    public int? IdPuntoAcceso { get; set; }
}

public sealed class MovimientoResumenDto
{
    public long IdMovimiento { get; set; }
    public string TipoMovimiento { get; set; } = string.Empty;
    public string Resultado { get; set; } = string.Empty;
    public string? PuntoAcceso { get; set; }
    public DateTime OcurridoEn { get; set; }
}

/// <summary>Respuesta de la validación operativa (portería): estado, motivo, datos del acceso y últimos movimientos.</summary>
public sealed class ValidacionQrDto
{
    public CarnetDto Carnet { get; set; } = new();
    public int? IdAutorizacion { get; set; }
    public int? IdSede { get; set; }
    public int? IdPermanenciaAbierta { get; set; }
    public List<MovimientoResumenDto> UltimosMovimientos { get; set; } = [];
}

public sealed class MarcaOrganizacionDto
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
    /// <summary>Etiqueta del destino en correo y carnet (Apartamento, Oficina, Bloque…). Parámetro accesos.terminologia_destino.</summary>
    public string TerminologiaDestino { get; set; } = "Destino";
    /// <summary>Ninguno | Reenviar. Parámetro accesos.notificar_cambios.</summary>
    public string NotificarCambios { get; set; } = "Reenviar";
    public bool TieneLogo { get; set; }
    public bool Personalizada { get; set; }
}

/// <summary>Vista previa de la marca sin guardarla: correo (HTML con imágenes incrustadas) y carnet de muestra.</summary>
public sealed class VistaPreviaMarcaDto
{
    public string Asunto { get; set; } = string.Empty;
    public string CorreoHtml { get; set; } = string.Empty;
    public CarnetDto Carnet { get; set; } = new();
    public string? LogoDataUri { get; set; }
    /// <summary>
    /// Enlace «Ver mi carnet de acceso» de la vista previa, armado con la dirección base del entorno (Sesion:UrlFrontend) y un
    /// token reservado no válido. El panel lo usa para reconocer el clic y mostrar el carnet de muestra.
    /// </summary>
    public string EnlaceCarnet { get; set; } = string.Empty;
}

public sealed class NotificacionAccesoDto
{
    public long IdNotificacionAcceso { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public string Estado { get; set; } = string.Empty;
    public string? Destino { get; set; }
    /// <summary>Visitante | Responsable | Solicitante (RF-12); null = la persona del registro.</summary>
    public string? RolDestinatario { get; set; }
    public int Intentos { get; set; }
    public string? UltimoError { get; set; }
    public DateTime CreadoEn { get; set; }
    public DateTime? EnviadoEn { get; set; }
}

/// <summary>
/// Personalización de la marca de una sede. Cada campo null hereda el valor de la configuración general de la organización;
/// solo se guardan los que la sede cambia.
/// </summary>
public sealed class MarcaSedeEntrada
{
    public string? NombreComercial { get; set; }
    public string? ColorPrimario { get; set; }
    public string? ColorSecundario { get; set; }
    public string? RemitenteNombre { get; set; }
    public string? RemitenteCorreo { get; set; }
    public string? PiePagina { get; set; }
    public string? TextoBienvenida { get; set; }
    public string? TextoInstrucciones { get; set; }
    public string? TerminologiaDestino { get; set; }
}

/// <summary>Sede en el selector de Marca y correo: si tiene personalización propia y cuántos campos cambia.</summary>
public sealed class MarcaSedeResumenDto
{
    public int IdSede { get; set; }
    public string Sede { get; set; } = string.Empty;
    public bool SedeActiva { get; set; }
    public bool Personalizada { get; set; }
    public int CamposPersonalizados { get; set; }
    public bool TieneLogoPropio { get; set; }
    public DateTime? ActualizadoEn { get; set; }
}

/// <summary>
/// Marca de una sede: lo personalizado (<see cref="Personalizacion"/>, null = hereda), la configuración general de la que hereda
/// y el resultado efectivo que reciben su correo y su carnet.
/// </summary>
public sealed class MarcaSedeDto
{
    public int IdSede { get; set; }
    public string Sede { get; set; } = string.Empty;
    public bool Personalizada { get; set; }
    public bool TieneLogoPropio { get; set; }
    public DateTime? ActualizadoEn { get; set; }
    public MarcaSedeEntrada Personalizacion { get; set; } = new();
    public MarcaOrganizacionDto General { get; set; } = new();
    public MarcaOrganizacionDto Efectiva { get; set; } = new();
}
