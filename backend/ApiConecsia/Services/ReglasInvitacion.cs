using ConecsIA.Domain.Entities;

namespace ApiConecsia.Services;

/// <summary>
/// Reglas centralizadas del ciclo de vida de una invitación de preautorización (RF-12, ADR-037). Funciones puras: quien llama
/// aporta la invitación, el registro y la hora local de la sede. Ningún estado cambia fuera de <see cref="Transicion"/>.
///
/// Estados persistidos: PendienteEnvio → PendienteConfirmacion (al salir el correo) → Aceptada | Rechazada | ConInconsistencias;
/// ConInconsistencias → EnCorreccion → PendienteConfirmacion (corrección + reenvío); Aceptada → IngresoRegistrado (primera entrada);
/// cualquiera no final → Cancelada (cancelar, rechazar o revocar el registro) o Vencida (pasó la vigencia sin completar el proceso).
/// «Vencida» además se deriva en cada lectura (<see cref="EstadoEfectivo"/>) y se persiste la próxima vez que algo toca la invitación.
/// Solo Aceptada e IngresoRegistrado habilitan el ingreso y el QR; la aprobación del registro y su vigencia se siguen exigiendo aparte.
/// </summary>
public static class ReglasInvitacion
{
    public const string PendienteEnvio = "PendienteEnvio", PendienteConfirmacion = "PendienteConfirmacion", Aceptada = "Aceptada", Rechazada = "Rechazada",
        ConInconsistencias = "ConInconsistencias", EnCorreccion = "EnCorreccion", Vencida = "Vencida", Cancelada = "Cancelada", IngresoRegistrado = "IngresoRegistrado";

    public const string ActorUsuario = "Usuario", ActorVisitante = "Visitante", ActorSistema = "Sistema";

    /// <summary>Tipos de <c>notificacion_acceso</c> de las invitaciones.</summary>
    public const string TipoInvitacion = "Invitacion", TipoReenvio = "InvitacionReenvio", TipoCorregida = "InvitacionCorregida",
        TipoAceptada = "InvitacionAceptada", TipoRechazada = "InvitacionRechazada", TipoInconsistencia = "InvitacionInconsistencia", TipoCancelada = "InvitacionCancelada";

    public const string RolVisitante = "Visitante", RolResponsable = "Responsable", RolSolicitante = "Solicitante";

    /// <summary>Tipos de correo al visitante que llevan enlace de confirmación (emiten un token nuevo al enviarse).</summary>
    public static bool LlevaEnlace(string tipo) => tipo is TipoInvitacion or TipoReenvio or TipoCorregida;

    public static bool EsTipoInvitacion(string tipo) => tipo.StartsWith("Invitacion", StringComparison.Ordinal);

    public static readonly string[] Todos = [PendienteEnvio, PendienteConfirmacion, Aceptada, Rechazada, ConInconsistencias, EnCorreccion, Vencida, Cancelada, IngresoRegistrado];

    /// <summary>Estados finales: no admiten más transiciones (salvo Aceptada → IngresoRegistrado / Vencida / Cancelada).</summary>
    public static bool EsFinal(string estado) => estado is Rechazada or Vencida or Cancelada or IngresoRegistrado;

    /// <summary>Estados en los que la invitación habilita el ingreso y el QR.</summary>
    public static bool HabilitaIngreso(string estado) => estado is Aceptada or IngresoRegistrado;

    /// <summary>Estados en los que el visitante puede responder (aceptar, rechazar o reportar).</summary>
    public static bool AdmiteRespuesta(string estado) => estado == PendienteConfirmacion;

    /// <summary>Estados desde los que se puede reenviar la invitación (mismo contenido, enlace nuevo).</summary>
    public static bool AdmiteReenvio(string estado) => estado is PendienteEnvio or PendienteConfirmacion;

    /// <summary>Estados desde los que un usuario autorizado puede corregir los datos.</summary>
    public static bool AdmiteCorreccion(string estado) => estado is ConInconsistencias or EnCorreccion or PendienteConfirmacion;

    private static readonly Dictionary<string, string[]> Permitidas = new()
    {
        [PendienteEnvio] = [PendienteConfirmacion, Cancelada, Vencida],
        [PendienteConfirmacion] = [PendienteConfirmacion, Aceptada, Rechazada, ConInconsistencias, Cancelada, Vencida],
        [ConInconsistencias] = [EnCorreccion, PendienteConfirmacion, Cancelada, Vencida],
        [EnCorreccion] = [PendienteConfirmacion, Cancelada, Vencida],
        [Aceptada] = [IngresoRegistrado, Cancelada, Vencida],
        [Rechazada] = [],
        [Vencida] = [],
        [Cancelada] = [],
        [IngresoRegistrado] = [],
    };

    /// <summary>Valida la transición; devuelve el error legible o null.</summary>
    public static string? Transicion(string desde, string hacia) =>
        Permitidas.TryGetValue(desde, out var destinos) && destinos.Contains(hacia)
            ? null
            : $"La invitación está {Texto(desde).ToLowerInvariant()}: no puede pasar a {Texto(hacia).ToLowerInvariant()}.";

    public static string Texto(string estado) => estado switch
    {
        PendienteEnvio => "Pendiente de envío", PendienteConfirmacion => "Pendiente de confirmación", Aceptada => "Aceptada", Rechazada => "Rechazada",
        ConInconsistencias => "Con inconsistencias", EnCorreccion => "En corrección", Vencida => "Vencida", Cancelada => "Cancelada",
        IngresoRegistrado => "Ingreso registrado", _ => estado,
    };

    /// <summary>
    /// Estado efectivo: el persistido, salvo que la invitación no haya terminado su proceso (sin ingreso) y el registro ya venció
    /// en la hora local de la sede: entonces es Vencida.
    /// </summary>
    public static string EstadoEfectivo(InvitacionAcceso invitacion, Autorizacion registro, DateTime local) =>
        !EsFinal(invitacion.Estado) && ReglasAutorizacion.Vencio(registro, local) ? Vencida : invitacion.Estado;

    /// <summary>Motivo por el que la invitación impide el ingreso (null si lo habilita). Mismo texto en la entrada, el detalle y el QR.</summary>
    public static string? MotivoBloqueo(string estadoEfectivo) => estadoEfectivo switch
    {
        Aceptada or IngresoRegistrado => null,
        PendienteEnvio or PendienteConfirmacion => "El visitante aún no ha confirmado la invitación.",
        ConInconsistencias or EnCorreccion => "La invitación tiene inconsistencias reportadas pendientes de corrección.",
        Rechazada => "El visitante rechazó la invitación.",
        Cancelada => "La invitación fue cancelada.",
        Vencida => "La invitación venció sin completarse.",
        _ => "La invitación no habilita el ingreso.",
    };

    /// <summary>
    /// Vencimiento del token: final del último día de vigencia del registro (hora local de la sede, convertido a UTC). Sin fecha
    /// final (recurrente abierto o permanente) se usa <paramref name="diasSinFin"/> días desde la emisión.
    /// </summary>
    public static DateTime ExpiracionToken(Autorizacion registro, string zonaHoraria, DateTime ahoraUtc, int diasSinFin = 30)
    {
        var ultimoDia = registro.Modalidad is ReglasAutorizacion.Unica or ReglasAutorizacion.Diaria ? registro.FechaInicio : registro.FechaFin;
        if (ultimoDia is not DateOnly dia) return ahoraUtc.AddDays(diasSinFin);
        var finLocal = dia.ToDateTime(new TimeOnly(23, 59, 59));
        try
        {
            var zona = TimeZoneInfo.FindSystemTimeZoneById(zonaHoraria);
            return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(finLocal, DateTimeKind.Unspecified), zona);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException or ArgumentException)
        {
            return DateTime.SpecifyKind(finLocal, DateTimeKind.Utc);
        }
    }

    // ---------- Campos reportables ----------

    public const string CampoNombre = "Nombre", CampoIdentificacion = "Identificacion", CampoFecha = "Fecha", CampoHorario = "Horario",
        CampoUbicacion = "Ubicacion", CampoUnidad = "Unidad", CampoResponsable = "Responsable", CampoMotivo = "Motivo";

    public static readonly string[] Campos = [CampoNombre, CampoIdentificacion, CampoFecha, CampoHorario, CampoUbicacion, CampoUnidad, CampoResponsable, CampoMotivo];

    public static string TextoCampo(string campo) => campo switch
    {
        CampoNombre => "Nombre del visitante", CampoIdentificacion => "Identificación", CampoFecha => "Fecha", CampoHorario => "Horario",
        CampoUbicacion => "Ubicación", CampoUnidad => "Unidad", CampoResponsable => "Responsable", CampoMotivo => "Motivo", _ => campo,
    };

    /// <summary>Foto de lo que ve el visitante (claves = campos reportables). Se guarda en <c>datos_enviados</c> en cada envío.</summary>
    public sealed record Datos(string Nombre, string Identificacion, string Fecha, string Horario, string Ubicacion, string Unidad, string Responsable, string Motivo)
    {
        public string? Valor(string campo) => campo switch
        {
            CampoNombre => Nombre, CampoIdentificacion => Identificacion, CampoFecha => Fecha, CampoHorario => Horario, CampoUbicacion => Ubicacion,
            CampoUnidad => Unidad, CampoResponsable => Responsable, CampoMotivo => Motivo, _ => null,
        };

        public Dictionary<string, string> ComoDiccionario() => Campos.ToDictionary(c => c, c => Valor(c) ?? "");
    }

    /// <summary>Texto del horario de la invitación: franja propia, horario efectivo por días o «Todo el día».</summary>
    public static string TextoHorario(Autorizacion a, IReadOnlyList<ReglasAcceso.Franja> horario)
    {
        if (a.HoraInicio is TimeOnly hi && a.HoraFin is TimeOnly hf) return $"{hi:HH\\:mm} a {hf:HH\\:mm}";
        if (horario.Count == 0) return "Todo el día";
        string[] dias = ["", "Lun", "Mar", "Mié", "Jue", "Vie", "Sáb", "Dom"];
        return string.Join(" · ", horario.GroupBy(f => f.DiaSemana).OrderBy(g => g.Key)
            .Select(g => $"{dias[g.Key]} {string.Join(", ", g.OrderBy(f => f.HoraInicio).Select(f => $"{f.HoraInicio:HH\\:mm}–{f.HoraFin:HH\\:mm}"))}"));
    }

    /// <summary>Texto de la fecha: un día (Única/Diaria) o el periodo.</summary>
    public static string TextoFecha(Autorizacion a) => a.Modalidad switch
    {
        ReglasAutorizacion.Unica or ReglasAutorizacion.Diaria => a.FechaInicio.ToString("dd/MM/yyyy"),
        _ => a.FechaFin is DateOnly fin ? $"{a.FechaInicio:dd/MM/yyyy} al {fin:dd/MM/yyyy}" : $"Desde {a.FechaInicio:dd/MM/yyyy}",
    };
}
