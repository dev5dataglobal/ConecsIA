using ConecsIA.Application.Seguridad;

namespace ConecsIA.Application.Reportes;

/// <summary>
/// Definición de un reporte de RF-24. <see cref="ModulosFuente"/>: además de Reportes·Consultar, el usuario necesita Consultar en
/// alguno de estos módulos (la fuente de los datos); así un reporte nunca muestra lo que el usuario no podría ver en su módulo.
/// <see cref="SoloAlcanceOrganizacion"/>: los datos no tienen sede (auditoría), por lo que un usuario limitado a sedes no lo consulta.
/// </summary>
public sealed record DefinicionReporte(
    string Codigo, string Nombre, string Descripcion, string Categoria, string Icono, IReadOnlyList<string> Filtros,
    IReadOnlyList<string> ModulosFuente, bool TieneGrafico = false, bool SoloAlcanceOrganizacion = false);

public static class CatalogoReportes
{
    public const string HistorialVisitas = "historial-visitas";
    public const string EntradasSalidas = "entradas-salidas";
    public const string Autorizaciones = "autorizaciones";
    public const string AutorizacionesVencidas = "autorizaciones-vencidas";
    public const string PersonasDentro = "personas-dentro";
    public const string Permanencia = "permanencia";
    public const string VisitasPorUbicacion = "visitas-ubicacion";
    public const string VisitasPorUnidad = "visitas-unidad";
    public const string MovimientosVehiculares = "movimientos-vehiculares";
    public const string Auditoria = "auditoria";

    // Claves de filtro (las mismas que usa el frontend).
    public const string FFechas = "fechas", FSede = "sede", FArea = "area", FPersona = "persona", FTipo = "tipo", FEstado = "estado";

    private static readonly string[] Accesos = [CodigosModulo.ControlAccesos, CodigosModulo.Registro];
    private static readonly string[] FuenteAutorizaciones = [CodigosModulo.ControlAccesos, CodigosModulo.Autorizaciones];

    public static readonly IReadOnlyList<DefinicionReporte> Todos =
    [
        new(HistorialVisitas, "Historial de visitas", "Registro histórico de visitas con su anfitrión, destino, entrada, salida y estado.",
            "Visitas", "visitas", [FFechas, FSede, FArea, FPersona, FTipo, FEstado], Accesos),
        new(EntradasSalidas, "Entradas y salidas", "Movimientos de ingreso y salida de personas, incluidos los intentos denegados.",
            "Accesos", "accesos", [FFechas, FSede, FArea, FPersona, FTipo, FEstado], Accesos),
        new(Autorizaciones, "Autorizaciones", "Autorizaciones de ingreso registradas, con su vigencia, responsable y estado.",
            "Autorizaciones", "autorizaciones", [FFechas, FSede, FArea, FPersona, FTipo, FEstado], FuenteAutorizaciones),
        new(AutorizacionesVencidas, "Autorizaciones vencidas", "Autorizaciones aprobadas cuya vigencia ya terminó y los días transcurridos desde el vencimiento.",
            "Autorizaciones", "calendario", [FFechas, FSede, FArea, FPersona, FTipo], FuenteAutorizaciones),
        new(PersonasDentro, "Personas actualmente dentro", "Personas con una entrada sin salida registrada al momento de la consulta.",
            "Accesos", "personas", [FSede, FArea, FPersona, FTipo], Accesos),
        new(Permanencia, "Permanencia", "Tiempo que cada persona permaneció en la instalación, con promedios, máximos y mínimos.",
            "Accesos", "reloj", [FFechas, FSede, FArea, FPersona, FEstado], Accesos),
        new(VisitasPorUbicacion, "Visitas por ubicación", "Visitas, visitantes, entradas, salidas y pendientes de salida por sede.",
            "Visitas", "sede", [FFechas, FSede, FPersona, FTipo], Accesos, TieneGrafico: true),
        new(VisitasPorUnidad, "Visitas por unidad", "Visitas consolidadas por la unidad o destino que recibe al visitante.",
            "Visitas", "organizacion", [FFechas, FSede, FArea, FPersona, FTipo], Accesos, TieneGrafico: true),
        new(MovimientosVehiculares, "Movimientos vehiculares", "Entradas y salidas de vehículos registradas en el control de accesos vehicular.",
            "Vehículos", "vehiculos", [FFechas, FSede, FPersona, FTipo, FEstado], [CodigosModulo.Vehiculos]),
        new(Auditoria, "Auditoría", "Bitácora de auditoría de la organización: quién hizo qué, cuándo y con qué resultado.",
            "Trazabilidad", "documento", [FFechas, FPersona, FTipo, FEstado], [CodigosModulo.Auditoria], SoloAlcanceOrganizacion: true),
    ];

    public static DefinicionReporte? Buscar(string? codigo) => Todos.FirstOrDefault(x => x.Codigo == codigo);
}
