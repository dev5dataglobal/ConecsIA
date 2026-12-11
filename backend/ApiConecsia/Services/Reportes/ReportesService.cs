using System.Globalization;
using System.Linq.Expressions;
using ConecsIA.Application.DTOs;
using ConecsIA.Application.Interfaces;
using ConecsIA.Domain.Entities;
using ConecsIA.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using static ConecsIA.Application.Reportes.CatalogoReportes;
using Catalogo = ConecsIA.Application.Reportes.CatalogoReportes;

namespace ApiConecsia.Services.Reportes;

/// <summary>
/// Consultas de los diez reportes de RF-24 (solo lectura). Todas pasan por el filtro global de organización del DbContext
/// (auditoría, que no lo tiene, se filtra explícitamente) y por las sedes del ámbito del usuario. Fechas: días calendario en la
/// zona horaria de la sede de cada registro (ADR-008, como el historial de ADR-034); la auditoría usa la zona de la organización.
/// La misma consulta alimenta la tabla (paginada) y las exportaciones (todas las filas, con máximo): no hay datos simulados.
/// </summary>
public sealed partial class ReportesService(ConecsiaDbContext db) : IReportesService
{
    public const int TamanoMaximoPagina = 200;

    public async Task<ResultadoReporteDto> ConsultarAsync(string codigo, FiltroReporte filtro, AmbitoReporte ambito, int? maximoFilas, CancellationToken ct)
    {
        Validar(filtro);
        var definicion = Buscar(codigo) ?? throw new FiltroReporteInvalidoException("El reporte no existe.");
        var ahora = DateTime.UtcNow;
        var destino = await EtiquetaDestinoAsync(ct);
        var sedes = ambito.Sedes?.ToList();
        var resultado = codigo switch
        {
            HistorialVisitas => await HistorialVisitasAsync(filtro, sedes, destino, maximoFilas, ct),
            EntradasSalidas => await EntradasSalidasAsync(filtro, sedes, destino, maximoFilas, ct),
            Autorizaciones => await AutorizacionesAsync(filtro, sedes, destino, maximoFilas, ahora, ct),
            AutorizacionesVencidas => await AutorizacionesVencidasAsync(filtro, sedes, destino, maximoFilas, ahora, ct),
            PersonasDentro => await PersonasDentroAsync(filtro, sedes, destino, maximoFilas, ahora, ct),
            Catalogo.Permanencia => await PermanenciaAsync(filtro, sedes, destino, maximoFilas, ct),
            VisitasPorUbicacion => await VisitasPorUbicacionAsync(filtro, sedes, maximoFilas, ct),
            VisitasPorUnidad => await VisitasPorUnidadAsync(filtro, sedes, destino, maximoFilas, ct),
            MovimientosVehiculares => await MovimientosVehicularesAsync(filtro, sedes, maximoFilas, ct),
            Catalogo.Auditoria => await AuditoriaAsync(filtro, ambito.IdOrganizacion, maximoFilas, ct),
            _ => throw new FiltroReporteInvalidoException("El reporte no existe."),
        };
        resultado.Codigo = definicion.Codigo;
        resultado.Nombre = definicion.Nombre;
        resultado.GeneradoEn = ahora;
        return resultado;
    }

    // ======================================================================
    // 3.1 Historial de visitas
    // ======================================================================

    private sealed class FilaVisita
    {
        public int IdVisita { get; set; }
        public string Persona { get; set; } = "";
        public string Documento { get; set; } = "";
        public string? Empresa { get; set; }
        public string? Anfitrion { get; set; }
        public string Sede { get; set; } = "";
        public string Area { get; set; } = "";
        public DateOnly? FechaEsperada { get; set; }
        public DateTime CreadoLocal { get; set; }
        public DateTime? EntradaLocal { get; set; }
        public DateTime? SalidaLocal { get; set; }
        public string Estado { get; set; } = "";
    }

    private async Task<ResultadoReporteDto> HistorialVisitasAsync(FiltroReporte f, List<int>? sedes, string destino, int? maximo, CancellationToken ct)
    {
        var visitas = VisitasFiltradas(f, sedes, conEstado: true);
        var q =
            from v in visitas
            join p in db.Personas on v.IdPersona equals p.IdPersona
            join s in db.Sedes on v.IdSede equals s.IdSede
            join ar in db.Areas on v.IdArea equals ar.IdArea
            from pe in db.Permanencias.Where(x => x.IdVisita == v.IdVisita).DefaultIfEmpty()
            from mo in db.MembresiasOrganizacion.Where(x => x.IdMembresia == v.IdMembresiaResponsable).DefaultIfEmpty()
            from uh in db.Usuarios.Where(x => x.IdUsuario == mo.IdUsuario).DefaultIfEmpty()
            from ph in db.Personas.Where(x => x.IdPersona == mo.IdPersona).DefaultIfEmpty()
            select new FilaVisita
            {
                IdVisita = v.IdVisita, Persona = p.Nombres + " " + p.Apellidos, Documento = p.NumeroDocumento, Empresa = p.EmpresaProcedencia,
                Anfitrion = ph != null ? ph.Nombres + " " + ph.Apellidos : uh.Correo,
                Sede = s.Nombre, Area = ar.Nombre, FechaEsperada = v.FechaEsperada,
                CreadoLocal = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(v.CreadoEn, s.ZonaHoraria),
                EntradaLocal = pe == null ? null : TimeZoneInfo.ConvertTimeBySystemTimeZoneId(pe.AbiertaEn, s.ZonaHoraria),
                SalidaLocal = pe == null || pe.CerradaEn == null ? null : TimeZoneInfo.ConvertTimeBySystemTimeZoneId(pe.CerradaEn.Value, s.ZonaHoraria),
                Estado = v.Estado,
            };
        var columnas = new List<Col<FilaVisita>>
        {
            new("id", "N.º visita", "numero", x => x.IdVisita, x => x.IdVisita),
            new("persona", "Visitante", "texto", x => x.Persona, x => x.Persona),
            new("documento", "Documento", "texto", x => x.Documento, x => x.Documento),
            new("empresa", "Empresa", "texto", x => x.Empresa, x => x.Empresa),
            new("anfitrion", "Recibe", "texto", x => x.Anfitrion),
            new("sede", "Sede", "texto", x => x.Sede, x => x.Sede),
            new("area", destino, "texto", x => x.Area, x => x.Area),
            new("fecha", "Fecha", "fecha", x => x.FechaEsperada ?? DateOnly.FromDateTime(x.CreadoLocal), x => x.CreadoLocal),
            new("entrada", "Hora de entrada", "hora", x => Hora(x.EntradaLocal), x => x.EntradaLocal),
            new("salida", "Hora de salida", "hora", x => Hora(x.SalidaLocal), x => x.SalidaLocal),
            new("estado", "Estado", "estado", x => TextoEstadoVisita(x.Estado), x => x.Estado),
        };
        var resultado = await EjecutarAsync(q, columnas, f, maximo, "fecha", true, x => x.IdVisita, ct);
        var conteo = await visitas.GroupBy(_ => 1).Select(g => new
        {
            Total = g.Count(),
            Visitantes = g.Select(x => x.IdPersona).Distinct().Count(),
            EnCurso = g.Count(x => x.Estado == ReglasVisita.Ingreso),
            Finalizadas = g.Count(x => x.Estado == ReglasVisita.Finalizada),
        }).SingleOrDefaultAsync(ct);
        resultado.Indicadores =
        [
            Indicador("total", "Visitas", conteo?.Total ?? 0),
            Indicador("visitantes", "Visitantes distintos", conteo?.Visitantes ?? 0),
            Indicador("enCurso", "En curso (sin salida)", conteo?.EnCurso ?? 0),
            Indicador("finalizadas", "Finalizadas", conteo?.Finalizadas ?? 0),
        ];
        resultado.Nota = "Fechas y horas en la zona horaria de cada sede. Una visita en curso no tiene hora de salida.";
        return resultado;
    }

    // ======================================================================
    // 3.2 Entradas y salidas
    // ======================================================================

    private sealed class FilaMovimiento
    {
        public long IdMovimiento { get; set; }
        public string Persona { get; set; } = "";
        public string Documento { get; set; } = "";
        public string Tipo { get; set; } = "";
        public DateTime OcurridoLocal { get; set; }
        public string Sede { get; set; } = "";
        public string PuntoAcceso { get; set; } = "";
        public string? Area { get; set; }
        public string? Operador { get; set; }
        public string Resultado { get; set; } = "";
        public string? Motivo { get; set; }
    }

    private async Task<ResultadoReporteDto> EntradasSalidasAsync(FiltroReporte f, List<int>? sedes, string destino, int? maximo, CancellationToken ct)
    {
        var movimientos = db.MovimientosAcceso.AsNoTracking().Where(m => sedes == null || sedes.Contains(m.IdSede));
        if (f.IdSede is int idSede) movimientos = movimientos.Where(m => m.IdSede == idSede);
        if (f.IdArea is int idArea)
            movimientos = movimientos.Where(m => db.Autorizaciones.Any(a => a.IdAutorizacion == m.IdAutorizacion && a.IdArea == idArea)
                || db.Visitas.Any(v => v.IdVisita == m.IdVisita && v.IdArea == idArea));
        if (Patron(f.Persona) is { } patron)
            movimientos = movimientos.Where(m => db.Personas.Any(p => p.IdPersona == m.IdPersona && (EF.Functions.ILike(p.NumeroDocumento, patron)
                || EF.Functions.ILike(p.NumeroDocumentoNormalizado, patron) || EF.Functions.ILike(p.Nombres + " " + p.Apellidos, patron))));
        if (Limpiar(f.Tipo) is { } tipo) movimientos = movimientos.Where(m => m.TipoMovimiento == tipo);
        if (Limpiar(f.Estado) is { } estado) movimientos = movimientos.Where(m => m.Resultado == estado);
        if (f.Desde is DateOnly d)
        {
            var desde = Inicio(d);
            movimientos = movimientos.Where(m => db.Sedes.Any(s => s.IdSede == m.IdSede && TimeZoneInfo.ConvertTimeBySystemTimeZoneId(m.OcurridoEn, s.ZonaHoraria) >= desde));
        }
        if (f.Hasta is DateOnly h)
        {
            var hasta = FinExclusivo(h);
            movimientos = movimientos.Where(m => db.Sedes.Any(s => s.IdSede == m.IdSede && TimeZoneInfo.ConvertTimeBySystemTimeZoneId(m.OcurridoEn, s.ZonaHoraria) < hasta));
        }

        var q =
            from m in movimientos
            join p in db.Personas on m.IdPersona equals p.IdPersona
            join s in db.Sedes on m.IdSede equals s.IdSede
            join z in db.PuntosAcceso on m.IdPuntoAcceso equals z.IdPuntoAcceso
            from v in db.Visitas.Where(x => x.IdVisita == m.IdVisita).DefaultIfEmpty()
            from a in db.Autorizaciones.Where(x => x.IdAutorizacion == m.IdAutorizacion).DefaultIfEmpty()
            from ar in db.Areas.Where(x => x.IdArea == (v != null ? v.IdArea : a.IdArea)).DefaultIfEmpty()
            from u in db.Usuarios.Where(x => x.IdUsuario == m.IdUsuarioRegistra).DefaultIfEmpty()
            select new FilaMovimiento
            {
                IdMovimiento = m.IdMovimiento, Persona = p.Nombres + " " + p.Apellidos, Documento = p.NumeroDocumento, Tipo = m.TipoMovimiento,
                OcurridoLocal = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(m.OcurridoEn, s.ZonaHoraria), Sede = s.Nombre, PuntoAcceso = z.Nombre,
                Area = ar.Nombre, Operador = u.Correo, Resultado = m.Resultado, Motivo = m.MotivoDenegacion,
            };
        var columnas = new List<Col<FilaMovimiento>>
        {
            new("persona", "Persona", "texto", x => x.Persona, x => x.Persona),
            new("documento", "Documento", "texto", x => x.Documento, x => x.Documento),
            new("tipo", "Movimiento", "estado", x => x.Tipo, x => x.Tipo),
            new("fecha", "Fecha", "fecha", x => DateOnly.FromDateTime(x.OcurridoLocal), x => x.OcurridoLocal),
            new("hora", "Hora", "hora", x => TimeOnly.FromDateTime(x.OcurridoLocal)),
            new("sede", "Sede", "texto", x => x.Sede, x => x.Sede),
            new("punto", "Punto de acceso", "texto", x => x.PuntoAcceso, x => x.PuntoAcceso),
            new("area", destino, "texto", x => x.Area, x => x.Area),
            new("operador", "Registrado por", "texto", x => x.Operador, x => x.Operador),
            new("estado", "Estado", "estado", x => x.Resultado == "Denegado" ? "Denegado" : "Confirmado", x => x.Resultado),
            new("motivo", "Motivo de denegación", "texto", x => x.Motivo),
        };
        var resultado = await EjecutarAsync(q, columnas, f, maximo, "fecha", true, x => x.IdMovimiento, ct);
        var conteo = await movimientos.GroupBy(_ => 1).Select(g => new
        {
            Total = g.Count(),
            Entradas = g.Count(x => x.TipoMovimiento == "Entrada" && x.Resultado == "Confirmado"),
            Salidas = g.Count(x => x.TipoMovimiento == "Salida" && x.Resultado == "Confirmado"),
            Denegados = g.Count(x => x.Resultado == "Denegado"),
        }).SingleOrDefaultAsync(ct);
        resultado.Indicadores =
        [
            Indicador("total", "Movimientos", conteo?.Total ?? 0),
            Indicador("entradas", "Entradas confirmadas", conteo?.Entradas ?? 0),
            Indicador("salidas", "Salidas confirmadas", conteo?.Salidas ?? 0),
            Indicador("denegados", "Intentos denegados", conteo?.Denegados ?? 0),
        ];
        resultado.Nota = "Fecha y hora en la zona horaria de la sede del movimiento.";
        return resultado;
    }

    // ======================================================================
    // 3.3 Autorizaciones y 3.4 Autorizaciones vencidas
    // ======================================================================

    private sealed class FilaAutorizacion
    {
        public int IdAutorizacion { get; set; }
        public string Persona { get; set; } = "";
        public string Documento { get; set; } = "";
        public string? Decisor { get; set; }
        public string Origen { get; set; } = "";
        public string? Anfitrion { get; set; }
        public string Sede { get; set; } = "";
        public string ZonaHoraria { get; set; } = "UTC";
        public string Area { get; set; } = "";
        public string Modalidad { get; set; } = "";
        public DateTime CreadoLocal { get; set; }
        public DateTime? DecididoLocal { get; set; }
        public DateOnly FechaInicio { get; set; }
        public DateOnly? FechaFin { get; set; }
        public TimeOnly? HoraInicio { get; set; }
        public TimeOnly? HoraFin { get; set; }
        public int? Cupo { get; set; }
        public int Consumidos { get; set; }
        public string Estado { get; set; } = "";
        public DateOnly HoyLocal { get; set; }
        public string Vigencia { get; set; } = "";
    }

    private IQueryable<Autorizacion> AutorizacionesFiltradas(FiltroReporte f, List<int>? sedes)
    {
        var q = db.Autorizaciones.AsNoTracking().Where(a => sedes == null || sedes.Contains(a.IdSede));
        if (f.IdSede is int idSede) q = q.Where(a => a.IdSede == idSede);
        if (f.IdArea is int idArea) q = q.Where(a => a.IdArea == idArea);
        if (Patron(f.Persona) is { } patron)
            q = q.Where(a => db.Personas.Any(p => p.IdPersona == a.IdPersona && (EF.Functions.ILike(p.NumeroDocumento, patron)
                || EF.Functions.ILike(p.NumeroDocumentoNormalizado, patron) || EF.Functions.ILike(p.Nombres + " " + p.Apellidos, patron))));
        if (Limpiar(f.Tipo) is { } modalidad) q = q.Where(a => a.Modalidad == modalidad);
        return q;
    }

    private IQueryable<FilaAutorizacion> ProyectarAutorizaciones(IQueryable<Autorizacion> origen) =>
        from a in origen
        join p in db.Personas on a.IdPersona equals p.IdPersona
        join s in db.Sedes on a.IdSede equals s.IdSede
        join ar in db.Areas on a.IdArea equals ar.IdArea
        from ud in db.Usuarios.Where(x => x.IdUsuario == a.IdUsuarioDecide).DefaultIfEmpty()
        from mo in db.MembresiasOrganizacion.Where(x => x.IdMembresia == a.IdMembresiaResponsable).DefaultIfEmpty()
        from uh in db.Usuarios.Where(x => x.IdUsuario == mo.IdUsuario).DefaultIfEmpty()
        from ph in db.Personas.Where(x => x.IdPersona == mo.IdPersona).DefaultIfEmpty()
        select new FilaAutorizacion
        {
            IdAutorizacion = a.IdAutorizacion, Persona = p.Nombres + " " + p.Apellidos, Documento = p.NumeroDocumento,
            Decisor = ud.Correo, Origen = a.Origen, Anfitrion = ph != null ? ph.Nombres + " " + ph.Apellidos : uh.Correo,
            Sede = s.Nombre, ZonaHoraria = s.ZonaHoraria, Area = ar.Nombre, Modalidad = a.Modalidad,
            CreadoLocal = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(a.CreadoEn, s.ZonaHoraria),
            DecididoLocal = a.DecididoEn == null ? null : TimeZoneInfo.ConvertTimeBySystemTimeZoneId(a.DecididoEn.Value, s.ZonaHoraria),
            FechaInicio = a.FechaInicio, FechaFin = a.FechaFin, HoraInicio = a.HoraInicio, HoraFin = a.HoraFin,
            Cupo = a.CupoIngresos, Consumidos = a.IngresosConsumidos, Estado = a.Estado,
        };

    /// <summary>Vigencia calculada con la regla del sistema (ReglasAutorizacion) en la hora local de la sede.</summary>
    private static void CompletarVigencia(List<FilaAutorizacion> filas, DateTime ahora)
    {
        foreach (var x in filas)
        {
            var local = ReglasVisita.HoraLocal(ahora, x.ZonaHoraria);
            x.HoyLocal = DateOnly.FromDateTime(local);
            var cupo = ReglasVisita.CupoEfectivo(new Autorizacion { CupoIngresos = x.Cupo, Modalidad = x.Modalidad });
            x.Vigencia = ReglasAutorizacion.Vigencia(x.Estado, x.Modalidad, x.FechaInicio, x.FechaFin, x.HoraInicio, x.HoraFin, cupo, x.Consumidos, local) switch
            {
                "NoAplica" => "—",
                var v => v,
            };
        }
    }

    /// <summary>
    /// Predicado SQL de «vencida» con el día y la hora locales de cada sede. PostgreSQL no puede convertir un parámetro de zona
    /// horaria en la traducción de EF, así que el instante local se calcula aquí una vez por zona y se compara por grupo de sedes.
    /// </summary>
    private async Task<Expression<Func<Autorizacion, bool>>> PredicadoVencidaAsync(List<int>? sedes, DateTime ahora, CancellationToken ct)
    {
        var zonas = await db.Sedes.AsNoTracking().Where(s => sedes == null || sedes.Contains(s.IdSede)).Select(s => new { s.IdSede, s.ZonaHoraria }).ToListAsync(ct);
        Expression<Func<Autorizacion, bool>> predicado = a => false;
        foreach (var zona in zonas.GroupBy(x => x.ZonaHoraria))
        {
            var local = ReglasVisita.HoraLocal(ahora, zona.Key);
            var hoy = DateOnly.FromDateTime(local);
            var hora = TimeOnly.FromDateTime(local);
            var ids = zona.Select(x => x.IdSede).ToList();
            Expression<Func<Autorizacion, bool>> parte = a => ids.Contains(a.IdSede) && (a.FechaFin < hoy ||
                (a.FechaFin == hoy && a.HoraFin != null && a.HoraFin <= hora &&
                 (a.Modalidad == ReglasAutorizacion.Temporal || a.Modalidad == ReglasAutorizacion.Unica || a.Modalidad == ReglasAutorizacion.Diaria)));
            predicado = O(predicado, parte);
        }
        return predicado;
    }

    private static Expression<Func<T, bool>> O<T>(Expression<Func<T, bool>> izquierda, Expression<Func<T, bool>> derecha)
    {
        var parametro = izquierda.Parameters[0];
        var cuerpo = new ReemplazarParametro(derecha.Parameters[0], parametro).Visit(derecha.Body);
        return Expression.Lambda<Func<T, bool>>(Expression.OrElse(izquierda.Body, cuerpo), parametro);
    }

    private sealed class ReemplazarParametro(ParameterExpression anterior, ParameterExpression nuevo) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == anterior ? nuevo : base.VisitParameter(node);
    }

    private static string Autoriza(FilaAutorizacion x) =>
        x.Decisor ?? (x.Origen == "Politica" ? "Automática (política)" : x.Estado == ReglasAutorizacion.Pendiente ? "Pendiente de decisión" : "—");

    private async Task<ResultadoReporteDto> AutorizacionesAsync(FiltroReporte f, List<int>? sedes, string destino, int? maximo, DateTime ahora, CancellationToken ct)
    {
        var autorizaciones = AutorizacionesFiltradas(f, sedes);
        if (Limpiar(f.Estado) is { } estado) autorizaciones = autorizaciones.Where(a => a.Estado == estado);
        // Rango de fechas sobre la fecha de creación, en la hora local de la sede.
        if (f.Desde is DateOnly d)
        {
            var desde = Inicio(d);
            autorizaciones = autorizaciones.Where(a => db.Sedes.Any(s => s.IdSede == a.IdSede && TimeZoneInfo.ConvertTimeBySystemTimeZoneId(a.CreadoEn, s.ZonaHoraria) >= desde));
        }
        if (f.Hasta is DateOnly h)
        {
            var hasta = FinExclusivo(h);
            autorizaciones = autorizaciones.Where(a => db.Sedes.Any(s => s.IdSede == a.IdSede && TimeZoneInfo.ConvertTimeBySystemTimeZoneId(a.CreadoEn, s.ZonaHoraria) < hasta));
        }
        var columnas = new List<Col<FilaAutorizacion>>
        {
            new("id", "Id", "numero", x => x.IdAutorizacion, x => x.IdAutorizacion),
            new("persona", "Persona autorizada", "texto", x => x.Persona, x => x.Persona),
            new("documento", "Documento", "texto", x => x.Documento, x => x.Documento),
            new("autoriza", "Autorizado por", "texto", Autoriza, x => x.Decisor),
            new("anfitrion", "Anfitrión", "texto", x => x.Anfitrion),
            new("sede", "Sede", "texto", x => x.Sede, x => x.Sede),
            new("area", destino, "texto", x => x.Area, x => x.Area),
            new("modalidad", "Modalidad", "texto", x => ReglasAutorizacion.TextoModalidad(x.Modalidad), x => x.Modalidad),
            new("creacion", "Creación", "fechaHora", x => x.CreadoLocal, x => x.CreadoLocal),
            new("inicio", "Inicio", "fecha", x => x.FechaInicio, x => x.FechaInicio),
            new("vencimiento", "Vencimiento", "fecha", x => x.FechaFin, x => x.FechaFin),
            new("estado", "Estado", "estado", x => x.Estado, x => x.Estado),
            new("vigencia", "Vigencia", "estado", x => x.Vigencia),
        };
        var resultado = await EjecutarAsync(ProyectarAutorizaciones(autorizaciones), columnas, f, maximo, "creacion", true, x => x.IdAutorizacion, ct,
            filas => CompletarVigencia(filas, ahora));
        var conteo = await autorizaciones.GroupBy(_ => 1).Select(g => new
        {
            Total = g.Count(),
            Pendientes = g.Count(x => x.Estado == ReglasAutorizacion.Pendiente),
            Aprobadas = g.Count(x => x.Estado == ReglasAutorizacion.Aprobada),
            Cerradas = g.Count(x => x.Estado == ReglasAutorizacion.Rechazada || x.Estado == "Revocada" || x.Estado == "Cancelada"),
        }).SingleOrDefaultAsync(ct);
        resultado.Indicadores =
        [
            Indicador("total", "Autorizaciones", conteo?.Total ?? 0),
            Indicador("pendientes", "Pendientes", conteo?.Pendientes ?? 0),
            Indicador("aprobadas", "Aprobadas", conteo?.Aprobadas ?? 0),
            Indicador("cerradas", "Rechazadas, revocadas o canceladas", conteo?.Cerradas ?? 0),
        ];
        resultado.Nota = "El rango de fechas filtra por la fecha de creación. «Aprobada» no implica vigente: la columna Vigencia aplica fechas, horario y cupo.";
        return resultado;
    }

    private async Task<ResultadoReporteDto> AutorizacionesVencidasAsync(FiltroReporte f, List<int>? sedes, string destino, int? maximo, DateTime ahora, CancellationToken ct)
    {
        // Misma regla que ReglasAutorizacion.Vencio, evaluada en SQL con la hora local de cada sede: terminó la fecha final o,
        // el último día, la hora final de una Temporal, Única o Diaria. Incluye las marcadas «Vencida» por el proceso histórico.
        var autorizaciones = AutorizacionesFiltradas(f, sedes)
            .Where(a => (a.Estado == ReglasAutorizacion.Aprobada || a.Estado == "Vencida") && a.FechaFin != null)
            .Where(await PredicadoVencidaAsync(sedes, ahora, ct));
        // Rango de fechas sobre la fecha de vencimiento.
        if (f.Desde is DateOnly d) autorizaciones = autorizaciones.Where(a => a.FechaFin >= d);
        if (f.Hasta is DateOnly h) autorizaciones = autorizaciones.Where(a => a.FechaFin <= h);
        var columnas = new List<Col<FilaAutorizacion>>
        {
            new("id", "Id", "numero", x => x.IdAutorizacion, x => x.IdAutorizacion),
            new("persona", "Persona autorizada", "texto", x => x.Persona, x => x.Persona),
            new("documento", "Documento", "texto", x => x.Documento, x => x.Documento),
            new("sede", "Sede", "texto", x => x.Sede, x => x.Sede),
            new("area", destino, "texto", x => x.Area, x => x.Area),
            new("responsable", "Responsable", "texto", x => x.Anfitrion),
            new("modalidad", "Modalidad", "texto", x => ReglasAutorizacion.TextoModalidad(x.Modalidad), x => x.Modalidad),
            new("autorizacion", "Fecha de autorización", "fecha", x => DateOnly.FromDateTime(x.DecididoLocal ?? x.CreadoLocal), x => x.CreadoLocal),
            new("vencimiento", "Vencimiento", "fecha", x => x.FechaFin, x => x.FechaFin),
            // Más días vencida = vencimiento más antiguo: ordena al revés que la fecha.
            new("dias", "Días vencida", "numero", x => x.FechaFin is DateOnly fin ? x.HoyLocal.DayNumber - fin.DayNumber : null, x => x.FechaFin, Invertido: true),
            new("estado", "Estado", "estado", x => x.Estado == "Vencida" ? "Vencida" : "Aprobada · vencida"),
        };
        var resultado = await EjecutarAsync(ProyectarAutorizaciones(autorizaciones), columnas, f, maximo, "vencimiento", true, x => x.IdAutorizacion, ct,
            filas => CompletarVigencia(filas, ahora));
        var conteo = await autorizaciones.GroupBy(_ => 1).Select(g => new
        {
            Total = g.Count(),
            Personas = g.Select(x => x.IdPersona).Distinct().Count(),
            Recurrentes = g.Count(x => x.Modalidad == ReglasAutorizacion.Recurrente || x.Modalidad == ReglasAutorizacion.Temporal),
        }).SingleOrDefaultAsync(ct);
        resultado.Indicadores =
        [
            Indicador("total", "Autorizaciones vencidas", conteo?.Total ?? 0),
            Indicador("personas", "Personas afectadas", conteo?.Personas ?? 0),
            Indicador("periodicas", "Temporales o recurrentes", conteo?.Recurrentes ?? 0),
        ];
        resultado.Nota = "Vencida = aprobada cuya fecha (y hora final, si aplica) ya pasó en la hora local de la sede. El rango de fechas filtra por la fecha de vencimiento. Las agotadas por cupo no se incluyen.";
        return resultado;
    }

    // ======================================================================
    // 3.5 Personas actualmente dentro y 3.6 Permanencia
    // ======================================================================

    private sealed class FilaPermanencia
    {
        public int IdPermanencia { get; set; }
        public string Persona { get; set; } = "";
        public string Documento { get; set; } = "";
        public string? Empresa { get; set; }
        public string Sede { get; set; } = "";
        public string Area { get; set; } = "";
        public string? PuntoEntrada { get; set; }
        public string? Anfitrion { get; set; }
        public DateTime AbiertaEn { get; set; }
        public DateTime EntradaLocal { get; set; }
        public DateTime? SalidaLocal { get; set; }
        public long? DuracionSegundos { get; set; }
        public string Estado { get; set; } = "";
    }

    private IQueryable<Permanencia> PermanenciasFiltradas(FiltroReporte f, List<int>? sedes)
    {
        var q = db.Permanencias.AsNoTracking().Where(x => sedes == null || sedes.Contains(x.IdSede));
        if (f.IdSede is int idSede) q = q.Where(x => x.IdSede == idSede);
        if (f.IdArea is int idArea) q = q.Where(x => db.Visitas.Any(v => v.IdVisita == x.IdVisita && v.IdArea == idArea));
        if (Patron(f.Persona) is { } patron)
            q = q.Where(x => db.Personas.Any(p => p.IdPersona == x.IdPersona && (EF.Functions.ILike(p.NumeroDocumento, patron)
                || EF.Functions.ILike(p.NumeroDocumentoNormalizado, patron) || EF.Functions.ILike(p.Nombres + " " + p.Apellidos, patron))));
        return q;
    }

    private IQueryable<FilaPermanencia> ProyectarPermanencias(IQueryable<Permanencia> origen) =>
        from pe in origen
        join v in db.Visitas on pe.IdVisita equals v.IdVisita
        join p in db.Personas on pe.IdPersona equals p.IdPersona
        join s in db.Sedes on pe.IdSede equals s.IdSede
        join ar in db.Areas on v.IdArea equals ar.IdArea
        from m in db.MovimientosAcceso.Where(x => x.IdMovimiento == pe.IdMovimientoEntrada).DefaultIfEmpty()
        from z in db.PuntosAcceso.Where(x => x.IdPuntoAcceso == m.IdPuntoAcceso).DefaultIfEmpty()
        from mo in db.MembresiasOrganizacion.Where(x => x.IdMembresia == v.IdMembresiaResponsable).DefaultIfEmpty()
        from uh in db.Usuarios.Where(x => x.IdUsuario == mo.IdUsuario).DefaultIfEmpty()
        from ph in db.Personas.Where(x => x.IdPersona == mo.IdPersona).DefaultIfEmpty()
        select new FilaPermanencia
        {
            IdPermanencia = pe.IdPermanencia, Persona = p.Nombres + " " + p.Apellidos, Documento = p.NumeroDocumento, Empresa = p.EmpresaProcedencia,
            Sede = s.Nombre, Area = ar.Nombre, PuntoEntrada = z.Nombre, Anfitrion = ph != null ? ph.Nombres + " " + ph.Apellidos : uh.Correo,
            AbiertaEn = pe.AbiertaEn, EntradaLocal = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(pe.AbiertaEn, s.ZonaHoraria),
            SalidaLocal = pe.CerradaEn == null ? null : TimeZoneInfo.ConvertTimeBySystemTimeZoneId(pe.CerradaEn.Value, s.ZonaHoraria),
            DuracionSegundos = pe.DuracionSegundos, Estado = pe.Estado,
        };

    private async Task<ResultadoReporteDto> PersonasDentroAsync(FiltroReporte f, List<int>? sedes, string destino, int? maximo, DateTime ahora, CancellationToken ct)
    {
        // Presencia = permanencia abierta: se abre con la entrada y se cierra con la salida (no se infiere de movimientos sueltos).
        var abiertas = PermanenciasFiltradas(f, sedes).Where(x => x.Estado == "Abierta");
        if (EnteroDe(f.Tipo) is int tipo) abiertas = abiertas.Where(x => db.Personas.Any(p => p.IdPersona == x.IdPersona && p.IdTipoPersona == tipo));
        var columnas = new List<Col<FilaPermanencia>>
        {
            new("persona", "Persona", "texto", x => x.Persona, x => x.Persona),
            new("documento", "Documento", "texto", x => x.Documento, x => x.Documento),
            new("empresa", "Empresa", "texto", x => x.Empresa, x => x.Empresa),
            new("sede", "Sede", "texto", x => x.Sede, x => x.Sede),
            new("area", destino, "texto", x => x.Area, x => x.Area),
            new("fecha", "Fecha de ingreso", "fecha", x => DateOnly.FromDateTime(x.EntradaLocal), x => x.AbiertaEn),
            new("hora", "Hora de ingreso", "hora", x => TimeOnly.FromDateTime(x.EntradaLocal)),
            // Más tiempo dentro = entrada más antigua: ordena al revés que el instante de entrada.
            new("tiempo", "Tiempo dentro", "duracion", x => Math.Max(0L, (long)(ahora - x.AbiertaEn).TotalSeconds), x => x.AbiertaEn, Invertido: true),
            new("anfitrion", "Anfitrión", "texto", x => x.Anfitrion),
        };
        var resultado = await EjecutarAsync(ProyectarPermanencias(abiertas), columnas, f, maximo, "fecha", false, x => x.IdPermanencia, ct);
        var conteo = await abiertas.GroupBy(_ => 1).Select(g => new { Total = g.Count(), Sedes = g.Select(x => x.IdSede).Distinct().Count(), Primera = g.Min(x => x.AbiertaEn) })
            .SingleOrDefaultAsync(ct);
        resultado.Indicadores =
        [
            Indicador("dentro", "Personas dentro", conteo?.Total ?? 0),
            Indicador("sedes", "Sedes con personas", conteo?.Sedes ?? 0),
            new() { Clave = "maximo", Etiqueta = "Mayor tiempo dentro", Formato = "duracion", Valor = conteo is null ? null : (decimal)Math.Max(0, (long)(ahora - conteo.Primera).TotalSeconds) },
        ];
        resultado.Nota = "Corte: instante de la consulta. Solo personas con entrada confirmada y sin salida registrada.";
        return resultado;
    }

    private async Task<ResultadoReporteDto> PermanenciaAsync(FiltroReporte f, List<int>? sedes, string destino, int? maximo, CancellationToken ct)
    {
        var permanencias = PermanenciasFiltradas(f, sedes);
        if (Limpiar(f.Estado) is { } estado) permanencias = permanencias.Where(x => x.Estado == estado);
        if (f.Desde is DateOnly d)
        {
            var desde = Inicio(d);
            permanencias = permanencias.Where(x => db.Sedes.Any(s => s.IdSede == x.IdSede && TimeZoneInfo.ConvertTimeBySystemTimeZoneId(x.AbiertaEn, s.ZonaHoraria) >= desde));
        }
        if (f.Hasta is DateOnly h)
        {
            var hasta = FinExclusivo(h);
            permanencias = permanencias.Where(x => db.Sedes.Any(s => s.IdSede == x.IdSede && TimeZoneInfo.ConvertTimeBySystemTimeZoneId(x.AbiertaEn, s.ZonaHoraria) < hasta));
        }
        var columnas = new List<Col<FilaPermanencia>>
        {
            new("persona", "Persona", "texto", x => x.Persona, x => x.Persona),
            new("documento", "Documento", "texto", x => x.Documento, x => x.Documento),
            new("sede", "Sede", "texto", x => x.Sede, x => x.Sede),
            new("area", destino, "texto", x => x.Area, x => x.Area),
            new("fecha", "Fecha", "fecha", x => DateOnly.FromDateTime(x.EntradaLocal), x => x.AbiertaEn),
            new("entrada", "Hora de entrada", "hora", x => TimeOnly.FromDateTime(x.EntradaLocal)),
            new("salida", "Salida", "fechaHora", x => x.SalidaLocal, x => x.SalidaLocal),
            // Una permanencia abierta no tiene duración final: se deja vacía en lugar de inventarla.
            new("duracion", "Permanencia", "duracion", x => x.DuracionSegundos, x => x.DuracionSegundos),
            new("estado", "Estado", "estado", x => x.Estado == "Abierta" ? "En curso" : "Finalizada", x => x.Estado),
        };
        var resultado = await EjecutarAsync(ProyectarPermanencias(permanencias), columnas, f, maximo, "fecha", true, x => x.IdPermanencia, ct);
        var conteo = await permanencias.GroupBy(_ => 1).Select(g => new
        {
            Total = g.Count(),
            Abiertas = g.Count(x => x.Estado == "Abierta"),
            Promedio = g.Where(x => x.Estado == "Cerrada").Average(x => (double?)x.DuracionSegundos),
            Maxima = g.Where(x => x.Estado == "Cerrada").Max(x => x.DuracionSegundos),
            Minima = g.Where(x => x.Estado == "Cerrada").Min(x => x.DuracionSegundos),
        }).SingleOrDefaultAsync(ct);
        resultado.Indicadores =
        [
            Indicador("total", "Permanencias", conteo?.Total ?? 0),
            Indicador("abiertas", "En curso (sin salida)", conteo?.Abiertas ?? 0),
            new() { Clave = "promedio", Etiqueta = "Permanencia promedio", Formato = "duracion", Valor = conteo?.Promedio is double p ? Math.Round((decimal)p) : null },
            new() { Clave = "maxima", Etiqueta = "Permanencia máxima", Formato = "duracion", Valor = conteo?.Maxima },
            new() { Clave = "minima", Etiqueta = "Permanencia mínima", Formato = "duracion", Valor = conteo?.Minima },
        ];
        resultado.Nota = "Promedio, máxima y mínima se calculan solo con permanencias finalizadas; las que siguen en curso no tienen salida ni duración final.";
        return resultado;
    }

    // ======================================================================
    // 3.7 Visitas por ubicación y 3.8 Visitas por unidad (agregados)
    // ======================================================================

    private sealed class FilaUbicacion
    {
        public int IdSede { get; set; }
        public string Sede { get; set; } = "";
        public long Visitas { get; set; }
        public long Visitantes { get; set; }
        public long Entradas { get; set; }
        public long Salidas { get; set; }
        public long Pendientes { get; set; }
    }

    private async Task<ResultadoReporteDto> VisitasPorUbicacionAsync(FiltroReporte f, List<int>? sedes, int? maximo, CancellationToken ct)
    {
        var visitas = VisitasFiltradas(f, sedes, conEstado: false, conArea: false);
        var porSede = await visitas.GroupBy(v => v.IdSede)
            .Select(g => new { IdSede = g.Key, Total = g.Count(), Visitantes = g.Select(x => x.IdPersona).Distinct().Count() }).ToListAsync(ct);
        var movimientos = await db.MovimientosAcceso.AsNoTracking()
            .Where(m => m.Resultado == "Confirmado" && visitas.Any(v => v.IdVisita == m.IdVisita))
            .GroupBy(m => new { m.IdSede, m.TipoMovimiento }).Select(g => new { g.Key.IdSede, g.Key.TipoMovimiento, Total = g.Count() }).ToListAsync(ct);
        var pendientes = await db.Permanencias.AsNoTracking()
            .Where(pe => pe.Estado == "Abierta" && visitas.Any(v => v.IdVisita == pe.IdVisita))
            .GroupBy(pe => pe.IdSede).Select(g => new { IdSede = g.Key, Total = g.Count() }).ToListAsync(ct);
        var ids = porSede.Select(x => x.IdSede).ToList();
        var nombres = await db.Sedes.AsNoTracking().Where(s => ids.Contains(s.IdSede)).ToDictionaryAsync(s => s.IdSede, s => s.Nombre, ct);
        var filas = porSede.Select(x => new FilaUbicacion
        {
            IdSede = x.IdSede, Sede = nombres.GetValueOrDefault(x.IdSede, $"Sede {x.IdSede}"), Visitas = x.Total, Visitantes = x.Visitantes,
            Entradas = movimientos.Where(m => m.IdSede == x.IdSede && m.TipoMovimiento == "Entrada").Sum(m => (long)m.Total),
            Salidas = movimientos.Where(m => m.IdSede == x.IdSede && m.TipoMovimiento == "Salida").Sum(m => (long)m.Total),
            Pendientes = pendientes.Where(p => p.IdSede == x.IdSede).Sum(p => (long)p.Total),
        }).ToList();
        var columnas = new List<Col<FilaUbicacion>>
        {
            new("sede", "Ubicación", "texto", x => x.Sede, x => x.Sede),
            new("visitas", "Total de visitas", "numero", x => x.Visitas, x => x.Visitas),
            new("visitantes", "Personas visitantes", "numero", x => x.Visitantes, x => x.Visitantes),
            new("entradas", "Entradas registradas", "numero", x => x.Entradas, x => x.Entradas),
            new("salidas", "Salidas registradas", "numero", x => x.Salidas, x => x.Salidas),
            new("pendientes", "Pendientes de salida", "numero", x => x.Pendientes, x => x.Pendientes),
        };
        var resultado = EjecutarEnMemoria(filas, columnas, f, maximo, "visitas", true, x => x.Sede);
        resultado.Indicadores =
        [
            Indicador("visitas", "Visitas", filas.Sum(x => x.Visitas)),
            Indicador("ubicaciones", "Ubicaciones con visitas", filas.Count),
            Indicador("entradas", "Entradas registradas", filas.Sum(x => x.Entradas)),
            Indicador("pendientes", "Pendientes de salida", filas.Sum(x => x.Pendientes)),
        ];
        var grafico = filas.OrderByDescending(x => x.Visitas).ThenBy(x => x.Sede).Take(12).ToList();
        resultado.Grafico = new GraficoReporteDto
        {
            Titulo = "Comparativo por ubicación",
            Categorias = grafico.Select(x => x.Sede).ToList(),
            Series =
            [
                new() { Etiqueta = "Visitas", Valores = grafico.Select(x => x.Visitas).ToList() },
                new() { Etiqueta = "Entradas", Valores = grafico.Select(x => x.Entradas).ToList() },
                new() { Etiqueta = "Salidas", Valores = grafico.Select(x => x.Salidas).ToList() },
            ],
        };
        resultado.Nota = "Cada visita es un episodio de ingreso; un visitante cuenta una vez por sede aunque tenga varias visitas. Entradas y salidas son movimientos confirmados de esas visitas.";
        return resultado;
    }

    private sealed class FilaUnidad
    {
        public int IdArea { get; set; }
        public string Area { get; set; } = "";
        public string Sede { get; set; } = "";
        public long Visitas { get; set; }
        public long Visitantes { get; set; }
        public DateOnly? Primera { get; set; }
        public DateOnly? Ultima { get; set; }
        public long Activas { get; set; }
        public long Finalizadas { get; set; }
    }

    private async Task<ResultadoReporteDto> VisitasPorUnidadAsync(FiltroReporte f, List<int>? sedes, string destino, int? maximo, CancellationToken ct)
    {
        var visitas = VisitasFiltradas(f, sedes, conEstado: false);
        var grupos = await visitas.GroupBy(v => v.IdArea).Select(g => new
        {
            IdArea = g.Key,
            Total = g.Count(),
            Visitantes = g.Select(x => x.IdPersona).Distinct().Count(),
            Activas = g.Count(x => x.Estado == ReglasVisita.Ingreso),
            Finalizadas = g.Count(x => x.Estado == ReglasVisita.Finalizada),
            Primera = g.Min(x => x.CreadoEn),
            Ultima = g.Max(x => x.CreadoEn),
        }).ToListAsync(ct);
        var ids = grupos.Select(x => x.IdArea).ToList();
        var areas = await (from ar in db.Areas.AsNoTracking()
                           join s in db.Sedes on ar.IdSede equals s.IdSede
                           where ids.Contains(ar.IdArea)
                           select new { ar.IdArea, ar.Nombre, Sede = s.Nombre, s.ZonaHoraria }).ToDictionaryAsync(x => x.IdArea, ct);
        var filas = grupos.Select(x =>
        {
            var area = areas.GetValueOrDefault(x.IdArea);
            var zona = area?.ZonaHoraria ?? "UTC";
            return new FilaUnidad
            {
                IdArea = x.IdArea, Area = area?.Nombre ?? $"#{x.IdArea}", Sede = area?.Sede ?? "", Visitas = x.Total, Visitantes = x.Visitantes,
                Activas = x.Activas, Finalizadas = x.Finalizadas,
                Primera = DateOnly.FromDateTime(ReglasVisita.HoraLocal(x.Primera, zona)), Ultima = DateOnly.FromDateTime(ReglasVisita.HoraLocal(x.Ultima, zona)),
            };
        }).ToList();
        var columnas = new List<Col<FilaUnidad>>
        {
            new("area", destino, "texto", x => x.Area, x => x.Area),
            new("sede", "Ubicación", "texto", x => x.Sede, x => x.Sede),
            new("visitas", "Total de visitas", "numero", x => x.Visitas, x => x.Visitas),
            new("visitantes", "Personas visitantes", "numero", x => x.Visitantes, x => x.Visitantes),
            new("primera", "Primera visita", "fecha", x => x.Primera, x => x.Primera),
            new("ultima", "Última visita", "fecha", x => x.Ultima, x => x.Ultima),
            new("activas", "Visitas activas", "numero", x => x.Activas, x => x.Activas),
            new("finalizadas", "Visitas finalizadas", "numero", x => x.Finalizadas, x => x.Finalizadas),
        };
        var resultado = EjecutarEnMemoria(filas, columnas, f, maximo, "visitas", true, x => x.Area);
        resultado.Indicadores =
        [
            Indicador("visitas", "Visitas", filas.Sum(x => x.Visitas)),
            Indicador("unidades", $"{destino} con visitas", filas.Count),
            Indicador("activas", "Visitas activas", filas.Sum(x => x.Activas)),
            Indicador("finalizadas", "Visitas finalizadas", filas.Sum(x => x.Finalizadas)),
        ];
        var grafico = filas.OrderByDescending(x => x.Visitas).ThenBy(x => x.Area).Take(12).ToList();
        resultado.Grafico = new GraficoReporteDto
        {
            Titulo = $"Comparativo por {destino.ToLower(CultureInfo.GetCultureInfo("es-CO"))}",
            Categorias = grafico.Select(x => string.IsNullOrEmpty(x.Sede) ? x.Area : $"{x.Area} · {x.Sede}").ToList(),
            Series =
            [
                new() { Etiqueta = "Visitas", Valores = grafico.Select(x => x.Visitas).ToList() },
                new() { Etiqueta = "Activas", Valores = grafico.Select(x => x.Activas).ToList() },
                new() { Etiqueta = "Finalizadas", Valores = grafico.Select(x => x.Finalizadas).ToList() },
            ],
        };
        resultado.Nota = "Activas = visitas con ingreso y sin salida; finalizadas = con salida registrada. Primera y última visita en la hora local de la sede.";
        return resultado;
    }

    // ======================================================================
    // 3.9 Movimientos vehiculares
    // ======================================================================

    public const string VehiculoDentro = "Dentro", VehiculoConSalida = "Con salida", VehiculoSalida = "Salida registrada";

    private sealed class FilaVehiculo
    {
        public long IdMovimiento { get; set; }
        public string Placa { get; set; } = "";
        public string? TipoVehiculo { get; set; }
        public string Conductor { get; set; } = "";
        public string Documento { get; set; } = "";
        public string Tipo { get; set; } = "";
        public DateTime OcurridoLocal { get; set; }
        public string Sede { get; set; } = "";
        public string PuntoAcceso { get; set; } = "";
        public string? Operador { get; set; }
        public bool TieneSalida { get; set; }
    }

    private async Task<ResultadoReporteDto> MovimientosVehicularesAsync(FiltroReporte f, List<int>? sedes, int? maximo, CancellationToken ct)
    {
        var movimientos = db.MovimientosObjeto.AsNoTracking().Where(m => m.TipoObjeto == "Vehiculo" && (sedes == null || sedes.Contains(m.IdSede)));
        if (f.IdSede is int idSede) movimientos = movimientos.Where(m => m.IdSede == idSede);
        if (Patron(f.Persona) is { } patron)
            movimientos = movimientos.Where(m => db.Personas.Any(p => p.IdPersona == m.IdPersonaResponsable && (EF.Functions.ILike(p.NumeroDocumento, patron)
                    || EF.Functions.ILike(p.NumeroDocumentoNormalizado, patron) || EF.Functions.ILike(p.Nombres + " " + p.Apellidos, patron)))
                || db.Vehiculos.Any(v => v.IdVehiculo == m.IdVehiculo && (EF.Functions.ILike(v.Placa, patron) || EF.Functions.ILike(v.PlacaNormalizada, patron))));
        if (Limpiar(f.Tipo) is { } tipo) movimientos = movimientos.Where(m => m.TipoMovimiento == tipo);
        switch (Limpiar(f.Estado))
        {
            case VehiculoDentro:
                movimientos = movimientos.Where(m => m.TipoMovimiento == "Entrada" && !db.MovimientosObjeto.Any(x => x.IdMovimientoEntrada == m.IdMovimientoObjeto));
                break;
            case VehiculoConSalida:
                movimientos = movimientos.Where(m => m.TipoMovimiento == "Entrada" && db.MovimientosObjeto.Any(x => x.IdMovimientoEntrada == m.IdMovimientoObjeto));
                break;
            case VehiculoSalida:
                movimientos = movimientos.Where(m => m.TipoMovimiento == "Salida");
                break;
            case null: break;
            default: throw new FiltroReporteInvalidoException("El estado no es válido para movimientos vehiculares.");
        }
        if (f.Desde is DateOnly d)
        {
            var desde = Inicio(d);
            movimientos = movimientos.Where(m => db.Sedes.Any(s => s.IdSede == m.IdSede && TimeZoneInfo.ConvertTimeBySystemTimeZoneId(m.OcurridoEn, s.ZonaHoraria) >= desde));
        }
        if (f.Hasta is DateOnly h)
        {
            var hasta = FinExclusivo(h);
            movimientos = movimientos.Where(m => db.Sedes.Any(s => s.IdSede == m.IdSede && TimeZoneInfo.ConvertTimeBySystemTimeZoneId(m.OcurridoEn, s.ZonaHoraria) < hasta));
        }
        var q =
            from m in movimientos
            join v in db.Vehiculos on m.IdVehiculo equals v.IdVehiculo
            join p in db.Personas on m.IdPersonaResponsable equals p.IdPersona
            join s in db.Sedes on m.IdSede equals s.IdSede
            join z in db.PuntosAcceso on m.IdPuntoAcceso equals z.IdPuntoAcceso
            from u in db.Usuarios.Where(x => x.IdUsuario == m.IdUsuarioRegistra).DefaultIfEmpty()
            select new FilaVehiculo
            {
                IdMovimiento = m.IdMovimientoObjeto, Placa = v.Placa, TipoVehiculo = v.Tipo, Conductor = p.Nombres + " " + p.Apellidos, Documento = p.NumeroDocumento,
                Tipo = m.TipoMovimiento, OcurridoLocal = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(m.OcurridoEn, s.ZonaHoraria), Sede = s.Nombre,
                PuntoAcceso = z.Nombre, Operador = u.Correo,
                TieneSalida = db.MovimientosObjeto.Any(x => x.IdMovimientoEntrada == m.IdMovimientoObjeto),
            };
        var columnas = new List<Col<FilaVehiculo>>
        {
            new("placa", "Placa", "texto", x => x.Placa, x => x.Placa),
            new("tipoVehiculo", "Tipo de vehículo", "texto", x => x.TipoVehiculo, x => x.TipoVehiculo),
            new("conductor", "Conductor", "texto", x => x.Conductor, x => x.Conductor),
            new("documento", "Documento", "texto", x => x.Documento, x => x.Documento),
            new("tipo", "Movimiento", "estado", x => x.Tipo, x => x.Tipo),
            new("fecha", "Fecha", "fecha", x => DateOnly.FromDateTime(x.OcurridoLocal), x => x.OcurridoLocal),
            new("hora", "Hora", "hora", x => TimeOnly.FromDateTime(x.OcurridoLocal)),
            new("sede", "Ubicación", "texto", x => x.Sede, x => x.Sede),
            new("punto", "Punto de acceso", "texto", x => x.PuntoAcceso, x => x.PuntoAcceso),
            new("operador", "Registrado por", "texto", x => x.Operador, x => x.Operador),
            new("estado", "Estado", "estado", x => x.Tipo == "Salida" ? VehiculoSalida : x.TieneSalida ? VehiculoConSalida : VehiculoDentro),
        };
        var resultado = await EjecutarAsync(q, columnas, f, maximo, "fecha", true, x => x.IdMovimiento, ct);
        var conteo = await movimientos.GroupBy(_ => 1).Select(g => new
        {
            Total = g.Count(),
            Entradas = g.Count(x => x.TipoMovimiento == "Entrada"),
            Salidas = g.Count(x => x.TipoMovimiento == "Salida"),
            Vehiculos = g.Select(x => x.IdVehiculo).Distinct().Count(),
        }).SingleOrDefaultAsync(ct);
        resultado.Indicadores =
        [
            Indicador("total", "Movimientos", conteo?.Total ?? 0),
            Indicador("entradas", "Entradas", conteo?.Entradas ?? 0),
            Indicador("salidas", "Salidas", conteo?.Salidas ?? 0),
            Indicador("vehiculos", "Vehículos distintos", conteo?.Vehiculos ?? 0),
        ];
        resultado.Nota = "Movimientos del control vehicular (movimiento_objeto). «Dentro»: entrada sin salida registrada. Conductor: persona responsable del ingreso.";
        return resultado;
    }

    // ======================================================================
    // 3.10 Auditoría
    // ======================================================================

    private sealed class FilaAuditoria
    {
        public long IdAuditoria { get; set; }
        public DateTime OcurridoLocal { get; set; }
        public string? Usuario { get; set; }
        public string TipoActor { get; set; } = "";
        public string Accion { get; set; } = "";
        public string Entidad { get; set; } = "";
        public string IdRegistro { get; set; } = "";
        public string Resultado { get; set; } = "";
        public string? Anterior { get; set; }
        public string? Nuevo { get; set; }
        public string? DireccionIp { get; set; }
    }

    // Se leen hasta 4 000 caracteres de cada valor para describirlo; la descripción final se recorta a 300.
    private const int LargoLecturaAuditoria = 4000;

    private async Task<ResultadoReporteDto> AuditoriaAsync(FiltroReporte f, int idOrganizacion, int? maximo, CancellationToken ct)
    {
        var zona = await db.Organizaciones.AsNoTracking().Where(x => x.IdOrganizacion == idOrganizacion).Select(x => x.ZonaHoraria).SingleOrDefaultAsync(ct) ?? "UTC";
        // auditoria no tiene filtro global (id_organizacion admite nulo): se filtra explícitamente por la organización activa.
        var registros = db.Auditorias.AsNoTracking().Where(x => x.IdOrganizacion == idOrganizacion);
        if (Patron(f.Persona) is { } patron)
            registros = registros.Where(x => db.Usuarios.Any(u => u.IdUsuario == x.IdUsuario && EF.Functions.ILike(u.Correo, patron)));
        if (Limpiar(f.Tipo) is { } entidad) registros = registros.Where(x => x.Entidad == entidad);
        if (Limpiar(f.Estado) is { } resultadoFiltro) registros = registros.Where(x => x.Resultado == resultadoFiltro);
        if (f.Desde is DateOnly d)
        {
            var desde = Inicio(d);
            registros = registros.Where(x => TimeZoneInfo.ConvertTimeBySystemTimeZoneId(x.OcurridoEn, zona) >= desde);
        }
        if (f.Hasta is DateOnly h)
        {
            var hasta = FinExclusivo(h);
            registros = registros.Where(x => TimeZoneInfo.ConvertTimeBySystemTimeZoneId(x.OcurridoEn, zona) < hasta);
        }
        var q =
            from x in registros
            from u in db.Usuarios.Where(u => u.IdUsuario == x.IdUsuario).DefaultIfEmpty()
            select new FilaAuditoria
            {
                IdAuditoria = x.IdAuditoria, OcurridoLocal = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(x.OcurridoEn, zona), Usuario = u.Correo, TipoActor = x.TipoActor,
                Accion = x.Accion, Entidad = x.Entidad, IdRegistro = x.IdRegistro, Resultado = x.Resultado,
                Anterior = x.ValorAnterior!.Substring(0, LargoLecturaAuditoria),
                Nuevo = x.ValorNuevo!.Substring(0, LargoLecturaAuditoria),
                DireccionIp = x.DireccionIp,
            };
        var columnas = new List<Col<FilaAuditoria>>
        {
            new("fecha", "Fecha y hora", "fechaHora", x => x.OcurridoLocal, x => x.OcurridoLocal),
            new("usuario", "Usuario", "texto", x => x.Usuario ?? x.TipoActor, x => x.Usuario),
            new("accion", "Acción", "texto", x => DescripcionAuditoria.Humanizar(x.Accion), x => x.Accion),
            new("modulo", "Módulo / entidad", "texto", x => DescripcionAuditoria.Humanizar(x.Entidad), x => x.Entidad),
            new("registro", "Registro afectado", "texto", x => x.IdRegistro, x => x.IdRegistro),
            new("resultado", "Resultado", "estado", x => x.Resultado, x => x.Resultado),
            new("detalle", "Descripción", "texto", x => DescripcionAuditoria.Describir(x.Accion, x.Anterior, x.Nuevo)),
            new("ip", "Dirección IP", "texto", x => DescripcionAuditoria.Ip(x.DireccionIp)),
        };
        var resultado = await EjecutarAsync(q, columnas, f, maximo, "fecha", true, x => x.IdAuditoria, ct);
        var conteo = await registros.GroupBy(_ => 1).Select(g => new
        {
            Total = g.Count(),
            Usuarios = g.Where(x => x.IdUsuario != null).Select(x => x.IdUsuario).Distinct().Count(),
            NoExitosos = g.Count(x => x.Resultado != "Exitoso"),
        }).SingleOrDefaultAsync(ct);
        resultado.Indicadores =
        [
            Indicador("total", "Eventos", conteo?.Total ?? 0),
            Indicador("usuarios", "Usuarios distintos", conteo?.Usuarios ?? 0),
            Indicador("noExitosos", "Resultados no exitosos", conteo?.NoExitosos ?? 0),
        ];
        resultado.Nota = $"Hora local de la organización ({zona}). La auditoría es de solo inserción: el reporte no la modifica. La descripción resume en texto los datos registrados (en modificaciones, los campos que cambiaron) hasta {DescripcionAuditoria.LargoMaximo} caracteres.";
        return resultado;
    }

    // ======================================================================
    // Visitas: filtros comunes
    // ======================================================================

    private IQueryable<Visita> VisitasFiltradas(FiltroReporte f, List<int>? sedes, bool conEstado, bool conArea = true)
    {
        var q = db.Visitas.AsNoTracking().Where(v => sedes == null || sedes.Contains(v.IdSede));
        if (f.IdSede is int idSede) q = q.Where(v => v.IdSede == idSede);
        if (conArea && f.IdArea is int idArea) q = q.Where(v => v.IdArea == idArea);
        if (Patron(f.Persona) is { } patron)
            q = q.Where(v => db.Personas.Any(p => p.IdPersona == v.IdPersona && (EF.Functions.ILike(p.NumeroDocumento, patron)
                || EF.Functions.ILike(p.NumeroDocumentoNormalizado, patron) || EF.Functions.ILike(p.Nombres + " " + p.Apellidos, patron))));
        if (EnteroDe(f.Tipo) is int tipo) q = q.Where(v => db.Personas.Any(p => p.IdPersona == v.IdPersona && p.IdTipoPersona == tipo));
        if (conEstado && Limpiar(f.Estado) is { } estado) q = q.Where(v => v.Estado == estado);
        // Fecha de la visita: la esperada (o la del ingreso) y, si no existe, el día local de su creación en la sede.
        if (f.Desde is DateOnly d)
        {
            var desde = Inicio(d);
            q = q.Where(v => v.FechaEsperada != null ? v.FechaEsperada >= d
                : db.Sedes.Any(s => s.IdSede == v.IdSede && TimeZoneInfo.ConvertTimeBySystemTimeZoneId(v.CreadoEn, s.ZonaHoraria) >= desde));
        }
        if (f.Hasta is DateOnly h)
        {
            var hasta = FinExclusivo(h);
            q = q.Where(v => v.FechaEsperada != null ? v.FechaEsperada <= h
                : db.Sedes.Any(s => s.IdSede == v.IdSede && TimeZoneInfo.ConvertTimeBySystemTimeZoneId(v.CreadoEn, s.ZonaHoraria) < hasta));
        }
        return q;
    }

    private static string TextoEstadoVisita(string estado) => estado == ReglasVisita.Ingreso ? "En curso" : estado;
}
