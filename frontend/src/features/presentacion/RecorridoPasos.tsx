import { Icono, type NombreIcono } from '../../shared/ui/Icono'
import { PASOS } from './contenido'

/** Icono de cada etapa, en el mismo orden que PASOS. */
const ICONOS: NombreIcono[] = ['personas', 'autorizaciones', 'documento', 'accesos', 'reportes']

/** «Cómo funciona»: cinco pasos sobre una línea, como renglones de una minuta. Vertical en móvil. */
export function RecorridoPasos() {
  return (
    <div className="lp-recorrido">
      <svg className="lp-trayecto" viewBox="0 0 100 2" preserveAspectRatio="none" aria-hidden="true">
        <line x1="0" y1="1" x2="100" y2="1" />
      </svg>
      <ol className="lp-pasos-v2">
        {PASOS.map((p, i) => (
          <li key={p.titulo} className="lp-paso2">
            <span className="lp-nodo" aria-hidden="true">
              {String(i + 1).padStart(2, '0')}
            </span>
            <article className="lp-paso2-tarjeta">
              <Icono nombre={ICONOS[i]!} className="lp-icono lp-paso2-icono" />
              <h3>
                <span className="lp-oculto">
                  Paso {i + 1} de {PASOS.length}:{' '}
                </span>
                {p.titulo}
              </h3>
              <p>{p.texto}</p>
            </article>
          </li>
        ))}
      </ol>
    </div>
  )
}
