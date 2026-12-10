import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Icono, type NombreIcono } from '../../shared/ui/Icono'
import { Selector } from '../../shared/ui/Selector'
import { Campo, Dialogo, EstadoConsulta } from '../administracion/componentes'
import { iniciales, mensajeError } from '../administracion/utilidades'
import { useAcciones } from '../modulos/apiModulos'
import { consultarNotificacionesAcceso, reenviarCorreoAcceso } from '../carnet/apiCarnet'
import {
  consultarAcceso, consultarBitacora, decidirAcceso, decidirObjeto, nuevaClave, registrarEntrada, registrarMovimientoObjeto, textoModalidad,
  DIAS, type AccionObjeto, type AccionRegistro, type EstadoAcceso, type ObjetoAcceso, type OpcionesAcceso, type RegistroAcceso, type VigenciaAcceso,
} from './apiControlAccesos'
import { condiciones, condicionesCortas, enSede, instante, motivosError, TEXTO_ESTADO, TEXTO_VIGENCIA } from './formato'
import { EstadoInvitacionEtiqueta, InvitacionAcceso } from './InvitacionAcceso'

export function EstadoAccesoEtiqueta({ estado, vigencia }: { estado: EstadoAcceso; vigencia?: VigenciaAcceso }) {
  const extra = vigencia ? TEXTO_VIGENCIA[vigencia] : ''
  return (
    <span className="au-estado-grupo">
      <span className="ad-estatus au-estado" data-estado={estado}>{TEXTO_ESTADO[estado] ?? estado}</span>
      {extra && <span className="au-vigencia" data-vigencia={vigencia}>{extra}</span>}
    </span>
  )
}

/** Ícono de bloque del detalle en una baldosa violeta tenue (decorativo, aria-hidden). */
function IconoBloque({ nombre }: { nombre: NombreIcono }) {
  return <Icono nombre={nombre} className="dt-icono" />
}

/** Instante del último cambio conocido: creación, decisión o la transición más reciente. */
function ultimoCambio(a: RegistroAcceso) {
  return [a.creadoEn, a.decididoEn, ...(a.historial ?? []).map((t) => t.ocurridoEn)].filter((x): x is string => Boolean(x))
    .reduce((m, x) => (new Date(x) > new Date(m) ? x : m))
}

/** Resumen de la decisión: quién decidió y en qué estado quedó el registro (o si sigue pendiente). */
function estadoDecision(a: RegistroAcceso) {
  const estado = TEXTO_ESTADO[a.estado] ?? a.estado
  if (a.estado === 'Pendiente') return 'Pendiente de decisión'
  if (a.decididoPor) return `${estado} por ${a.decididoPor}`
  if (a.origen === 'Politica') return `${estado} por política de la categoría`
  return estado
}

/** Chip con el usuario que hizo el cambio o registró el movimiento. */
function Actor({ nombre }: { nombre: string }) {
  return <span className="dt-actor"><Icono nombre="perfil" />{nombre}</span>
}

const ACCIONES: Record<AccionRegistro, { titulo: string; boton: string; exitoso: string; motivo: string | null; peligro: boolean }> = {
  aprobar: { titulo: 'Aprobar acceso', boton: 'Aprobar', exitoso: 'Acceso aprobado. Rige según sus fechas y horario.', motivo: null, peligro: false },
  rechazar: { titulo: 'Rechazar acceso', boton: 'Rechazar', exitoso: 'Acceso rechazado. Se conserva en el historial.', motivo: 'Motivo del rechazo', peligro: true },
  revocar: { titulo: 'Revocar acceso', boton: 'Revocar', exitoso: 'Acceso revocado: no habilita nuevos ingresos.', motivo: 'Motivo de la revocación', peligro: true },
  cancelar: { titulo: 'Cancelar acceso', boton: 'Cancelar registro', exitoso: 'Registro cancelado.', motivo: 'Motivo de la cancelación', peligro: true },
}
const TEXTO_OBJETO: Record<string, string> = { Pendiente: 'Pendiente', Aprobada: 'Aprobado', Rechazada: 'Rechazado', Revocada: 'Revocado' }
const TEXTO_EVENTO: Record<string, string> = {
  Crear: 'Registro creado', AprobarPorPolitica: 'Aprobado por política de la categoría', Aprobar: 'Aprobado', Rechazar: 'Rechazado', Revocar: 'Revocado',
  Cancelar: 'Cancelado', CambiarHorario: 'Horario modificado', Solicitar: 'Objeto solicitado', RegistrarEntrada: 'Entrada', RegistrarSalida: 'Salida',
  IngresoFueraDeHorario: 'Ingreso fuera de horario (alerta)', Migrar: 'Migrado desde Visitas', Registrar: 'Visita registrada (módulo anterior)',
  RegistrarEntradaObjeto: 'Entrada del objeto', RegistrarSalidaObjeto: 'Salida del objeto',
  CrearInvitacion: 'Invitación registrada', ReenviarInvitacion: 'Invitación reenviada', RevisarInvitacion: 'Invitación en corrección',
  CorregirInvitacion: 'Invitación corregida', AceptarInvitacion: 'El visitante aceptó la invitación', RechazarInvitacion: 'El visitante rechazó la invitación',
  ReportarInconsistencia: 'El visitante reportó datos incorrectos', VencerInvitacion: 'Invitación vencida',
}

/**
 * Detalle del registro de acceso: condiciones, motivos actuales de ingreso, decisiones (persona y objetos por separado),
 * entrada por un punto de acceso, historial de estados, movimientos y bitácora inmutable.
 */
export function DetalleAcceso({ id, opciones, onClose, onAviso }: { id: number; opciones: OpcionesAcceso | undefined; onClose: () => void; onAviso: (m: string) => void }) {
  const control = useAcciones('control_accesos')
  const autorizaciones = useAcciones('autorizaciones')
  const vehiculosMod = useAcciones('vehiculos')
  const dispositivosMod = useAcciones('dispositivos')
  const queryClient = useQueryClient()
  const [conObjetos, setConObjetos] = useState(true)
  const detalle = useQuery({ queryKey: ['accesos', 'detalle', id], queryFn: () => consultarAcceso(id) })
  const [accion, setAccion] = useState<AccionRegistro | null>(null)
  const [motivo, setMotivo] = useState('')
  const [errorMotivo, setErrorMotivo] = useState<string | null>(null)
  const [verBitacora, setVerBitacora] = useState(false)
  const bitacora = useQuery({ queryKey: ['accesos', 'bitacora', id], queryFn: () => consultarBitacora(id), enabled: verBitacora })
  const refrescar = (resultado?: RegistroAcceso) => {
    if (resultado) queryClient.setQueryData(['accesos', 'detalle', id], resultado)
    void queryClient.invalidateQueries({ queryKey: ['accesos'], predicate: (q) => !(q.queryKey[1] === 'detalle' && q.queryKey[2] === id && resultado) })
  }
  const decidir = useMutation({
    mutationFn: (a: AccionRegistro) => decidirAcceso(id, a, motivo.trim() || null, a === 'aprobar' && ofreceObjetos(detalle.data) && conObjetos),
    onSuccess: (resultado, a) => {
      const general = a === 'aprobar' && ofreceObjetos(detalle.data) && conObjetos
      const aprobados = general ? (detalle.data?.objetos ?? []).filter((o) => o.estado === 'Pendiente' && resultado.objetos.find((r) => r.idAutorizacionObjeto === o.idAutorizacionObjeto)?.estado === 'Aprobada').length : 0
      const quedan = resultado.objetos.filter((o) => o.estado === 'Pendiente').length
      refrescar(resultado); setAccion(null); setMotivo('')
      onAviso(general
        ? `Acceso aprobado junto con ${aprobados} vehículo${aprobados === 1 ? '' : 's'} o dispositivo${aprobados === 1 ? '' : 's'}.${quedan ? ` ${quedan} quedó${quedan === 1 ? '' : 'on'} pendiente${quedan === 1 ? '' : 's'}: decídelo${quedan === 1 ? '' : 's'} uno por uno.` : ''}`
        : ACCIONES[a].exitoso)
    },
    // Un 409 (otro usuario cambió el registro) deja el detalle desactualizado: se recarga.
    onError: () => refrescar(),
  })
  const a = detalle.data

  /** Vehículos y dispositivos pendientes que este usuario puede aprobar con el registro (aprobación general). */
  function ofreceObjetos(r: RegistroAcceso | undefined) {
    const pendientes = r?.objetos.filter((o) => o.estado === 'Pendiente') ?? []
    const acceso = (o: ObjetoAcceso) => { const m = o.tipoObjeto === 'Vehiculo' ? vehiculosMod : dispositivosMod; return m.consultar || m.anadir || m.editar }
    return autorizaciones.editar && pendientes.length > 0 && pendientes.every(acceso)
  }
  const pendientesObjetos = (a?.objetos ?? []).filter((o) => o.estado === 'Pendiente')
  // Solo visual: la entrada confirmada más reciente se resalta en lima mientras la persona sigue dentro.
  const entradaVigente = a?.dentro
    ? [...(a.movimientos ?? [])].filter((m) => m.tipoMovimiento === 'Entrada' && m.resultado !== 'Denegado')
      .sort((x, y) => y.ocurridoEn.localeCompare(x.ocurridoEn))[0]?.idMovimiento
    : undefined

  function confirmar() {
    if (!accion) return
    if (ACCIONES[accion].motivo && !motivo.trim()) { setErrorMotivo(`Indica el ${ACCIONES[accion].motivo!.toLowerCase()}.`); return }
    setErrorMotivo(null)
    if (!decidir.isPending) decidir.mutate(accion)
  }

  // Coherencia visual: el servidor decide (el anfitrión puede decidir en flujo Anfitrion aunque no tenga Autorizaciones·Editar).
  const puedeDecidir = autorizaciones.editar || a?.flujoAprobacion === 'Anfitrion'
  const disponibles: AccionRegistro[] = !a ? [] : [
    ...(a.estado === 'Pendiente' && puedeDecidir ? ['aprobar', 'rechazar'] as const : []),
    ...(a.estado === 'Aprobada' && autorizaciones.editar ? ['revocar'] as const : []),
    ...((a.estado === 'Pendiente' || a.estado === 'Aprobada') && control.editar ? ['cancelar'] as const : []),
  ]

  return (
    <Dialogo titulo={a ? `Detalle de acceso #${a.idAutorizacion} · ${a.persona}` : 'Detalle de acceso'} eyebrow="Control de accesos"
      icono="accesos" ancho="matriz" onClose={onClose} onSubmit={(e) => e.preventDefault()}
      pie={(
        <>
          {a && <span className="dt-actualizado">Última actualización: <span className="ui-sello">{instante(ultimoCambio(a))}</span></span>}
          <button type="button" className="ad-boton-sec" onClick={onClose}>Cerrar</button>
          {accion === null && disponibles.map((x) => (
            <button key={x} type="button" className={ACCIONES[x].peligro ? 'ad-boton-sec au-peligro' : 'ad-boton'} onClick={() => { decidir.reset(); setAccion(x) }}>{ACCIONES[x].boton}</button>
          ))}
        </>
      )}>
      <EstadoConsulta loading={detalle.isLoading} error={detalle.error} empty={false} vacio="" />
      {a && (
        <>
          <div className="dt-perfil">
            <span className="dt-perfil-avatar" aria-hidden="true">{iniciales(a.persona)}</span>
            <div className="dt-perfil-texto">
              <strong>{a.persona}</strong>
              <span>
                {a.categoria ?? `Acceso ${textoModalidad(a.modalidad).toLowerCase()}`} · {textoModalidad(a.modalidad)}
                {a.cupoIngresos ? ` · ${a.ingresosConsumidos}/${a.cupoIngresos} ingreso${a.cupoIngresos === 1 ? '' : 's'}` : ''}
              </span>
              <span className="dt-perfil-doc"><Icono nombre="personas" />{a.documentoPersona}</span>
            </div>
            <div className="dt-perfil-estado">
              <EstadoAccesoEtiqueta estado={a.estado} vigencia={a.vigencia} />
              {a.dentro && <span className="au-vigencia ca-dentro" data-vigencia="Vigente">Dentro</span>}
              {a.invitacion && <EstadoInvitacionEtiqueta estado={a.invitacion.estado} />}
            </div>
          </div>
          <div className="dt-bloques">
            <section className="dt-bloque" aria-label="Acceso autorizado">
              <h3><IconoBloque nombre="autorizaciones" />Acceso autorizado</h3>
              <dl>
                <div><dt>Sede y destino</dt><dd className="dt-linea-icono"><Icono nombre="ubicacion" /><span>{a.sede} · {a.area}</span></dd></div>
                <div>
                  <dt>Vigencia y condiciones</dt>
                  <dd className="dt-linea-icono" title={condiciones(a)}><Icono nombre="calendario" /><span>{condicionesCortas(a).fechas}</span></dd>
                  <dd className="dt-linea-icono"><Icono nombre="reloj" /><span>{condicionesCortas(a).horario}</span></dd>
                  {a.horario.length > 0 && (
                    <dd className="dt-dias" aria-label="Días autorizados">
                      {DIAS.map((d) => {
                        const activo = a.horario.some((f) => f.diaSemana === d.valor)
                        return <span key={d.valor} data-activo={activo || undefined} title={d.texto}>{d.texto.slice(0, 3)}</span>
                      })}
                    </dd>
                  )}
                </div>
              </dl>
            </section>
            <section className="dt-bloque" aria-label="Trazabilidad">
              <h3><IconoBloque nombre="documento" />Trazabilidad</h3>
              <dl>
                <div><dt>Anfitrión</dt><dd className="dt-linea-icono"><Icono nombre="perfil" /><span>{a.anfitrion ?? '—'}</span></dd></div>
                <div>
                  <dt>Fecha de registro</dt>
                  <dd className="dt-linea-icono"><Icono nombre="calendario" /><span><span className="ui-sello">{instante(a.creadoEn)}</span>{a.origen === 'Migracion' ? ' · migrado' : ''}</span></dd>
                  <dd className="dt-linea-icono dt-linea-sub"><span>Registrado por {a.creadoPor ?? '—'}</span></dd>
                </div>
                <div>
                  <dt>Estado de decisión</dt>
                  <dd className="dt-linea-icono"><Icono nombre={a.estado === 'Pendiente' ? 'reloj' : 'check'} /><span>{estadoDecision(a)}</span></dd>
                  {a.decididoEn && <dd className="dt-linea-icono dt-linea-sub"><span className="ui-sello">{instante(a.decididoEn)}</span></dd>}
                </div>
              </dl>
            </section>
          </div>
          {(a.motivo || a.observacion || a.motivoDecision) && (
            <section className="dt-bloque" aria-label="Motivos y observaciones">
              <h3><IconoBloque nombre="mensaje" />Motivos y observaciones</h3>
              <dl>
                {a.motivo && <div><dt>Motivo del ingreso</dt><dd><p className="dt-nota">{a.motivo}</p></dd></div>}
                {a.observacion && <div><dt>Observación</dt><dd><p className="dt-nota">{a.observacion}</p></dd></div>}
                {a.motivoDecision && <div><dt>Motivo de la decisión</dt><dd><p className="dt-nota" data-tono={a.estado === 'Aprobada' ? undefined : 'rechazo'}>{a.motivoDecision}</p></dd></div>}
              </dl>
            </section>
          )}
          {a.invitacion && <InvitacionAcceso acceso={a} opciones={opciones} onAviso={onAviso} onCambio={() => refrescar()} />}
          {accion && (
            <div className="pe-subformulario" role="group" aria-label={ACCIONES[accion].titulo}>
              <strong>{ACCIONES[accion].titulo}</strong>
              {accion === 'aprobar' && ofreceObjetos(a) && (
                <fieldset className="au-aprobacion-general">
                  <legend>Este acceso incluye {pendientesObjetos.length} vehículo{pendientesObjetos.length === 1 ? '' : 's'} o dispositivo{pendientesObjetos.length === 1 ? '' : 's'} pendiente{pendientesObjetos.length === 1 ? '' : 's'}. ¿Los apruebas también?</legend>
                  <label><input type="radio" name="aprobacion-general" checked={conObjetos} onChange={() => setConObjetos(true)} /> Sí, aprobar todo en una sola decisión <small>({pendientesObjetos.map((o) => o.objeto ?? o.tipoObjeto).join(', ')})</small></label>
                  <label><input type="radio" name="aprobacion-general" checked={!conObjetos} onChange={() => setConObjetos(false)} /> No, aprobar solo a la persona y decidir cada vehículo o dispositivo después</label>
                  <small>Rechazar un vehículo o dispositivo se hace siempre uno por uno, desde su fila.</small>
                </fieldset>
              )}
              <Campo etiqueta={ACCIONES[accion].motivo ?? 'Observación (opcional)'} error={errorMotivo ?? undefined}>
                <textarea value={motivo} maxLength={500} autoFocus aria-invalid={Boolean(errorMotivo)} onChange={(e) => setMotivo(e.target.value)} />
              </Campo>
              {decidir.error && <p className="ad-mensaje" role="alert">{mensajeError(decidir.error)}</p>}
              <div className="pe-subacciones">
                <button type="button" className="ad-boton-sec" onClick={() => { setAccion(null); setErrorMotivo(null) }}>Volver</button>
                <button type="button" className={ACCIONES[accion].peligro ? 'ad-boton-peligro' : 'ad-boton'} onClick={confirmar} disabled={decidir.isPending}>{decidir.isPending ? 'Guardando…' : `Confirmar: ${ACCIONES[accion].boton.toLowerCase()}`}</button>
              </div>
            </div>
          )}
          {a.estado === 'Aprobada' && !a.dentro && control.anadir && <EntradaAcceso acceso={a} opciones={opciones} onRegistrada={(m) => { refrescar(); onAviso(m) }} />}
          {a.estado === 'Aprobada' && control.consultar && <CorreoAcceso id={a.idAutorizacion} puedeReenviar={control.editar} onAviso={onAviso} />}
          <ObjetosAcceso acceso={a} opciones={opciones} puedeDecidir={autorizaciones.editar} onCambio={(r, m) => { refrescar(r); onAviso(m) }} />
          <div className="dt-historiales">
            <section className="dt-bloque" aria-label="Historial de estados">
              <h3><IconoBloque nombre="reloj" />Historial de estados</h3>
              <ol className="dt-linea dt-linea-estados">
                {(a.historial ?? []).map((t, i) => (
                  <li key={i} data-tono={t.estadoNuevo === 'Rechazada' || t.estadoNuevo === 'Revocada' || t.estadoNuevo === 'Cancelada' ? 'rechazo' : t.estadoNuevo === 'Aprobada' ? 'aprobado' : undefined}>
                    <strong>{t.estadoAnterior ? `${TEXTO_ESTADO[t.estadoAnterior as EstadoAcceso] ?? t.estadoAnterior} → ${TEXTO_ESTADO[t.estadoNuevo as EstadoAcceso] ?? t.estadoNuevo}` : `Registrado (${TEXTO_ESTADO[t.estadoNuevo as EstadoAcceso] ?? t.estadoNuevo})`}</strong>
                    <small className="ui-sello">{instante(t.ocurridoEn)}</small>
                    <Actor nombre={t.actor ?? 'Sistema'} />
                    {t.observacion && (
                      <div className="dt-nota dt-nota-titulada" data-tono={t.estadoNuevo === 'Rechazada' || t.estadoNuevo === 'Revocada' || t.estadoNuevo === 'Cancelada' ? 'rechazo' : undefined}>
                        <span><Icono nombre="mensaje" />{t.estadoAnterior ? 'Observación' : 'Motivo'}</span>
                        <p>{t.observacion}</p>
                      </div>
                    )}
                  </li>
                ))}
              </ol>
            </section>
            <div className="dt-historiales-lado">
              <section className="dt-bloque" aria-label="Movimientos">
                <h3><IconoBloque nombre="accesos" />Entradas, salidas e intentos</h3>
                {(a.movimientos?.length ?? 0) === 0 && <p className="dt-vacio">Aún no hay entradas ni salidas.</p>}
                {(a.movimientos?.length ?? 0) > 0 && (
                  <ol className="dt-movimientos">
                    {a.movimientos!.map((m) => {
                      const denegado = m.resultado === 'Denegado'
                      return (
                        <li key={m.idMovimiento} className="dt-movimiento" data-tipo={m.tipoMovimiento} data-tono={denegado ? 'rechazo' : m.idMovimiento === entradaVigente ? 'vigente' : undefined}>
                          <span className="dt-movimiento-icono" aria-hidden="true"><Icono nombre={m.tipoMovimiento === 'Entrada' ? 'accesos' : 'salir'} /></span>
                          <div>
                            <strong>{m.tipoMovimiento}{denegado ? ' denegada' : ''} · {m.puntoAcceso}</strong>
                            <small className="ui-sello">{enSede(m.ocurridoEn, a.zonaHoraria)}</small>
                            <Actor nombre={m.operador ?? '—'} />
                            <span className="dt-resultado">{denegado ? 'Denegado' : m.idMovimiento === entradaVigente ? 'Exitoso · sigue dentro' : 'Exitoso'}</span>
                            {m.motivo && <p className="dt-nota">{m.motivo}</p>}
                          </div>
                        </li>
                      )
                    })}
                  </ol>
                )}
              </section>
              <section className="dt-bloque dt-bitacora" aria-label="Bitácora">
                <button type="button" className="dt-bitacora-boton" aria-expanded={verBitacora} onClick={() => setVerBitacora((v) => !v)}>
                  <span className="dt-movimiento-icono" aria-hidden="true"><Icono nombre="documento" /></span>
                  <span><strong>Bitácora de seguridad</strong><small>{verBitacora ? 'Ocultar bitácora' : 'Ver bitácora completa (inmutable)'}</small></span>
                  <Icono nombre={verBitacora ? 'chevron' : 'derecha'} className="dt-bitacora-flecha" />
                </button>
                {verBitacora && <EstadoConsulta loading={bitacora.isLoading} error={bitacora.error} empty={!bitacora.data?.length} vacio="Sin eventos." />}
                {verBitacora && bitacora.data && bitacora.data.length > 0 && (
                  <ol className="dt-linea" aria-label="Eventos de la bitácora">
                    {bitacora.data.map((e) => (
                      <li key={e.idAuditoria} data-tono={e.resultado === 'Denegado' || e.resultado === 'Rechazado' ? 'rechazo' : e.resultado === 'Alerta' ? 'violeta' : undefined}>
                        <strong>{TEXTO_EVENTO[e.accion] ?? e.accion}{e.entidad !== 'Autorizacion' && e.entidad !== 'InvitacionAcceso' ? ` · ${e.entidad === 'AutorizacionObjeto' ? 'objeto' : e.entidad.toLowerCase()} #${e.idRegistro}` : ''}{e.resultado !== 'Exitoso' ? ` (${e.resultado.toLowerCase()})` : ''}</strong>
                        <small className="ui-sello">{instante(e.ocurridoEn)}{e.direccionIp ? ` · IP ${e.direccionIp}` : ''}</small>
                        <Actor nombre={e.usuario ?? (['AceptarInvitacion', 'RechazarInvitacion', 'ReportarInconsistencia'].includes(e.accion) ? 'Visitante' : 'Sistema')} />
                      </li>
                    ))}
                  </ol>
                )}
              </section>
            </div>
          </div>
        </>
      )}
    </Dialogo>
  )
}

const TEXTO_ENVIO: Record<string, string> = { Pendiente: 'En cola', Enviado: 'Enviado', Fallido: 'Fallido' }
const TEXTO_TIPO_ENVIO: Record<string, string> = { Aprobado: 'Aprobación', Reenvio: 'Reenvío', Modificado: 'Cambio', Revocado: 'Aviso de revocación' }

/** Correo con el QR de acceso: estado de los envíos y «Reenviar correo de acceso» (emite un QR nuevo y revoca el anterior; queda auditado). */
function CorreoAcceso({ id, puedeReenviar, onAviso }: { id: number; puedeReenviar: boolean; onAviso: (m: string) => void }) {
  const queryClient = useQueryClient()
  const [confirmar, setConfirmar] = useState(false)
  const envios = useQuery({ queryKey: ['accesos', 'notificaciones', id], queryFn: () => consultarNotificacionesAcceso(id), refetchInterval: (q) => (Array.isArray(q.state.data) && q.state.data.some((n) => n.estado === 'Pendiente') ? 3000 : false) })
  const lista = Array.isArray(envios.data) ? envios.data : []
  const reenviar = useMutation({
    mutationFn: () => reenviarCorreoAcceso(id),
    onSuccess: (n) => {
      setConfirmar(false)
      void queryClient.invalidateQueries({ queryKey: ['accesos', 'notificaciones', id] })
      onAviso(n.estado === 'Fallido' ? `No se pudo encolar el correo: ${n.ultimoError ?? 'revisa el correo de la persona.'}` : 'Correo en cola. El QR anterior ya no es válido.')
    },
  })
  return (
    <section className="dt-bloque" aria-label="Correo de acceso">
      <h3><IconoBloque nombre="correo" />Correo de acceso</h3>
      {envios.isLoading && <p className="dt-nota">Cargando envíos…</p>}
      {envios.data !== undefined && lista.length === 0 && <p className="dt-nota">Aún no se ha enviado el correo con el código QR.</p>}
      {lista.length > 0 && (
        <ol className="dt-linea" aria-label="Envíos de correo">
          {lista.map((n) => (
            <li key={n.idNotificacionAcceso} data-tono={n.estado === 'Fallido' ? 'rechazo' : undefined}>
              <strong>{TEXTO_TIPO_ENVIO[n.tipo] ?? n.tipo} · {TEXTO_ENVIO[n.estado] ?? n.estado}{n.destino ? ` · ${n.destino}` : ''}</strong>
              <small className="ui-sello">{instante(n.enviadoEn ?? n.creadoEn)} · {n.intentos} intento{n.intentos === 1 ? '' : 's'}</small>
              {n.ultimoError && <p className="dt-nota" data-tono="rechazo">{n.ultimoError}</p>}
            </li>
          ))}
        </ol>
      )}
      {puedeReenviar && !confirmar && <button type="button" className="ad-boton-sec" onClick={() => { reenviar.reset(); setConfirmar(true) }}>Reenviar correo de acceso</button>}
      {confirmar && (
        <div className="pe-subformulario" role="group" aria-label="Reenviar correo de acceso">
          <p className="dt-nota">Se emitirá un código QR nuevo y el anterior dejará de funcionar de inmediato.</p>
          {reenviar.error && <p className="ad-mensaje" role="alert">{mensajeError(reenviar.error)}</p>}
          <div className="pe-subacciones">
            <button type="button" className="ad-boton-sec" onClick={() => setConfirmar(false)}>Volver</button>
            <button type="button" className="ad-boton" onClick={() => reenviar.mutate()} disabled={reenviar.isPending}>{reenviar.isPending ? 'Enviando…' : 'Confirmar reenvío'}</button>
          </div>
        </div>
      )}
    </section>
  )
}

/** Entrada por un punto de acceso de la sede. Una clave de idempotencia por intento; se reutiliza si el envío falla. */
function EntradaAcceso({ acceso, opciones, onRegistrada }: { acceso: RegistroAcceso; opciones: OpcionesAcceso | undefined; onRegistrada: (m: string) => void }) {
  const puntos = (opciones?.puntosAcceso ?? []).filter((p) => p.idSede === acceso.idSede && p.modoAcceso !== 'Salida')
  const [idPunto, setIdPunto] = useState(puntos.length === 1 ? puntos[0]!.id : 0)
  const [observacion, setObservacion] = useState('')
  const [clave, setClave] = useState(nuevaClave)
  const entrada = useMutation({
    mutationFn: () => registrarEntrada(acceso.idAutorizacion, idPunto, observacion.trim() || null, clave),
    onSuccess: (r) => { setClave(nuevaClave()); onRegistrada(r.alertas.length ? `Entrada registrada con alerta: ${r.alertas.join(' ')}` : 'Entrada registrada.') },
    // Un rechazo del servidor es definitivo para ese intento: el siguiente usa otra clave.
    onError: () => setClave(nuevaClave()),
  })
  return (
    <section className="dt-bloque" aria-label="Registrar entrada">
      <h3><IconoBloque nombre="entrada" />Registrar entrada</h3>
      {(acceso.motivosIngreso?.length ?? 0) > 0 && (
        <ul className="vi-alerta" aria-label="Motivos por los que hoy no puede ingresar">{acceso.motivosIngreso!.map((m) => <li key={m}>{m}</li>)}</ul>
      )}
      <div className="ad-rejilla">
        <Campo etiqueta="Punto de acceso">
          <Selector className="sel-campo" etiqueta="Punto de acceso" valor={String(idPunto || '')} onChange={(v) => setIdPunto(Number(v))}
            opciones={[{ valor: '', texto: puntos.length ? 'Selecciona…' : 'La sede no tiene puntos de entrada', deshabilitada: true }, ...puntos.map((p) => ({ valor: String(p.id), texto: p.nombre }))]} />
        </Campo>
        <Campo etiqueta="Observación (opcional)">
          <input value={observacion} maxLength={500} onChange={(e) => setObservacion(e.target.value)} />
        </Campo>
      </div>
      {entrada.error && <ul className="ad-mensaje" role="alert">{motivosError(entrada.error).map((m) => <li key={m}>{m}</li>)}</ul>}
      <button type="button" className="ad-boton" disabled={!idPunto || entrada.isPending} onClick={() => entrada.mutate()}>{entrada.isPending ? 'Registrando…' : 'Registrar entrada'}</button>
    </section>
  )
}

/**
 * Cada vehículo o dispositivo tiene su propia decisión: aprobar a la persona no los aprueba. En portería se registra su
 * entrada (con la persona ya dentro y el objeto aprobado) y su salida, que no depende de la persona (ADR-030, D-10).
 * Los botones siguen los permisos visibles; el servidor valida todo.
 */
function ObjetosAcceso({ acceso, opciones, puedeDecidir, onCambio }: { acceso: RegistroAcceso; opciones: OpcionesAcceso | undefined; puedeDecidir: boolean; onCambio: (r: RegistroAcceso | undefined, m: string) => void }) {
  const control = useAcciones('control_accesos')
  const vehiculos = useAcciones('vehiculos')
  const dispositivos = useAcciones('dispositivos')
  const [movimiento, setMovimiento] = useState<{ id: number; tipo: 'entrada' | 'salida' } | null>(null)
  const [decision, setDecision] = useState<{ id: number; accion: AccionObjeto } | null>(null)
  const [motivo, setMotivo] = useState('')
  const [errorMotivo, setErrorMotivo] = useState<string | null>(null)
  const decidir = useMutation({
    mutationFn: (d: { id: number; accion: AccionObjeto }) => decidirObjeto(acceso.idAutorizacion, d.id, d.accion, motivo.trim() || null),
    onSuccess: (r, d) => { setDecision(null); setMotivo(''); onCambio(r, d.accion === 'aprobar' ? 'Elemento aprobado.' : d.accion === 'rechazar' ? 'Elemento rechazado.' : 'Elemento revocado.') },
  })
  if (acceso.objetos.length === 0) return null
  return (
    <section className="dt-bloque" aria-label="Vehículos y dispositivos">
      <h3><IconoBloque nombre="vehiculos" />Vehículos y dispositivos</h3>
      <ul className="dt-objetos">
        {acceso.objetos.map((o) => {
          const activa = decision?.id === o.idAutorizacionObjeto ? decision : null
          const botones: AccionObjeto[] = !puedeDecidir ? [] : o.estado === 'Pendiente' ? ['aprobar', 'rechazar'] : o.estado === 'Aprobada' ? ['revocar'] : []
          const modulo = o.tipoObjeto === 'Vehiculo' ? vehiculos : dispositivos
          const conModulo = modulo.consultar || modulo.anadir || modulo.editar
          const tipoMovimiento = o.dentro
            ? (control.editar && conModulo ? 'salida' as const : null)
            : (o.estado === 'Aprobada' && acceso.estado === 'Aprobada' && acceso.dentro && control.anadir && conModulo ? 'entrada' as const : null)
          const moviendo = movimiento?.id === o.idAutorizacionObjeto ? movimiento : null
          return (
            <li key={o.idAutorizacionObjeto} className="dt-objeto">
              <header>
                <div><strong>{o.objeto ?? `${o.tipoObjeto} #${o.idObjeto}`}</strong><small>{o.tipoObjeto === 'Vehiculo' ? 'Vehículo' : 'Dispositivo'}{o.decididoPor ? ` · ${o.decididoPor}` : ''}</small></div>
                <div className="dt-objeto-acciones">
                  {o.dentro && <span className="au-vigencia ca-dentro" data-vigencia="Vigente">Dentro</span>}
                  <span className="dt-decision" data-estado={o.estado}>{TEXTO_OBJETO[o.estado]}</span>
                  {!activa && !moviendo && tipoMovimiento && (
                    <button type="button" className="ad-boton-sec" onClick={() => { setDecision(null); setMovimiento({ id: o.idAutorizacionObjeto, tipo: tipoMovimiento }) }}>
                      {tipoMovimiento === 'entrada' ? 'Registrar entrada' : 'Registrar salida'}
                    </button>
                  )}
                  {!activa && botones.map((b) => (
                    <button key={b} type="button" className={b === 'aprobar' ? 'ad-boton-sec dt-boton-verde' : 'ad-boton-sec au-peligro'}
                      onClick={() => { decidir.reset(); setErrorMotivo(null); setMovimiento(null); setDecision({ id: o.idAutorizacionObjeto, accion: b }) }}>
                      {b === 'aprobar' ? 'Aprobar' : b === 'rechazar' ? 'Rechazar' : 'Revocar'}
                    </button>
                  ))}
                </div>
              </header>
              {o.idAutorizacionObjetoAnterior && <p className="dt-nota">Reenvío de la solicitud revocada #{o.idAutorizacionObjetoAnterior}.</p>}
              {o.motivoDecision && <p className="dt-nota" data-tono={o.estado === 'Aprobada' ? undefined : 'rechazo'}>{o.motivoDecision}</p>}
              {o.dentro && o.entradaEn && <p className="dt-nota">Dentro desde {enSede(o.entradaEn, acceso.zonaHoraria)}{acceso.dentro ? '' : ' · la persona ya salió'}</p>}
              {moviendo && (
                <MovimientoObjeto acceso={acceso} objeto={o} tipo={moviendo.tipo} opciones={opciones} onCancelar={() => setMovimiento(null)}
                  onRegistrado={(m) => { setMovimiento(null); onCambio(undefined, m) }} />
              )}
              {activa && (
                <div className="pe-subformulario" role="group" aria-label={`Decidir ${o.objeto ?? 'elemento'}`}>
                  <Campo etiqueta={activa.accion === 'aprobar' ? 'Observación (opcional)' : 'Motivo'} error={errorMotivo ?? undefined}>
                    <textarea value={motivo} maxLength={500} autoFocus aria-invalid={Boolean(errorMotivo)} onChange={(e) => setMotivo(e.target.value)} />
                  </Campo>
                  {decidir.error && <p className="ad-mensaje" role="alert">{mensajeError(decidir.error)}</p>}
                  <div className="pe-subacciones">
                    <button type="button" className="ad-boton-sec" onClick={() => { setDecision(null); setMotivo(''); setErrorMotivo(null) }}>Volver</button>
                    <button type="button" className="ad-boton" disabled={decidir.isPending} onClick={() => {
                      if (activa.accion !== 'aprobar' && !motivo.trim()) { setErrorMotivo('Indica el motivo.'); return }
                      if (!decidir.isPending) decidir.mutate(activa)
                    }}>{decidir.isPending ? 'Guardando…' : 'Confirmar'}</button>
                  </div>
                </div>
              )}
            </li>
          )
        })}
      </ul>
    </section>
  )
}

/** Entrada o salida del vehículo o dispositivo por un punto de la sede. Una clave de idempotencia por intento. */
function MovimientoObjeto({ acceso, objeto, tipo, opciones, onCancelar, onRegistrado }: {
  acceso: RegistroAcceso; objeto: ObjetoAcceso; tipo: 'entrada' | 'salida'; opciones: OpcionesAcceso | undefined; onCancelar: () => void; onRegistrado: (m: string) => void
}) {
  const puntos = (opciones?.puntosAcceso ?? []).filter((p) => p.idSede === acceso.idSede && p.modoAcceso !== (tipo === 'entrada' ? 'Salida' : 'Entrada'))
  const [idPunto, setIdPunto] = useState(puntos.length === 1 ? puntos[0]!.id : 0)
  const [observacion, setObservacion] = useState('')
  const [clave, setClave] = useState(nuevaClave)
  const nombre = objeto.tipoObjeto === 'Vehiculo' ? 'vehículo' : 'dispositivo'
  const registrar = useMutation({
    mutationFn: () => registrarMovimientoObjeto(acceso.idAutorizacion, objeto.idAutorizacionObjeto, tipo, idPunto, observacion.trim() || null, clave),
    onSuccess: (r) => {
      setClave(nuevaClave())
      onRegistrado(tipo === 'entrada' ? `Entrada del ${nombre} registrada.` : `Salida del ${nombre} registrada${r.personaFuera ? ' (la persona ya había salido)' : ''}.`)
    },
    // Un rechazo del servidor es definitivo para ese intento: el siguiente usa otra clave.
    onError: () => setClave(nuevaClave()),
  })
  const titulo = tipo === 'entrada' ? 'Punto de entrada' : 'Punto de salida'
  return (
    <div className="pe-subformulario" role="group" aria-label={`${tipo === 'entrada' ? 'Entrada' : 'Salida'} de ${objeto.objeto ?? nombre}`}>
      <div className="ad-rejilla">
        <Campo etiqueta={titulo}>
          <Selector className="sel-campo" etiqueta={titulo} valor={String(idPunto || '')} onChange={(v) => setIdPunto(Number(v))}
            opciones={[{ valor: '', texto: puntos.length ? 'Selecciona…' : `La sede no tiene puntos de ${tipo}`, deshabilitada: true }, ...puntos.map((p) => ({ valor: String(p.id), texto: p.nombre }))]} />
        </Campo>
        <Campo etiqueta="Observación (opcional)">
          <input value={observacion} maxLength={500} onChange={(e) => setObservacion(e.target.value)} />
        </Campo>
      </div>
      {registrar.error && <ul className="ad-mensaje" role="alert">{motivosError(registrar.error).map((m) => <li key={m}>{m}</li>)}</ul>}
      <div className="pe-subacciones">
        <button type="button" className="ad-boton-sec" onClick={onCancelar}>Volver</button>
        <button type="button" className="ad-boton" disabled={!idPunto || registrar.isPending} onClick={() => registrar.mutate()}>
          {registrar.isPending ? 'Registrando…' : tipo === 'entrada' ? 'Confirmar entrada' : 'Confirmar salida'}
        </button>
      </div>
    </div>
  )
}
