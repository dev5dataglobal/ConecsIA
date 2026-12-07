import { useEffect, useId, useState, type ReactNode } from 'react'
import { Link } from 'react-router'
import { Icono, type NombreIcono } from '../../shared/ui/Icono'
import { LogoConecsia } from '../../shared/ui/Marca'
import { CarruselSectores } from './CarruselSectores'
import { ComparativaRetos } from './ComparativaRetos'
import { BeneficiosSection } from './BeneficiosSection'
import { PreguntasFrecuentes } from './PreguntasFrecuentes'
import { RecorridoPasos } from './RecorridoPasos'
import { ServiciosBento } from './ServiciosBento'
import { ACTIVIDAD_DEMO, SECCIONES_NAV } from './contenido'
import { FormularioContacto } from './FormularioContacto'
import './presentacion.css'

const ANIO = new Date().getFullYear()

/** Logo y nombre; en el pie «IA» va en el color de acento. */
function Marca({ iaResaltada = false }: { iaResaltada?: boolean }) {
  return (
    <span className="lp-marca">
      <LogoConecsia className="lp-marca-logo" />
      <strong>Conecs{iaResaltada ? <span className="lp-violeta-solido">IA</span> : 'IA'}</strong>
    </span>
  )
}

function Encabezado() {
  const [abierto, setAbierto] = useState(false)
  const [compacto, setCompacto] = useState(false)

  useEffect(() => {
    const alDesplazar = () => setCompacto(window.scrollY > 24)
    alDesplazar()
    window.addEventListener('scroll', alDesplazar, { passive: true })
    return () => window.removeEventListener('scroll', alDesplazar)
  }, [])

  useEffect(() => {
    if (!abierto) return
    const esc = (e: KeyboardEvent) => e.key === 'Escape' && setAbierto(false)
    window.addEventListener('keydown', esc)
    return () => window.removeEventListener('keydown', esc)
  }, [abierto])

  return (
    <header className="lp-header" data-compacto={compacto || undefined}>
      <nav className="lp-nav" aria-label="Principal">
        <a href="#inicio" className="lp-enlace-marca" aria-label="ConecsIA, ir al inicio">
          <Marca />
        </a>
        <button
          type="button"
          className="lp-menu-btn"
          aria-expanded={abierto}
          aria-controls="lp-menu"
          onClick={() => setAbierto((a) => !a)}
        >
          <Icono nombre={abierto ? 'cerrar' : 'menu'} className="lp-icono" />
          <span className="lp-oculto">{abierto ? 'Cerrar menú' : 'Abrir menú'}</span>
        </button>
        <div id="lp-menu" className="lp-menu" data-abierto={abierto || undefined}>
          <ul>
            {SECCIONES_NAV.map((s) => (
              <li key={s.id}>
                <a href={`#${s.id}`} onClick={() => setAbierto(false)}>
                  {s.texto}
                </a>
              </li>
            ))}
          </ul>
          <Link to="/ingresar" className="lp-btn lp-btn-pri lp-btn-login">
            Iniciar sesión
          </Link>
        </div>
      </nav>
    </header>
  )
}

/** Patrón decorativo tipo QR, determinista y sin datos (mismo criterio que el ingreso). */
const CELDAS = Array.from({ length: 81 }, (_, i) => {
  const f = Math.floor(i / 9)
  const c = i % 9
  const marco = (a: number, b: number) => a <= 2 && b <= 2 && !(a === 1 && b === 1)
  if (marco(f, c) || marco(f, 8 - c) || marco(8 - f, c)) return true
  if ((f <= 3 && (c <= 3 || c >= 5)) || (f >= 5 && c <= 3)) return false
  return (f * 7 + c * 5 + f * c) % 3 !== 0
})

/** Línea de tiempo de la autorización de ejemplo, con su sello de hora (datos ficticios). */
const FLUJO = [
  { paso: 'Solicitada', hora: '07:41' },
  { paso: 'Aprobada', hora: '07:52' },
  { paso: 'Vigente', hora: '08:00' },
  { paso: 'Entrada registrada', hora: '08:42' },
] as const

/** Horas ficticias de la actividad reciente que acompaña al pase. */
const HORAS_ACTIVIDAD = ['08:42', '08:37', '08:15'] as const

function Seccion({
  id,
  eyebrow,
  titulo,
  intro,
  children,
  tono = 'a',
  className = '',
}: {
  id?: string
  eyebrow: string
  titulo: ReactNode
  intro?: ReactNode
  children: ReactNode
  tono?: 'a' | 'b' | 'c'
  className?: string
}) {
  const tid = useId()
  return (
    <section id={id} className={`lp-banda lp-banda-${tono} ${className}`} aria-labelledby={tid}>
      <div className="lp-seccion">
        <div className="lp-cab">
          <p className="lp-eyebrow">{eyebrow}</p>
          <h2 id={tid}>{titulo}</h2>
          {intro && <p className="lp-intro">{intro}</p>}
        </div>
        {children}
      </div>
    </section>
  )
}

function Qr({ className = '' }: { className?: string }) {
  return (
    <span className={`lp-qr ${className}`} aria-hidden="true">
      {CELDAS.map((on, i) => (
        <i key={i} data-on={on || undefined} />
      ))}
    </span>
  )
}

/**
 * Visual del hero: el pase de visitante con QR como objeto (plástico, ranura, sello de hora) junto a
 * la línea de tiempo de su autorización y la actividad reciente de la sede. Todo con datos ficticios.
 */
function EscenaHero() {
  return (
    <div
      className="lp-escena"
      role="img"
      aria-label="Ilustración con datos ficticios: una autorización avanza de solicitada a entrada registrada, junto a una invitación con código QR y la actividad reciente de una sede de ejemplo."
    >
      <div className="lp-pase" aria-hidden="true">
        <span className="lp-pase-franja">
          <span className="lp-pase-ranura" />
          <span className="lp-pase-emisor">
            <LogoConecsia className="lp-pase-logo" />
            ConecsIA
          </span>
        </span>
        <div className="lp-pase-cab">
          <span className="lp-pase-etq">Invitación · ejemplo</span>
          <span className="lp-pase-tipo">Visitante</span>
        </div>
        <div className="lp-pase-persona">
          <span className="lp-avatar">VI</span>
          <span>
            <b>Visitante de ejemplo</b>
            <small>Recepción · Sede demo</small>
          </span>
        </div>
        <Qr />
        <dl className="lp-pase-datos">
          <div>
            <dt>Vigencia</dt>
            <dd className="ui-sello">Hoy · 08:00 – 17:00</dd>
          </div>
          <div>
            <dt>Zonas</dt>
            <dd>Lobby, Piso 2</dd>
          </div>
        </dl>
        <p className="lp-pase-sello ui-sello">08:42 · Portería norte</p>
        <small className="lp-pase-nota">Válida solo en la sede y el horario autorizados</small>
      </div>

      <div className="lp-registro" aria-hidden="true">
        <div className="lp-registro-cab">
          <b>Autorización</b>
          <span className="ui-sello">Única · Hoy</span>
        </div>
        <ol className="lp-flujo">
          {FLUJO.map((f, i) => (
            <li key={f.paso} data-ultimo={i === FLUJO.length - 1 || undefined}>
              <span className="lp-flujo-marca">
                <Icono nombre="check" className="lp-icono" />
              </span>
              <span className="lp-flujo-paso">{f.paso}</span>
              <span className="ui-sello">{f.hora}</span>
            </li>
          ))}
        </ol>

        <div className="lp-feed">
          <p className="lp-feed-titulo">
            Actividad reciente <span className="ui-sello">Sede demo</span>
          </p>
          {ACTIVIDAD_DEMO.slice(0, 3).map((a, i) => (
            <div key={a.nombre} className="lp-feed-item">
              <span className="lp-feed-hora ui-sello">{HORAS_ACTIVIDAD[i]}</span>
              <span className="lp-demo-texto">
                <b>{a.nombre}</b>
                <small>{a.lugar}</small>
              </span>
              <span className={`lp-chip lp-chip-${a.tono}`}>{a.estado}</span>
            </div>
          ))}
        </div>
        <p className="lp-escena-nota ui-sello">Datos de ejemplo</p>
      </div>
    </div>
  )
}

/** Vista del producto: ventana de aplicación con una autorización y la actividad (ficticia). */
function VistaProducto() {
  const menu: NombreIcono[] = ['dashboard', 'personas', 'autorizaciones', 'visitas', 'accesos']
  return (
    <figure className="lp-ventana" aria-label="Vista ilustrativa con datos ficticios">
      <div className="lp-ventana-barra" aria-hidden="true">
        <span />
        <span />
        <span />
        <b>ConecsIA · demostración</b>
        <span className="ui-sello">Datos de ejemplo</span>
      </div>
      <div className="lp-ventana-cuerpo">
        <nav className="lp-ventana-menu" aria-hidden="true">
          {menu.map((m, i) => (
            <span key={m} data-activo={i === 4 || undefined}>
              <Icono nombre={m} className="lp-icono" />
            </span>
          ))}
        </nav>
        <div className="lp-ventana-persona">
          <span className="lp-avatar lp-avatar-grande" aria-hidden="true">
            VI
          </span>
          <b>Visitante de ejemplo</b>
          <small>Documento ••••••</small>
          <dl>
            <div>
              <dt>Destino</dt>
              <dd>Recepción · Sede demo</dd>
            </div>
            <div>
              <dt>Zonas</dt>
              <dd>Lobby, Piso 2</dd>
            </div>
            <div>
              <dt>Vigencia</dt>
              <dd className="ui-sello">Hoy · 08:00 – 17:00</dd>
            </div>
            <div>
              <dt>Autorizó</dt>
              <dd>Autorizador de ejemplo</dd>
            </div>
          </dl>
          <span className="lp-chip lp-chip-aprobada">Vigente</span>
        </div>
        <div className="lp-ventana-actividad">
          <p className="lp-ventana-titulo">Actividad reciente</p>
          <ul>
            {ACTIVIDAD_DEMO.map((a) => (
              <li key={a.nombre}>
                <span className="lp-avatar" aria-hidden="true">
                  {a.iniciales}
                </span>
                <span className="lp-demo-texto">
                  <b>{a.nombre}</b>
                  <small>{a.lugar}</small>
                </span>
                <span className={`lp-chip lp-chip-${a.tono}`}>{a.estado}</span>
              </li>
            ))}
          </ul>
        </div>
      </div>
      <figcaption>
        Ilustración del producto. No corresponde a personas ni registros reales.
      </figcaption>
    </figure>
  )
}

export function PresentacionPage() {
  useEffect(() => {
    const previo = document.title
    document.title = 'ConecsIA – Gestión y control de accesos'
    return () => {
      document.title = previo
    }
  }, [])

  return (
    <div className="lp">
      <a href="#contenido" className="lp-saltar">
        Saltar al contenido
      </a>
      <Encabezado />

      <main id="contenido">
        {/* 1. Qué es */}
        <section id="inicio" className="lp-hero" aria-labelledby="lp-titulo">
          <div className="lp-hero-copy lp-entra">
            <h1 id="lp-titulo">
              Cada acceso bajo control. <span className="lp-h1-tenue">Cada visita, registrada</span>
            </h1>
            <p className="lp-sub">
              ConecsIA ayuda a las organizaciones a administrar autorizaciones, registrar entradas y
              salidas en el punto de acceso y consultar quién sigue dentro y el historial de cada
              sede.
            </p>
            <div className="lp-ctas">
              <a href="#contacto" className="lp-btn lp-btn-pri lp-btn-hero">
                Solicitar información
              </a>
              <a href="#como-funciona" className="lp-btn lp-btn-sec lp-btn-hero">
                Conocer cómo funciona
              </a>
            </div>
          </div>
          <div className="lp-hero-visual lp-entra">
            <EscenaHero />
          </div>
        </section>

        {/* 1b. Problema que resuelve: comparativa Hoy → Con ConecsIA */}
        <ComparativaRetos />

        {/* 2. Cómo funciona: recorrido en cinco pasos */}
        <Seccion
          id="como-funciona"
          tono="b"
          className="lp-banda-recorrido"
          eyebrow="Cómo funciona"
          titulo="De la autorización al historial, en cinco pasos"
          intro="Las opciones disponibles pueden variar según la configuración de cada organización."
        >
          <RecorridoPasos />
        </Seccion>

        {/* 3. Servicios: rejilla con entradas y salidas como pieza principal */}
        <Seccion
          id="servicios"
          tono="a"
          className="lp-banda-servicios"
          eyebrow="Servicios"
          titulo="Todo lo necesario para controlar el ingreso"
        >
          <ServiciosBento />
        </Seccion>

        {/* 4. Para quién: carrusel con tarjeta central */}
        <Seccion
          tono="b"
          className="lp-banda-sectores"
          eyebrow="Para quién"
          titulo="Una base común, configurable para cada organización"
          intro="La terminología, los catálogos y las políticas se ajustan al funcionamiento de cada entidad. Los ejemplos son ilustrativos."
        >
          <CarruselSectores />
        </Seccion>

        {/* 5. Beneficios */}
        <BeneficiosSection />

        {/* Vista del producto */}
        <Seccion
          tono="b"
          eyebrow="Así se ve"
          titulo="La actividad de tus sedes, de un vistazo"
          intro="Quién está autorizado, a dónde va, hasta cuándo y qué movimientos hubo."
        >
          <VistaProducto />
        </Seccion>

        {/* FAQ */}
        <PreguntasFrecuentes />

        {/* 6. Contacto */}
        <section
          id="contacto"
          className="lp-banda lp-banda-b lp-banda-contacto"
          aria-labelledby="lp-contacto-titulo"
        >
          <div className="lp-seccion lp-contacto">
            <div className="lp-contacto-copy">
              <p className="lp-eyebrow">Contacto</p>
              <h2 id="lp-contacto-titulo">
                Hablemos sobre cómo gestionar los accesos de tu organización
              </h2>
              <p className="lp-intro">
                Déjanos tus datos y te contactaremos para mostrarte la plataforma.
              </p>
              <ol className="lp-contacto-pasos" aria-label="Qué sigue">
                <li>Recibimos tu solicitud</li>
                <li>Te contactamos por correo</li>
                <li>Coordinamos una presentación</li>
              </ol>
            </div>
            <FormularioContacto />
          </div>
        </section>
      </main>

      <footer className="lp-footer">
        <div className="lp-footer-marca">
          <Marca iaResaltada />
          <p>
            Plataforma para gestionar autorizaciones, visitas y el registro de entradas y salidas.
          </p>
        </div>
        <nav aria-label="Pie de página">
          <ul>
            {SECCIONES_NAV.map((s) => (
              <li key={s.id}>
                <a href={`#${s.id}`}>{s.texto}</a>
              </li>
            ))}
            <li className="lp-footer-ingresar">
              <Link to="/ingresar">Iniciar sesión</Link>
            </li>
          </ul>
        </nav>
        <p className="lp-footer-legal">
          <small>© {ANIO} ConecsIA</small>
          <span aria-hidden="true">·</span>
          <small>
            Elaborado por <span className="lp-footer-autor">DataGlobal</span>
          </small>
        </p>
      </footer>
    </div>
  )
}
