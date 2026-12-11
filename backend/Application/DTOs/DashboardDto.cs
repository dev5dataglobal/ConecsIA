namespace ConecsIA.Application.DTOs;

public sealed class DashboardDto
{
    public DashboardOrganizationDto Organizacion { get; set; } = new();
    public IReadOnlyList<DashboardSedeDto> Sedes { get; set; } = [];
    public DashboardResumenDto Resumen { get; set; } = new();
    public IReadOnlyList<DashboardSerieDto> VisitasPorDia { get; set; } = [];
    public IReadOnlyList<DashboardDistribucionDto> DistribucionPorTipo { get; set; } = [];
    public IReadOnlyList<DashboardPersonaDentroDto> PersonasDentro { get; set; } = [];
    public IReadOnlyList<DashboardActividadDto> ActividadReciente { get; set; } = [];
    /// <summary>Entradas confirmadas del periodo por hora local de la sede (siempre 24 posiciones, 0–23).</summary>
    public IReadOnlyList<DashboardFranjaDto> EntradasPorHora { get; set; } = [];
    /// <summary>Autorizaciones aprobadas y vigentes que terminan dentro de <see cref="VentanaPorVencerHoras"/> horas, las más próximas primero.</summary>
    public IReadOnlyList<DashboardPorVencerDto> PorVencer { get; set; } = [];
    /// <summary>Permanencias abiertas cuyo horario autorizado del día de ingreso ya terminó, las más antiguas primero.</summary>
    public IReadOnlyList<DashboardSinSalidaDto> SinSalida { get; set; } = [];
    public int VentanaPorVencerHoras { get; set; }
}

public sealed class DashboardOrganizationDto { public int IdOrganizacion { get; set; } public string Nombre { get; set; } = string.Empty; }
public sealed class DashboardSedeDto { public int IdSede { get; set; } public string Nombre { get; set; } = string.Empty; }
public sealed class DashboardResumenDto
{
    public int PersonasDentro { get; set; }
    public int Visitas { get; set; }
    /// <summary>Aprobadas y vigentes ahora (no vencidas, no consumidas ni programadas).</summary>
    public int AutorizacionesActivas { get; set; }
    /// <summary>Solicitudes que esperan decisión (no depende del periodo).</summary>
    public int AutorizacionesPendientes { get; set; }
    /// <summary>Solicitudes rechazadas dentro del periodo.</summary>
    public int AutorizacionesRechazadas { get; set; }
    public int AutorizacionesPorVencer { get; set; }
    public int PersonasSinSalida { get; set; }
    public int AlertasPendientes { get; set; }
}
public sealed class DashboardFranjaDto { public int Hora { get; set; } public int Total { get; set; } }
public sealed class DashboardPorVencerDto { public int IdAutorizacion { get; set; } public string Persona { get; set; } = string.Empty; public string Sede { get; set; } = string.Empty; public string Modalidad { get; set; } = string.Empty; public DateTime VenceLocal { get; set; } }
public sealed class DashboardSinSalidaDto { public int IdPermanencia { get; set; } public int IdPersona { get; set; } public string Persona { get; set; } = string.Empty; public string Sede { get; set; } = string.Empty; public DateTime EntradaEn { get; set; } }
public sealed class DashboardSerieDto { public DateOnly Fecha { get; set; } public int Total { get; set; } }
public sealed class DashboardDistribucionDto { public string Tipo { get; set; } = string.Empty; public int Total { get; set; } }
public sealed class DashboardPersonaDentroDto
{
    public int IdPersona { get; set; }
    public string Persona { get; set; } = string.Empty;
    public string Tipo { get; set; } = string.Empty;
    public DateTime EntradaEn { get; set; }
    public string? ZonaDestino { get; set; }
    public string Estado { get; set; } = string.Empty;
}
public sealed class DashboardActividadDto { public string Tipo { get; set; } = string.Empty; public string Titulo { get; set; } = string.Empty; public string? Detalle { get; set; } public DateTime OcurrioEn { get; set; } }
