import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Icono } from '../../shared/ui/Icono'
import { Selector } from '../../shared/ui/Selector'
import { Campo, EstadoConsulta } from '../administracion/componentes'
import { mensajeError } from '../administracion/utilidades'
import { useAcciones } from '../modulos/apiModulos'
import { consultarCatalogosPersona, consultarPersona } from '../personas/apiPersonas'
import { PersonaFormulario } from '../personas/PersonasPage'
import {
  consultarInvitacion, corregirInvitacion, reenviarInvitacion, revisarInvitacion, textoEstadoInvitacion,
  type CorreccionInvitacionEntrada, type EstadoInvitacion, type InvitacionDetalle, type OpcionesAcceso, type RegistroAcceso,
} from './apiControlAccesos'
import { hoyIso, instante } from './formato'

/*
 * Invitación de preautorización (RF-12) dentro del detalle del registro de acceso: estado, datos que ve el visitante,
 * inconsistencias reportadas (pendientes y resueltas), correcciones con valores anteriores y nuevos, historial de estados y
 * correos. Acciones: reenviar, pasar a corrección y corregir y reenviar. Los botones siguen los permisos y el estado que
 * informa el servidor; el servidor vuelve a validar todo.
 */

export function EstadoInvitacionEtiqueta({ estado }: { estado: EstadoInvitacion }) {
  return <span className="inv-estado" data-estado={estado}><Icono nombre="correo" />{textoEstadoInvitacion(estado)}</span>
}

const TEXTO_TIPO: Record<string, string> = {
  Invitacion: 'Invitación', InvitacionReenvio: 'Reenvío', InvitacionCorregida: 'Invitación corregida', InvitacionAceptada: 'Aviso: aceptada',
  InvitacionRechazada: 'Aviso: rechazada', InvitacionInconsistencia: 'Aviso: inconsistencias', InvitacionCancelada: 'Cancelación',
}
const TEXTO_ROL: Record<string, string> = { Visitante: 'visitante', Responsable: 'responsable', Solicitante: 'quien registró' }
const TEXTO_ENVIO: Record<string, string> = { Pendiente: 'En cola', Enviado: 'Enviado', Fallido: 'Fallido' }
const TEXTO_ACTOR: Record<string, string> = { Visitante: 'Visitante', Sistema: 'Sistema' }

export function InvitacionAcceso({ acceso, opciones, onAviso, onCambio }: {
  acceso: RegistroAcceso
  opciones: OpcionesAcceso | undefined
  onAviso: (m: string) => void
  onCambio: () => void
}) {
  const id = acceso.idAutorizacion
  const queryClient = useQueryClient()
  const [modo, setModo] = useState<'reenviar' | 'revisar' | 'corregir' | null>(null)
  const [verHistorial, setVerHistorial] = useState(false)
  const invitacion = useQuery({
    queryKey: ['accesos', 'invitacion', id], queryFn: () => consultarInvitacion(id),
    // Mientras haya un correo en cola se vuelve a consultar para ver el envío.
    refetchInterval: (q) => (q.state.data?.notificaciones.some((n) => n.estado === 'Pendiente') ? 3000 : false),
  })
  const actualizar = (resultado: InvitacionDetalle, mensaje: string) => {
    queryClient.setQueryData(['accesos', 'invitacion', id], resultado)
    setModo(null)
    onCambio()
    onAviso(mensaje)
  }
  const reenviar = useMutation({ mutationFn: () => reenviarInvitacion(id), onSuccess: (r) => actualizar(r, 'Invitación en cola. El enlace anterior ya no funciona.') })
  const [observacion, setObservacion] = useState('')
  const revisar = useMutation({ mutationFn: () => revisarInvitacion(id, observacion.trim() || null), onSuccess: (r) => actualizar(r, 'Invitación en corrección.') })
  const v = invitacion.data
  const pendientes = v?.inconsistencias.filter((i) => i.estado === 'Pendiente') ?? []
  const resueltas = v?.inconsistencias.filter((i) => i.estado === 'Resuelta') ?? []

  return (
    <section className="dt-bloque inv-bloque" aria-label="Invitación al visitante">
      <h3><Icono nombre="correo" className="dt-icono" />Invitación al visitante</h3>
      <EstadoConsulta loading={invitacion.isLoading} error={invitacion.error} empty={false} vacio="" />
      {v && (
        <>
          <div className="inv-cabecera">
            <EstadoInvitacionEtiqueta estado={v.estado} />
            <span className="ad-tenue">
              {v.enviadaEn ? `Enviada ${instante(v.enviadaEn)} a ${v.correoDestino ?? '—'}${v.envios > 1 ? ` · ${v.envios} envíos` : ''}` : 'Aún no se ha enviado.'}
              {v.respondidaEn ? ` · Respondió ${instante(v.respondidaEn)}` : ''}
            </span>
          </div>
          {v.motivoBloqueo && <p className="vi-alerta inv-bloqueo">{v.motivoBloqueo}</p>}
          {v.motivoRechazo && <p className="dt-nota" data-tono="rechazo">Motivo del visitante: {v.motivoRechazo}</p>}

          {pendientes.length > 0 && (
            <div className="inv-inconsistencias" role="group" aria-label="Datos reportados por el visitante">
              <strong><Icono nombre="alertas" /> {pendientes.length === 1 ? 'Un dato reportado como incorrecto' : `${pendientes.length} datos reportados como incorrectos`}</strong>
              <ul>
                {pendientes.map((i) => (
                  <li key={i.idInconsistencia}>
                    <span className="inv-campo">{i.campoTexto}</span>
                    <span><s>{i.valorRegistrado || '—'}</s> → <strong>{i.valorSugerido || '—'}</strong></span>
                    <small className="ui-sello">{instante(i.reportadaEn)}</small>
                  </li>
                ))}
              </ul>
              {pendientes[0]?.comentario && <p className="dt-nota">Comentario: {pendientes[0].comentario}</p>}
            </div>
          )}

          <dl className="inv-datos">
            {v.datos.map((d) => <div key={d.campo}><dt>{d.etiqueta}</dt><dd>{d.valor || '—'}</dd></div>)}
          </dl>

          {modo === null && (v.puedeReenviar || v.puedeIniciarCorreccion || v.puedeCorregir) && (
            <div className="pe-subacciones inv-acciones">
              {v.puedeIniciarCorreccion && <button type="button" className="ad-boton-sec" onClick={() => { revisar.reset(); setModo('revisar') }}>Revisar inconsistencias</button>}
              {v.puedeCorregir && <button type="button" className="ad-boton-editar" onClick={() => setModo('corregir')}>{pendientes.length ? 'Corregir y reenviar' : 'Corregir datos'}</button>}
              {v.puedeReenviar && <button type="button" className="ad-boton-sec" onClick={() => { reenviar.reset(); setModo('reenviar') }}>Reenviar invitación</button>}
            </div>
          )}
          {modo === 'reenviar' && (
            <div className="pe-subformulario" role="group" aria-label="Reenviar invitación">
              <p className="dt-nota">Se enviará un enlace nuevo al visitante y el anterior dejará de funcionar de inmediato.</p>
              {reenviar.error && <p className="ad-mensaje" role="alert">{mensajeError(reenviar.error)}</p>}
              <div className="pe-subacciones">
                <button type="button" className="ad-boton-sec" onClick={() => setModo(null)}>Volver</button>
                <button type="button" className="ad-boton" disabled={reenviar.isPending} onClick={() => reenviar.mutate()}>{reenviar.isPending ? 'Enviando…' : 'Confirmar reenvío'}</button>
              </div>
            </div>
          )}
          {modo === 'revisar' && (
            <div className="pe-subformulario" role="group" aria-label="Revisar inconsistencias">
              <p className="dt-nota">La invitación pasa a «En corrección» para que el equipo sepa que la estás atendiendo.</p>
              <Campo etiqueta="Observación (opcional)">
                <textarea value={observacion} maxLength={1000} onChange={(e) => setObservacion(e.target.value)} />
              </Campo>
              {revisar.error && <p className="ad-mensaje" role="alert">{mensajeError(revisar.error)}</p>}
              <div className="pe-subacciones">
                <button type="button" className="ad-boton-sec" onClick={() => setModo(null)}>Volver</button>
                <button type="button" className="ad-boton" disabled={revisar.isPending} onClick={() => revisar.mutate()}>{revisar.isPending ? 'Guardando…' : 'Pasar a corrección'}</button>
              </div>
            </div>
          )}
          {modo === 'corregir' && (
            <CorreccionInvitacion acceso={acceso} opciones={opciones} campos={pendientes.map((i) => i.campo)}
              onCancelar={() => setModo(null)} onCorregida={(r) => actualizar(r, 'Invitación corregida y en cola para el visitante.')} />
          )}

          {v.correcciones.length > 0 && (
            <div className="inv-subbloque">
              <h4>Correcciones</h4>
              <ol className="dt-linea">
                {v.correcciones.map((c) => (
                  <li key={c.idCorreccion}>
                    <strong>{c.cambios.length ? c.cambios.map((x) => x.etiqueta).join(', ') : 'Sin cambios de datos'}</strong>
                    <small className="ui-sello">{c.usuario ?? '—'} · {instante(c.corregidaEn)}</small>
                    {c.cambios.map((x) => <p key={x.campo} className="dt-nota">{x.etiqueta}: <s>{x.anterior || '—'}</s> → {x.nuevo || '—'}</p>)}
                    {c.observacion && <p className="dt-nota">{c.observacion}</p>}
                  </li>
                ))}
              </ol>
            </div>
          )}
          {resueltas.length > 0 && (
            <div className="inv-subbloque">
              <h4>Inconsistencias atendidas</h4>
              <ul className="inv-resueltas">
                {resueltas.map((i) => (
                  <li key={i.idInconsistencia}>{i.campoTexto}: «{i.valorRegistrado || '—'}» → «{i.valorSugerido || '—'}» <small className="ui-sello">{instante(i.reportadaEn)}{i.resueltaPor ? ` · resolvió ${i.resueltaPor}` : ''}</small></li>
                ))}
              </ul>
            </div>
          )}

          <button type="button" className="ad-enlace" aria-expanded={verHistorial} onClick={() => setVerHistorial((x) => !x)}>
            {verHistorial ? 'Ocultar historial de la invitación' : 'Ver historial y correos de la invitación'}
          </button>
          {verHistorial && (
            <div className="inv-historial">
              <ol className="dt-linea" aria-label="Historial de la invitación">
                {v.historial.map((t, i) => (
                  <li key={i} data-tono={t.estadoNuevo === 'Rechazada' || t.estadoNuevo === 'Cancelada' || t.estadoNuevo === 'Vencida' ? 'rechazo' : t.estadoNuevo === 'Aceptada' || t.estadoNuevo === 'IngresoRegistrado' ? 'vigente' : undefined}>
                    <strong>{t.estadoAnterior && t.estadoAnterior !== t.estadoNuevo ? `${textoEstadoInvitacion(t.estadoAnterior)} → ` : ''}{textoEstadoInvitacion(t.estadoNuevo)}</strong>
                    <small className="ui-sello">{TEXTO_ACTOR[t.actorTipo] ?? t.actor ?? 'Usuario'} · {instante(t.ocurridoEn)}</small>
                    {t.observacion && <p className="dt-nota">{t.observacion}</p>}
                  </li>
                ))}
              </ol>
              {v.notificaciones.length > 0 && (
                <ol className="dt-linea" aria-label="Correos de la invitación">
                  {v.notificaciones.map((n) => (
                    <li key={n.idNotificacionAcceso} data-tono={n.estado === 'Fallido' ? 'rechazo' : undefined}>
                      <strong>{TEXTO_TIPO[n.tipo] ?? n.tipo} · {TEXTO_ENVIO[n.estado] ?? n.estado}{n.rolDestinatario ? ` · ${TEXTO_ROL[n.rolDestinatario] ?? n.rolDestinatario}` : ''}{n.destino ? ` (${n.destino})` : ''}</strong>
                      <small className="ui-sello">{instante(n.enviadoEn ?? n.creadoEn)} · {n.intentos} intento{n.intentos === 1 ? '' : 's'}</small>
                      {n.ultimoError && <p className="dt-nota" data-tono="rechazo">{n.ultimoError}</p>}
                    </li>
                  ))}
                </ol>
              )}
            </div>
          )}
        </>
      )}
    </section>
  )
}

/**
 * Corrección de la solicitud: solo viajan los campos que cambian. Nombre e identificación son datos de la persona: se corrigen
 * con su formulario (Personas) y la corrección los compara con lo que vio el visitante. Exige observación si no cambia nada.
 */
function CorreccionInvitacion({ acceso, opciones, campos, onCancelar, onCorregida }: {
  acceso: RegistroAcceso
  opciones: OpcionesAcceso | undefined
  campos: string[]
  onCancelar: () => void
  onCorregida: (r: InvitacionDetalle) => void
}) {
  const personasMod = useAcciones('personas')
  const unDia = acceso.modalidad === 'Unica' || acceso.modalidad === 'Diaria'
  const hhmm = (h: string | null) => h?.slice(0, 5) ?? ''
  const [d, setD] = useState({
    idSede: acceso.idSede, idArea: acceso.idArea, idMembresiaResponsable: acceso.idMembresiaResponsable, fechaInicio: acceso.fechaInicio,
    fechaFin: acceso.fechaFin ?? '', horaInicio: hhmm(acceso.horaInicio), horaFin: hhmm(acceso.horaFin), motivo: acceso.motivo ?? '', observacion: '',
  })
  const [error, setError] = useState<string | null>(null)
  const [editarPersona, setEditarPersona] = useState(false)
  const persona = useQuery({ queryKey: ['persona', acceso.idPersona], queryFn: () => consultarPersona(acceso.idPersona), enabled: editarPersona })
  const catalogos = useQuery({ queryKey: ['personas', 'catalogos'], queryFn: consultarCatalogosPersona, enabled: editarPersona })
  const areas = (opciones?.areas ?? []).filter((x) => x.idSede === d.idSede)
  const designados = (opciones?.areas ?? []).find((x) => x.id === d.idArea)?.responsables ?? []
  const anfitriones = designados.length ? (opciones?.anfitriones ?? []).filter((r) => designados.includes(r.id)) : (opciones?.anfitriones ?? [])
  const cambiar = (parcial: Partial<typeof d>) => setD((x) => ({ ...x, ...parcial }))
  const corregir = useMutation({ mutationFn: (cuerpo: CorreccionInvitacionEntrada) => corregirInvitacion(acceso.idAutorizacion, cuerpo), onSuccess: onCorregida })
  const marca = (campo: string) => (campos.includes(campo) ? 'inv-reportado' : undefined)

  function enviar() {
    const cuerpo: CorreccionInvitacionEntrada = {}
    if (d.idSede !== acceso.idSede) cuerpo.idSede = d.idSede
    if (d.idArea !== acceso.idArea) cuerpo.idArea = d.idArea
    if (d.idMembresiaResponsable !== acceso.idMembresiaResponsable) cuerpo.idMembresiaResponsable = d.idMembresiaResponsable
    if (d.fechaInicio !== acceso.fechaInicio) cuerpo.fechaInicio = d.fechaInicio
    if (!unDia && d.fechaFin && d.fechaFin !== (acceso.fechaFin ?? '')) cuerpo.fechaFin = d.fechaFin
    if (d.horaInicio && d.horaInicio !== hhmm(acceso.horaInicio)) cuerpo.horaInicio = `${d.horaInicio}:00`
    if (d.horaFin && d.horaFin !== hhmm(acceso.horaFin)) cuerpo.horaFin = `${d.horaFin}:00`
    if (d.motivo.trim() !== (acceso.motivo ?? '')) cuerpo.motivo = d.motivo.trim()
    cuerpo.observacion = d.observacion.trim() || null
    // Validación de cortesía (el servidor valida todo).
    if (!d.idArea) return setError('Selecciona la unidad o destino.')
    if (!d.idMembresiaResponsable) return setError('Selecciona el responsable.')
    if (!d.motivo.trim()) return setError('El motivo de la visita no puede quedar vacío.')
    if (unDia && d.fechaInicio < hoyIso()) return setError('La fecha de la visita no puede ser anterior a hoy.')
    if (d.horaInicio && d.horaFin && d.horaFin <= d.horaInicio) return setError('La hora de finalización debe ser posterior a la de inicio.')
    setError(null)
    if (!corregir.isPending) corregir.mutate(cuerpo)
  }

  return (
    <div className="pe-subformulario inv-correccion" role="group" aria-label="Corregir la invitación">
      <strong>Corregir la información de la solicitud</strong>
      <p className="dt-nota">Al guardar se registra el cambio (antes y después), las inconsistencias quedan atendidas y el visitante recibe un enlace nuevo para confirmar.</p>
      {(campos.includes('Nombre') || campos.includes('Identificacion')) && (
        <p className="ca-nota-invitacion" role="note">
          El visitante reportó su {campos.includes('Nombre') && campos.includes('Identificacion') ? 'nombre e identificación' : campos.includes('Nombre') ? 'nombre' : 'identificación'}: son datos de la persona.
          {personasMod.editar
            ? <> <button type="button" className="ad-enlace" onClick={() => setEditarPersona(true)}>Corregir datos del visitante</button> y luego guarda esta corrección.</>
            : ' Pide a quien administra Personas que los corrija y luego guarda esta corrección.'}
        </p>
      )}
      <div className="ad-rejilla">
        <Campo etiqueta="Sede">
          <span className={marca('Ubicacion')}>
            <Selector className="sel-campo" etiqueta="Sede" valor={String(d.idSede)} onChange={(v) => cambiar({ idSede: Number(v), idArea: 0 })}
              opciones={(opciones?.sedes ?? []).map((s) => ({ valor: String(s.id), texto: s.nombre }))} />
          </span>
        </Campo>
        <Campo etiqueta="Unidad o destino">
          <span className={marca('Unidad')}>
            <Selector className="sel-campo" etiqueta="Unidad o destino" valor={String(d.idArea || '')} onChange={(v) => cambiar({ idArea: Number(v) })}
              opciones={[{ valor: '', texto: areas.length ? 'Selecciona…' : 'La sede no tiene destinos activos', deshabilitada: true }, ...areas.map((x) => ({ valor: String(x.id), texto: x.nombre }))]} />
          </span>
        </Campo>
        <Campo etiqueta="Responsable" ancho="completo">
          <span className={marca('Responsable')}>
            <Selector className="sel-campo" etiqueta="Responsable" buscable valor={String(d.idMembresiaResponsable || '')} onChange={(v) => cambiar({ idMembresiaResponsable: Number(v) })}
              opciones={[{ valor: '', texto: 'Selecciona…', deshabilitada: true }, ...anfitriones.map((r) => ({ valor: String(r.id), texto: r.nombre }))]} />
          </span>
        </Campo>
        <Campo etiqueta={unDia ? 'Fecha de la visita' : 'Fecha de inicio'}>
          <input type="date" className={marca('Fecha')} value={d.fechaInicio} min={hoyIso()} onChange={(e) => cambiar({ fechaInicio: e.target.value })} />
        </Campo>
        {!unDia && (
          <Campo etiqueta="Fecha de finalización">
            <input type="date" className={marca('Fecha')} value={d.fechaFin} min={d.fechaInicio} onChange={(e) => cambiar({ fechaFin: e.target.value })} />
          </Campo>
        )}
        {(unDia || acceso.modalidad === 'Temporal') && (
          <>
            <Campo etiqueta="Hora de inicio"><input type="time" className={marca('Horario')} value={d.horaInicio} onChange={(e) => cambiar({ horaInicio: e.target.value })} /></Campo>
            <Campo etiqueta="Hora de finalización"><input type="time" className={marca('Horario')} value={d.horaFin} onChange={(e) => cambiar({ horaFin: e.target.value })} /></Campo>
          </>
        )}
        <Campo etiqueta="Motivo de la visita" ancho="completo">
          <textarea className={marca('Motivo')} value={d.motivo} maxLength={500} onChange={(e) => cambiar({ motivo: e.target.value })} />
        </Campo>
        <Campo etiqueta="Observación de la corrección (obligatoria si no cambias datos)" ancho="completo">
          <textarea value={d.observacion} maxLength={1000} onChange={(e) => cambiar({ observacion: e.target.value })} />
        </Campo>
      </div>
      {(error || corregir.error) && <p className="ad-mensaje" role="alert">{error ?? mensajeError(corregir.error)}</p>}
      <div className="pe-subacciones">
        <button type="button" className="ad-boton-sec" onClick={onCancelar}>Volver</button>
        <button type="button" className="ad-boton" disabled={corregir.isPending} onClick={enviar}>{corregir.isPending ? 'Guardando…' : 'Guardar y reenviar'}</button>
      </div>
      {editarPersona && persona.data && (
        <PersonaFormulario persona={{ ...persona.data, telefonoPrincipal: null }} catalogos={catalogos.data} onClose={() => setEditarPersona(false)}
          onVerExistente={() => setEditarPersona(false)} onGuardado={() => setEditarPersona(false)} />
      )}
    </div>
  )
}
