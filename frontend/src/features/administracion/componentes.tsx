import { useEffect, useId, type FormEvent, type ReactNode } from 'react'
import { ApiError } from '../../shared/api/problemDetails'
import { Icono, type NombreIcono } from '../../shared/ui/Icono'
import { Selector } from '../../shared/ui/Selector'
import { iniciales, mensajeError } from './utilidades'

/** Piezas compartidas por las secciones de administración (mismo lenguaje visual del dashboard). */

/** Icono del banner según la sección de las migas (solo presentación); `icono` lo sobrescribe. */
const ICONO_POR_MIGAS: Record<string, NombreIcono> = { Operación: 'accesos', Administración: 'administracion', Reportes: 'reportes' }

/**
 * Banner de página (noche violeta, igual que el dashboard): tile de icono, migas, título, descripción
 * y acciones. Las pestañas (`children`) se pintan justo debajo, sobre fondo claro.
 */
export function Cabecera({ titulo, descripcion, accion, children, migas = 'Administración', icono }: { titulo: string; descripcion: string; accion?: ReactNode; children?: ReactNode; migas?: string; icono?: NombreIcono }) {
  return (
    <>
      <header className="ad-hero">
        <div className="ad-hero-fila">
          <div className="ad-hero-titulo">
            <span className="ad-hero-icono" aria-hidden="true"><Icono nombre={icono ?? ICONO_POR_MIGAS[migas] ?? 'dashboard'} /></span>
            <div className="ad-hero-texto">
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

/**
 * Página de una sección: banner + pestañas + (indicadores) + tarjeta de contenido.
 * `resumen` recibe una fila de `Indicador` que se pinta entre las pestañas y la tarjeta.
 */
export function Marco({ titulo, descripcion, accion, pestanas, children, migas, icono, resumen }: { titulo: string; descripcion: string; accion?: ReactNode; pestanas: ReactNode; children: ReactNode; migas?: string; icono?: NombreIcono; resumen?: ReactNode }) {
  return (
    <div className="ad">
      <Cabecera titulo={titulo} descripcion={descripcion} accion={accion} migas={migas} icono={icono}>{pestanas}</Cabecera>
      {resumen && <div className="ad-kpis" role="group" aria-label={`Resumen de ${titulo.toLowerCase()}`}>{resumen}</div>}
      <section id="ad-panel" className="ad-tarjeta" aria-label={titulo}>{children}</section>
    </div>
  )
}

/**
 * Indicador (tarjeta KPI). Solo muestra cifras reales que entrega la API; mientras carga muestra «—».
 * Con `onClick` se vuelve un botón (p. ej. aplicar un filtro) y `activo` marca la selección.
 */
export function Indicador({ icono, valor, etiqueta, tono = 'morado', onClick, activo }: {
  icono: NombreIcono
  valor: ReactNode
  etiqueta: string
  tono?: 'morado' | 'lima' | 'lila' | 'noche'
  onClick?: () => void
  activo?: boolean
}) {
  const contenido = (
    <>
      <span className="ad-kpi-icono" aria-hidden="true"><Icono nombre={icono} /></span>
      <span className="ad-kpi-texto">
        <span>{etiqueta}</span>
        <strong>{valor ?? '—'}</strong>
      </span>
    </>
  )
  return onClick
    ? <button type="button" className="ad-kpi" data-tono={tono} aria-pressed={activo ?? undefined} onClick={onClick}>{contenido}</button>
    : <div className="ad-kpi" data-tono={tono}>{contenido}</div>
}

/** Paginación: total, página actual y navegación. Conserva los botones «Anterior» y «Siguiente». */
export function Paginacion({ total, pagina, paginas, unidad, onCambiar, etiqueta }: {
  total: number
  pagina: number
  paginas: number
  /** Singular y plural, p. ej. ['registro', 'registros']. */
  unidad: [string, string]
  onCambiar: (pagina: number) => void
  etiqueta: string
}) {
  // Ventana de hasta 5 números alrededor de la página actual.
  const inicio = Math.max(1, Math.min(pagina - 2, paginas - 4))
  const numeros = Array.from({ length: Math.min(5, paginas) }, (_, i) => inicio + i)
  return (
    <nav className="ad-paginacion" aria-label={etiqueta}>
      <span>{total} {total === 1 ? unidad[0] : unidad[1]} · Página {pagina} de {paginas}</span>
      <button type="button" className="ad-pag-boton" disabled={pagina <= 1} onClick={() => onCambiar(pagina - 1)}>Anterior</button>
      {numeros.map((n) => (
        <button key={n} type="button" className="ad-pag-numero" aria-current={n === pagina ? 'page' : undefined}
          aria-label={`Página ${n}`} onClick={() => n !== pagina && onCambiar(n)}>{n}</button>
      ))}
      <button type="button" className="ad-pag-boton" disabled={pagina >= paginas} onClick={() => onCambiar(pagina + 1)}>Siguiente</button>
    </nav>
  )
}

/** Celda de persona con avatar de iniciales, nombre y dato secundario. */
export function CeldaPersona({ nombre, detalle }: { nombre: string; detalle?: ReactNode }) {
  return (
    <span className="ad-persona">
      <span className="ad-avatar" aria-hidden="true">{iniciales(nombre)}</span>
      <span>
        <strong>{nombre}</strong>
        {detalle && <small>{detalle}</small>}
      </span>
    </span>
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
      <Icono nombre={tipo === 'vacio' ? 'vacio' : tipo === 'permiso' ? 'autorizaciones' : 'alertas'} className="ad-estado-icono" />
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

/** Formulario modal con tile de icono en la cabecera. `ancho`: 'normal' | 'amplio' (formularios de varias columnas) | 'matriz'. */
export function Dialogo({ titulo, eyebrow, icono, avatar, meta, ancho = 'normal', onClose, onSubmit, children, pie, className, tono }: {
  titulo: string
  eyebrow: ReactNode
  /** Clase adicional del modal (estilos propios de un módulo). */
  className?: string
  /** Tono del ícono de la cabecera (p. ej. la prioridad de una alerta). */
  tono?: string
  icono: NombreIcono
  /** Reemplaza el ícono (p. ej. iniciales de la persona); el eyebrow pasa a ir debajo del título como subtítulo. */
  avatar?: ReactNode
  /** Fila de etiquetas bajo el título (estado, documento…). */
  meta?: ReactNode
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
      <form className={className ? `ad-modal ${className}` : 'ad-modal'} data-ancho={ancho} data-tono={tono} onSubmit={onSubmit} role="dialog" aria-modal="true" aria-labelledby={id} noValidate>
        <header data-avatar={avatar ? '' : undefined}>
          {avatar ?? <span className="ad-modal-icono" aria-hidden="true"><Icono nombre={icono} /></span>}
          <div>
            {!avatar && <span className="ad-modal-eyebrow">{eyebrow}</span>}
            <h2 id={id}>{titulo}</h2>
            {avatar && <span className="ad-modal-sub">{eyebrow}</span>}
            {meta && <div className="ad-modal-meta">{meta}</div>}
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

export function Filtro({ etiqueta, valor, onChange, opciones, icono }: { etiqueta: string; valor: string; onChange: (valor: string) => void; opciones: { valor: string; texto: string }[]; icono?: NombreIcono }) {
  return <Selector className="ad-select-corto" etiqueta={etiqueta} valor={valor} onChange={onChange} opciones={opciones} icono={icono ? <Icono nombre={icono} /> : undefined} />
}

/**
 * Acción con icono. Tono por intención: editar (violeta), peligro (rojo: inactivar/eliminar), éxito (verde: activar).
 * Sin `tono` se deduce: `peligro` → peligro; icono «check» → éxito; resto → editar.
 */
export function BotonIcono({ etiqueta, icono, onClick, peligro, tono }: { etiqueta: string; icono: NombreIcono; onClick: () => void; peligro?: boolean; tono?: 'editar' | 'peligro' | 'exito' }) {
  const efectivo = tono ?? (peligro ? 'peligro' : icono === 'check' ? 'exito' : 'editar')
  return (
    <button type="button" className="ad-accion" data-tono={efectivo} data-icono={icono} data-peligro={efectivo === 'peligro' || undefined} onClick={onClick} aria-label={etiqueta} title={etiqueta}>
      <Icono nombre={icono} />
    </button>
  )
}
