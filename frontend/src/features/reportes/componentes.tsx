import { useState, type FormEvent } from 'react'
import { Icono } from '../../shared/ui/Icono'
import { Selector } from '../../shared/ui/Selector'
import type { ColumnaReporte, FiltrosReporte, GraficoReporte, OpcionesFiltro, ResultadoReporte } from './apiReportes'
import { formatear, isoLocal, rangoInvalido, tonoEstado } from './formato'

// ======================================================================
// Panel de filtros (configurado por los filtros que declara el reporte)
// ======================================================================

const RANGOS: { id: string; texto: string; rango: () => Pick<FiltrosReporte, 'desde' | 'hasta'> }[] = [
  { id: 'hoy', texto: 'Hoy', rango: () => ({ desde: isoLocal(new Date()), hasta: isoLocal(new Date()) }) },
  { id: '7d', texto: '7 días', rango: () => ({ desde: isoLocal(new Date(Date.now() - 6 * 86_400_000)), hasta: isoLocal(new Date()) }) },
  { id: '30d', texto: '30 días', rango: () => ({ desde: isoLocal(new Date(Date.now() - 29 * 86_400_000)), hasta: isoLocal(new Date()) }) },
  {
    id: 'mes', texto: 'Este mes',
    rango: () => { const hoy = new Date(); return { desde: isoLocal(new Date(hoy.getFullYear(), hoy.getMonth(), 1)), hasta: isoLocal(hoy) } },
  },
]


/**
 * Filtros del reporte. Se editan en un borrador y se aplican con «Consultar»; la tabla, Excel y PDF usan siempre los
 * aplicados. El destino depende de la sede elegida (solo se listan los de esa sede).
 */
export function PanelFiltros({ opciones, borrador, onCambiar, onConsultar, onLimpiar, cargando, pendiente }: {
  opciones: OpcionesFiltro
  borrador: FiltrosReporte
  onCambiar: (cambios: Partial<FiltrosReporte>) => void
  onConsultar: () => void
  onLimpiar: () => void
  cargando: boolean
  /** Hay cambios en el borrador que aún no se consultaron. */
  pendiente: boolean
}) {
  const usa = (filtro: string) => opciones.filtros.includes(filtro)
  const invalido = rangoInvalido(borrador)
  const areas = opciones.areas.filter((a) => !borrador.idSede || String(a.idSede) === borrador.idSede)
  const rangoActivo = RANGOS.find((r) => { const x = r.rango(); return x.desde === borrador.desde && x.hasta === borrador.hasta })?.id
  const enviar = (event: FormEvent) => {
    event.preventDefault()
    if (!invalido) onConsultar()
  }

  return (
    <form className="rp-panel" onSubmit={enviar} aria-label="Filtros del reporte" noValidate>
      {usa('fechas') && (
        <div className="rp-campo rp-rango" role="group" aria-labelledby="rp-rango-titulo">
          <span id="rp-rango-titulo">{opciones.etiquetaFecha}</span>
          <span className="rp-fechas">
            <label className="rp-control">
              <Icono nombre="calendario" />
              <span className="rp-prefijo">Desde</span>
              <input type="date" aria-label="Fecha inicial" value={borrador.desde ?? ''} max={borrador.hasta || undefined} aria-invalid={invalido}
                onChange={(e) => onCambiar({ desde: e.target.value })} />
            </label>
            <label className="rp-control">
              <Icono nombre="calendario" />
              <span className="rp-prefijo">Hasta</span>
              <input type="date" aria-label="Fecha final" value={borrador.hasta ?? ''} min={borrador.desde || undefined} aria-invalid={invalido}
                onChange={(e) => onCambiar({ hasta: e.target.value })} />
            </label>
            <span className="rp-atajos" role="group" aria-label="Rangos rápidos">
              {RANGOS.map((r) => (
                <button key={r.id} type="button" aria-pressed={rangoActivo === r.id} onClick={() => onCambiar(r.rango())}>{r.texto}</button>
              ))}
            </span>
          </span>
          {invalido
            ? <small className="rp-error" role="alert">La fecha inicial no puede ser posterior a la fecha final.</small>
            : <small>Días completos en la hora local de cada sede. Sin fechas se consulta todo el historial.</small>}
        </div>
      )}
      <div className="rp-selectores">
        {usa('sede') && (
          <div className="rp-campo">
            <span>Sede</span>
            <Selector etiqueta="Sede" icono={<Icono nombre="sede" />} valor={borrador.idSede ?? ''} buscable={opciones.sedes.length > 8}
              onChange={(v) => onCambiar({ idSede: v, idArea: v && areas.some((a) => String(a.id) === borrador.idArea && String(a.idSede) === v) ? borrador.idArea : '' })}
              opciones={[{ valor: '', texto: 'Todas las sedes' }, ...opciones.sedes]} />
          </div>
        )}
        {usa('area') && (
          <div className="rp-campo">
            <span>{opciones.etiquetaDestino}</span>
            <Selector etiqueta={opciones.etiquetaDestino} icono={<Icono nombre="organizacion" />} valor={borrador.idArea ?? ''} buscable={areas.length > 8}
              onChange={(v) => onCambiar({ idArea: v })}
              opciones={[{ valor: '', texto: borrador.idSede ? 'Todos los de la sede' : 'Todos' }, ...areas.map((a) => ({ valor: String(a.id), texto: a.nombre }))]} />
          </div>
        )}
        {usa('persona') && (
          <label className="rp-campo">
            <span>{opciones.etiquetaPersona}</span>
            <span className="rp-control">
              <Icono nombre="buscar" />
              <input type="search" value={borrador.persona ?? ''} maxLength={100} placeholder="Escribe para buscar…" autoComplete="off"
                aria-label={opciones.etiquetaPersona} onChange={(e) => onCambiar({ persona: e.target.value })} />
            </span>
          </label>
        )}
        {usa('tipo') && opciones.tipos.length > 0 && (
          <div className="rp-campo">
            <span>{opciones.etiquetaTipo}</span>
            <Selector etiqueta={opciones.etiquetaTipo} icono={<Icono nombre="actualizar" />} valor={borrador.tipo ?? ''} onChange={(v) => onCambiar({ tipo: v })}
              opciones={[{ valor: '', texto: 'Todos' }, ...opciones.tipos]} buscable={opciones.tipos.length > 8} />
          </div>
        )}
        {usa('estado') && opciones.estados.length > 0 && (
          <div className="rp-campo">
            <span>Estado</span>
            <Selector etiqueta="Estado" icono={<span className="rp-icono-estado" />} valor={borrador.estado ?? ''} onChange={(v) => onCambiar({ estado: v })}
              opciones={[{ valor: '', texto: 'Todos' }, ...opciones.estados]} />
          </div>
        )}
      </div>
      <div className="rp-acciones-filtro">
        <button type="submit" className="ad-boton-editar" disabled={invalido || cargando} aria-busy={cargando || undefined}>
          <Icono nombre="buscar" /> {cargando ? 'Consultando…' : 'Consultar'}
        </button>
        <button type="button" className="ad-boton-sec" onClick={onLimpiar}>
          <Icono nombre="cerrar" /> Limpiar
        </button>
        {pendiente && !invalido && (
          <small className="rp-pendiente" role="status"><Icono nombre="alertas" /> Hay cambios sin consultar: la tabla y las exportaciones usan los filtros aplicados.</small>
        )}
      </div>
    </form>
  )
}

// ======================================================================
// Exportación
// ======================================================================

export function BotonesExportacion({ total, maximoExcel, maximoPdf, deshabilitado, onExportar }: {
  total: number
  maximoExcel: number
  maximoPdf: number
  deshabilitado: boolean
  onExportar: (formato: 'excel' | 'pdf') => Promise<void>
}) {
  const [generando, setGenerando] = useState<'excel' | 'pdf' | null>(null)
  const exportar = async (formato: 'excel' | 'pdf') => {
    setGenerando(formato)
    try { await onExportar(formato) } finally { setGenerando(null) }
  }
  const excede = (maximo: number) => maximo > 0 && total > maximo
  const boton = (formato: 'excel' | 'pdf', texto: string, maximo: number) => (
    <button type="button" className="rp-exportar" data-formato={formato} disabled={deshabilitado || generando !== null || total === 0 || excede(maximo)}
      aria-busy={generando === formato || undefined} onClick={() => void exportar(formato)}
      title={excede(maximo) ? `Máximo ${maximo.toLocaleString('es-CO')} registros: acota los filtros` : `Exportar ${total.toLocaleString('es-CO')} registros`}>
      <Icono nombre={formato === 'pdf' ? 'pdf' : 'documento'} />
      {generando === formato ? 'Generando…' : texto}
    </button>
  )
  return (
    <div className="rp-exportaciones" role="group" aria-label="Exportar resultados">
      {boton('excel', 'Exportar Excel', maximoExcel)}
      {boton('pdf', 'Exportar PDF', maximoPdf)}
    </div>
  )
}

// ======================================================================
// Tabla de resultados (ordenamiento en el servidor)
// ======================================================================

export function TablaReporte({ resultado, onOrdenar }: { resultado: ResultadoReporte; onOrdenar: (clave: string) => void }) {
  // El documento ya se muestra bajo el nombre de la persona: en pantalla no se repite como columna (Excel y PDF sí la incluyen).
  const conPersona = resultado.columnas.some((c) => COLUMNAS_PERSONA.has(c.clave))
  const columnas = conPersona ? resultado.columnas.filter((c) => c.clave !== 'documento') : resultado.columnas
  return (
    <div className="ad-tabla-wrap rp-tabla-wrap">
      <table className="ad-tabla rp-tabla">
        <caption className="sr-only">{resultado.nombre}: {resultado.total} registros</caption>
        <thead>
          <tr>
            {columnas.map((c) => {
              const activa = resultado.orden === c.clave
              return (
                <th key={c.clave} scope="col" data-tipo={c.tipo}
                  aria-sort={activa ? (resultado.direccion === 'asc' ? 'ascending' : 'descending') : undefined}>
                  {c.ordenable
                    ? (
                      <button type="button" className="rp-orden" onClick={() => onOrdenar(c.clave)}>
                        {c.titulo}
                        <span aria-hidden="true" className="rp-flecha" data-activa={activa || undefined}>
                          {activa ? (resultado.direccion === 'asc' ? '↑' : '↓') : '↓'}
                        </span>
                      </button>
                    )
                    : c.titulo}
                </th>
              )
            })}
          </tr>
        </thead>
        <tbody>
          {resultado.filas.map((fila, i) => (
            <tr key={i}>
              {columnas.map((c) => <Celda key={c.clave} columna={c} valor={fila[c.clave] ?? null} documento={fila.documento} />)}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

/** Columnas que identifican a una persona: se muestran con sus iniciales y el documento debajo. */
const COLUMNAS_PERSONA = new Set(['persona', 'conductor'])

const iniciales = (nombre: string) =>
  nombre.split(/\s+/).filter((p) => /^\p{L}/u.test(p)).slice(0, 2).map((p) => p[0]!.toUpperCase()).join('') || '·'

function Celda({ columna, valor, documento }: { columna: ColumnaReporte; valor: string | number | null; documento?: string | number | null }) {
  const texto = formatear(columna.tipo, valor)
  if (columna.clave === 'tipo' && (valor === 'Entrada' || valor === 'Salida')) {
    return (
      <td>
        <span className="rp-movimiento" data-tipo={valor === 'Entrada' ? 'entrada' : 'salida'}>
          <Icono nombre={valor === 'Entrada' ? 'entrada' : 'salida'} /> {texto}
        </span>
      </td>
    )
  }
  if (columna.tipo === 'estado' && valor !== null) return <td><span className="ad-estatus" data-tono={tonoEstado(texto)}>{texto}</span></td>
  if (COLUMNAS_PERSONA.has(columna.clave) && valor !== null) {
    return (
      <td className="rp-persona">
        <span className="rp-persona-celda">
          <span className="rp-avatar" aria-hidden="true">{iniciales(texto)}</span>
          <span>
            <strong title={texto}>{texto}</strong>
            {documento !== null && documento !== undefined && documento !== '' && <small>ID: {documento}</small>}
          </span>
        </span>
      </td>
    )
  }
  if (valor === null) return <td className="rp-vacio" data-tipo={columna.tipo}>—</td>
  return <td data-tipo={columna.tipo} title={texto.length > 60 ? texto : undefined}>{texto}</td>
}

// ======================================================================
// Gráfico comparativo: barras horizontales agrupadas (una fila por sede o unidad)
// ======================================================================

/** Paleta categórica en orden fijo (morado, lila, verde de marca) validada para daltonismo; el texto nunca usa el color de la serie. */
const COLORES = ['#5641c4', '#9c8be7', '#7a9a1f']

export function GraficoBarras({ grafico }: { grafico: GraficoReporte }) {
  const [activo, setActivo] = useState<{ categoria: number; serie: number } | null>(null)
  const maximo = Math.max(1, ...grafico.series.flatMap((s) => s.valores))
  return (
    <figure className="rp-grafico" aria-labelledby="rp-grafico-titulo">
      <figcaption>
        <h2 id="rp-grafico-titulo">{grafico.titulo}</h2>
        <ul className="rp-leyenda" aria-label="Series">
          {grafico.series.map((s, i) => (
            <li key={s.etiqueta}><span className="rp-muestra" style={{ background: COLORES[i % COLORES.length] }} aria-hidden="true" />{s.etiqueta}</li>
          ))}
        </ul>
      </figcaption>
      <div className="rp-barras" role="list">
        {grafico.categorias.map((categoria, c) => (
          <div key={categoria} className="rp-barra-fila" role="listitem" aria-label={`${categoria}: ${grafico.series.map((s) => `${s.etiqueta} ${s.valores[c] ?? 0}`).join(', ')}`}>
            <span className="rp-barra-etiqueta" title={categoria}>{categoria}</span>
            <span className="rp-barra-grupo" aria-hidden="true">
              {grafico.series.map((s, i) => {
                const valor = s.valores[c] ?? 0
                const resaltada = activo?.categoria === c && activo.serie === i
                return (
                  <span key={s.etiqueta} className="rp-barra-linea" onMouseEnter={() => setActivo({ categoria: c, serie: i })} onMouseLeave={() => setActivo(null)}>
                    <span className="rp-barra" data-resaltada={resaltada || undefined}
                      style={{ width: `${Math.max(valor > 0 ? 1.5 : 0, (valor / maximo) * 100)}%`, background: COLORES[i % COLORES.length] }} />
                    <span className="rp-barra-valor">{valor.toLocaleString('es-CO')}</span>
                    {resaltada && <span className="rp-tooltip" role="tooltip">{s.etiqueta}: {valor.toLocaleString('es-CO')}</span>}
                  </span>
                )
              })}
            </span>
          </div>
        ))}
      </div>
    </figure>
  )
}
