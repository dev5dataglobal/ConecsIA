import { useEffect, useRef, useState, type FormEvent, type ReactNode } from 'react'
import { TIPOS_ORGANIZACION, TIPOS_SOLICITUD, type TipoSolicitud } from './contenido'
import {
  CONTACTO_VACIO,
  enviarContacto,
  validarContacto,
  type DatosContacto,
  type ErroresContacto,
  type FalloEnvio,
} from './contacto'
import { universo } from './universoBus'

type EstadoEnvio = 'inactivo' | 'enviando' | 'enviado' | FalloEnvio

const MENSAJES_FALLO: Record<FalloEnvio, string> = {
  datos: 'El servidor rechazó algunos datos. Revísalos e inténtalo de nuevo.',
  limite:
    'Recibimos varios envíos desde tu conexión. Espera un momento antes de intentarlo otra vez.',
  red: 'No pudimos enviar tu mensaje. Revisa tu conexión e inténtalo de nuevo.',
}

/** Campos del formulario compacto (teléfono y sedes son opcionales en el backend y se omiten). */
type Campo = 'nombre' | 'organizacion' | 'correo' | 'tipo' | 'mensaje'
const ORDEN: Campo[] = ['nombre', 'organizacion', 'correo', 'tipo', 'mensaje']

function Grupo({
  id,
  etiqueta,
  error,
  children,
}: {
  id: string
  etiqueta: string
  error?: string
  children: ReactNode
}) {
  return (
    <div className="lp-campo" data-error={error ? true : undefined}>
      <label htmlFor={id}>{etiqueta}</label>
      {children}
      {error && (
        <small id={`${id}-error`} className="lp-error">
          {error}
        </small>
      )}
    </div>
  )
}

const IconoChat = () => (
  <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.1" aria-hidden="true">
    <path
      strokeLinecap="round"
      strokeLinejoin="round"
      d="M8 10h.01M12 10h.01M16 10h.01M9 16H5a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2h-5l-5 5v-5Z"
    />
  </svg>
)
const IconoCerrar = () => (
  <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.2" aria-hidden="true">
    <path strokeLinecap="round" strokeLinejoin="round" d="M6 18 18 6M6 6l12 12" />
  </svg>
)

/**
 * «Comunícate con nosotros»: botón flotante con panel de contacto. Envía al endpoint público real
 * (`POST /api/publico/contactos`); el motivo de la solicitud viaja al inicio del mensaje porque el
 * backend no tiene un campo propio. Éxito solo con 202; nunca se inventa un número de radicado.
 */
export function WidgetContacto({
  abierto,
  solicitud,
  onSolicitud,
  onCambiar,
}: {
  abierto: boolean
  solicitud: TipoSolicitud
  onSolicitud: (s: TipoSolicitud) => void
  onCambiar: (abierto: boolean) => void
}) {
  const [datos, setDatos] = useState<DatosContacto>(CONTACTO_VACIO)
  const [errores, setErrores] = useState<ErroresContacto>({})
  const [estado, setEstado] = useState<EstadoEnvio>('inactivo')
  const panel = useRef<HTMLDivElement>(null)
  const boton = useRef<HTMLButtonElement>(null)
  const trampa = useRef<HTMLInputElement>(null)

  // Al abrir lleva el foco al primer campo (o a la confirmación).
  useEffect(() => {
    if (!abierto) return
    const t = window.setTimeout(
      () => panel.current?.querySelector<HTMLElement>('input, button.lp-btn')?.focus(),
      60,
    )
    return () => window.clearTimeout(t)
  }, [abierto])

  useEffect(() => {
    if (!abierto) return
    const esc = (e: KeyboardEvent) => {
      if (e.key !== 'Escape') return
      onCambiar(false)
      boton.current?.focus()
    }
    window.addEventListener('keydown', esc)
    return () => window.removeEventListener('keydown', esc)
  }, [abierto, onCambiar])

  const cambiar = (k: Campo) => (e: { target: { value: string } }) => {
    setDatos((d) => ({ ...d, [k]: e.target.value }))
    if (errores[k]) setErrores((er) => ({ ...er, [k]: undefined }))
  }
  const a11y = (k: Campo) => ({
    id: `contacto-${k}`,
    'aria-invalid': errores[k] ? true : undefined,
    'aria-describedby': errores[k] ? `contacto-${k}-error` : undefined,
  })

  async function enviar(e: FormEvent) {
    e.preventDefault()
    const er = validarContacto(datos)
    setErrores(er)
    const primero = ORDEN.find((k) => er[k])
    if (primero) {
      panel.current?.querySelector<HTMLElement>(`#contacto-${primero}`)?.focus()
      return
    }
    setEstado('enviando')
    try {
      await enviarContacto(
        { ...datos, mensaje: `[${solicitud}] ${datos.mensaje.trim()}` },
        trampa.current?.value,
      )
      setEstado('enviado')
      setDatos(CONTACTO_VACIO)
      universo.pulso()
    } catch (fallo) {
      setEstado(fallo === 'datos' || fallo === 'limite' ? fallo : 'red')
    }
  }

  return (
    <div className="lp-widget">
      <div
        ref={panel}
        id="lp-widget-panel"
        className="lp-widget-panel"
        role="dialog"
        aria-modal="false"
        aria-labelledby="lp-widget-titulo"
        data-abierto={abierto || undefined}
        hidden={!abierto}
      >
        <div className="lp-widget-cab">
          <span className="lp-widget-icono" aria-hidden="true">
            <IconoChat />
          </span>
          <div>
            <h2 id="lp-widget-titulo">Comunícate con nosotros</h2>
            <p className="lp-mono">Equipo comercial · Dataglobal</p>
          </div>
          <button
            type="button"
            className="lp-widget-cerrar"
            aria-label="Cerrar formulario de contacto"
            onClick={() => {
              onCambiar(false)
              boton.current?.focus()
            }}
          >
            <IconoCerrar />
          </button>
        </div>

        {estado === 'enviado' ? (
          <div className="lp-widget-ok" role="status">
            <span className="lp-widget-check" aria-hidden="true">
              ✓
            </span>
            <span className="lp-mono lp-widget-sello">Solicitud recibida</span>
            <h3>¡Gracias por escribirnos!</h3>
            <p>
              El equipo de <b>Dataglobal</b> revisará tu solicitud y te contactará al correo que
              indicaste.
            </p>
            <button
              type="button"
              className="lp-btn lp-btn-fantasma"
              onClick={() => setEstado('inactivo')}
            >
              Enviar otra solicitud
            </button>
          </div>
        ) : (
          <form
            className="lp-widget-form"
            noValidate
            onSubmit={enviar}
            aria-label="Formulario de contacto"
          >
            <div className="lp-widget-par">
              <Grupo id="contacto-nombre" etiqueta="Nombre" error={errores.nombre}>
                <input
                  {...a11y('nombre')}
                  placeholder="Tu nombre"
                  autoComplete="name"
                  maxLength={120}
                  value={datos.nombre}
                  onChange={cambiar('nombre')}
                  required
                />
              </Grupo>
              <Grupo
                id="contacto-organizacion"
                etiqueta="Organización"
                error={errores.organizacion}
              >
                <input
                  {...a11y('organizacion')}
                  placeholder="Nombre de tu organización"
                  autoComplete="organization"
                  maxLength={150}
                  value={datos.organizacion}
                  onChange={cambiar('organizacion')}
                  required
                />
              </Grupo>
            </div>
            <Grupo id="contacto-correo" etiqueta="Correo electrónico" error={errores.correo}>
              <input
                {...a11y('correo')}
                type="email"
                placeholder="nombre@organizacion.com"
                autoComplete="email"
                maxLength={200}
                value={datos.correo}
                onChange={cambiar('correo')}
                required
              />
            </Grupo>
            <div className="lp-widget-par">
              <Grupo id="contacto-tipo" etiqueta="Tipo de organización" error={errores.tipo}>
                <select {...a11y('tipo')} value={datos.tipo} onChange={cambiar('tipo')} required>
                  <option value="">Selecciona</option>
                  {TIPOS_ORGANIZACION.map((t) => (
                    <option key={t}>{t}</option>
                  ))}
                </select>
              </Grupo>
              <Grupo id="contacto-solicitud" etiqueta="Tipo de solicitud">
                <select
                  id="contacto-solicitud"
                  value={solicitud}
                  onChange={(e) => onSolicitud(e.target.value as TipoSolicitud)}
                >
                  {TIPOS_SOLICITUD.map((t) => (
                    <option key={t}>{t}</option>
                  ))}
                </select>
              </Grupo>
            </div>
            <Grupo id="contacto-mensaje" etiqueta="Mensaje" error={errores.mensaje}>
              <textarea
                {...a11y('mensaje')}
                rows={3}
                maxLength={1900}
                placeholder="Cuéntanos sobre tus sedes o lo que necesitas controlar…"
                value={datos.mensaje}
                onChange={cambiar('mensaje')}
                required
              />
            </Grupo>

            {/* Campo trampa para bots: fuera de la vista, del orden de tabulación y del árbol accesible. */}
            <input
              ref={trampa}
              className="lp-trampa"
              name="sitio_web"
              tabIndex={-1}
              autoComplete="off"
              aria-hidden="true"
              defaultValue=""
            />

            {(estado === 'datos' || estado === 'limite' || estado === 'red') && (
              <p className="lp-aviso" role="alert">
                {MENSAJES_FALLO[estado]} Tu mensaje <b>no se ha enviado</b>.
              </p>
            )}

            <button
              type="submit"
              className="lp-btn lp-btn-pri lp-btn-bloque"
              disabled={estado === 'enviando'}
            >
              {estado === 'enviando' ? 'Enviando…' : 'Enviar solicitud'}
              <span aria-hidden="true">→</span>
            </button>
            <p className="lp-widget-nota lp-mono">Te responderemos al correo que indiques.</p>
          </form>
        )}
      </div>

      <div className="lp-widget-lanzador">
        <span className="lp-widget-etiqueta" aria-hidden="true">
          <i />
          Escríbenos
        </span>
        <button
          ref={boton}
          type="button"
          className="lp-widget-boton"
          aria-expanded={abierto}
          aria-controls="lp-widget-panel"
          aria-label={abierto ? 'Cerrar formulario de contacto' : 'Abrir formulario de contacto'}
          onClick={() => onCambiar(!abierto)}
        >
          {!abierto && <span className="lp-widget-punto" aria-hidden="true" />}
          {abierto ? <IconoCerrar /> : <IconoChat />}
        </button>
      </div>
    </div>
  )
}
