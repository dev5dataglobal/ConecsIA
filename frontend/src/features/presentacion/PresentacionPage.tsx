import { useEffect, useRef, useState } from 'react'
import { Link } from 'react-router'
import { LogoConecsia } from '../../shared/ui/Marca'
import { CursorOrbe, UniversoFondo } from './Ambiente'
import { useMagnetico, useRevelar } from './efectos'
import { CarruselSectores } from './CarruselSectores'
import { MOMENTOS, RESPALDO, SECCIONES_NAV, type TipoSolicitud } from './contenido'
import { PaseDemo } from './PaseDemo'
import { usePaseDemo } from './estadoPase'
import { WidgetContacto } from './WidgetContacto'
import './presentacion.css'

const ANIO = new Date().getFullYear()

const Flecha = () => (
  <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.4" aria-hidden="true">
    <path strokeLinecap="round" strokeLinejoin="round" d="M5 12h14m0 0-6-6m6 6-6 6" />
  </svg>
)

function Encabezado({ onContacto }: { onContacto: () => void }) {
  const [menu, setMenu] = useState(false)
  const [compacto, setCompacto] = useState(false)

  useEffect(() => {
    const alDesplazar = () => setCompacto(window.scrollY > 24)
    alDesplazar()
    window.addEventListener('scroll', alDesplazar, { passive: true })
    return () => window.removeEventListener('scroll', alDesplazar)
  }, [])

  useEffect(() => {
    if (!menu) return
    const esc = (e: KeyboardEvent) => e.key === 'Escape' && setMenu(false)
    window.addEventListener('keydown', esc)
    return () => window.removeEventListener('keydown', esc)
  }, [menu])

  return (
    <header
      className="lp-header"
      data-compacto={compacto || menu || undefined}
      data-menu={menu || undefined}
    >
      <div className="lp-header-fila">
        <a href="#apertura" className="lp-marca" aria-label="ConecsIA, ir al inicio">
          <span className="lp-marca-tile">
            <LogoConecsia />
          </span>
          <span className="lp-marca-texto">
            <strong>ConecsIA</strong>
            <small>
              <i aria-hidden="true" />
              Desarrollado por <b>Dataglobal</b>
            </small>
          </span>
        </a>

        <nav className="lp-nav" aria-label="Principal">
          {SECCIONES_NAV.map((s) => (
            <a key={s.id} href={`#${s.id}`}>
              {s.texto}
            </a>
          ))}
        </nav>

        <div className="lp-acciones">
          <Link to="/ingresar" className="lp-ingresar">
            Iniciar sesión
          </Link>
          <button
            type="button"
            className="lp-btn lp-btn-blanco lp-magnetico lp-solo-sm"
            onClick={onContacto}
          >
            Comunícate con nosotros <span aria-hidden="true">→</span>
          </button>
          <button
            type="button"
            className="lp-menu-btn"
            aria-expanded={menu}
            aria-controls="lp-menu-movil"
            aria-label={menu ? 'Cerrar menú' : 'Abrir menú'}
            onClick={() => setMenu((m) => !m)}
          >
            <svg
              viewBox="0 0 24 24"
              fill="none"
              stroke="currentColor"
              strokeWidth="2"
              aria-hidden="true"
            >
              <path
                strokeLinecap="round"
                d={menu ? 'M6 18 18 6M6 6l12 12' : 'M4 7h16M4 12h16M4 17h16'}
              />
            </svg>
          </button>
        </div>
      </div>

      <div id="lp-menu-movil" className="lp-menu-movil" hidden={!menu}>
        {SECCIONES_NAV.map((s) => (
          <a key={s.id} href={`#${s.id}`} onClick={() => setMenu(false)}>
            {s.texto}
          </a>
        ))}
        <button
          type="button"
          className="lp-btn lp-btn-blanco lp-btn-bloque"
          onClick={() => {
            setMenu(false)
            onContacto()
          }}
        >
          Comunícate con nosotros <span aria-hidden="true">→</span>
        </button>
      </div>
    </header>
  )
}

function Apertura({ onAdquirir }: { onAdquirir: () => void }) {
  const demo = usePaseDemo()
  return (
    <section id="apertura" className="lp-apertura" aria-labelledby="lp-titulo">
      <div className="lp-apertura-grid">
        <div className="lp-apertura-copy lp-halo">
          <p className="lp-vivo">
            <span className="lp-vivo-punto" aria-hidden="true" />
            Control de accesos en tiempo real
          </p>
          <h1 id="lp-titulo">
            Gestiona cada acceso de forma segura y <span className="lp-lima">eficiente.</span>
          </h1>
          <p className="lp-sub">
            Visitantes, contratistas y proveedores autorizados antes de llegar. Una plataforma
            diseñada para fluir sin fricción en todas tus sedes.
          </p>
          <div className="lp-apertura-acciones">
            <button
              type="button"
              className="lp-btn lp-btn-pri lp-btn-grande lp-magnetico"
              onClick={onAdquirir}
            >
              Adquirir ConecsIA
              <Flecha />
            </button>
            <div className="lp-registro" aria-live="polite">
              <span className="lp-registro-valor lp-mono">
                {demo.ultimo ? demo.ultimo.hora : 'QR'}
              </span>
              <span className="lp-registro-texto">
                {demo.ultimo
                  ? `Entrada registrada · ${demo.ultimo.punto}`
                  : 'Toca «Validar pase» para ver la demostración'}
              </span>
            </div>
          </div>
        </div>
        <div className="lp-apertura-pase">
          <PaseDemo demo={demo} />
        </div>
      </div>
      <a href="#experiencia" className="lp-bajar" aria-label="Ir a la experiencia">
        <span aria-hidden="true" />
      </a>
    </section>
  )
}

function Narrativa() {
  return (
    <section id="experiencia" className="lp-narrativa" aria-labelledby="lp-narrativa-titulo">
      <div className="lp-contenedor">
        <div className="lp-narrativa-cab" data-revelar>
          <p className="lp-eyebrow">Flujo de trabajo</p>
          <h2 id="lp-narrativa-titulo">
            Una experiencia diseñada para moverse al ritmo de tu operación.
          </h2>
        </div>
        <ol className="lp-momentos">
          {MOMENTOS.map((m, i) => (
            <li
              key={m.numero}
              className="lp-momento"
              data-lado={i % 2 ? 'der' : 'izq'}
              data-acento={m.acento}
              data-revelar
            >
              <div className="lp-momento-num" aria-hidden="true">
                <span>{m.numero}</span>
                <i />
              </div>
              <div className="lp-momento-texto lp-halo">
                <p className="lp-momento-etq">{m.etiqueta}</p>
                <h3>{m.titulo}</h3>
                <p>{m.texto}</p>
              </div>
            </li>
          ))}
        </ol>
      </div>
    </section>
  )
}

function ParaQuien() {
  return (
    <section id="para-quien" className="lp-para-quien" aria-labelledby="lp-pq-titulo">
      <div className="lp-contenedor lp-halo" data-revelar>
        <p className="lp-pildora">Para quién</p>
        <h2 id="lp-pq-titulo">Una base común, configurable para cada organización</h2>
        <p className="lp-intro">
          La terminología, los catálogos y las políticas se ajustan al funcionamiento de cada
          entidad. Los ejemplos son ilustrativos.
        </p>
      </div>
      <div data-revelar>
        <CarruselSectores />
      </div>
    </section>
  )
}

function Respaldo({ onContacto }: { onContacto: () => void }) {
  return (
    <section id="dataglobal" className="lp-respaldo" aria-labelledby="lp-respaldo-titulo">
      <div className="lp-contenedor lp-respaldo-interior" data-revelar>
        <p className="lp-sello lp-mono">
          <i aria-hidden="true" />
          Ingeniería de software · Dataglobal
          <i aria-hidden="true" />
        </p>
        <h2 id="lp-respaldo-titulo">
          Ingeniería de acceso diseñada y respaldada por{' '}
          <span className="lp-lima">Dataglobal.</span>
        </h2>
        <p className="lp-intro">
          Implementación acompañada, evolución continua y soporte directo con el equipo que
          construye ConecsIA.
        </p>
        <dl className="lp-respaldo-datos">
          {RESPALDO.map((r) => (
            <div key={r.valor}>
              <dt>{r.texto}</dt>
              <dd className="lp-mono">{r.valor}</dd>
            </div>
          ))}
        </dl>
        <div className="lp-respaldo-acciones">
          <button
            type="button"
            className="lp-btn lp-btn-lima lp-btn-grande lp-magnetico"
            onClick={onContacto}
          >
            Comunícate con nosotros <span aria-hidden="true">→</span>
          </button>
          <Link to="/ingresar" className="lp-enlace-suave">
            Ya tengo cuenta · Iniciar sesión
          </Link>
        </div>
      </div>
    </section>
  )
}

export function PresentacionPage() {
  const raiz = useRef<HTMLDivElement>(null)
  const [contactoAbierto, setContactoAbierto] = useState(false)
  const [solicitud, setSolicitud] = useState<TipoSolicitud>('Adquirir ConecsIA')
  const abrirContacto = (motivo?: TipoSolicitud) => {
    if (motivo) setSolicitud(motivo)
    setContactoAbierto(true)
  }

  useRevelar(raiz)
  useMagnetico(raiz)

  // Título y fondo del documento (evita el destello lavanda del resto de la app al rebotar el scroll).
  useEffect(() => {
    const previo = document.title
    const raizHtml = document.documentElement
    const fondoPrevio = raizHtml.style.backgroundColor
    document.title = 'ConecsIA – Gestión y control de accesos · Dataglobal'
    raizHtml.style.backgroundColor = '#0a0914'
    raizHtml.classList.add('lp-scroll-suave')
    return () => {
      document.title = previo
      raizHtml.style.backgroundColor = fondoPrevio
      raizHtml.classList.remove('lp-scroll-suave')
    }
  }, [])

  return (
    <div ref={raiz} className="lp">
      <a href="#contenido" className="lp-saltar">
        Saltar al contenido
      </a>
      <UniversoFondo />
      <CursorOrbe />
      <Encabezado onContacto={() => abrirContacto()} />

      <main id="contenido" className="lp-main">
        <Apertura onAdquirir={() => abrirContacto('Adquirir ConecsIA')} />
        <Narrativa />
        <ParaQuien />
        <Respaldo onContacto={() => abrirContacto()} />
      </main>

      <footer className="lp-footer">
        <div className="lp-contenedor lp-footer-fila lp-mono">
          <p>
            <i aria-hidden="true" />
            ConecsIA · Desarrollado por <b>Dataglobal</b>
          </p>
          <p>
            © {ANIO} Dataglobal · <Link to="/ingresar">Iniciar sesión</Link>
          </p>
        </div>
      </footer>

      <WidgetContacto
        abierto={contactoAbierto}
        solicitud={solicitud}
        onSolicitud={setSolicitud}
        onCambiar={setContactoAbierto}
      />
    </div>
  )
}
