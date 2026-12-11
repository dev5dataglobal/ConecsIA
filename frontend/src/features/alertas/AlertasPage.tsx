import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState, type FormEvent } from 'react'
import { Link, useSearchParams } from 'react-router'
import { Icono } from '../../shared/ui/Icono'
import { Buscador, Campo, Cabecera, Dialogo, EstadoConsulta, Filtro, Indicador, Paginacion } from '../administracion/componentes'
import { mensajeError, useAviso, useDiferido } from '../administracion/utilidades'
import { leerOrganizacionActiva } from '../sesion/sesion'
import {
  consultarAlerta,
  consultarAlertas,
  consultarOpcionesAlertas,
  fechaHora,
  TEXTO_ESTADO_ENVIO,
  TEXTO_PRIORIDAD,
  TONO_ESTADO_ALERTA,
  TONO_ESTADO_ENVIO,
  TONO_PRIORIDAD,
  transicionarAlerta,
  type Alerta,
} from '../notificaciones/apiNotificaciones'
import '../administracion/administracion.css'
import '../notificaciones/notificaciones.css'

const TAMANO = 20
const ESTADOS = [
  { valor: '', texto: 'Todos los estados' },
  { valor: 'Nueva', texto: 'Nuevas' },
  { valor: 'Revisada', texto: 'Revisadas' },
  { valor: 'Cerrada', texto: 'Cerradas' },
]
const CATEGORIAS = [
  { valor: '', texto: 'Todas las categorías' },
  { valor: 'Autorizaciones', texto: 'Autorizaciones' },
  { valor: 'Visitas', texto: 'Visitas' },
  { valor: 'Objetos', texto: 'Vehículos y dispositivos' },
  { valor: 'Seguridad', texto: 'Seguridad' },
]

/**
 * Bandeja de alertas (RF-21). Quien tiene Alertas·Consultar ve las de su alcance; los demás, las que recibieron. El estado de la
 * alerta (Nueva → Revisada → Cerrada) es compartido; la lectura es de cada usuario. Revisar o cerrar no gestiona la solicitud:
 * para eso se abre el registro relacionado. Todo lo valida el servidor.
 */
export function AlertasPage() {
  const [params, setParams] = useSearchParams()
  const [estado, setEstado] = useState('Nueva')
  const [categoria, setCategoria] = useState('')
  const [prioridad, setPrioridad] = useState('')
  const [evento, setEvento] = useState('')
  const [idSede, setIdSede] = useState('')
  const [buscar, setBuscar] = useState('')
  const [pagina, setPagina] = useState(1)
  const texto = useDiferido(buscar)
  const organizacion = leerOrganizacionActiva()
  const { avisar, aviso } = useAviso()
  const seleccion = Number(params.get('alerta')) || null

  const opciones = useQuery({ queryKey: ['alertas-opciones', organizacion], queryFn: consultarOpcionesAlertas, staleTime: 5 * 60_000 })
  const alertas = useQuery({
    queryKey: ['alertas', organizacion, estado, categoria, prioridad, evento, idSede, texto, pagina],
    queryFn: () => consultarAlertas({ estado, categoria, prioridad, evento, idSede, buscar: texto, pagina, tamano: TAMANO }),
    placeholderData: keepPreviousData,
    refetchInterval: 60_000,
  })
  const filtrar = (cambio: () => void) => { cambio(); setPagina(1) }
  const porEstado = alertas.data?.porEstado ?? {}
  const total = alertas.data?.total ?? 0
  const abrir = (id: number | null) => setParams((p) => { const n = new URLSearchParams(p); if (id) n.set('alerta', String(id)); else n.delete('alerta'); return n }, { replace: true })

  return (
    <div className="ad">
      <Cabecera titulo="Alertas" migas="Operación" icono="alertas"
        descripcion={alertas.data?.puedeVerTodas === false
          ? 'Alertas de las que eres destinatario. Abre cada una para ver su detalle y el registro relacionado.'
          : 'Novedades operativas y de seguridad de las sedes a tu cargo: revísalas y ciérralas dejando constancia de su atención.'} />
      <div className="ad-kpis" role="group" aria-label="Alertas por estado">
        <Indicador icono="alertas" tono="lima" etiqueta="Nuevas" valor={alertas.data ? porEstado.Nueva ?? 0 : undefined} activo={estado === 'Nueva'} onClick={() => filtrar(() => setEstado('Nueva'))} />
        <Indicador icono="reloj" tono="lila" etiqueta="Revisadas" valor={alertas.data ? porEstado.Revisada ?? 0 : undefined} activo={estado === 'Revisada'} onClick={() => filtrar(() => setEstado('Revisada'))} />
        <Indicador icono="check" tono="morado" etiqueta="Cerradas" valor={alertas.data ? porEstado.Cerrada ?? 0 : undefined} activo={estado === 'Cerrada'} onClick={() => filtrar(() => setEstado('Cerrada'))} />
      </div>
      <section className="ad-tarjeta" aria-label="Bandeja de alertas">
        <div className="ad-herramientas">
          <Buscador valor={buscar} onChange={(v) => filtrar(() => setBuscar(v))} etiqueta="Buscar alertas" placeholder="Buscar por persona, sede o descripción" />
          <Filtro etiqueta="Estado" valor={estado} onChange={(v) => filtrar(() => setEstado(v))} opciones={ESTADOS} />
          <Filtro etiqueta="Categoría" valor={categoria} onChange={(v) => filtrar(() => setCategoria(v))} opciones={CATEGORIAS} />
          <Filtro etiqueta="Prioridad" valor={prioridad} onChange={(v) => filtrar(() => setPrioridad(v))}
            opciones={[{ valor: '', texto: 'Todas las prioridades' }, ...(opciones.data?.prioridades ?? []).map((p) => ({ valor: p, texto: TEXTO_PRIORIDAD[p] }))]} />
          <Filtro etiqueta="Evento" valor={evento} onChange={(v) => filtrar(() => setEvento(v))}
            opciones={[{ valor: '', texto: 'Todos los eventos' }, ...(opciones.data?.eventos ?? []).filter((e) => !categoria || e.categoria === categoria).map((e) => ({ valor: e.codigo, texto: e.nombre }))]} />
          {(opciones.data?.sedes.length ?? 0) > 1 && (
            <Filtro etiqueta="Sede" valor={idSede} onChange={(v) => filtrar(() => setIdSede(v))}
              opciones={[{ valor: '', texto: 'Todas las sedes' }, ...(opciones.data?.sedes ?? []).map((s) => ({ valor: String(s.id), texto: s.nombre }))]} />
          )}
        </div>
        <EstadoConsulta loading={alertas.isLoading} error={alertas.error} empty={total === 0}
          vacio={estado === 'Nueva' && !texto && !categoria && !prioridad && !evento ? 'No hay alertas nuevas. Todo está en orden.' : 'Ninguna alerta coincide con los filtros.'} />
        {total > 0 && (
          <>
            <div className="ad-tabla-wrap">
              <table className="ad-tabla al-tabla">
                <thead>
                  <tr>
                    <th scope="col">Alerta</th>
                    <th scope="col">Sede</th>
                    <th scope="col">Fecha</th>
                    <th scope="col">Prioridad</th>
                    <th scope="col">Estado</th>
                    <th scope="col"><span className="sr-only">Acciones</span></th>
                  </tr>
                </thead>
                <tbody>
                  {alertas.data!.items.map((a) => <FilaAlerta key={a.idAlerta} a={a} onAbrir={() => abrir(a.idAlerta)} />)}
                </tbody>
              </table>
            </div>
            <Paginacion total={total} pagina={pagina} paginas={Math.max(1, Math.ceil(total / TAMANO))} unidad={['alerta', 'alertas']} onCambiar={setPagina} etiqueta="Páginas de alertas" />
          </>
        )}
      </section>
      {seleccion && <DetalleAlerta id={seleccion} onClose={() => abrir(null)} onCambio={avisar} />}
      {aviso}
    </div>
  )
}

function FilaAlerta({ a, onAbrir }: { a: Alerta; onAbrir: () => void }) {
  const sinLeer = a.soyDestinatario && !a.leidaPorMi
  return (
    <tr className="al-fila" data-prioridad={a.prioridad} data-estado={a.estado} data-sin-leer={sinLeer || undefined}>
      <td>
        <span className="al-alerta">
          <span className="al-icono" data-categoria={a.categoria} aria-hidden="true">
            <Icono nombre={a.categoria === 'Seguridad' ? 'alertas' : a.categoria === 'Objetos' ? 'vehiculos' : a.categoria === 'Visitas' ? 'visitas' : 'autorizaciones'} />
          </span>
          <span className="al-texto">
            <strong>{a.evento}{sinLeer && <span className="al-punto" aria-label="Sin leer" />}</strong>
            <small>{a.descripcion}</small>
            {a.cerradaPor && <small className="al-cerrada">Cerrada por {a.cerradaPor}</small>}
          </span>
        </span>
      </td>
      <td>{a.sede ?? '—'}</td>
      <td className="al-fecha">{fechaHora(a.generadaEn)}</td>
      <td><span className="ad-estatus" data-tono={TONO_PRIORIDAD[a.prioridad]}>{TEXTO_PRIORIDAD[a.prioridad]}</span></td>
      <td><span className="ad-estatus" data-tono={TONO_ESTADO_ALERTA[a.estado]}>{a.estado}</span></td>
      <td><button type="button" className="ad-boton-sec al-ver" onClick={onAbrir} aria-label={`Ver detalle de ${a.evento}`}>Ver detalle</button></td>
    </tr>
  )
}

function DetalleAlerta({ id, onClose, onCambio }: { id: number; onClose: () => void; onCambio: (mensaje: string) => void }) {
  const queryClient = useQueryClient()
  const [accion, setAccion] = useState<'revisar' | 'cerrar' | null>(null)
  const [observacion, setObservacion] = useState('')
  const [errorObs, setErrorObs] = useState<string>()
  const detalle = useQuery({ queryKey: ['alerta', id], queryFn: () => consultarAlerta(id) })
  const transicion = useMutation({
    mutationFn: () => transicionarAlerta(id, accion!, { observacion: observacion.trim() || null, version: detalle.data!.alerta.version }),
    onSuccess: (a) => {
      void queryClient.invalidateQueries({ queryKey: ['alertas'] })
      void queryClient.invalidateQueries({ queryKey: ['alerta', id] })
      setAccion(null)
      setObservacion('')
      onCambio(a.estado === 'Cerrada' ? 'Alerta cerrada.' : 'Alerta marcada como revisada.')
    },
  })
  // Al abrirla, el servidor marca como leída la notificación propia: se refresca la campana.
  const cargada = detalle.isSuccess
  useEffect(() => {
    if (!cargada) return
    void queryClient.invalidateQueries({ queryKey: ['notificaciones-resumen'] })
    void queryClient.invalidateQueries({ queryKey: ['notificaciones'] })
  }, [cargada, queryClient])

  function enviar(event: FormEvent) {
    event.preventDefault()
    if (!accion) return
    const falta = accion === 'cerrar' && !observacion.trim()
    setErrorObs(falta ? 'Indica cómo se atendió la alerta.' : undefined)
    if (!falta && !transicion.isPending) transicion.mutate()
  }

  const d = detalle.data
  const a = d?.alerta
  const texto = a ? separarMotivo(a.descripcion) : null
  const [sede, area] = (a?.sede ?? '').split(' · ')
  return (
    <Dialogo titulo={a?.evento ?? 'Alerta'} className="al-modal" tono={a?.prioridad}
      eyebrow={<span className="al-eyebrow"><Icono nombre="autorizaciones" />{a ? `Alerta #${a.idAlerta} · ${a.categoria}` : 'Alerta'}</span>}
      icono="alertas" ancho="amplio" onClose={onClose} onSubmit={enviar}
      pie={accion ? (
        <>
          <button type="button" className="ad-boton-sec al-pie-izq" onClick={() => setAccion(null)}>Cancelar</button>
          <button type="submit" className="ad-boton" disabled={transicion.isPending}>
            <Icono nombre={accion === 'cerrar' ? 'vacio' : 'check'} />
            {transicion.isPending ? 'Guardando…' : accion === 'cerrar' ? 'Cerrar alerta' : 'Marcar como revisada'}
          </button>
        </>
      ) : (
        <>
          <button type="button" className="ad-boton-sec al-pie-izq" onClick={onClose}>Cerrar ventana</button>
          {a?.puedeGestionar && a.estado === 'Nueva' && (
            <button type="button" className="ad-boton-sec" onClick={() => setAccion('revisar')}><Icono nombre="check" /> Marcar como revisada</button>
          )}
          {a?.puedeGestionar && <button type="button" className="ad-boton" onClick={() => setAccion('cerrar')}><Icono nombre="vacio" /> Cerrar alerta</button>}
        </>
      )}>
      <EstadoConsulta loading={detalle.isLoading} error={detalle.error} empty={false} vacio="" />
      {d && a && texto && (
        <div className="al-detalle">
          <p className="al-descripcion">
            {texto.principal}
            {texto.motivo && <span className="al-motivo">{texto.motivo}</span>}
          </p>
          <dl className="al-datos">
            <div><dt>Estado</dt><dd><span className="ad-estatus" data-tono={TONO_ESTADO_ALERTA[a.estado]}>{a.estado}</span></dd></div>
            <div>
              <dt>Prioridad</dt>
              <dd><span className="al-prioridad" data-prioridad={a.prioridad}>{(a.prioridad === 'Alta' || a.prioridad === 'Critica') && <Icono nombre="alertas" />}{TEXTO_PRIORIDAD[a.prioridad]}</span></dd>
            </div>
            <div><dt>Generada</dt><dd className="al-dato-icono"><Icono nombre="reloj" />{fechaHora(a.generadaEn)}</dd></div>
            {a.sede && (
              <div>
                <dt>Sede</dt>
                <dd className="al-dato-icono"><Icono nombre="ubicacion" /><span>{sede}{area && <small>{area}</small>}</span></dd>
              </div>
            )}
            {d.estadoRegistro && <div><dt>Registro relacionado</dt><dd className="al-dato-icono"><Icono nombre="documento" />{d.estadoRegistro}</dd></div>}
            {d.evento && <div className="al-dato-ancho"><dt>Originado por</dt><dd className="al-dato-icono"><Icono nombre="perfil" />{d.evento.actor ?? 'Sistema'}</dd></div>}
          </dl>
          {a.enlace && (
            <p className="al-enlace"><Link className="ad-boton-sec" to={a.enlace} onClick={onClose}>Abrir el registro para gestionarlo <Icono nombre="derecha" /></Link></p>
          )}
          {accion && (
            <Campo etiqueta={accion === 'cerrar' ? 'Resultado de la atención' : 'Observación (opcional)'} error={errorObs} ancho="completo">
              <textarea rows={3} maxLength={1000} autoFocus value={observacion} aria-invalid={Boolean(errorObs)} onChange={(e) => setObservacion(e.target.value)} />
            </Campo>
          )}
          {accion === 'cerrar' && <p className="ad-ayuda">Cerrar la alerta deja constancia de su atención; no aprueba, rechaza ni cierra la solicitud o permanencia relacionada.</p>}
          {transicion.error && <p className="ad-mensaje" role="alert">{mensajeError(transicion.error, 'No se pudo cambiar el estado de la alerta.')}</p>}
          <section className="al-seccion">
            <h3><Icono nombre="actualizar" /> Seguimiento</h3>
            <ol className="al-linea">
              {d.seguimiento.map((t, i) => (
                <li key={i}>
                  <span className="al-linea-titulo">
                    {t.estadoAnterior ? `${t.estadoAnterior} → ${t.estadoNuevo}` : t.estadoNuevo}
                    <span className="al-actor"><Icono nombre={t.actor === 'Sistema' ? 'administracion' : 'perfil'} />{t.actor}</span>
                  </span>
                  <small>{fechaHora(t.ocurridoEn)}{t.observacion ? ` · ${t.observacion}` : ''}</small>
                </li>
              ))}
            </ol>
          </section>
          {d.destinatarios.length > 0 && (
            <section className="al-seccion">
              <h3><Icono nombre="personas" /> Destinatarios ({d.destinatarios.length})</h3>
              <ul className="al-linea">
                {d.destinatarios.map((x) => (
                  <li key={`${x.idUsuario}-${x.secuencia}`}>
                    <span className="al-linea-titulo">{x.usuario}{x.secuencia > 0 ? ` · recordatorio ${x.secuencia}` : ''}</span>
                    <small>Notificado {fechaHora(x.notificadoEn)} · {x.leidaEn ? `leída ${fechaHora(x.leidaEn)}` : 'sin leer'}</small>
                  </li>
                ))}
              </ul>
            </section>
          )}
          {d.correos.length > 0 && (
            <section className="al-seccion">
              <h3><Icono nombre="correo" /> Correos</h3>
              <ul className="al-linea">
                {d.correos.map((c) => (
                  <li key={c.idEnvio}>
                    <span className="al-linea-titulo">{c.destino} <span className="ad-estatus" data-tono={TONO_ESTADO_ENVIO[c.estado]}>{TEXTO_ESTADO_ENVIO[c.estado]}</span></span>
                    <small>{c.intentos} intento(s){c.enviadoEn ? ` · enviado ${fechaHora(c.enviadoEn)}` : ''}{c.ultimoError ? ` · ${c.ultimoError}` : ''}</small>
                  </li>
                ))}
              </ul>
            </section>
          )}
        </div>
      )}
    </Dialogo>
  )
}

/** Separa una frase final «Etiqueta: valor» (p. ej. «Motivo del cierre: Prueba») para mostrarla como etiqueta destacada. */
function separarMotivo(descripcion: string): { principal: string; motivo: string | null } {
  const m = /^(.*?[.!?])\s+([A-ZÁÉÍÓÚÑ][^.:]{2,40}:\s*.+?)\.?$/u.exec(descripcion.trim())
  return m ? { principal: m[1]!, motivo: m[2]! } : { principal: descripcion, motivo: null }
}
