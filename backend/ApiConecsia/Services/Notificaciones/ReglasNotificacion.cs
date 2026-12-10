using System.Text.Json;
using System.Text.RegularExpressions;
using ConecsIA.Domain.Entities;

namespace ApiConecsia.Services.Notificaciones;

/// <summary>Códigos estables del catálogo de eventos (ADR-038). La fila del catálogo vive en <c>evento_catalogo</c>.</summary>
public static class CodigosEvento
{
    public const string AutorizacionSolicitada = "autorizacion.solicitada", AutorizacionAprobada = "autorizacion.aprobada",
        AutorizacionRechazada = "autorizacion.rechazada", AutorizacionProximaVencer = "autorizacion.proxima_vencer",
        AutorizacionVencida = "autorizacion.vencida", AutorizacionRevocada = "autorizacion.revocada";

    public const string InvitacionCreada = "invitacion.creada", VisitaPendiente = "visita.pendiente_autorizacion", VisitaAprobada = "visita.aprobada",
        VisitaRechazada = "visita.rechazada", VisitaLlegada = "visita.llegada", VisitaIngreso = "visita.ingreso", VisitaFinalizada = "visita.finalizada",
        VisitaSinSalida = "visita.sin_salida";

    public const string VehiculoSolicitado = "vehiculo.solicitado", VehiculoAprobado = "vehiculo.aprobado", VehiculoRechazado = "vehiculo.rechazado",
        DispositivoSolicitado = "dispositivo.solicitado", DispositivoAprobado = "dispositivo.aprobado", DispositivoRechazado = "dispositivo.rechazado",
        ObjetoRevocado = "objeto.revocado";

    public const string IngresoSinAutorizacion = "ingreso.sin_autorizacion", IngresoFueraHorario = "ingreso.fuera_horario",
        AccesoRevocadoIntento = "seguridad.acceso_revocado", QrReutilizado = "seguridad.qr_reutilizado", PermanenciaProlongada = "permanencia.prolongada";

    /// <summary>
    /// Eventos que representan algo por gestionar: admiten recordatorios y, si al enviar ya se gestionó, el correo se omite.
    /// La consulta de la notificación nunca cuenta como gestión.
    /// </summary>
    public static bool EsPendienteDeGestion(string codigo) => codigo is AutorizacionSolicitada or VisitaPendiente or VehiculoSolicitado
        or DispositivoSolicitado or PermanenciaProlongada or VisitaSinSalida or AutorizacionProximaVencer;
}

public static class Prioridades
{
    public static readonly string[] Todas = ["Baja", "Media", "Alta", "Critica"];
}

public static class EstadosAlerta
{
    public const string Nueva = "Nueva", Revisada = "Revisada", Cerrada = "Cerrada";

    /// <summary>Solo Nueva → Revisada → Cerrada (también Nueva → Cerrada). Cerrada es terminal; no hay reapertura definida.</summary>
    public static string? Validar(string desde, string hacia) => (desde, hacia) switch
    {
        (Nueva, Revisada) or (Nueva, Cerrada) or (Revisada, Cerrada) => null,
        (Cerrada, _) => "La alerta está cerrada: no admite más cambios.",
        _ => $"No se puede pasar una alerta de {desde} a {hacia}.",
    };
}

public static class EstadosEnvio
{
    public const string Pendiente = "Pendiente", EnProceso = "EnProceso", Enviado = "Enviado", Reintentando = "Reintentando", Error = "Error", Omitido = "Omitido";
}

/// <summary>Requisito de permiso: el usuario debe tener la acción sobre el módulo (código estable de app_modulos).</summary>
public sealed record RequisitoPermiso(string Modulo, string Accion);

/// <summary>
/// Reglas de destinatarios de un evento. Se unen (OR) los mecanismos activos; los requisitos de <see cref="Permisos"/> se
/// combinan con AND (el usuario debe cumplirlos todos) y siempre respetan el alcance por sede de la membresía.
/// Nunca se usan nombres ni identificadores de perfil.
/// </summary>
public sealed record ReglasDestinatarios
{
    public List<RequisitoPermiso> Permisos { get; init; } = [];
    /// <summary>Persona que recibe al visitante (anfitrión del registro).</summary>
    public bool Responsable { get; init; }
    /// <summary>Usuario que creó la solicitud.</summary>
    public bool Solicitante { get; init; }
    /// <summary>Responsables designados del destino (área) del registro.</summary>
    public bool ResponsablesArea { get; init; }
    /// <summary>Usuario responsable de la sede (designado en la sede).</summary>
    public bool ResponsableSede { get; init; }
    /// <summary>Usuarios adicionales (deben ser miembros activos de la organización).</summary>
    public List<int> Usuarios { get; init; } = [];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static ReglasDestinatarios Leer(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new();
        try { return JsonSerializer.Deserialize<ReglasDestinatarios>(json, Json) ?? new(); }
        catch (JsonException) { return new(); }
    }

    public string Serializar() => JsonSerializer.Serialize(this, Json);

    public bool Vacia => Permisos.Count == 0 && !Responsable && !Solicitante && !ResponsablesArea && !ResponsableSede && Usuarios.Count == 0;
}

/// <summary>Configuración vigente de un evento en una organización (fila propia o, sin ella, valores del catálogo).</summary>
public sealed record ConfiguracionEfectiva(
    EventoCatalogo Catalogo, bool Activo, bool AlertaInterna, bool Correo, string Prioridad, ReglasDestinatarios Reglas,
    int? UmbralMinutos, int? RecordatorioMinutos, int MaximoRecordatorios, int AgruparMinutos, int? IdPlantilla, bool Personalizada)
{
    public const int MaximoRecordatoriosDefecto = 3;

    public static ConfiguracionEfectiva Desde(EventoCatalogo c, EventoConfiguracion? x) => x is null
        ? new(c, c.ActivoDefecto || c.Obligatorio, c.AlertaDefecto || c.Obligatorio, c.CorreoDefecto && c.CorreoDisponible, c.PrioridadDefecto,
            ReglasDestinatarios.Leer(c.ReglasDefecto), null, null, MaximoRecordatoriosDefecto, 0, null, false)
        // Un evento obligatorio de seguridad conserva siempre su alerta interna, aunque la fila diga otra cosa.
        : new(c, x.Activo || c.Obligatorio, x.AlertaInterna || c.Obligatorio, x.Correo && c.CorreoDisponible, x.Prioridad,
            ReglasDestinatarios.Leer(x.Reglas), x.UmbralMinutos, x.RecordatorioMinutos, x.MaximoRecordatorios ?? MaximoRecordatoriosDefecto,
            x.AgruparMinutos ?? 0, x.IdPlantilla, true);
}

/// <summary>Variable disponible en las plantillas. Las sensibles no se admiten en el asunto.</summary>
/// <para><c>Etiqueta</c> y <c>Grupo</c> son la presentación en el editor (nombre legible y agrupación), con una sola fuente en el backend.</para>
public sealed record VariablePlantilla(string Nombre, string Descripcion, string Ejemplo, bool Sensible = false, bool Opcional = false,
    string Etiqueta = "", string Grupo = GruposVariable.Detalle);

public static class GruposVariable
{
    public const string Persona = "Persona y visita", Lugar = "Lugar y momento", Detalle = "Detalle del aviso";
}

/// <summary>
/// Plantillas con variables <c>{{nombre}}</c> de una lista cerrada: el contenido de la organización es texto, nunca código.
/// Validación: solo variables existentes y disponibles para el evento, llaves balanceadas, sin variables sensibles en el
/// asunto. Al enviar, una variable obligatoria sin valor impide el envío (información incompleta).
/// </summary>
public static partial class PlantillasNotificacion
{
    public const string TextoNoAplica = "No aplica";

    public static readonly IReadOnlyList<VariablePlantilla> Todas =
    [
        new("organizacion", "Nombre de la organización", "Torre Empresarial Norte", Etiqueta: "Organización", Grupo: GruposVariable.Detalle),
        new("evento", "Nombre del evento", "Visita pendiente de autorización", Etiqueta: "Nombre del aviso", Grupo: GruposVariable.Detalle),
        new("descripcion", "Descripción de la situación", "Se registró una visita que requiere autorización.", Etiqueta: "Descripción", Grupo: GruposVariable.Detalle),
        new("fecha_evento", "Fecha del evento (hora local de la sede)", "07/12/2026", Etiqueta: "Fecha", Grupo: GruposVariable.Lugar),
        new("hora_evento", "Hora del evento (hora local de la sede)", "09:45", Etiqueta: "Hora", Grupo: GruposVariable.Lugar),
        new("prioridad", "Prioridad configurada", "Alta", Etiqueta: "Prioridad", Grupo: GruposVariable.Detalle),
        new("sede", "Sede", "Sede Centro", Etiqueta: "Sede", Grupo: GruposVariable.Lugar),
        new("destino", "Destino o área", "Gerencia", Etiqueta: "Destino / área", Grupo: GruposVariable.Persona),
        new("nombre_visitante", "Nombre de la persona relacionada", "Laura Gómez", Etiqueta: "Nombre de la persona", Grupo: GruposVariable.Persona),
        new("identificacion_visitante", "Identificación enmascarada de la persona", "CC ****5678", Sensible: true, Opcional: true, Etiqueta: "Documento (enmascarado)", Grupo: GruposVariable.Persona),
        new("anfitrion", "Persona que recibe la visita", "ana@empresa.com", Opcional: true, Etiqueta: "Anfitrión", Grupo: GruposVariable.Persona),
        new("fecha_visita", "Fecha de inicio de la visita o autorización", "08/12/2026", Etiqueta: "Fecha de la visita", Grupo: GruposVariable.Persona),
        new("hora_llegada", "Hora de llegada registrada", "09:40", Opcional: true, Etiqueta: "Hora de llegada", Grupo: GruposVariable.Persona),
        new("punto_acceso", "Punto de acceso", "Recepción", Opcional: true, Etiqueta: "Punto de acceso", Grupo: GruposVariable.Lugar),
        new("fecha_vencimiento", "Fecha de vencimiento de la autorización", "31/12/2026", Opcional: true, Etiqueta: "Fecha de vencimiento", Grupo: GruposVariable.Lugar),
        new("usuario_accion", "Usuario que realizó la acción", "operador@empresa.com", Opcional: true, Etiqueta: "Usuario que hizo la acción", Grupo: GruposVariable.Detalle),
        new("estado_solicitud", "Estado actual de la solicitud", "Pendiente", Etiqueta: "Estado de la solicitud", Grupo: GruposVariable.Detalle),
        new("motivo", "Motivo o detalle del evento", "Fuera del horario autorizado", Opcional: true, Etiqueta: "Motivo", Grupo: GruposVariable.Detalle),
        new("objeto", "Vehículo o dispositivo", "Vehículo ABC123", Opcional: true, Etiqueta: "Vehículo o dispositivo", Grupo: GruposVariable.Persona),
        new("enlace", "Enlace al sistema (requiere iniciar sesión)", "https://app.conecsia.co/alertas?alerta=12", Etiqueta: "Enlace al sistema", Grupo: GruposVariable.Detalle),
    ];

    private static readonly Dictionary<string, VariablePlantilla> PorNombre = Todas.ToDictionary(x => x.Nombre);

    [GeneratedRegex(@"\{\{\s*([a-zA-Z0-9_\.]+)\s*\}\}")]
    private static partial Regex Marcador();

    public static IReadOnlyList<string> VariablesDe(EventoCatalogo evento) =>
        evento.Variables.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public static IEnumerable<string> Usadas(string texto) => Marcador().Matches(texto).Select(m => m.Groups[1].Value).Distinct();

    /// <summary>Errores de validación (vacío = válida).</summary>
    public static List<string> Validar(EventoCatalogo evento, string asunto, string cuerpo)
    {
        var errores = new List<string>();
        if (string.IsNullOrWhiteSpace(asunto)) errores.Add("El asunto es obligatorio.");
        if (string.IsNullOrWhiteSpace(cuerpo)) errores.Add("El contenido es obligatorio.");
        var disponibles = VariablesDe(evento).ToHashSet();
        foreach (var (campo, texto) in new[] { ("asunto", asunto ?? ""), ("contenido", cuerpo ?? "") })
        {
            // Llaves sueltas que no forman un marcador válido: probablemente una variable mal escrita.
            var sinMarcadores = Marcador().Replace(texto, "");
            if (sinMarcadores.Contains("{{") || sinMarcadores.Contains("}}")) errores.Add($"El {campo} tiene llaves {{{{ }}}} que no forman una variable válida.");
            foreach (var nombre in Usadas(texto))
            {
                if (!PorNombre.TryGetValue(nombre, out var variable)) errores.Add($"La variable {{{{{nombre}}}}} no existe.");
                else if (!disponibles.Contains(nombre)) errores.Add($"La variable {{{{{nombre}}}}} no está disponible para el evento «{evento.Nombre}».");
                else if (campo == "asunto" && variable.Sensible) errores.Add($"La variable {{{{{nombre}}}}} contiene datos personales y no puede ir en el asunto.");
            }
        }
        return errores.Distinct().ToList();
    }

    /// <summary>Reemplaza las variables. Devuelve también las obligatorias que no tienen valor (el envío no debe salir).</summary>
    public static (string Texto, List<string> Faltantes) Renderizar(string plantilla, IReadOnlyDictionary<string, string?> valores)
    {
        var faltantes = new List<string>();
        var texto = Marcador().Replace(plantilla, m =>
        {
            var nombre = m.Groups[1].Value;
            if (valores.TryGetValue(nombre, out var valor) && !string.IsNullOrWhiteSpace(valor)) return valor!;
            if (PorNombre.TryGetValue(nombre, out var v) && v.Opcional) return TextoNoAplica;
            faltantes.Add(nombre);
            return "";
        });
        return (texto, faltantes);
    }

    /// <summary>Valores de ejemplo para la vista previa.</summary>
    public static Dictionary<string, string?> Ejemplos() => Todas.ToDictionary(x => x.Nombre, x => (string?)x.Ejemplo);

    public static VariablePlantilla? Buscar(string nombre) => PorNombre.GetValueOrDefault(nombre);
}
