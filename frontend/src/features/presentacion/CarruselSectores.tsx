import { useRef, useState, type CSSProperties, type KeyboardEvent, type PointerEvent } from 'react'
import { SECTORES } from './contenido'
import { IlustracionSector } from './IlustracionSector'
import { universo } from './universoBus'

/** Distancia circular más corta entre i y el activo, en [-n/2, n/2]. */
function desfase(i: number, activo: number, n: number) {
  let d = (i - activo) % n
  if (d > n / 2) d -= n
  if (d < -n / 2) d += n
  return d
}

const Flecha = ({ atras = false }: { atras?: boolean }) => (
  <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
    <path
      strokeLinecap="round"
      strokeLinejoin="round"
      d={atras ? 'M19 12H5m0 0 6 6m-6-6 6-6' : 'M5 12h14m0 0-6-6m6 6-6 6'}
    />
  </svg>
)

/**
 * Carrusel «Para quién» con profundidad 3D: la tarjeta activa al frente; las vecinas giran hacia el
 * centro, se alejan y se atenúan. Ciclo continuo, botones, indicadores, teclado y gesto de deslizar.
 * Sin avance automático. Cambiar de sector tiñe el núcleo 3D del fondo.
 */
export function CarruselSectores({ inicial = 2 }: { inicial?: number }) {
  const n = SECTORES.length
  const [activo, setActivo] = useState(inicial)
  const gesto = useRef<{ x: number; y: number; id: number } | null>(null)

  const ir = (i: number) => {
    const destino = ((i % n) + n) % n
    setActivo(destino)
    universo.tinte(destino)
  }

  function tecla(e: KeyboardEvent) {
    if (e.key === 'ArrowRight') ir(activo + 1)
    else if (e.key === 'ArrowLeft') ir(activo - 1)
    else if (e.key === 'Home') ir(0)
    else if (e.key === 'End') ir(n - 1)
    else return
    e.preventDefault()
  }

  // Deslizar (táctil o ratón): solo cuenta un gesto mayormente horizontal de más de 40 px.
  function bajar(e: PointerEvent<HTMLDivElement>) {
    if (e.pointerType === 'mouse' && e.button !== 0) return
    gesto.current = { x: e.clientX, y: e.clientY, id: e.pointerId }
  }
  function soltar(e: PointerEvent<HTMLDivElement>) {
    const g = gesto.current
    gesto.current = null
    if (!g || g.id !== e.pointerId) return
    const dx = e.clientX - g.x
    const dy = e.clientY - g.y
    if (Math.abs(dx) > 40 && Math.abs(dx) > Math.abs(dy)) ir(activo + (dx < 0 ? 1 : -1))
  }

  const actual = SECTORES[activo]!

  return (
    <div
      className="lp-cs"
      role="region"
      aria-roledescription="carrusel"
      aria-label="Tipos de organización"
    >
      <div
        className="lp-cs-escenario"
        tabIndex={0}
        aria-label="Tipos de organización: usa las flechas izquierda y derecha para cambiar"
        onKeyDown={tecla}
        onPointerDown={bajar}
        onPointerUp={soltar}
        onPointerCancel={() => (gesto.current = null)}
      >
        {SECTORES.map((s, i) => {
          const d = desfase(i, activo, n)
          const central = d === 0
          return (
            <article
              key={s.nombre}
              className="lp-cs-tarjeta"
              data-central={central || undefined}
              data-oculta={Math.abs(d) > 2 || undefined}
              style={{ '--d': d, '--ad': Math.abs(d) } as CSSProperties}
              role="group"
              aria-roledescription="diapositiva"
              aria-label={`${i + 1} de ${n}: ${s.nombre}`}
              aria-hidden={!central || undefined}
              onClick={central ? undefined : () => ir(i)}
            >
              <span className="lp-cs-aura" aria-hidden="true" />
              <div className="lp-cs-cab">
                <span className="lp-mono">
                  {String(i + 1).padStart(2, '0')} / {String(n).padStart(2, '0')}
                </span>
                {central && (
                  <span className="lp-cs-insignia">
                    <i aria-hidden="true" />
                    Seleccionado
                  </span>
                )}
              </div>
              <IlustracionSector escena={s.escena} />
              <div className="lp-cs-texto">
                <h3>{s.nombre}</h3>
                <p>{s.ejemplo}</p>
                <ol className="lp-cs-flujo" aria-label="Flujo de acceso">
                  {s.flujo.map((paso) => (
                    <li key={paso}>
                      <span>{paso}</span>
                    </li>
                  ))}
                </ol>
              </div>
            </article>
          )
        })}
      </div>

      <p className="lp-oculto" aria-live="polite">
        {actual.nombre}, {activo + 1} de {n}
      </p>

      <div className="lp-cs-controles">
        <div className="lp-cs-puntos">
          {SECTORES.map((s, i) => (
            <button
              key={s.nombre}
              type="button"
              aria-label={`Ver ${s.nombre}`}
              aria-current={i === activo || undefined}
              onClick={() => ir(i)}
            />
          ))}
        </div>
        <span className="lp-cs-contador lp-mono" aria-hidden="true">
          <b>{activo + 1}</b> / {n}
        </span>
        <div className="lp-cs-flechas">
          <button
            type="button"
            className="lp-cs-btn"
            aria-label="Tipo de organización anterior"
            onClick={() => ir(activo - 1)}
          >
            <Flecha atras />
          </button>
          <button
            type="button"
            className="lp-cs-btn"
            aria-label="Tipo de organización siguiente"
            onClick={() => ir(activo + 1)}
          >
            <Flecha />
          </button>
        </div>
      </div>
    </div>
  )
}
