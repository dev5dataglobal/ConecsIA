import { Icono } from '../../shared/ui/Icono'
import { RETOS } from './contenido'

/** Sección «El reto»: mensaje a la izquierda y pares Hoy → Con ConecsIA a la derecha. */
export function ComparativaRetos() {
  return (
    <section id="reto" className="lp-banda lp-banda-a lp-banda-reto" aria-labelledby="lp-reto-titulo">
      <div className="lp-seccion lp-reto-grid">
        <div className="lp-reto-mensaje">
          <p className="lp-eyebrow">El reto</p>
          <h2 id="lp-reto-titulo">
            Gestionar accesos no debería depender de la memoria de la portería
          </h2>
          <p className="lp-intro">Lo que hoy está disperso, ConecsIA lo ordena en un solo flujo.</p>
        </div>

        <div className="lp-comparativa">
          <div className="lp-comp-cab" aria-hidden="true">
            <span>Hoy</span>
            <span>Con ConecsIA</span>
          </div>
          <ol className="lp-comp-lista">
            {RETOS.map((r) => (
              <li key={r.reto} className="lp-comp-fila">
                <div className="lp-comp-antes">
                  <Icono nombre={r.icono} className="lp-icono lp-comp-icono" />
                  <p>
                    <span className="lp-comp-etq">Hoy</span>
                    <span className="lp-oculto">: </span>
                    {r.reto}
                  </p>
                </div>
                <div className="lp-comp-despues">
                  <Icono nombre="check" className="lp-icono lp-comp-icono" />
                  <p>
                    <span className="lp-comp-etq">Con ConecsIA</span>
                    <span className="lp-oculto">: </span>
                    {r.respuesta}
                  </p>
                </div>
              </li>
            ))}
          </ol>
        </div>
      </div>
    </section>
  )
}
