import { apiDescarga, apiFetch } from '../../shared/api/http'

/** Reporte del catálogo (RF-24). El servidor solo devuelve los que el usuario puede consultar. */
export interface ReporteCatalogo {
  codigo: string
  nombre: string
  descripcion: string
  categoria: string
  icono: string
  /** fechas | sede | area | persona | tipo | estado */
  filtros: string[]
  tieneGrafico: boolean
}

export type TipoColumna = 'texto' | 'numero' | 'fecha' | 'hora' | 'fechaHora' | 'duracion' | 'estado'

export interface ColumnaReporte {
  clave: string
  titulo: string
  tipo: TipoColumna
  ordenable: boolean
}

export interface IndicadorReporte {
  clave: string
  etiqueta: string
  valor: number | null
  formato: 'numero' | 'duracion'
}

export interface GraficoReporte {
  titulo: string
  categorias: string[]
  series: { etiqueta: string; valores: number[] }[]
}

export type ValorCelda = string | number | null

export interface ResultadoReporte {
  codigo: string
  nombre: string
  columnas: ColumnaReporte[]
  filas: Record<string, ValorCelda>[]
  total: number
  pagina: number
  tamano: number
  orden: string | null
  direccion: 'asc' | 'desc'
  indicadores: IndicadorReporte[]
  grafico: GraficoReporte | null
  generadoEn: string
  nota: string | null
}

export interface OpcionFiltro {
  valor: string
  texto: string
}

export interface OpcionesFiltro {
  filtros: string[]
  etiquetaFecha: string
  etiquetaTipo: string
  etiquetaPersona: string
  etiquetaDestino: string
  sedes: OpcionFiltro[]
  areas: { id: number; idSede: number; nombre: string }[]
  tipos: OpcionFiltro[]
  estados: OpcionFiltro[]
  maximoFilasExcel: number
  maximoFilasPdf: number
}

/** Filtros aplicados (los mismos para la tabla, Excel y PDF). */
export interface FiltrosReporte {
  desde?: string
  hasta?: string
  idSede?: string
  idArea?: string
  persona?: string
  tipo?: string
  estado?: string
}

export interface ConsultaReporte extends FiltrosReporte {
  pagina: number
  tamano: number
  orden?: string
  direccion?: 'asc' | 'desc'
}

export const CLAVES_FILTRO = ['desde', 'hasta', 'idSede', 'idArea', 'persona', 'tipo', 'estado'] as const

/** Query string solo con los valores presentes (la organización nunca viaja: la decide el servidor). */
export function parametros(consulta: Partial<ConsultaReporte>): string {
  const query = new URLSearchParams()
  for (const [clave, valor] of Object.entries(consulta)) {
    if (valor !== undefined && valor !== null && String(valor).trim() !== '') query.set(clave, String(valor).trim())
  }
  return query.toString()
}

export const consultarCatalogoReportes = () => apiFetch<ReporteCatalogo[]>('/api/reportes')
export const consultarOpcionesReporte = (codigo: string) => apiFetch<OpcionesFiltro>(`/api/reportes/${encodeURIComponent(codigo)}/filtros`)
export const consultarReporte = (codigo: string, consulta: ConsultaReporte) =>
  apiFetch<ResultadoReporte>(`/api/reportes/${encodeURIComponent(codigo)}?${parametros(consulta)}`)

/** Genera el archivo en el servidor con los filtros aplicados (todas las filas, no solo la página) y lo descarga. */
export async function exportarReporte(codigo: string, formato: 'excel' | 'pdf', filtros: FiltrosReporte, orden?: { orden?: string; direccion?: 'asc' | 'desc' }) {
  const archivo = await apiDescarga(`/api/reportes/${encodeURIComponent(codigo)}/${formato}?${parametros({ ...filtros, ...orden })}`)
  const sello = new Date().toISOString().slice(0, 16).replace(/[-:T]/g, '')
  const url = URL.createObjectURL(archivo)
  const enlace = document.createElement('a')
  enlace.href = url
  enlace.download = `${codigo}-${sello}.${formato === 'excel' ? 'xlsx' : 'pdf'}`
  document.body.appendChild(enlace)
  enlace.click()
  enlace.remove()
  setTimeout(() => URL.revokeObjectURL(url), 1000)
}
