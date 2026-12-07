import type { ReactNode } from 'react'
import { Icono, type NombreIcono } from '../../shared/ui/Icono'
import { SERVICIOS } from './contenido'

/**
 * Vistas ilustrativas dentro de algunas tarjetas. Solo etiquetas genéricas: sin nombres, documentos
 * ni cantidades. Decorativas (aria-hidden); las horas son de ejemplo.
 */
const MODALIDADES = ['Única', 'Diaria', 'Temporal', 'Recurrente', 'Permanente']

const VISTAS: Partial<Record<NombreIcono, ReactNode>> = {
  personas: (
    <div className="lp-sv-buscar">
      <Icono nombre="buscar" className="lp-icono" /> Buscar por documento
    </div>
  ),
  sede: (
    <ol className="lp-sv-arbol">
      {(['Sede', 'Área', 'Zona', 'Punto de acceso'] as const).map((t) => (
        <li key={t}>{t}</li>
      ))}
    </ol>
  ),
  accesos: (
    <ul className="lp-sv-eventos">
      {(
        [
          ['entrada', 'Entrada registrada', '08:42 · Portería norte'],
          ['salida', 'Salida registrada', '08:15 · Torre B'],
          ['entrada', 'Entrada registrada', '07:58 · Portería norte'],
        ] as const
      ).map(([i, t, sello], k) => (
        <li key={k} className="lp-sv-evento">
          <Icono nombre={i} className="lp-icono" />
          <span className="lp-sv-lineas">
            <b>{t}</b>
            <small>Persona · punto de acceso · operador</small>
          </span>
          <span className="ui-sello">{sello}</span>
        </li>
      ))}
    </ul>
  ),
  reportes: (
    <ol className="lp-sv-tiempo">
      {(
        [
          ['Solicitud creada', '07:41'],
          ['Autorización aprobada', '07:52'],
          ['Entrada registrada', '08:42'],
        ] as const
      ).map(([t, h]) => (
        <li key={t}>
          <span>{t}</span>
          <span className="ui-sello">{h}</span>
        </li>
      ))}
    </ol>
  ),
  administracion: (
    <ul className="lp-sv-roles">
      {['Consultar', 'Añadir', 'Editar'].map((r) => (
        <li key={r}>
          <span className="lp-sv-caja" data-on="">
            <Icono nombre="check" className="lp-icono" />
          </span>
          {r}
        </li>
      ))}
      <li>
        <span className="lp-sv-caja" /> Por sede
      </li>
    </ul>
  ),
}

/** «Servicios»: rejilla de tamaños variados; entradas y salidas es la tarjeta principal. */
export function ServiciosBento() {
  return (
    <ul className="lp-sv">
      {SERVICIOS.map((s) => (
        <li key={s.titulo} className={`lp-sv-bloque lp-sv-${s.icono}`}>
          <div className="lp-sv-cab">
            <Icono nombre={s.icono} className="lp-icono lp-sv-icono" />
            <h3>{s.titulo}</h3>
            <p>{s.texto}</p>
            {s.opcional && (
              <span className="lp-sv-opcional">
                Módulo opcional según el plan de la organización
              </span>
            )}
          </div>
          {s.icono === 'autorizaciones' && (
            <ul className="lp-sv-modalidades" aria-label="Modalidades de autorización">
              {MODALIDADES.map((m, j) => (
                <li key={m} data-activa={j === 0 || undefined}>
                  {m}
                </li>
              ))}
            </ul>
          )}
          {VISTAS[s.icono] && (
            <div className="lp-sv-vista" aria-hidden="true">
              {VISTAS[s.icono]}
            </div>
          )}
          {s.icono === 'accesos' && (
            <span className="lp-sv-sello ui-sello">Ejemplo ilustrativo</span>
          )}
        </li>
      ))}
    </ul>
  )
}
