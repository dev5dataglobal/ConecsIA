using System.ComponentModel.DataAnnotations;

namespace ConecsIA.Application.DTOs;

/*
 * Módulos Vehículos y Dispositivos: consulta de los objetos de las personas con el estado de su autorización de ingreso y
 * gestión de solicitudes (solicitar, aprobar, rechazar, revocar, reenviar). No hay un flujo propio: las solicitudes son
 * filas de autorizacion_objeto dentro de un registro de acceso de la persona, las mismas que ve Control de accesos.
 * Ninguna entrada lleva organización, solicitante ni decisor: el servidor los toma del contexto y del token.
 */

/// <summary>Estado de acceso del objeto en la lista: el de su solicitud más reciente, o SinSolicitud.</summary>
public static class EstadoAccesoObjeto
{
    public const string SinSolicitud = "SinSolicitud";
}

/// <summary>Fila de la tabla de Vehículos o Dispositivos (un objeto con su persona asociada).</summary>
public sealed class ObjetoGestionDto
{
    /// <summary>Vehiculo | Dispositivo.</summary>
    public string TipoObjeto { get; set; } = "";
    public int IdObjeto { get; set; }
    public int IdPersona { get; set; }
    public string Persona { get; set; } = "";
    public string DocumentoPersona { get; set; } = "";
    public bool PersonaActiva { get; set; }
    /// <summary>Objeto activo y, en vehículos, vínculo con la persona activo.</summary>
    public bool Activo { get; set; }

    // Vehículo
    public string? Placa { get; set; }
    public string? TipoVehiculo { get; set; }
    public string? Relacion { get; set; }

    // Dispositivo
    public int? IdTipoDispositivo { get; set; }
    public string? TipoDispositivo { get; set; }
    public string? CodigoIdentificador { get; set; }
    public string? Serial { get; set; }
    public string? Descripcion { get; set; }

    public string? Marca { get; set; }
    public string? Modelo { get; set; }
    public string? Color { get; set; }

    /// <summary>Pendiente | Aprobada | Rechazada | Revocada | SinSolicitud.</summary>
    public string Estado { get; set; } = EstadoAccesoObjeto.SinSolicitud;
    /// <summary>Aprobada cuyo periodo ya terminó en la fecha local de la sede (no habilita ingresos).</summary>
    public bool Vencida { get; set; }
    public int? IdAutorizacionObjeto { get; set; }
    public int? IdAutorizacion { get; set; }
    public string? EstadoRegistro { get; set; }
    public string? Sede { get; set; }
    public string? Area { get; set; }
    public DateTime? SolicitadoEn { get; set; }
    public DateTime? DecididoEn { get; set; }
    public string? MotivoDecision { get; set; }
    /// <summary>Solicitudes en el historial del objeto con esta persona (en el alcance del usuario).</summary>
    public int Solicitudes { get; set; }
    /// <summary>Tiene una entrada sin salida.</summary>
    public bool Dentro { get; set; }
}

public sealed class PaginaObjetosGestionDto
{
    public List<ObjetoGestionDto> Registros { get; set; } = [];
    public int Total { get; set; }
    public int Pagina { get; set; }
    public int Tamano { get; set; }
    /// <summary>Cuántos objetos (sin filtro de estado) están en cada estado; alimenta los indicadores.</summary>
    public Dictionary<string, int> PorEstado { get; set; } = [];
}

/// <summary>Una solicitud de acceso del objeto con su trazabilidad completa.</summary>
public sealed class SolicitudObjetoDto
{
    public int IdAutorizacionObjeto { get; set; }
    public string TipoObjeto { get; set; } = "";
    public int IdObjeto { get; set; }
    public string? Objeto { get; set; }
    public int IdPersona { get; set; }
    public string Persona { get; set; } = "";
    public string DocumentoPersona { get; set; } = "";
    public string Estado { get; set; } = "";
    public bool Vencida { get; set; }
    public int? IdAutorizacion { get; set; }
    public string? EstadoRegistro { get; set; }
    public string? Categoria { get; set; }
    public string Sede { get; set; } = "";
    public string? Area { get; set; }
    /// <summary>Encargado del registro de acceso (anfitrión) al que llega la solicitud.</summary>
    public string? Encargado { get; set; }
    public DateOnly FechaInicio { get; set; }
    /// <summary>null = sin fecha final (acceso permanente).</summary>
    public DateOnly? FechaFin { get; set; }
    public string? Motivo { get; set; }
    public string? MotivoDecision { get; set; }
    public string? SolicitadoPor { get; set; }
    public DateTime SolicitadoEn { get; set; }
    public string? DecididoPor { get; set; }
    public DateTime? DecididoEn { get; set; }
    /// <summary>Solicitud revocada que esta reenvía.</summary>
    public int? IdAutorizacionObjetoAnterior { get; set; }
    /// <summary>Reenvío que reemplazó a esta solicitud (si fue revocada y se reenvió).</summary>
    public int? ReenviadaComo { get; set; }
    public List<TransicionObjetoDto> Transiciones { get; set; } = [];
}

public sealed class TransicionObjetoDto
{
    public string? EstadoAnterior { get; set; }
    public string EstadoNuevo { get; set; } = "";
    public string? Motivo { get; set; }
    public string? Actor { get; set; }
    public DateTime OcurridoEn { get; set; }
}

/// <summary>Registro de acceso activo de la persona al que se puede agregar la solicitud del objeto.</summary>
public sealed class RegistroDisponibleDto
{
    public int IdAutorizacion { get; set; }
    public string Estado { get; set; } = "";
    public string? Categoria { get; set; }
    public string Modalidad { get; set; } = "";
    public string Sede { get; set; } = "";
    public string Area { get; set; } = "";
    public string? Encargado { get; set; }
    public DateOnly FechaInicio { get; set; }
    public DateOnly? FechaFin { get; set; }
}

/// <summary>Solicitud de acceso del objeto dentro de un registro de acceso activo de la persona.</summary>
public sealed class SolicitudObjetoEntrada
{
    [Range(1, int.MaxValue, ErrorMessage = "Seleccione el registro de acceso.")]
    public int IdAutorizacion { get; set; }

    [MaxLength(500)]
    public string? Motivo { get; set; }
}

/// <summary>Reenvío de una solicitud revocada. Sin registro se usa el de la solicitud anterior.</summary>
public sealed class ReenvioObjetoEntrada
{
    public int? IdAutorizacion { get; set; }

    [MaxLength(500)]
    public string? Motivo { get; set; }
}
