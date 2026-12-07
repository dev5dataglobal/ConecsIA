import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router'
import { Campo, Dialogo, EstadoConsulta } from '../administracion/componentes'
import { mensajeError } from '../administracion/utilidades'
import { useAcciones } from '../modulos/apiModulos'
import { textoModalidad } from '../control-accesos/apiControlAccesos'
import { fecha, instante } from '../control-accesos/formato'
import {
  consultarRegistrosDisponibles, consultarSolicitudes, decidirSolicitud, reenviarSolicitud, solicitarAcceso,
  type AccionSolicitud, type EstadoObjeto, type ModuloObjeto, type RefObjeto, type SolicitudObjeto,
} from './apiObjetosAcceso'

const TEXTO_ESTADO_OBJETO: Record<EstadoObjeto, string> = {
  Pendiente: 'Pendiente de aprobación', Aprobada: 'Aprobado', Rechazada: 'Rechazado', Revocada: 'Revocado', SinSolicitud: 'Sin solicitud',
}

export function EstadoObjetoEtiqueta({ estado, vencida, dentro }: { estado: EstadoObjeto; vencida?: boolean; dentro?: boolean }) {
  return (
    <span className="au-estado-grupo">
      <span className="ad-estatus au-estado" data-estado={estado}>{TEXTO_ESTADO_OBJETO[estado]}</span>
      {vencida && <span className="au-vigencia" data-vigencia="Vencida">Vencido</span>}
      {dentro && <span className="au-vigencia" data-vigencia="Vigente">Dentro</span>}
    </span>
  )
}

/** Refresca este módulo, el otro y Control de accesos: todas sus consultas cuelgan de ['accesos']. */
function useRefrescar() {
  const queryClient = useQueryClient()
  return () => void queryClient.invalidateQueries({ queryKey: ['accesos'] })
}

const DECISIONES: Record<AccionSolicitud, { titulo: string; boton: string; texto: string; motivo: string | null; exito: string; peligro: boolean }> = {
  aprobar: {
    titulo: 'Aprobar solicitud', boton: 'Aprobar', motivo: null, peligro: false, exito: 'Solicitud aprobada. Ya se refleja en Control de accesos.',
    texto: 'El acceso queda aprobado según las fechas y el horario del registro. Aprobado no es vigente: la portería valida cada ingreso.',
  },
  rechazar: {
    titulo: 'Rechazar solicitud', boton: 'Rechazar', motivo: 'Motivo del rechazo', peligro: true, exito: 'Solicitud rechazada. El motivo queda en el historial.',
    texto: 'La solicitud no habilitará el ingreso. El rechazo y su motivo quedan registrados con tu usuario.',
  },
  revocar: {
    titulo: 'Revocar acceso', boton: 'Revocar', motivo: 'Justificación de la revocación', peligro: true, exito: 'Acceso revocado: no habilita nuevos ingresos.',
    texto: 'El acceso deja de habilitar nuevos ingresos de inmediato. Si está dentro, su salida se sigue registrando normalmente.',
  },
}

/** Confirmación de aprobar, rechazar o revocar; pide la observación o el motivo cuando la operación lo exige. */
export function DecisionSolicitud({ modulo, idSolicitud, accion, objeto, persona, onClose, onHecho }: {
  modulo: ModuloObjeto; idSolicitud: number; accion: AccionSolicitud; objeto: string; persona: string; onClose: () => void; onHecho: (mensaje: string) => void
}) {
  const refrescar = useRefrescar()
  const config = DECISIONES[accion]
  const [motivo, setMotivo] = useState('')
  const [errorMotivo, setErrorMotivo] = useState<string | null>(null)
  const decidir = useMutation({
    mutationFn: () => decidirSolicitud(modulo, idSolicitud, accion, motivo.trim() || null),
    onSuccess: () => { refrescar(); onHecho(config.exito) },
    // Un 409 (otro usuario la decidió) deja la tabla desactualizada: se recarga.
    onError: () => refrescar(),
  })
  function confirmar() {
    if (config.motivo && !motivo.trim()) { setErrorMotivo(`Indica el ${config.motivo.toLowerCase()}.`); return }
    setErrorMotivo(null)
    if (!decidir.isPending) decidir.mutate()
  }
  return (
    <Dialogo titulo={config.titulo} eyebrow={`${objeto} · ${persona}`} icono={modulo} onClose={onClose}
      onSubmit={(e) => { e.preventDefault(); confirmar() }}
      pie={(
        <>
          <button type="button" className="ad-boton-sec" onClick={onClose}>Cancelar</button>
          <button type="submit" className={config.peligro ? 'ad-boton ad-boton-peligro' : 'ad-boton'} disabled={decidir.isPending}>
            {decidir.isPending ? 'Guardando…' : `Confirmar: ${config.boton.toLowerCase()}`}
          </button>
        </>
      )}>
      <p className="ob-texto">{config.texto}</p>
      <Campo etiqueta={config.motivo ?? 'Observación (opcional)'} error={errorMotivo ?? undefined}>
        <textarea value={motivo} maxLength={500} autoFocus aria-invalid={Boolean(errorMotivo)} onChange={(e) => setMotivo(e.target.value)} />
      </Campo>
      {decidir.error && <p className="ad-mensaje" role="alert">{mensajeError(decidir.error)}</p>}
    </Dialogo>
  )
}

/**
 * Solicitar (o reenviar) el acceso del objeto. La solicitud va dentro de un registro de acceso activo de la persona (su sede,
 * destino, periodo y encargado); si no tiene ninguno se ofrece crearlo en Control de accesos. Siempre nace Pendiente.
 */
export function SolicitarAcceso({ modulo, refObjeto, objeto, persona, anterior, onClose, onHecho }: {
  modulo: ModuloObjeto; refObjeto: RefObjeto; objeto: string; persona: string
  /** Solicitud revocada que se reenvía (con su registro, que se preselecciona si sigue activo). */
  anterior: { idSolicitud: number; idAutorizacion: number | null } | null
  onClose: () => void; onHecho: (mensaje: string) => void
}) {
  const refrescar = useRefrescar()
  const control = useAcciones('control_accesos')
  const registros = useQuery({
    queryKey: ['accesos', 'gestion-objetos', modulo, 'registros-disponibles', refObjeto.idObjeto, refObjeto.idPersona],
    queryFn: () => consultarRegistrosDisponibles(modulo, refObjeto),
  })
  const [elegido, setElegido] = useState<number | null>(null)
  const [motivo, setMotivo] = useState('')
  const [errorRegistro, setErrorRegistro] = useState<string | null>(null)
  const lista = registros.data ?? []
  const preseleccion = elegido ?? (lista.find((r) => r.idAutorizacion === anterior?.idAutorizacion)?.idAutorizacion ?? (lista.length === 1 ? lista[0]!.idAutorizacion : null))
  const enviar = useMutation({
    mutationFn: (idAutorizacion: number) => anterior
      ? reenviarSolicitud(modulo, anterior.idSolicitud, idAutorizacion, motivo.trim() || null)
      : solicitarAcceso(modulo, refObjeto, idAutorizacion, motivo.trim() || null),
    onSuccess: (s) => {
      refrescar()
      onHecho(`${anterior ? 'Solicitud reenviada' : 'Solicitud enviada'} a ${s.encargado ?? 'el encargado del registro'}. Queda pendiente de aprobación.`)
    },
    onError: () => refrescar(),
  })
  function confirmar() {
    if (!preseleccion) { setErrorRegistro('Elige el registro de acceso en el que se solicita.'); return }
    setErrorRegistro(null)
    if (!enviar.isPending) enviar.mutate(preseleccion)
  }
  const titulo = anterior ? 'Reenviar solicitud de acceso' : 'Solicitar acceso'
  return (
    <Dialogo titulo={titulo} eyebrow={`${objeto} · ${persona}`} icono={modulo} ancho="amplio" onClose={onClose}
      onSubmit={(e) => { e.preventDefault(); confirmar() }}
      pie={(
        <>
          <button type="button" className="ad-boton-sec" onClick={onClose}>Cancelar</button>
          {lista.length > 0 && <button type="submit" className="ad-boton" disabled={enviar.isPending}>{enviar.isPending ? 'Enviando…' : anterior ? 'Reenviar solicitud' : 'Enviar solicitud'}</button>}
        </>
      )}>
      <p className="ob-texto">
        {anterior
          ? `Se crea una solicitud nueva vinculada a la revocada #${anterior.idSolicitud}, que se conserva en el historial. No habilita el acceso hasta que se apruebe.`
          : 'La solicitud se agrega al registro de acceso de la persona y queda pendiente de aprobación por el encargado. También aparece en Control de accesos.'}
      </p>
      <EstadoConsulta loading={registros.isLoading} error={registros.error} empty={false} vacio="" />
      {registros.data && lista.length === 0 && (
        <div className="ob-sin-registro" role="note">
          <strong>{persona} no tiene un registro de acceso activo que admita {modulo === 'vehiculos' ? 'vehículos' : 'dispositivos'}.</strong>
          <span>La solicitud necesita la sede, el destino, el periodo y el encargado de un registro de acceso.</span>
          {control.anadir && <Link className="ad-enlace" to={`/control-accesos?persona=${refObjeto.idPersona}`}>Crear un registro de acceso en Control de accesos</Link>}
        </div>
      )}
      {lista.length > 0 && (
        <fieldset className="ob-registros" aria-invalid={Boolean(errorRegistro)}>
          <legend>Registro de acceso</legend>
          {lista.map((r) => (
            <label key={r.idAutorizacion} className="ob-registro" data-elegido={preseleccion === r.idAutorizacion || undefined}>
              <input type="radio" name="registro" checked={preseleccion === r.idAutorizacion} onChange={() => setElegido(r.idAutorizacion)} />
              <span>
                <strong>{r.sede} · {r.area}</strong>
                <small>
                  #{r.idAutorizacion} · {r.categoria ?? 'Acceso'} · {textoModalidad(r.modalidad)} · {fecha(r.fechaInicio)}{r.fechaFin ? ` → ${fecha(r.fechaFin)}` : ', sin fecha final'}
                  {' · '}{r.estado === 'Aprobada' ? 'aprobado' : 'pendiente'}
                </small>
                <small>Encargado: {r.encargado ?? '—'}</small>
              </span>
            </label>
          ))}
          {errorRegistro && <small className="ad-campo-error">{errorRegistro}</small>}
        </fieldset>
      )}
      {lista.length > 0 && (
        <Campo etiqueta="Observación para el encargado (opcional)">
          <textarea value={motivo} maxLength={500} onChange={(e) => setMotivo(e.target.value)} />
        </Campo>
      )}
      {enviar.error && <p className="ad-mensaje" role="alert">{mensajeError(enviar.error)}</p>}
    </Dialogo>
  )
}

/** Acción pedida desde el historial: la página abre el diálogo correspondiente. */
export type AccionHistorial =
  | { tipo: 'decidir'; accion: AccionSolicitud; idSolicitud: number }
  | { tipo: 'reenviar'; idSolicitud: number; idAutorizacion: number | null }
  | { tipo: 'solicitar' }

const TEXTO_TRANSICION: Record<string, string> = { Pendiente: 'Solicitada', Aprobada: 'Aprobada', Rechazada: 'Rechazada', Revocada: 'Revocada' }

/** Historial completo de solicitudes del objeto con la persona: actores, fechas, motivos, reenvíos y transiciones. */
export function HistorialObjeto({ modulo, refObjeto, objeto, persona, puedeSolicitar, puedeDecidir, onClose, onAccion }: {
  modulo: ModuloObjeto; refObjeto: RefObjeto; objeto: string; persona: string; puedeSolicitar: boolean; puedeDecidir: boolean
  onClose: () => void; onAccion: (a: AccionHistorial) => void
}) {
  const solicitudes = useQuery({
    queryKey: ['accesos', 'gestion-objetos', modulo, 'solicitudes', refObjeto.idObjeto, refObjeto.idPersona],
    queryFn: () => consultarSolicitudes(modulo, refObjeto),
  })
  return (
    <Dialogo titulo={objeto} eyebrow={`Historial de solicitudes · ${persona}`} icono={modulo} ancho="matriz" onClose={onClose} onSubmit={(e) => e.preventDefault()}
      pie={(
        <>
          <button type="button" className="ad-boton-sec" onClick={onClose}>Cerrar</button>
          {puedeSolicitar && <button type="button" className="ad-boton" onClick={() => onAccion({ tipo: 'solicitar' })}>Nueva solicitud</button>}
        </>
      )}>
      <EstadoConsulta loading={solicitudes.isLoading} error={solicitudes.error} empty={solicitudes.data?.length === 0} vacio="Aún no se ha solicitado el acceso." />
      {(solicitudes.data ?? []).length > 0 && (
        <ol className="ob-solicitudes" aria-label="Solicitudes de acceso">
          {solicitudes.data!.map((s) => <Solicitud key={s.idAutorizacionObjeto} s={s} puedeSolicitar={puedeSolicitar} puedeDecidir={puedeDecidir} onAccion={onAccion} />)}
        </ol>
      )}
    </Dialogo>
  )
}

function Solicitud({ s, puedeSolicitar, puedeDecidir, onAccion }: { s: SolicitudObjeto; puedeSolicitar: boolean; puedeDecidir: boolean; onAccion: (a: AccionHistorial) => void }) {
  const decidir = (accion: AccionSolicitud) => onAccion({ tipo: 'decidir', accion, idSolicitud: s.idAutorizacionObjeto })
  return (
    <li className="dt-bloque ob-solicitud" aria-label={`Solicitud #${s.idAutorizacionObjeto}`}>
      <header>
        <div>
          <strong>Solicitud #{s.idAutorizacionObjeto}</strong>
          <small>{s.sede}{s.area ? ` · ${s.area}` : ''} · registro #{s.idAutorizacion ?? '—'}{s.estadoRegistro && s.estadoRegistro !== 'Aprobada' ? ` (${s.estadoRegistro.toLowerCase()})` : ''}</small>
        </div>
        <EstadoObjetoEtiqueta estado={s.estado} vencida={s.vencida} />
      </header>
      <dl className="ob-datos">
        <div><dt>Solicitada por</dt><dd>{s.solicitadoPor ?? '—'}<small className="ui-sello">{instante(s.solicitadoEn)}</small></dd></div>
        <div><dt>Encargado</dt><dd>{s.encargado ?? '—'}</dd></div>
        <div><dt>Periodo</dt><dd>{fecha(s.fechaInicio)}{s.fechaFin ? ` → ${fecha(s.fechaFin)}` : ', sin fecha final'}<small>{s.categoria ?? ''}</small></dd></div>
        {s.decididoPor && <div><dt>{s.estado === 'Revocada' ? 'Revocada por' : 'Decidida por'}</dt><dd>{s.decididoPor}<small className="ui-sello">{s.decididoEn && instante(s.decididoEn)}</small></dd></div>}
      </dl>
      {s.idAutorizacionObjetoAnterior && <p className="dt-nota">Reenvío de la solicitud revocada #{s.idAutorizacionObjetoAnterior}.</p>}
      {s.reenviadaComo && <p className="dt-nota">Se reenvió como la solicitud #{s.reenviadaComo}.</p>}
      {s.motivo && <p className="dt-nota">Motivo: {s.motivo}</p>}
      {s.motivoDecision && <p className="dt-nota" data-tono={s.estado === 'Aprobada' ? undefined : 'rechazo'}>{s.estado === 'Aprobada' ? 'Observación' : 'Motivo'}: {s.motivoDecision}</p>}
      <ol className="dt-linea" aria-label={`Transiciones de la solicitud #${s.idAutorizacionObjeto}`}>
        {s.transiciones.map((t, i) => (
          <li key={i} data-tono={t.estadoNuevo === 'Rechazada' || t.estadoNuevo === 'Revocada' ? 'rechazo' : undefined}>
            <strong>{TEXTO_TRANSICION[t.estadoNuevo] ?? t.estadoNuevo}</strong>
            <small className="ui-sello">{t.actor ?? 'Sistema'} · {instante(t.ocurridoEn)}</small>
            {t.motivo && <p className="dt-nota">{t.motivo}</p>}
          </li>
        ))}
      </ol>
      <div className="pe-subacciones">
        {s.estado === 'Pendiente' && puedeDecidir && (
          <>
            <button type="button" className="ad-boton-sec au-peligro" onClick={() => decidir('rechazar')}>Rechazar</button>
            <button type="button" className="ad-boton-sec dt-boton-verde" onClick={() => decidir('aprobar')}>Aprobar</button>
          </>
        )}
        {s.estado === 'Aprobada' && puedeDecidir && <button type="button" className="ad-boton-sec au-peligro" onClick={() => decidir('revocar')}>Revocar</button>}
        {s.estado === 'Revocada' && !s.reenviadaComo && puedeSolicitar && (
          <button type="button" className="ad-boton-sec" onClick={() => onAccion({ tipo: 'reenviar', idSolicitud: s.idAutorizacionObjeto, idAutorizacion: s.idAutorizacion })}>Reenviar solicitud</button>
        )}
      </div>
    </li>
  )
}
