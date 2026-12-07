import { useEffect, useId, useRef, useState, type KeyboardEvent } from 'react'
import './selector.css'

export interface OpcionAutocompletar {
  valor: string
  texto: string
  /** Texto secundario (p. ej. «inactivo»). */
  detalle?: string
  deshabilitada?: boolean
}

/** Texto comparable para buscar: minúsculas y sin tildes («portatil» encuentra «Portátil»). */
function normalizarBusqueda(texto: string) {
  return texto.trim().replace(/\s+/g, ' ').toLocaleLowerCase('es').normalize('NFD').replace(/[\u0300-\u036f]/g, '')
}

/** Clave de duplicado (la misma regla que el servidor): sin espacios sobrantes y sin distinguir mayúsculas. */
function claveDuplicado(texto: string) {
  return texto.trim().replace(/\s+/g, ' ').toLocaleUpperCase('es')
}

/**
 * Campo con autocompletado (patrón combobox de WAI-ARIA con lista): se escribe para filtrar las opciones (sin distinguir
 * tildes ni mayúsculas), se elige con clic, flechas y Enter. Si `onCrear` está definido y el texto no coincide con ninguna
 * opción (mismo nombre sin importar mayúsculas ni espacios), ofrece «crear» ese texto sin salir del formulario.
 * Escape cierra la lista (sin cerrar el diálogo que lo contiene) y, si se estaba escribiendo, restaura la selección.
 */
export function Autocompletar({ etiqueta, valor, opciones, onChange, onCrear, textoCrear, creando, cargando, invalido, deshabilitado, placeholder, className }: {
  etiqueta: string
  valor: string
  opciones: OpcionAutocompletar[]
  onChange: (valor: string) => void
  /** Crea una opción nueva con el texto escrito (normalizado). Sin él, no se ofrece crear. */
  onCrear?: (texto: string) => void
  /** Rótulo de la opción de crear. */
  textoCrear?: (texto: string) => string
  creando?: boolean
  cargando?: boolean
  invalido?: boolean
  deshabilitado?: boolean
  placeholder?: string
  className?: string
}) {
  const id = useId()
  const raiz = useRef<HTMLDivElement>(null)
  const campo = useRef<HTMLInputElement>(null)
  const lista = useRef<HTMLUListElement>(null)
  const seleccionada = opciones.find((o) => o.valor === valor)
  // null = no se está escribiendo: el campo muestra la opción elegida.
  const [texto, setTexto] = useState<string | null>(null)
  const [abierto, setAbierto] = useState(false)
  const [activo, setActivo] = useState(0)
  const mostrado = texto ?? seleccionada?.texto ?? ''

  const termino = normalizarBusqueda(texto ?? '')
  const visibles = opciones.filter((o) => !termino || normalizarBusqueda(o.texto).includes(termino))
  const limpio = (texto ?? '').trim().replace(/\s+/g, ' ')
  const exacta = limpio ? opciones.find((o) => claveDuplicado(o.texto) === claveDuplicado(limpio)) : undefined
  const ofrecerCrear = Boolean(onCrear && limpio && !exacta)
  // Elementos navegables: las opciones habilitadas y, al final, «crear».
  const elegibles = [...visibles.filter((o) => !o.deshabilitada).map((o) => o.valor), ...(ofrecerCrear ? ['__crear__'] : [])]

  useEffect(() => {
    if (!abierto) return
    const alPulsarFuera = (event: MouseEvent) => {
      if (raiz.current && !raiz.current.contains(event.target as Node)) { setAbierto(false); setTexto(null) }
    }
    document.addEventListener('mousedown', alPulsarFuera)
    return () => document.removeEventListener('mousedown', alPulsarFuera)
  }, [abierto])

  useEffect(() => {
    if (abierto) lista.current?.querySelector<HTMLElement>('[data-activo]')?.scrollIntoView?.({ block: 'nearest' })
  }, [abierto, activo])

  function abrir() {
    if (deshabilitado) return
    const actual = elegibles.indexOf(valor)
    setActivo(actual >= 0 ? actual : 0)
    setAbierto(true)
  }

  function escribir(nuevo: string) {
    setTexto(nuevo)
    setAbierto(true)
    // La coincidencia exacta (o la primera visible) queda activa; si no hay ninguna, «crear».
    const t = normalizarBusqueda(nuevo)
    const coincidencias = opciones.filter((o) => !o.deshabilitada && (!t || normalizarBusqueda(o.texto).includes(t)))
    const igual = coincidencias.findIndex((o) => claveDuplicado(o.texto) === claveDuplicado(nuevo))
    setActivo(igual >= 0 ? igual : 0)
  }

  function elegir(valorElegido: string) {
    if (valorElegido === '__crear__') {
      if (onCrear && limpio && !creando) onCrear(limpio)
    } else if (valorElegido !== valor) onChange(valorElegido)
    setTexto(null)
    setAbierto(false)
  }

  function tecla(event: KeyboardEvent<HTMLInputElement>) {
    switch (event.key) {
      case 'ArrowDown':
        event.preventDefault()
        if (!abierto) abrir()
        else setActivo((a) => Math.min(elegibles.length - 1, a + 1))
        break
      case 'ArrowUp': event.preventDefault(); setActivo((a) => Math.max(0, a - 1)); break
      case 'Enter':
        // Enter nunca envía el formulario que contiene el campo.
        event.preventDefault()
        event.stopPropagation()
        if (abierto && elegibles[activo] !== undefined) elegir(elegibles[activo]!)
        break
      case 'Escape':
        if (abierto || texto !== null) {
          event.preventDefault(); event.stopPropagation(); event.nativeEvent.stopImmediatePropagation()
          setAbierto(false); setTexto(null)
        }
        break
      case 'Tab': setAbierto(false); setTexto(null); break
    }
  }

  const idActivo = elegibles[activo] === undefined ? undefined : elegibles[activo] === '__crear__' ? `${id}-crear` : `${id}-op-${elegibles[activo]}`

  return (
    <div className={`sel aut ${className ?? ''}`} ref={raiz} data-abierto={abierto || undefined}>
      <div className="aut-control">
        <input
          ref={campo}
          className="aut-campo"
          type="text"
          role="combobox"
          aria-label={etiqueta}
          aria-expanded={abierto}
          aria-controls={`${id}-lista`}
          aria-autocomplete="list"
          aria-activedescendant={abierto ? idActivo : undefined}
          aria-invalid={invalido || undefined}
          aria-busy={creando || cargando || undefined}
          autoComplete="off"
          spellCheck={false}
          disabled={deshabilitado}
          placeholder={placeholder}
          value={mostrado}
          onChange={(e) => escribir(e.target.value)}
          onFocus={() => { if (!abierto) abrir() }}
          onClick={() => { if (!abierto) abrir() }}
          onKeyDown={tecla}
        />
        {creando ? <span className="aut-girando" aria-hidden="true" /> : (
          <svg className="sel-chevron" viewBox="0 0 24 24" aria-hidden="true" onMouseDown={(e) => { e.preventDefault(); if (abierto) setAbierto(false); else { campo.current?.focus(); abrir() } }}>
            <path d="m6 9 6 6 6-6" />
          </svg>
        )}
      </div>
      {abierto && (
        <ul ref={lista} id={`${id}-lista`} className="sel-lista aut-lista" role="listbox" aria-label={etiqueta}>
          {cargando && <li className="sel-sin-resultados" role="presentation">Cargando…</li>}
          {!cargando && visibles.map((o) => {
            const indice = elegibles.indexOf(o.valor)
            return (
              <li key={o.valor} id={`${id}-op-${o.valor}`} role="option" className="sel-opcion" aria-selected={o.valor === valor}
                aria-disabled={o.deshabilitada || undefined} data-activo={(indice >= 0 && indice === activo) || undefined}
                onMouseEnter={() => indice >= 0 && setActivo(indice)} onMouseDown={(e) => e.preventDefault()} onClick={() => !o.deshabilitada && elegir(o.valor)}>
                <span>{o.texto}{o.detalle && <small className="aut-detalle"> · {o.detalle}</small>}</span>
                <svg className="sel-check" viewBox="0 0 24 24" aria-hidden="true"><path d="m5 12.5 4.5 4.5L19 7.5" /></svg>
              </li>
            )
          })}
          {!cargando && visibles.length === 0 && !ofrecerCrear && <li className="sel-sin-resultados" role="presentation">Sin resultados</li>}
          {!cargando && ofrecerCrear && (
            <li id={`${id}-crear`} role="option" aria-selected={false} className="sel-opcion aut-crear" data-activo={elegibles[activo] === '__crear__' || undefined}
              onMouseEnter={() => setActivo(elegibles.length - 1)} onMouseDown={(e) => e.preventDefault()} onClick={() => elegir('__crear__')}>
              <span><b aria-hidden="true">+</b> {textoCrear ? textoCrear(limpio) : `Crear «${limpio}»`}</span>
            </li>
          )}
        </ul>
      )}
    </div>
  )
}
