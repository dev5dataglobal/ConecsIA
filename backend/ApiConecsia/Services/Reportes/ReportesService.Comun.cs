using System.Globalization;
using System.Linq.Expressions;
using ConecsIA.Application.DTOs;
using ConecsIA.Application.Interfaces;
using Microsoft.EntityFrameworkCore;
using static ConecsIA.Application.Reportes.CatalogoReportes;
using Catalogo = ConecsIA.Application.Reportes.CatalogoReportes;

namespace ApiConecsia.Services.Reportes;

/// <summary>
/// Columna de un reporte: clave (la de la fila serializada), título, tipo de dato, valor y, si es ordenable, la expresión que
/// se traduce a ORDER BY. <paramref name="Invertido"/>: la expresión ordena al revés que la columna (p. ej. «días vencida»
/// ordena por fecha de vencimiento descendente).
/// </summary>
internal sealed record Col<T>(string Clave, string Titulo, string Tipo, Func<T, object?> Valor, Expression<Func<T, object?>>? Orden = null, bool Invertido = false);

public sealed partial class ReportesService
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-CO");

    // ---------- Ejecución ----------

    /// <summary>
    /// Cuenta, valida el máximo exportable, ordena (columna pedida + desempate) y pagina en el servidor. Sin máximo devuelve una
    /// página; con máximo (exportación) devuelve todas las filas de los filtros.
    /// </summary>
    private static async Task<ResultadoReporteDto> EjecutarAsync<T>(IQueryable<T> query, IReadOnlyList<Col<T>> columnas, FiltroReporte f, int? maximo,
        string ordenDefecto, bool descDefecto, Expression<Func<T, object?>> desempate, CancellationToken ct, Action<List<T>>? completar = null)
    {
        var (columna, desc) = ResolverOrden(columnas, f, ordenDefecto, descDefecto);
        var total = await query.CountAsync(ct);
        if (maximo is int max && total > max) throw new LimiteReporteExcedidoException(total, max);
        var ordenada = Ordenar(Ordenar(query, columna.Orden!, desc ^ columna.Invertido, primero: true), desempate, desc ^ columna.Invertido, primero: false);
        var (pagina, tamano) = Pagina(f, maximo, total);
        var filas = await ordenada.Skip((pagina - 1) * tamano).Take(tamano).ToListAsync(ct);
        completar?.Invoke(filas);
        return Construir(columnas, filas, total, pagina, tamano, columna.Clave, desc);
    }

    /// <summary>Mismo contrato que <see cref="EjecutarAsync{T}"/> para reportes ya agregados en memoria (pocas filas: una por sede o unidad).</summary>
    private static ResultadoReporteDto EjecutarEnMemoria<T>(List<T> filas, IReadOnlyList<Col<T>> columnas, FiltroReporte f, int? maximo,
        string ordenDefecto, bool descDefecto, Func<T, object?> desempate)
    {
        var (columna, desc) = ResolverOrden(columnas, f, ordenDefecto, descDefecto);
        if (maximo is int max && filas.Count > max) throw new LimiteReporteExcedidoException(filas.Count, max);
        var clave = columna.Orden!.Compile();
        var comparador = Comparer<object?>.Create(Comparar);
        var ordenadas = desc ^ columna.Invertido
            ? filas.OrderByDescending(clave, comparador).ThenBy(desempate, comparador)
            : filas.OrderBy(clave, comparador).ThenBy(desempate, comparador);
        var (pagina, tamano) = Pagina(f, maximo, filas.Count);
        return Construir(columnas, ordenadas.Skip((pagina - 1) * tamano).Take(tamano).ToList(), filas.Count, pagina, tamano, columna.Clave, desc);
    }

    private static int Comparar(object? a, object? b) => (a, b) switch
    {
        (null, null) => 0,
        (null, _) => -1,
        (_, null) => 1,
        (string x, string y) => string.Compare(x, y, Cultura, CompareOptions.IgnoreCase),
        (IComparable x, _) => x.CompareTo(b),
        _ => 0,
    };

    private static ResultadoReporteDto Construir<T>(IReadOnlyList<Col<T>> columnas, List<T> filas, int total, int pagina, int tamano, string orden, bool desc) => new()
    {
        Columnas = columnas.Select(c => new ColumnaReporteDto { Clave = c.Clave, Titulo = c.Titulo, Tipo = c.Tipo, Ordenable = c.Orden is not null }).ToList(),
        Filas = filas.Select(fila => columnas.ToDictionary(c => c.Clave, c => c.Valor(fila))).ToList(),
        Total = total,
        Pagina = pagina,
        Tamano = tamano,
        Orden = orden,
        Direccion = desc ? "desc" : "asc",
    };

    private static (Col<T> Columna, bool Desc) ResolverOrden<T>(IReadOnlyList<Col<T>> columnas, FiltroReporte f, string ordenDefecto, bool descDefecto)
    {
        if (string.IsNullOrWhiteSpace(f.Orden)) return (columnas.First(c => c.Clave == ordenDefecto), f.Direccion is null ? descDefecto : f.Direccion == "desc");
        var columna = columnas.FirstOrDefault(c => c.Clave == f.Orden && c.Orden is not null)
            ?? throw new FiltroReporteInvalidoException($"No se puede ordenar por «{f.Orden}».");
        return (columna, f.Direccion != "asc");
    }

    private static (int Pagina, int Tamano) Pagina(FiltroReporte f, int? maximo, int total) =>
        maximo is null ? (Math.Max(1, f.Pagina), Math.Clamp(f.Tamano, 1, TamanoMaximoPagina)) : (1, Math.Max(1, total));

    /// <summary>
    /// OrderBy/ThenBy con el tipo real de la expresión (se quita la conversión a object) para que EF Core lo traduzca a ORDER BY.
    /// Solo se usan expresiones declaradas en el código: el cliente elige una clave de columna, nunca una expresión.
    /// </summary>
    private static IQueryable<T> Ordenar<T>(IQueryable<T> query, Expression<Func<T, object?>> selector, bool desc, bool primero)
    {
        var cuerpo = selector.Body is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } conversion ? conversion.Operand : selector.Body;
        var lambda = Expression.Lambda(cuerpo, selector.Parameters);
        var metodo = (primero ? "OrderBy" : "ThenBy") + (desc ? "Descending" : "");
        var llamada = Expression.Call(typeof(Queryable), metodo, [typeof(T), cuerpo.Type], query.Expression, Expression.Quote(lambda));
        return query.Provider.CreateQuery<T>(llamada);
    }

    // ---------- Validación y utilidades ----------

    private static void Validar(FiltroReporte f)
    {
        if (f.Desde is DateOnly d && f.Hasta is DateOnly h && d > h)
            throw new FiltroReporteInvalidoException("La fecha inicial no puede ser posterior a la fecha final.");
        if (f.Direccion is not (null or "asc" or "desc")) throw new FiltroReporteInvalidoException("La dirección de orden debe ser asc o desc.");
        if (f.Persona?.Length > 100) throw new FiltroReporteInvalidoException("La búsqueda de persona admite máximo 100 caracteres.");
        if (f.Tipo?.Length > 100 || f.Estado?.Length > 100) throw new FiltroReporteInvalidoException("El tipo o el estado no son válidos.");
    }

    private static DateTime Inicio(DateOnly dia) => dia.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);

    /// <summary>Inicio del día siguiente: «hasta» incluye el día completo.</summary>
    private static DateTime FinExclusivo(DateOnly dia) => dia.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);

    private static string? Limpiar(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    private static int? EnteroDe(string? texto) =>
        Limpiar(texto) is { } t ? int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : throw new FiltroReporteInvalidoException("El tipo no es válido.") : null;

    /// <summary>Patrón ILIKE de búsqueda parcial con los comodines del usuario neutralizados.</summary>
    private static string? Patron(string? texto) =>
        Limpiar(texto) is { } t ? $"%{t.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%" : null;

    private static TimeOnly? Hora(DateTime? instante) => instante is DateTime x ? TimeOnly.FromDateTime(x) : null;

    private static IndicadorReporteDto Indicador(string clave, string etiqueta, long valor) => new() { Clave = clave, Etiqueta = etiqueta, Valor = valor };

    private async Task<string> EtiquetaDestinoAsync(CancellationToken ct) =>
        await db.ParametrosOrganizacion.AsNoTracking().Where(x => x.Clave == MarcaService.ParametroTerminologiaDestino).Select(x => x.Valor).FirstOrDefaultAsync(ct)
            is { Length: > 0 } etiqueta ? etiqueta : "Unidad";

    // ---------- Opciones de filtros ----------

    public async Task<OpcionesFiltroReporteDto> OpcionesAsync(string codigo, AmbitoReporte ambito, CancellationToken ct)
    {
        var definicion = Buscar(codigo) ?? throw new FiltroReporteInvalidoException("El reporte no existe.");
        var alcance = ambito.Sedes?.ToList();
        var opciones = new OpcionesFiltroReporteDto { Filtros = definicion.Filtros, EtiquetaDestino = await EtiquetaDestinoAsync(ct) };
        if (definicion.Filtros.Contains(FSede) || definicion.Filtros.Contains(FArea))
        {
            // Incluye sedes y destinos inactivos: conservan historial consultable.
            opciones.Sedes = await db.Sedes.AsNoTracking().Where(s => alcance == null || alcance.Contains(s.IdSede)).OrderBy(s => s.Nombre)
                .Select(s => new OpcionFiltroDto { Valor = s.IdSede.ToString(), Texto = s.Activo ? s.Nombre : s.Nombre + " (inactiva)" }).ToListAsync(ct);
            if (definicion.Filtros.Contains(FArea))
                opciones.Areas = await db.Areas.AsNoTracking().Where(a => alcance == null || alcance.Contains(a.IdSede)).OrderBy(a => a.Nombre)
                    .Select(a => new OpcionAreaReporteDto { Id = a.IdArea, IdSede = a.IdSede, Nombre = a.Activo ? a.Nombre : a.Nombre + " (inactiva)" }).ToListAsync(ct);
        }

        var tiposPersona = db.TiposPersona.AsNoTracking().OrderBy(t => t.Nombre).Select(t => new OpcionFiltroDto { Valor = t.IdTipoPersona.ToString(), Texto = t.Nombre });
        List<OpcionFiltroDto> Fijas(params (string Valor, string Texto)[] valores) => valores.Select(x => new OpcionFiltroDto { Valor = x.Valor, Texto = x.Texto }).ToList();
        static List<OpcionFiltroDto> Textos(IEnumerable<string> valores, Func<string, string>? texto = null) =>
            valores.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().OrderBy(x => x).Select(x => new OpcionFiltroDto { Valor = x, Texto = texto?.Invoke(x) ?? x }).ToList();
        var movimiento = Fijas(("Entrada", "Entrada"), ("Salida", "Salida"));

        switch (codigo)
        {
            case HistorialVisitas:
                opciones.EtiquetaFecha = "Fecha de visita";
                opciones.EtiquetaTipo = "Tipo de persona";
                opciones.Tipos = await tiposPersona.ToListAsync(ct);
                opciones.Estados = Textos(await db.Visitas.AsNoTracking().Where(v => alcance == null || alcance.Contains(v.IdSede)).Select(v => v.Estado).Distinct().ToListAsync(ct),
                    TextoEstadoVisita);
                break;
            case EntradasSalidas:
                opciones.EtiquetaFecha = "Fecha del movimiento";
                opciones.EtiquetaTipo = "Movimiento";
                opciones.Tipos = movimiento;
                opciones.Estados = Fijas(("Confirmado", "Confirmado"), ("Denegado", "Denegado"));
                break;
            case Autorizaciones:
            case AutorizacionesVencidas:
                opciones.EtiquetaFecha = codigo == Autorizaciones ? "Fecha de creación" : "Fecha de vencimiento";
                opciones.EtiquetaTipo = "Modalidad";
                var autorizaciones = db.Autorizaciones.AsNoTracking().Where(a => alcance == null || alcance.Contains(a.IdSede));
                opciones.Tipos = Textos(await autorizaciones.Select(a => a.Modalidad).Distinct().ToListAsync(ct), ReglasAutorizacion.TextoModalidad);
                if (codigo == Autorizaciones) opciones.Estados = Textos(await autorizaciones.Select(a => a.Estado).Distinct().ToListAsync(ct));
                break;
            case PersonasDentro:
            case VisitasPorUbicacion:
            case VisitasPorUnidad:
                opciones.EtiquetaFecha = "Fecha de visita";
                opciones.EtiquetaTipo = "Tipo de persona";
                opciones.Tipos = await tiposPersona.ToListAsync(ct);
                break;
            case Catalogo.Permanencia:
                opciones.EtiquetaFecha = "Fecha de entrada";
                opciones.Estados = Fijas(("Abierta", "En curso"), ("Cerrada", "Finalizada"));
                break;
            case MovimientosVehiculares:
                opciones.EtiquetaFecha = "Fecha del movimiento";
                opciones.EtiquetaTipo = "Movimiento";
                opciones.EtiquetaPersona = "Conductor, documento o placa";
                opciones.Tipos = movimiento;
                opciones.Estados = Fijas((VehiculoDentro, VehiculoDentro), (VehiculoConSalida, VehiculoConSalida), (VehiculoSalida, VehiculoSalida));
                break;
            case Catalogo.Auditoria:
                opciones.EtiquetaFecha = "Fecha del evento";
                opciones.EtiquetaTipo = "Módulo / entidad";
                opciones.EtiquetaPersona = "Correo del usuario";
                var auditoria = db.Auditorias.AsNoTracking().Where(x => x.IdOrganizacion == ambito.IdOrganizacion);
                opciones.Tipos = Textos(await auditoria.Select(x => x.Entidad).Distinct().OrderBy(x => x).Take(300).ToListAsync(ct));
                opciones.Estados = Textos(await auditoria.Select(x => x.Resultado).Distinct().ToListAsync(ct));
                break;
        }
        return opciones;
    }

    // ---------- Filtros en texto para el encabezado ----------

    public async Task<List<FiltroAplicadoDto>> DescribirFiltrosAsync(string codigo, FiltroReporte f, CancellationToken ct)
    {
        var definicion = Buscar(codigo) ?? throw new FiltroReporteInvalidoException("El reporte no existe.");
        var lista = new List<FiltroAplicadoDto>();
        void Agregar(string etiqueta, string? valor) { if (!string.IsNullOrWhiteSpace(valor)) lista.Add(new FiltroAplicadoDto { Etiqueta = etiqueta, Valor = valor }); }
        var usa = definicion.Filtros;
        if (usa.Contains(FFechas)) Agregar("Periodo", Periodo(f) ?? "Todo el historial");
        if (codigo == PersonasDentro) Agregar("Corte", "Instante de generación");
        if (usa.Contains(FSede) && f.IdSede is int s)
            Agregar("Sede", await db.Sedes.AsNoTracking().Where(x => x.IdSede == s).Select(x => x.Nombre).SingleOrDefaultAsync(ct) ?? $"#{s}");
        if (usa.Contains(FArea) && f.IdArea is int a)
            Agregar(await EtiquetaDestinoAsync(ct), await db.Areas.AsNoTracking().Where(x => x.IdArea == a).Select(x => x.Nombre).SingleOrDefaultAsync(ct) ?? $"#{a}");
        if (usa.Contains(FPersona)) Agregar(codigo == Catalogo.Auditoria ? "Usuario" : "Persona", Limpiar(f.Persona));
        if (usa.Contains(FTipo) && Limpiar(f.Tipo) is { } tipo)
        {
            var opciones = await OpcionesTipoEstadoAsync(codigo, ct);
            Agregar(opciones.EtiquetaTipo, opciones.Tipos.FirstOrDefault(x => x.Valor == tipo)?.Texto ?? tipo);
        }
        if (usa.Contains(FEstado) && Limpiar(f.Estado) is { } estado)
        {
            var opciones = await OpcionesTipoEstadoAsync(codigo, ct);
            Agregar("Estado", opciones.Estados.FirstOrDefault(x => x.Valor == estado)?.Texto ?? estado);
        }
        if (lista.Count == (usa.Contains(FFechas) ? 1 : 0)) Agregar("Otros filtros", "Ninguno");
        return lista;
    }

    /// <summary>Textos de tipo y estado (sin sedes): basta el ámbito de organización porque solo traduce valores ya elegidos.</summary>
    private Task<OpcionesFiltroReporteDto> OpcionesTipoEstadoAsync(string codigo, CancellationToken ct) =>
        OpcionesAsync(codigo, new AmbitoReporte(db.CurrentOrganizationId, null), ct);

    private static string Dia(DateOnly dia) => dia.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    public static string? Periodo(FiltroReporte f) => (f.Desde, f.Hasta) switch
    {
        (DateOnly d, DateOnly h) => $"{Dia(d)} – {Dia(h)}",
        (DateOnly d, null) => $"Desde {Dia(d)}",
        (null, DateOnly h) => $"Hasta {Dia(h)}",
        _ => null,
    };
}
