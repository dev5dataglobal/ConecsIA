using ConecsIA.Domain.Entities;

namespace ApiConecsia.Services;

/// <summary>
/// Reglas puras de los indicadores del dashboard (RF-23, PRD §10.2). Las horas son locales de la sede (ADR-008).
/// Provisional (D-99): ventana «por vencer» fija de <see cref="VentanaPorVencerHoras"/> h; «sin salida» = permanencia abierta
/// pasado el fin del horario autorizado del día de ingreso, sin margen (el aviso con margen es D-87/D-91).
/// </summary>
public static class ReglasDashboard
{
    public const int VentanaPorVencerHoras = 72;

    /// <summary>
    /// Instante local en que termina la autorización; null si no tiene fin. Temporal, Única y Diaria terminan a su hora de fin;
    /// Recurrente (y cualquier otra con fecha final) al terminar el día final.
    /// </summary>
    public static DateTime? FinLocal(string modalidad, DateOnly? fechaFin, TimeOnly? horaFin)
    {
        if (fechaFin is not DateOnly fin) return null;
        var usaHora = modalidad is ReglasAutorizacion.Temporal or ReglasAutorizacion.Unica or ReglasAutorizacion.Diaria;
        return fin.ToDateTime(usaHora && horaFin is TimeOnly h ? h : new TimeOnly(23, 59, 59));
    }

    /// <summary>La autorización vigente termina en las próximas <see cref="VentanaPorVencerHoras"/> horas.</summary>
    public static bool PorVencer(string modalidad, DateOnly? fechaFin, TimeOnly? horaFin, DateTime ahoraLocal)
    {
        var fin = FinLocal(modalidad, fechaFin, horaFin);
        return fin is DateTime f && f > ahoraLocal && f <= ahoraLocal.AddHours(VentanaPorVencerHoras);
    }

    /// <summary>Fin del horario autorizado del día de ingreso: la hora fin de la autorización o el final de ese día.</summary>
    public static DateTime FinHorarioDelDia(DateTime entradaLocal, TimeOnly? horaFin) =>
        DateOnly.FromDateTime(entradaLocal).ToDateTime(horaFin ?? new TimeOnly(23, 59, 59));

    public static bool SinSalida(DateTime entradaLocal, TimeOnly? horaFin, DateTime ahoraLocal) =>
        FinHorarioDelDia(entradaLocal, horaFin) <= ahoraLocal;
}
