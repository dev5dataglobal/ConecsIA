import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type CSSProperties } from 'react'
import { useParams } from 'react-router'
import {
  aceptarInvitacion, consultarInvitacionPublica, rechazarInvitacion, reportarInconsistencias, urlLogoInvitacion,
  type InvitacionPublica,
} from './apiInvitacionPublica'
import '../carnet/carnet.css'
import './invitacion.css'

/**
 * Ruta pública /acceso/invitacion/:token (RF-12): el visitante revisa la invitación y la acepta, la rechaza o reporta datos que
 * no corresponden, sin crear cuenta. Cada acción pide confirmación; el servidor valida el estado y rechaza respuestas repetidas.
 * Móvil primero: una columna, botones a todo el ancho y textos cortos.
 */
export function InvitacionPublicaPage() {
  const { token = '' } = useParams()
  const queryClient = useQueryClient()
  const invitacion = useQuery({ queryKey: ['invitacion-publica', token], queryFn: () => consultarInvitacionPublica(token), retry: false, refetchOnWindowFocus: false })
  const [paso, setPaso] = useState<'ver' | 'aceptar' | 'rechazar' | 'reportar'>('ver')
  const [motivo, setMotivo] = useState('')
  const alResponder = (r: InvitacionPublica) => { queryClient.setQueryData(['invitacion-publica', token], r); setPaso('ver') }
  const aceptar = useMutation({ mutationFn: () => aceptarInvitacion(token), onSuccess: alResponder })
  const rechazar = useMutation({ mutationFn: () => rechazarInvitacion(token, motivo.trim() || null), onSuccess: alResponder })
  const v = invitacion.data
  const estilo = v ? ({ '--cn-primario': v.marca.colorPrimario, '--cn-secundario': v.marca.colorSecundario } as CSSProperties) : undefined

  return (
    <main className="cn-pagina iv-pagina">
      {invitacion.isLoading && <p className="cn-aviso" aria-busy="true">Cargando tu invitación…</p>}
      {invitacion.error && (
        <section className="cn iv" aria-labelledby="iv-no-disponible">
          <header className="cn-marca"><strong>Invitación</strong></header>
          <div className="iv-cuerpo">
            <h1 id="iv-no-disponible" className="iv-titulo">Enlace no disponible</h1>
            <p className="iv-texto" role="alert">{invitacion.error.message}</p>
          </div>
        </section>
      )}
      {v && (
        <article className="cn iv" style={estilo} data-estado={v.estado} aria-labelledby="iv-titulo">
          <header className="cn-marca">
            {v.marca.tieneLogo && <img className="cn-logo" src={urlLogoInvitacion(token)} alt="" onError={(e) => { e.currentTarget.hidden = true }} />}
            <strong>{v.organizacion}</strong>
          </header>
          <div className="iv-cuerpo">
            <p className="iv-eyebrow">Invitación a una visita</p>
            <h1 id="iv-titulo" className="iv-titulo">{v.datos.find((d) => d.campo === 'Nombre')?.valor ?? 'Tu visita'}</h1>
            <p className="iv-estado" data-estado={v.estado}><span className="iv-punto" aria-hidden="true" />{v.estadoTexto}</p>
            {v.mensaje && <p className="iv-texto">{v.mensaje}</p>}

            {paso !== 'reportar' && (
              <dl className="iv-datos">
                {v.datos.filter((d) => d.campo !== 'Nombre').map((d) => (
                  <div key={d.campo}><dt>{d.etiqueta}</dt><dd>{d.valor || '—'}</dd></div>
                ))}
              </dl>
            )}

            {v.puedeResponder && paso === 'ver' && (
              <div className="iv-acciones">
                <button type="button" className="iv-boton" onClick={() => { aceptar.reset(); setPaso('aceptar') }}>Aceptar visita</button>
                <button type="button" className="iv-boton-sec" onClick={() => { rechazar.reset(); setPaso('rechazar') }}>Rechazar visita</button>
                <button type="button" className="iv-enlace" onClick={() => setPaso('reportar')}>Reportar inconsistencia</button>
              </div>
            )}

            {paso === 'aceptar' && (
              <div className="iv-confirmar" role="group" aria-label="Confirmar aceptación">
                <p><strong>¿Confirmas que asistirás?</strong> Avisaremos a quien te invitó. Recibirás tu código de ingreso por correo cuando la visita esté aprobada.</p>
                {aceptar.error && <p className="iv-error" role="alert">{aceptar.error.message}</p>}
                <div className="iv-acciones">
                  <button type="button" className="iv-boton" disabled={aceptar.isPending} onClick={() => aceptar.mutate()}>{aceptar.isPending ? 'Enviando…' : 'Sí, acepto la visita'}</button>
                  <button type="button" className="iv-boton-sec" onClick={() => setPaso('ver')}>Volver</button>
                </div>
              </div>
            )}

            {paso === 'rechazar' && (
              <div className="iv-confirmar" role="group" aria-label="Confirmar rechazo">
                <p><strong>¿Seguro que no asistirás?</strong> La invitación quedará rechazada y no podrás usarla para ingresar.</p>
                <label className="iv-campo">
                  <span>Motivo (opcional)</span>
                  <textarea value={motivo} maxLength={500} rows={3} onChange={(e) => setMotivo(e.target.value)} />
                </label>
                {rechazar.error && <p className="iv-error" role="alert">{rechazar.error.message}</p>}
                <div className="iv-acciones">
                  <button type="button" className="iv-boton iv-peligro" disabled={rechazar.isPending} onClick={() => rechazar.mutate()}>{rechazar.isPending ? 'Enviando…' : 'Sí, rechazar la visita'}</button>
                  <button type="button" className="iv-boton-sec" onClick={() => setPaso('ver')}>Volver</button>
                </div>
              </div>
            )}

            {paso === 'reportar' && <ReporteInconsistencias invitacion={v} token={token} onVolver={() => setPaso('ver')} onEnviado={alResponder} />}
          </div>
          <footer className="cn-pie">
            <span>{v.marca.piePagina ?? `${v.organizacion} · Control de accesos con ConecsIA`}</span>
            <span>Este enlace es personal. No lo compartas.</span>
          </footer>
        </article>
      )}
    </main>
  )
}

/** Formulario de inconsistencias: el visitante marca los datos que no corresponden y escribe el dato correcto u observación. */
function ReporteInconsistencias({ invitacion, token, onVolver, onEnviado }: {
  invitacion: InvitacionPublica; token: string; onVolver: () => void; onEnviado: (r: InvitacionPublica) => void
}) {
  const [marcados, setMarcados] = useState<Record<string, string>>({})
  const [comentario, setComentario] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [confirmar, setConfirmar] = useState(false)
  const enviar = useMutation({
    mutationFn: () => reportarInconsistencias(token, Object.entries(marcados).map(([campo, valorCorrecto]) => ({ campo, valorCorrecto: valorCorrecto.trim() })), comentario.trim() || null),
    onSuccess: onEnviado,
  })
  const alternar = (campo: string, activo: boolean) =>
    setMarcados((m) => { const copia = { ...m }; if (activo) copia[campo] = ''; else delete copia[campo]; return copia })

  function revisar() {
    const campos = Object.keys(marcados)
    if (campos.length === 0) return setError('Marca al menos un dato que no corresponda.')
    if (campos.some((c) => !marcados[c]!.trim())) return setError('Escribe el dato correcto o una observación para cada dato marcado.')
    setError(null)
    setConfirmar(true)
  }

  return (
    <div className="iv-reporte" role="group" aria-label="Reportar inconsistencia">
      <p className="iv-texto"><strong>¿Qué datos no corresponden?</strong> Marca cada uno y escribe el dato correcto. Quien te invitó los corregirá y te enviará la invitación de nuevo.</p>
      <ul className="iv-campos">
        {invitacion.datos.map((d) => {
          const activo = d.campo in marcados
          return (
            <li key={d.campo} data-activo={activo || undefined}>
              <label className="iv-check">
                <input type="checkbox" checked={activo} disabled={confirmar} onChange={(e) => alternar(d.campo, e.target.checked)} />
                <span><small>{d.etiqueta}</small>{d.valor || '—'}</span>
              </label>
              {activo && (
                <label className="iv-campo">
                  <span>Dato correcto u observación</span>
                  <input value={marcados[d.campo]} maxLength={500} disabled={confirmar} onChange={(e) => setMarcados((m) => ({ ...m, [d.campo]: e.target.value }))} />
                </label>
              )}
            </li>
          )
        })}
      </ul>
      <label className="iv-campo">
        <span>Comentario adicional (opcional)</span>
        <textarea value={comentario} maxLength={1000} rows={3} disabled={confirmar} onChange={(e) => setComentario(e.target.value)} />
      </label>
      {(error ?? enviar.error) && <p className="iv-error" role="alert">{error ?? enviar.error?.message}</p>}
      {!confirmar ? (
        <div className="iv-acciones">
          <button type="button" className="iv-boton" onClick={revisar}>Continuar</button>
          <button type="button" className="iv-boton-sec" onClick={onVolver}>Volver</button>
        </div>
      ) : (
        <div className="iv-confirmar">
          <p><strong>¿Enviar el reporte de {Object.keys(marcados).length === 1 ? 'un dato' : `${Object.keys(marcados).length} datos`}?</strong> La visita no quedará confirmada hasta que revises la invitación corregida.</p>
          <div className="iv-acciones">
            <button type="button" className="iv-boton" disabled={enviar.isPending} onClick={() => enviar.mutate()}>{enviar.isPending ? 'Enviando…' : 'Sí, enviar reporte'}</button>
            <button type="button" className="iv-boton-sec" onClick={() => setConfirmar(false)}>Editar</button>
          </div>
        </div>
      )}
    </div>
  )
}
