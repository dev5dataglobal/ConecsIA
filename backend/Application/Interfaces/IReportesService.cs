using ConecsIA.Application.DTOs;

namespace ConecsIA.Application.Interfaces;

/// <summary>Consultas de los reportes de RF-24. Todas filtran por la organización del contexto y por las sedes del ámbito.</summary>
public interface IReportesService
{
    /// <summary>
    /// Ejecuta el reporte. Con <paramref name="maximoFilas"/> (exportación) devuelve todas las filas que cumplen los filtros, sin
    /// paginar, o lanza <see cref="LimiteReporteExcedidoException"/> si superan el máximo.
    /// </summary>
    Task<ResultadoReporteDto> ConsultarAsync(string codigo, FiltroReporte filtro, AmbitoReporte ambito, int? maximoFilas, CancellationToken ct);

    Task<OpcionesFiltroReporteDto> OpcionesAsync(string codigo, AmbitoReporte ambito, CancellationToken ct);

    /// <summary>Filtros aplicados en texto legible (nombres, no identificadores) para el encabezado de los archivos.</summary>
    Task<List<FiltroAplicadoDto>> DescribirFiltrosAsync(string codigo, FiltroReporte filtro, CancellationToken ct);
}

/// <summary>Genera los archivos a partir del mismo resultado que muestra la pantalla.</summary>
public interface IExportadorReportes
{
    byte[] GenerarExcel(EncabezadoReporte encabezado, ResultadoReporteDto resultado);
    byte[] GenerarPdf(EncabezadoReporte encabezado, ResultadoReporteDto resultado);
    /// <summary>Convierte el logo a PNG si no es PNG ni JPEG (p. ej. WebP); null si no se puede leer.</summary>
    byte[]? NormalizarLogo(byte[] contenido);
}

/// <summary>El resultado supera el máximo de filas exportables: se pide acotar los filtros.</summary>
public sealed class LimiteReporteExcedidoException(int total, int maximo)
    : Exception($"El resultado tiene {total:N0} registros y el máximo exportable es {maximo:N0}: acota el rango de fechas o los filtros.")
{
    public int Total { get; } = total;
    public int Maximo { get; } = maximo;
}

/// <summary>Valor de filtro no válido (fechas invertidas, orden no permitido…).</summary>
public sealed class FiltroReporteInvalidoException(string mensaje) : Exception(mensaje);
