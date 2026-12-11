namespace ConecsIA.Application.DTOs;

/// <summary>Reporte del catálogo de Gestión → Reportes (RF-24) que el usuario puede consultar.</summary>
public sealed class ReporteCatalogoDto
{
    public string Codigo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Descripcion { get; set; } = "";
    /// <summary>Visitas | Accesos | Autorizaciones | Vehículos | Trazabilidad.</summary>
    public string Categoria { get; set; } = "";
    public string Icono { get; set; } = "";
    /// <summary>Filtros que aplican al reporte: fechas, sede, area, persona, tipo, estado.</summary>
    public IReadOnlyList<string> Filtros { get; set; } = [];
    public bool TieneGrafico { get; set; }
}

/// <summary>
/// Filtros comunes de los reportes. Llegan por query string y se aplican en el servidor; los que no apliquen al reporte se
/// ignoran. La organización nunca viene del cliente: se toma del contexto autenticado.
/// </summary>
public sealed class FiltroReporte
{
    public DateOnly? Desde { get; set; }
    public DateOnly? Hasta { get; set; }
    public int? IdSede { get; set; }
    public int? IdArea { get; set; }
    /// <summary>Texto parcial: nombre o documento de la persona (en auditoría, el correo del usuario; en vehículos, también la placa).</summary>
    public string? Persona { get; set; }
    public string? Tipo { get; set; }
    public string? Estado { get; set; }
    /// <summary>Clave de la columna por la que se ordena (debe ser ordenable).</summary>
    public string? Orden { get; set; }
    /// <summary>asc | desc.</summary>
    public string? Direccion { get; set; }
    public int Pagina { get; set; } = 1;
    public int Tamano { get; set; } = 25;
}

/// <summary>Alcance del usuario resuelto en el servidor: organización activa y sedes asignadas (null = todas).</summary>
public sealed record AmbitoReporte(int IdOrganizacion, IReadOnlyList<int>? Sedes);

/// <summary>Columna del resultado. Tipo: texto | numero | fecha | hora | fechaHora | duracion | estado.</summary>
public sealed class ColumnaReporteDto
{
    public string Clave { get; set; } = "";
    public string Titulo { get; set; } = "";
    public string Tipo { get; set; } = "texto";
    public bool Ordenable { get; set; }
}

/// <summary>Indicador agregado. Formato: numero | duracion (segundos). Valor null = no hay datos para calcularlo.</summary>
public sealed class IndicadorReporteDto
{
    public string Clave { get; set; } = "";
    public string Etiqueta { get; set; } = "";
    public decimal? Valor { get; set; }
    public string Formato { get; set; } = "numero";
}

public sealed class SerieGraficoDto
{
    public string Etiqueta { get; set; } = "";
    public List<long> Valores { get; set; } = [];
}

/// <summary>Gráfico comparativo de barras: una categoría por sede o unidad y una serie por métrica.</summary>
public sealed class GraficoReporteDto
{
    public string Titulo { get; set; } = "";
    public List<string> Categorias { get; set; } = [];
    public List<SerieGraficoDto> Series { get; set; } = [];
}

/// <summary>
/// Resultado de un reporte. Las fechas y horas ya están en la hora local de la sede de cada fila (auditoría: la zona de la
/// organización). <see cref="Filas"/> usa las claves de <see cref="Columnas"/>; la misma estructura alimenta la tabla, Excel y PDF.
/// </summary>
public sealed class ResultadoReporteDto
{
    public string Codigo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public List<ColumnaReporteDto> Columnas { get; set; } = [];
    public List<Dictionary<string, object?>> Filas { get; set; } = [];
    public int Total { get; set; }
    public int Pagina { get; set; }
    public int Tamano { get; set; }
    public string? Orden { get; set; }
    public string Direccion { get; set; } = "desc";
    public List<IndicadorReporteDto> Indicadores { get; set; } = [];
    public GraficoReporteDto? Grafico { get; set; }
    /// <summary>Instante de corte de la consulta (UTC).</summary>
    public DateTime GeneradoEn { get; set; }
    /// <summary>Aclaración sobre cómo se calculan los datos (p. ej. zona horaria o corte).</summary>
    public string? Nota { get; set; }
}

public sealed class OpcionFiltroDto
{
    public string Valor { get; set; } = "";
    public string Texto { get; set; } = "";
}

public sealed class OpcionAreaReporteDto
{
    public int Id { get; set; }
    public int IdSede { get; set; }
    public string Nombre { get; set; } = "";
}

/// <summary>Opciones de los filtros de un reporte, cargadas desde los datos de la organización y el alcance del usuario.</summary>
public sealed class OpcionesFiltroReporteDto
{
    public IReadOnlyList<string> Filtros { get; set; } = [];
    public string EtiquetaFecha { get; set; } = "Fecha";
    public string EtiquetaTipo { get; set; } = "Tipo";
    public string EtiquetaPersona { get; set; } = "Persona o documento";
    /// <summary>Nombre del destino en la organización (Unidad, Apartamento, Oficina…).</summary>
    public string EtiquetaDestino { get; set; } = "Unidad";
    public List<OpcionFiltroDto> Sedes { get; set; } = [];
    public List<OpcionAreaReporteDto> Areas { get; set; } = [];
    public List<OpcionFiltroDto> Tipos { get; set; } = [];
    public List<OpcionFiltroDto> Estados { get; set; } = [];
    public int MaximoFilasExcel { get; set; }
    public int MaximoFilasPdf { get; set; }
}

/// <summary>Encabezado corporativo de los archivos exportados (marca resuelta con ADR-032 y datos de generación).</summary>
public sealed class EncabezadoReporte
{
    public string Organizacion { get; set; } = "";
    public string? Identificacion { get; set; }
    public string? Contacto { get; set; }
    public string? PiePagina { get; set; }
    public string ColorPrimario { get; set; } = "#6953DA";
    /// <summary>Logo en PNG o JPEG (los WebP se convierten antes); null = la organización no configuró logo.</summary>
    public byte[]? Logo { get; set; }
    public string NombreReporte { get; set; } = "";
    public string Descripcion { get; set; } = "";
    /// <summary>Instante de generación en la hora local de la organización.</summary>
    public DateTime GeneradoEnLocal { get; set; }
    public string ZonaHoraria { get; set; } = "UTC";
    public string GeneradoPor { get; set; } = "";
    public string? Periodo { get; set; }
    public List<FiltroAplicadoDto> Filtros { get; set; } = [];
}
