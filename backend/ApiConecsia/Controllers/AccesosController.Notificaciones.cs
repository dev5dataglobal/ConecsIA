using ApiConecsia.Helpers;
using ApiConecsia.Services;
using ApiConecsia.Services.Notificaciones;
using ConecsIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ApiConecsia.Controllers;

/// <summary>
/// Publicación de eventos al motor centralizado (ADR-038). El controlador solo informa el hecho y su clave de deduplicación;
/// destinatarios, canales, plantillas y envío los decide el motor con la configuración de la organización.
/// «Visita» = registro cuya categoría exige invitación (RF-12); el resto son autorizaciones (D-88, Propuesta).
/// </summary>
public sealed partial class AccesosController
{
    /// <summary>Ventana en la que los intentos repetidos sobre un mismo registro son un único evento de seguridad.</summary>
    private const int VentanaIntentosMinutos = 10;
    private const string MotivoYaDentro = "La persona ya está dentro de esta sede; registra antes su salida.";

    private async Task<bool> EsVisitaAsync(Autorizacion registro, CancellationToken ct) =>
        registro.IdCategoriaAcceso is int c && await Db.CategoriasAcceso.AsNoTracking().Where(x => x.IdCategoriaAcceso == c).Select(x => x.ExigeInvitacion).FirstOrDefaultAsync(ct);

    private Task PublicarRegistroAsync(string codigo, Autorizacion r, string clave, CancellationToken ct, object? datos = null, long? idMovimiento = null, int? idVisita = null) =>
        eventos.PublicarAsync(new EventoNegocio(OrganizacionActiva, codigo, clave)
        {
            IdSede = r.IdSede, Entidad = "Autorizacion", IdEntidad = r.IdAutorizacion.ToString(), IdAutorizacion = r.IdAutorizacion, IdPersona = r.IdPersona,
            IdUsuarioActor = User.IdUsuario(), Datos = datos, IdMovimiento = idMovimiento, IdVisita = idVisita,
        }, ct);

    private Task PublicarObjetoAsync(string codigo, AutorizacionObjeto o, CancellationToken ct, string? motivo = null) =>
        eventos.PublicarAsync(new EventoNegocio(OrganizacionActiva, codigo, o.IdAutorizacionObjeto.ToString())
        {
            IdSede = o.IdSede, Entidad = "AutorizacionObjeto", IdEntidad = o.IdAutorizacionObjeto.ToString(), IdAutorizacion = o.IdAutorizacion, IdPersona = o.IdPersona,
            IdUsuarioActor = User.IdUsuario(), Datos = motivo is null ? null : new { motivo },
        }, ct);

    private static string CodigoObjeto(AutorizacionObjeto o, string accion) => (o.TipoObjeto == "Vehiculo", accion) switch
    {
        (_, "Revocar") => CodigosEvento.ObjetoRevocado,
        (true, "Solicitar") => CodigosEvento.VehiculoSolicitado,
        (true, "Aprobar") => CodigosEvento.VehiculoAprobado,
        (true, _) => CodigosEvento.VehiculoRechazado,
        (false, "Solicitar") => CodigosEvento.DispositivoSolicitado,
        (false, "Aprobar") => CodigosEvento.DispositivoAprobado,
        _ => CodigosEvento.DispositivoRechazado,
    };

    /// <summary>
    /// Clasifica un ingreso denegado: acceso revocado, ingreso único ya utilizado (reutilización de QR), fuera de horario o sin
    /// autorización vigente. «Ya está dentro» no es un intento sin autorización y no genera evento.
    /// </summary>
    private static string? ClasificarDenegacion(Autorizacion registro, IReadOnlyCollection<string> bloqueos, IReadOnlyCollection<string> horario)
    {
        if (registro.Estado == ReglasAcceso.Revocada) return CodigosEvento.AccesoRevocadoIntento;
        if (registro.CupoIngresos is int cupo && registro.IngresosConsumidos >= cupo) return CodigosEvento.QrReutilizado;
        if (bloqueos.Any(x => x != MotivoYaDentro)) return CodigosEvento.IngresoSinAutorizacion;
        return horario.Count > 0 ? CodigosEvento.IngresoFueraHorario : null;
    }

    /// <summary>Motivo de un QR inactivo → evento de seguridad (null = no aplica, p. ej. token de otra organización).</summary>
    private static string? ClasificarQr(string? motivo) => motivo switch
    {
        CarnetService.Revocado => CodigosEvento.AccesoRevocadoIntento,
        CarnetService.Agotado => CodigosEvento.QrReutilizado,
        CarnetService.FueraDeHorario => CodigosEvento.IngresoFueraHorario,
        CarnetService.Vencido or CarnetService.AunNoInicia or CarnetService.InvitacionNoConfirmada => CodigosEvento.IngresoSinAutorizacion,
        _ => null,
    };

    /// <summary>Intento de ingreso (escaneo o registro): un evento por registro, tipo y ventana de 10 minutos.</summary>
    private Task PublicarIntentoAsync(string codigo, Autorizacion registro, IEnumerable<string> motivos, string? punto, CancellationToken ct, long? idMovimiento = null) =>
        PublicarRegistroAsync(codigo, registro, $"{registro.IdAutorizacion}:{PublicadorEventos.Ventana(DateTime.UtcNow, VentanaIntentosMinutos)}", ct,
            new { motivo = string.Join(" ", motivos.Distinct()), punto }, idMovimiento);
}
