import { Icono, type NombreIcono } from '../../shared/ui/Icono'
import { BENEFICIOS } from './contenido'

const ICONOS: NombreIcono[] = [
  'dashboard',
  'autorizaciones',
  'accesos',
  'check',
  'reloj',
  'configuracion',
  'documento',
]

export function BeneficiosSection() {
  return (
    <section
      id="beneficios"
      className="lp-banda lp-banda-a lp-banda-beneficios"
      aria-labelledby="beneficios-titulo"
    >
      <div className="lp-seccion lp-beneficios-layout">
        <div className="lp-cab">
          <p className="lp-eyebrow">Beneficios</p>
          <h2 id="beneficios-titulo">Más claridad en cada ingreso</h2>
          <p className="lp-intro">
            Ventajas que se derivan directamente de cómo funciona la plataforma.
          </p>
        </div>
        <ul className="lp-beneficios" aria-label="Beneficios de ConecsIA">
          {BENEFICIOS.map((beneficio, i) => (
            <li key={beneficio.titulo} className="lp-beneficio">
              <Icono nombre={ICONOS[i]!} className="lp-icono lp-beneficio-icono" />
              <span className="lp-beneficio-copy">
                <b>{beneficio.titulo}</b>
                <small>{beneficio.texto}</small>
              </span>
            </li>
          ))}
        </ul>
      </div>
    </section>
  )
}
