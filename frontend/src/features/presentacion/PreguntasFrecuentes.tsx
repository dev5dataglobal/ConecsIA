import { useState } from 'react'
import { Icono } from '../../shared/ui/Icono'
import { PREGUNTAS } from './contenido'

export function PreguntasFrecuentes() {
  const [abiertas, setAbiertas] = useState<Set<number>>(new Set([0]))

  function alternar(indice: number) {
    setAbiertas((actuales) => {
      const siguiente = new Set(actuales)
      if (siguiente.has(indice)) siguiente.delete(indice)
      else siguiente.add(indice)
      return siguiente
    })
  }

  return (
    <section
      id="preguntas-frecuentes"
      className="lp-banda lp-banda-faq"
      aria-labelledby="lp-faq-titulo"
    >
      <div className="lp-seccion lp-faq-layout">
        <div className="lp-faq-intro">
          <p className="lp-eyebrow">Preguntas frecuentes</p>
          <h2 id="lp-faq-titulo">Lo que suelen preguntarnos</h2>
          <p className="lp-intro">Respuestas rápidas sobre la plataforma.</p>
          <a href="#contacto" className="lp-faq-contacto">
            <span>¿Tienes otra consulta? Contáctanos</span>
            <Icono nombre="flecha" className="lp-icono lp-faq-contacto-flecha" />
          </a>
        </div>

        <div className="lp-faq" aria-label="Preguntas frecuentes">
          {PREGUNTAS.map((pregunta, indice) => {
            const abierta = abiertas.has(indice)
            const respuestaId = `lp-faq-respuesta-${indice}`
            return (
              <article
                key={pregunta.p}
                className={`lp-faq-item ${abierta ? 'lp-faq-item-abierto' : ''}`}
              >
                <h3>
                  <button
                    type="button"
                    className="lp-faq-trigger"
                    aria-expanded={abierta}
                    aria-controls={respuestaId}
                    onClick={() => alternar(indice)}
                  >
                    <span>{pregunta.p}</span>
                    <span className="lp-faq-signo" aria-hidden="true" />
                  </button>
                </h3>
                <div
                  id={respuestaId}
                  className={`lp-faq-respuesta ${abierta ? 'lp-faq-respuesta-abierta' : ''}`}
                  aria-hidden={!abierta}
                >
                  <p>{pregunta.r}</p>
                </div>
              </article>
            )
          })}
        </div>
      </div>
    </section>
  )
}
