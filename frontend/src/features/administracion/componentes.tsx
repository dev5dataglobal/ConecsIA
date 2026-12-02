import { useEffect, useId, type FormEvent, type ReactNode } from 'react'
import { ApiError } from '../../shared/api/problemDetails'
import { Icono, type NombreIcono } from '../../shared/ui/Icono'
import { Selector } from '../../shared/ui/Selector'
import { mensajeError } from './utilidades'

/** Piezas compartidas por las secciones de administración (mismo lenguaje visual del dashboard). */

/** Icono del banner por sección de migas (solo presentación); `icono` lo sobrescribe. */
const ICONO_POR_MIGAS: Record<string, NombreIcono> = { Operación: 'accesos', Administración: 'administracion', Reportes: 'reportes' }

/**
 * Banner de módulo: migas, icono, título, descripción y acciones. Las pestañas (`children`) se pintan
 * justo debajo del banner, sobre fondo claro, para que el banner quede igual en todos los módulos.
 */
export function Cabecera({ titulo, descripcion, accion, children, migas = 'Administración', icono }: { titulo: string; descripcion: string; accion?: ReactNode; children?: ReactNode; migas?: string; icono?: NombreIcono }) {
  return (
    <>
      <header className="ad-hero">
        <div className="ad-hero-fondo" aria-hidden="true" />
        <div className="ad-hero-fila">
          <div className="ad-hero-titulo">
            <span className="ad-hero-icono" aria-hidden="true"><Icono nombre={icono ?? ICONO_POR_MIGAS[migas] ?? 'dashboard'} /></span>
            <div>
              <nav className="ad-migas" aria-label="Ruta de navegación">
                Inicio <Icono nombre="derecha" /> {migas}
              </nav>
              <h1>{titulo}</h1>
              {descripcion && <p>{descripcion}</p>}
            </div>
          </div>
          {accion}
        </div>
      </header>
      {children}
    </>
  )
}

/** Página de una sección: banner + pestañas + tarjeta de contenido. */
export function Marco({ titulo, descripcion, accion, pestanas, children, migas, icono }: { titulo: string; descripcion: string; accion?: ReactNode; pestanas: ReactNode; children: ReactNode; migas?: string; icono?: NombreIcono }) {
  return (
    <div className="ad">
      <Cabecera titulo={titulo} descripcion={descripcion} accion={accion} migas={migas} icono={icono}>{pestanas}</Cabecera>
      <section id="ad-panel" className="ad-tarjeta" aria-label={titulo}>{children}</section>
    </div>
  )
}

export function BotonNuevo({ texto, onClick, disabled }: { texto: string; onClick: () => void; disabled?: boolean }) {
  return (
    <button className="ad-boton" type="button" onClick={onClick} disabled={disabled}>
      <span aria-hidden="true">+</span> {texto}
    </button>
  )
}

export function Estatus({ activo, texto }: { activo: boolean; texto?: string }) {
  return <span className="ad-estatus" data-tono={activo ? 'activo' : 'inactivo'}>{texto ?? (activo ? 'Activo' : 'Inactivo')}</span>
}

export function EstadoConsulta({ loading, error, empty, vacio }: { loading: boolean; error: unknown; empty: boolean; vacio: string }) {
  if (loading) return <div className="ad-cargando" aria-busy="true" aria-label="Cargando"><div /><div /><div /></div>
  if (error) {
    const status = error instanceof ApiError ? error.status : 0
    if (status === 403) return <Estado tipo="permiso" texto="Tu perfil no tiene permiso para consultar esta información." />
    return <Estado tipo="error" texto={mensajeError(error, 'No se pudo cargar la información. Inténtalo de nuevo.')} />
  }
  return empty ? <Estado tipo="vacio" texto={vacio} /> : null
}

export function Estado({ tipo, texto }: { tipo: 'vacio' | 'error' | 'permiso'; texto: string }) {
  return (
    <div className="ad-estado" data-tipo={tipo} role={tipo === 'vacio' ? undefined : 'alert'}>
      <span><Icono nombre={tipo === 'vacio' ? 'vacio' : tipo === 'permiso' ? 'autorizaciones' : 'alertas'} /></span>
      <p>{texto}</p>
    </div>
  )
}

function useEscape(onClose: () => void) {
  useEffect(() => {
    const alPresionarTecla = (event: KeyboardEvent) => { if (event.key === 'Escape') onClose() }
    document.addEventListener('keydown', alPresionarTecla)
    return () => document.removeEventListener('keydown', alPresionarTecla)
  }, [onClose])
}

/** Formulario modal. `ancho`: 'normal' | 'amplio' (formularios de varias columnas) | 'matriz'. */
export function Dialogo({ titulo, eyebrow, icono, ancho = 'normal', onClose, onSubmit, children, pie }: {
  titulo: string
  eyebrow: string
  icono: NombreIcono
  ancho?: 'normal' | 'amplio' | 'matriz'
  onClose: () => void
  onSubmit: (event: FormEvent) => void
  children: ReactNode
  pie: ReactNode
}) {
  const id = useId()
  useEscape(onClose)
  return (
    <div className="ad-velo" role="presentation" onMouseDown={(event) => { if (event.target === event.currentTarget) onClose() }}>
      <form className="ad-modal" data-ancho={ancho} onSubmit={onSubmit} role="dialog" aria-modal="true" aria-labelledby={id} noValidate>
        <header>
          <span className="ad-modal-icono" aria-hidden="true"><Icono nombre={icono} /></span>
          <div>
            <span className="ad-modal-eyebrow">{eyebrow}</span>
            <h2 id={id}>{titulo}</h2>
          </div>
          <button type="button" className="ad-cerrar" onClick={onClose} aria-label="Cerrar"><Icono nombre="cerrar" /></button>
        </header>
        <div className="ad-modal-cuerpo">{children}</div>
        <footer>{pie}</footer>
      </form>
    </div>
  )
}

/** Confirmación previa a inactivar (o reactivar) un registro. */
export function Confirmar({ titulo, texto, accion, peligro, pendiente, error, onConfirmar, onCancelar }: {
  titulo: string
  texto: string
  accion: string
  peligro?: boolean
  pendiente: boolean
  error?: string | null
  onConfirmar: () => void
  onCancelar: () => void
}) {
  const id = useId()
  useEscape(onCancelar)
  return (
    <div className="ad-velo" role="presentation" onMouseDown={(event) => { if (event.target === event.currentTarget) onCancelar() }}>
      <section className="ad-modal ad-confirmar" role="alertdialog" aria-modal="true" aria-labelledby={id}>
        <span className="ad-confirmar-icono" data-peligro={peligro || undefined} aria-hidden="true"><Icono nombre={peligro ? 'alertas' : 'autorizaciones'} /></span>
        <h2 id={id}>{titulo}</h2>
        <p>{texto}</p>
        {error && <p className="ad-mensaje" role="alert">{error}</p>}
        <footer>
          <button type="button" className="ad-boton-sec" onClick={onCancelar} autoFocus>Cancelar</button>
          <button type="button" className={peligro ? 'ad-boton ad-boton-peligro' : 'ad-boton'} onClick={onConfirmar} disabled={pendiente}>
            {pendiente ? 'Procesando…' : accion}
          </button>
        </footer>
      </section>
    </div>
  )
}

export function Interruptor({ etiqueta, ayuda, checked, onChange, disabled }: { etiqueta: string; ayuda?: string; checked: boolean; onChange: (valor: boolean) => void; disabled?: boolean }) {
  return (
    <label className="ad-interruptor">
      <input type="checkbox" role="switch" checked={checked} disabled={disabled} onChange={(event) => onChange(event.target.checked)} />
      <span aria-hidden="true" className="ad-interruptor-pista" />
      <span>
        <strong>{etiqueta}</strong>
        {ayuda && <small>{ayuda}</small>}
      </span>
    </label>
  )
}

/** Etiqueta + control; el error queda fuera de la etiqueta para no alterar el nombre accesible del campo. */
export function Campo({ etiqueta, error, children, ancho }: { etiqueta: string; error?: string; children: ReactNode; ancho?: 'completo' }) {
  return (
    <div className="ad-campo-grupo" data-ancho={ancho}>
      <label className="ad-campo" data-error={error ? true : undefined}>
        <span>{etiqueta}</span>
        {children}
      </label>
      {error && <small className="ad-campo-error">{error}</small>}
    </div>
  )
}

export function BotonesFormulario({ onCancelar, pendiente, texto = 'Guardar' }: { onCancelar: () => void; pendiente: boolean; texto?: string }) {
  return (
    <>
      <button type="button" className="ad-boton-sec" onClick={onCancelar}>Cancelar</button>
      <button className="ad-boton" type="submit" disabled={pendiente} aria-busy={pendiente || undefined}>{pendiente ? 'Guardando…' : texto}</button>
    </>
  )
}

export function Buscador({ valor, onChange, placeholder, etiqueta }: { valor: string; onChange: (valor: string) => void; placeholder: string; etiqueta: string }) {
  return (
    <label className="ad-buscar">
      <Icono nombre="buscar" />
      <span className="sr-only">{etiqueta}</span>
      <input type="search" value={valor} onChange={(event) => onChange(event.target.value)} placeholder={placeholder} />
    </label>
  )
}

export function Filtro({ etiqueta, valor, onChange, opciones }: { etiqueta: string; valor: string; onChange: (valor: string) => void; opciones: { valor: string; texto: string }[] }) {
  return <Selector className="ad-select-corto" etiqueta={etiqueta} valor={valor} onChange={onChange} opciones={opciones} />
}

/**
 * Acción con icono. Tono por intención: editar (violeta), peligro (rojo: inactivar/eliminar), éxito (verde: activar).
 * Sin `tono` se deduce: `peligro` → peligro; icono «check» → éxito; resto → editar.
 */
export function BotonIcono({ etiqueta, icono, onClick, peligro, tono }: { etiqueta: string; icono: NombreIcono; onClick: () => void; peligro?: boolean; tono?: 'editar' | 'peligro' | 'exito' }) {
  const efectivo = tono ?? (peligro ? 'peligro' : icono === 'check' ? 'exito' : 'editar')
  return (
    <button type="button" className="ad-accion" data-tono={efectivo} data-peligro={efectivo === 'peligro' || undefined} onClick={onClick} aria-label={etiqueta} title={etiqueta}>
      <Icono nombre={icono} />
    </button>
  )
}
