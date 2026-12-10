import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { Icono } from '../../shared/ui/Icono'
import { leerOrganizacionActiva } from '../sesion/sesion'
import {
  consultarEventosNotificacion,
  consultarNotificaciones,
  consultarResumenNotificaciones,
  haceCuanto,
  marcarLeida,
  marcarTodasLeidas,
  TEXTO_PRIORIDAD,
  type Notificacion,
} from './apiNotificaciones'
import './notificaciones.css'

/** Intervalo de consulta del indicador (no hay canal en tiempo real; ADR-011 sigue en Propuesta). */
const INTERVALO_MS = 30_000

/**
 * Centro de notificaciones (campana). Muestra solo las notificaciones del usuario en la organización activa; abrir una la marca
 * como leída para ese usuario (no cambia el estado de la alerta ni resuelve el evento). Una notificación agrupada conserva cada
 * evento: se pueden desplegar y abrir uno por uno.
 */
export function CentroNotificaciones() {
  const [abierto, setAbierto] = useState(false)
  const [soloNoLeidas, setSoloNoLeidas] = useState(false)
  const raiz = useRef<HTMLDivElement>(null)
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const organizacion = leerOrganizacionActiva()
  const resumen = useQuery({
    queryKey: ['notificaciones-resumen', organizacion],
    queryFn: consultarResumenNotificaciones,
    refetchInterval: INTERVALO_MS,
    staleTime: 10_000,
  })
  const lista = useQuery({
    queryKey: ['notificaciones', organizacion, soloNoLeidas],
    queryFn: () => consultarNotificaciones({ soloNoLeidas, tamano: 15 }),
    enabled: abierto,
  })
  const refrescar = () => {
    void queryClient.invalidateQueries({ queryKey: ['notificaciones'] })
    void queryClient.invalidateQueries({ queryKey: ['notificaciones-resumen'] })
  }
  const leer = useMutation({ mutationFn: marcarLeida, onSuccess: refrescar })
  const leerTodas = useMutation({ mutationFn: marcarTodasLeidas, onSuccess: refrescar })

  useEffect(() => {
    if (!abierto) return
    const fuera = (event: MouseEvent) => { if (raiz.current && !raiz.current.contains(event.target as Node)) setAbierto(false) }
    const tecla = (event: KeyboardEvent) => { if (event.key === 'Escape') setAbierto(false) }
    document.addEventListener('mousedown', fuera)
    document.addEventListener('keydown', tecla)
    return () => {
      document.removeEventListener('mousedown', fuera)
      document.removeEventListener('keydown', tecla)
    }
  }, [abierto])

  function abrir(n: Notificacion, enlace: string | null) {
    if (!n.leidaEn) leer.mutate(n.idNotificacion)
    setAbierto(false)
    if (enlace) void navigate(enlace)
  }

  const noLeidas = resumen.data?.noLeidas ?? 0
  const items = lista.data?.items ?? []
  return (
    <div className="sh-notificaciones" ref={raiz}>
      <button
        type="button"
        className="sh-boton-icono sh-campana"
        aria-label={noLeidas ? `Notificaciones: ${noLeidas} sin leer` : 'Notificaciones'}
        title="Notificaciones"
        aria-haspopup="dialog"
        aria-expanded={abierto}
        onClick={() => setAbierto((v) => !v)}
      >
        <Icono nombre="campana" />
        {noLeidas > 0 && <span className="nt-indicador" aria-hidden="true">{noLeidas > 99 ? '99+' : noLeidas}</span>}
      </button>
      {abierto && (
        <section className="sh-panel nt-panel" role="dialog" aria-label="Notificaciones">
          <header className="nt-cabecera">
            <span>Notificaciones</span>
            <div className="nt-cabecera-acciones">
              <button type="button" className="nt-enlace" aria-pressed={soloNoLeidas} onClick={() => setSoloNoLeidas((v) => !v)}>
                {soloNoLeidas ? 'Ver todas' : 'Solo sin leer'}
              </button>
              {noLeidas > 0 && (
                <button type="button" className="nt-enlace" onClick={() => leerTodas.mutate()} disabled={leerTodas.isPending}>Marcar todas como leídas</button>
              )}
            </div>
          </header>
          {lista.isLoading && <div className="nt-cargando" aria-busy="true" aria-label="Cargando notificaciones"><span /><span /><span /></div>}
          {lista.isError && <p className="nt-error" role="alert">No se pudieron cargar las notificaciones.</p>}
          {lista.data && items.length === 0 && (
            <div className="sh-panel-vacio">
              <span aria-hidden="true"><Icono nombre="campana" /></span>
              <strong>Estás al día</strong>
              <p>{soloNoLeidas ? 'No tienes notificaciones sin leer.' : 'Aquí verás los avisos de solicitudes, accesos y alertas que te correspondan.'}</p>
            </div>
          )}
          {items.length > 0 && (
            <ul className="nt-lista">
              {items.map((n) => <ItemNotificacion key={n.idNotificacion} n={n} onAbrir={abrir} />)}
            </ul>
          )}
          <footer className="nt-pie">
            <Link to="/alertas" onClick={() => setAbierto(false)}>Ir a la bandeja de alertas</Link>
          </footer>
        </section>
      )}
    </div>
  )
}

function ItemNotificacion({ n, onAbrir }: { n: Notificacion; onAbrir: (n: Notificacion, enlace: string | null) => void }) {
  const [desplegado, setDesplegado] = useState(false)
  const eventos = useQuery({ queryKey: ['notificacion-eventos', n.idNotificacion], queryFn: () => consultarEventosNotificacion(n.idNotificacion), enabled: desplegado })
  return (
    <li className="nt-item" data-leida={Boolean(n.leidaEn) || undefined} data-prioridad={n.prioridad}>
      <button type="button" className="nt-item-principal" onClick={() => onAbrir(n, n.enlace)}>
        <span className="nt-punto" aria-hidden="true" />
        <span className="nt-item-texto">
          <strong>{n.titulo}</strong>
          <span>{n.mensaje}</span>
          <small>
            {haceCuanto(n.ultimoEventoEn)} · Prioridad {TEXTO_PRIORIDAD[n.prioridad].toLowerCase()}
            {n.esRecordatorio && ' · Recordatorio'}
            {!n.leidaEn && <span className="sr-only"> · Sin leer</span>}
          </small>
        </span>
      </button>
      {n.conteo > 1 && (
        <button type="button" className="nt-enlace nt-desplegar" aria-expanded={desplegado} onClick={() => setDesplegado((v) => !v)}>
          {desplegado ? 'Ocultar' : `Ver los ${n.conteo} eventos`}
        </button>
      )}
      {desplegado && (
        <ul className="nt-eventos">
          {eventos.isLoading && <li className="nt-tenue">Cargando…</li>}
          {eventos.data?.map((e) => (
            <li key={`${e.idEvento}-${e.secuencia}`}>
              <button type="button" className="nt-enlace" onClick={() => onAbrir(n, e.enlace)}>
                {e.descripcion ?? e.evento}
              </button>
              {e.estadoAlerta && <small> · {e.estadoAlerta}</small>}
            </li>
          ))}
        </ul>
      )}
    </li>
  )
}
