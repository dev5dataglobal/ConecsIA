import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useEffect, useMemo, useRef, useState } from 'react'
import { Link, useParams, useSearchParams } from 'react-router'
import { Icono, type NombreIcono } from '../../shared/ui/Icono'
import { Selector } from '../../shared/ui/Selector'
import { ApiError } from '../../shared/api/problemDetails'
import { leerOrganizacionActiva } from '../sesion/sesion'
import { Cabecera, Estado, EstadoConsulta, Paginacion } from '../administracion/componentes'
import { mensajeError, useAviso } from '../administracion/utilidades'
import {
  CLAVES_FILTRO, consultarCatalogoReportes, consultarOpcionesReporte, consultarReporte, exportarReporte,
  type ConsultaReporte, type FiltrosReporte, type IndicadorReporte, type ReporteCatalogo,
} from './apiReportes'
import { BotonesExportacion, GraficoBarras, PanelFiltros, TablaReporte } from './componentes'
import { formatearIndicador } from './formato'
import '../administracion/administracion.css'
import './reportes.css'

const ICONOS: Record<string, NombreIcono> = {
  visitas: 'visitas', accesos: 'accesos', autorizaciones: 'autorizaciones', calendario: 'calendario', personas: 'personas', reloj: 'reloj',
  sede: 'sede', organizacion: 'organizacion', vehiculos: 'vehiculos', documento: 'documento',
}
const ETIQUETA_FILTRO: Record<string, string> = { fechas: 'Fechas', sede: 'Sede', area: 'Destino', persona: 'Persona', tipo: 'Tipo', estado: 'Estado' }
/** Color del icono de cada reporte en el catálogo. */
const COLOR_REPORTE: Record<string, string> = {
  'historial-visitas': 'violeta', 'entradas-salidas': 'indigo', autorizaciones: 'purpura', 'autorizaciones-vencidas': 'ambar',
  'personas-dentro': 'cielo', permanencia: 'pizarra', 'visitas-ubicacion': 'violeta', 'visitas-unidad': 'violeta',
  'movimientos-vehiculares': 'turquesa', auditoria: 'gris',
}

function useCatalogo() {
  return useQuery({ queryKey: ['reportes', 'catalogo', leerOrganizacionActiva()], queryFn: consultarCatalogoReportes, staleTime: 60_000 })
}

// ======================================================================
// Catálogo (Gestión → Reportes)
// ======================================================================

/** Catálogo de reportes de RF-24 agrupado por categoría. El servidor solo lista los que el usuario puede consultar. */
export function ReportesPage() {
  const catalogo = useCatalogo()
  const [categoria, setCategoria] = useState('')
  const [busqueda, setBusqueda] = useState('')
  const buscador = useRef<HTMLInputElement>(null)
  const reportes = useMemo(() => catalogo.data ?? [], [catalogo.data])
  const categorias = useMemo(() => [...new Set(reportes.map((r) => r.categoria))], [reportes])
  const termino = normalizar(busqueda.trim())
  const visibles = reportes.filter((r) => (!categoria || r.categoria === categoria)
    && (!termino || normalizar(`${r.nombre} ${r.descripcion} ${r.categoria}`).includes(termino)))
  const mac = typeof navigator !== 'undefined' && /Mac|iPhone|iPad/.test(navigator.platform)

  // Atajo Ctrl/⌘ + K para enfocar la búsqueda.
  useEffect(() => {
    const alPulsar = (e: KeyboardEvent) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
        e.preventDefault()
        buscador.current?.focus()
      }
    }
    window.addEventListener('keydown', alPulsar)
    return () => window.removeEventListener('keydown', alPulsar)
  }, [])

  return (
    <div className="ad rp">
      <Cabecera titulo="Reportes" migas="Gestión" icono="reportes"
        descripcion="Consulta la operación con filtros y exporta los resultados a Excel o PDF con el encabezado de tu organización. Solo ves los reportes y las sedes que tu perfil permite." />

      {reportes.length > 0 && (
        <div className="rp-barra-catalogo">
          <label className="rp-buscador">
            <Icono nombre="buscar" />
            <input ref={buscador} type="search" value={busqueda} onChange={(e) => setBusqueda(e.target.value)} placeholder="Buscar reportes o consultas…"
              aria-label="Buscar reportes" autoComplete="off" />
            <kbd aria-hidden="true">{mac ? '⌘K' : 'Ctrl K'}</kbd>
          </label>
          {categorias.length > 1 && (
            <div className="rp-pestanas" role="tablist" aria-label="Categorías de reportes">
              <button type="button" role="tab" aria-selected={categoria === ''} onClick={() => setCategoria('')}>
                Todos ({reportes.length})
              </button>
              {categorias.map((c) => (
                <button key={c} type="button" role="tab" aria-selected={categoria === c} onClick={() => setCategoria(c)}>{c}</button>
              ))}
            </div>
          )}
        </div>
      )}

      {(catalogo.isLoading || catalogo.error || reportes.length === 0) && (
        <section className="ad-tarjeta" aria-label="Catálogo de reportes">
          <EstadoConsulta loading={catalogo.isLoading} error={catalogo.error} empty={!catalogo.isLoading && !catalogo.error && reportes.length === 0}
            vacio="Tu perfil no tiene reportes disponibles. Solicita al administrador acceso a los módulos de origen (Control de accesos, Vehículos o Auditoría)." />
        </section>
      )}
      {reportes.length > 0 && (visibles.length > 0
        ? (
          <ul className="rp-catalogo" aria-label="Catálogo de reportes">
            {visibles.map((r) => <TarjetaReporte key={r.codigo} reporte={r} />)}
          </ul>
        )
        : (
          <section className="ad-tarjeta">
            <Estado tipo="vacio" texto={`Ningún reporte coincide con «${busqueda.trim()}».`} />
          </section>
        ))}
    </div>
  )
}

const normalizar = (texto: string) => texto.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase()

function TarjetaReporte({ reporte }: { reporte: ReporteCatalogo }) {
  // Sin filtro de fechas el reporte es una foto del instante de la consulta (p. ej. personas dentro).
  const enVivo = !reporte.filtros.includes('fechas')
  return (
    <li>
      <Link to={`/reportes/${reporte.codigo}`} className="rp-tarjeta" data-color={COLOR_REPORTE[reporte.codigo] ?? 'violeta'}>
        <span className="rp-tarjeta-icono" aria-hidden="true"><Icono nombre={ICONOS[reporte.icono] ?? 'reportes'} /></span>
        <span className="rp-tarjeta-texto">
          <span className="rp-tarjeta-categoria" data-categoria={normalizar(reporte.categoria)}>{reporte.categoria}</span>
          <strong>{reporte.nombre}</strong>
          <span>{reporte.descripcion}</span>
          <span className="rp-tarjeta-filtros">
            {reporte.filtros.map((f) => <span key={f}>{ETIQUETA_FILTRO[f] ?? f}</span>)}
            {enVivo && <span data-vivo><i aria-hidden="true" />En tiempo real</span>}
            {reporte.tieneGrafico && <span data-grafico><Icono nombre="reportes" />Gráfico</span>}
          </span>
        </span>
        <Icono nombre="derecha" className="rp-tarjeta-flecha" />
      </Link>
    </li>
  )
}

// ======================================================================
// Vista de un reporte
// ======================================================================

const TAMANOS = ['25', '50', '100', '200']

type TonoIndicador = 'violeta' | 'exito' | 'info' | 'peligro' | 'aviso' | 'lila'

/** Icono y color de cada indicador según su significado (clave del servidor); el primero usa el icono del reporte. */
function estiloIndicador(x: IndicadorReporte, iconoReporte?: NombreIcono): { tono: TonoIndicador; icono: NombreIcono } {
  if (iconoReporte) return { tono: 'violeta', icono: iconoReporte }
  const c = x.clave.toLowerCase()
  if (/deneg|noexit|cerrad/.test(c)) return { tono: 'peligro', icono: 'cerrar' }
  if (/entrada/.test(c)) return { tono: 'exito', icono: 'entrada' }
  if (/salida/.test(c)) return { tono: 'info', icono: 'salida' }
  if (/finaliz|aprobad/.test(c)) return { tono: 'exito', icono: 'check' }
  if (/pendient|encurso|abierta|activa|dentro|periodic/.test(c) || x.formato === 'duracion') return { tono: 'aviso', icono: 'reloj' }
  if (/sede|ubicacion/.test(c)) return { tono: 'info', icono: 'sede' }
  if (/unidad/.test(c)) return { tono: 'info', icono: 'organizacion' }
  if (/vehicul/.test(c)) return { tono: 'info', icono: 'vehiculos' }
  return { tono: 'lila', icono: 'personas' }
}

function leerFiltros(params: URLSearchParams): FiltrosReporte {
  const filtros: FiltrosReporte = {}
  for (const clave of CLAVES_FILTRO) {
    const valor = params.get(clave)
    if (valor) filtros[clave] = valor
  }
  return filtros
}

const limpiarVacios = (f: FiltrosReporte): FiltrosReporte =>
  Object.fromEntries(Object.entries(f).filter(([, v]) => v !== undefined && String(v).trim() !== '').map(([k, v]) => [k, String(v).trim()]))
const mismos = (a: FiltrosReporte, b: FiltrosReporte) => JSON.stringify(limpiarVacios(a)) === JSON.stringify(limpiarVacios(b))

/**
 * Vista genérica: la configuración (columnas, filtros, indicadores, gráfico) llega del servidor, así un solo componente
 * atiende los diez reportes. Los filtros aplicados, la página y el orden viven en la URL: se conservan al exportar, al
 * recargar y al volver atrás, y Excel/PDF reciben exactamente los mismos.
 */
export function ReporteVista() {
  const { codigo = '' } = useParams()
  const [params, setParams] = useSearchParams()
  const aplicados = useMemo(() => leerFiltros(params), [params])
  const [borrador, setBorrador] = useState<FiltrosReporte>(aplicados)
  const [errorExportacion, setErrorExportacion] = useState<unknown>(null)
  const { avisar, aviso } = useAviso()
  const pagina = Math.max(1, Number(params.get('pagina')) || 1)
  const tamano = TAMANOS.includes(params.get('tamano') ?? '') ? Number(params.get('tamano')) : 25
  const orden = params.get('orden') ?? undefined
  const direccion = params.get('direccion') === 'asc' ? 'asc' : params.get('direccion') === 'desc' ? 'desc' : undefined
  const organizacion = leerOrganizacionActiva()

  const catalogo = useCatalogo()
  const definicion = catalogo.data?.find((r) => r.codigo === codigo)
  const opciones = useQuery({ queryKey: ['reportes', 'opciones', codigo, organizacion], queryFn: () => consultarOpcionesReporte(codigo), enabled: Boolean(definicion), staleTime: 60_000 })
  const consulta: ConsultaReporte = { ...aplicados, pagina, tamano, orden, direccion }
  const resultado = useQuery({
    queryKey: ['reportes', 'resultado', codigo, organizacion, consulta],
    queryFn: () => consultarReporte(codigo, consulta),
    enabled: Boolean(definicion),
    placeholderData: keepPreviousData,
  })

  const actualizar = (cambios: Record<string, string | undefined>) => {
    const siguiente = new URLSearchParams(params)
    for (const [clave, valor] of Object.entries(cambios)) {
      if (valor === undefined || valor === '') siguiente.delete(clave)
      else siguiente.set(clave, valor)
    }
    setParams(siguiente, { replace: false })
  }
  const consultar = () => {
    const filtros = limpiarVacios(borrador)
    actualizar({ ...Object.fromEntries(CLAVES_FILTRO.map((c) => [c, filtros[c]])), pagina: undefined })
    setErrorExportacion(null)
    if (mismos(filtros, aplicados)) void resultado.refetch()
  }
  const limpiar = () => {
    setBorrador({})
    setErrorExportacion(null)
    setParams(new URLSearchParams(), { replace: false })
  }
  const ordenar = (clave: string) => {
    const actual = resultado.data?.orden === clave ? resultado.data.direccion : undefined
    actualizar({ orden: clave, direccion: actual === 'desc' ? 'asc' : 'desc', pagina: undefined })
  }
  const exportar = async (formato: 'excel' | 'pdf') => {
    setErrorExportacion(null)
    try {
      await exportarReporte(codigo, formato, aplicados, { orden: resultado.data?.orden ?? undefined, direccion: resultado.data?.direccion })
      avisar(`${formato === 'pdf' ? 'PDF' : 'Excel'} generado con ${resultado.data?.total.toLocaleString('es-CO')} registros.`)
    } catch (error) {
      setErrorExportacion(error)
    }
  }

  if (catalogo.isLoading) return <div className="ad rp"><div className="ad-cargando" aria-busy="true" aria-label="Cargando"><div /><div /><div /></div></div>
  if (!definicion) {
    return (
      <div className="ad rp">
        <Cabecera titulo="Reporte no disponible" migas="Gestión" icono="reportes" descripcion="" />
        <section className="ad-tarjeta">
          {catalogo.error
            ? <EstadoConsulta loading={false} error={catalogo.error} empty={false} vacio="" />
            : <Estado tipo="permiso" texto="El reporte no existe o tu perfil no tiene acceso a la información que contiene." />}
          <Link to="/reportes" className="ad-boton-sec rp-volver"><Icono nombre="colapsar" /> Volver a reportes</Link>
        </section>
      </div>
    )
  }

  const datos = resultado.data
  const paginas = datos ? Math.max(1, Math.ceil(datos.total / datos.tamano)) : 1
  const errorConsulta = resultado.error instanceof ApiError && resultado.error.status === 400 ? null : resultado.error

  return (
    <div className="ad rp">
      <Cabecera titulo={definicion.nombre} migas="Gestión · Reportes" icono={ICONOS[definicion.icono] ?? 'reportes'} descripcion={definicion.descripcion}
        accion={(
          <div className="rp-cabecera-acciones">
            <Link to="/reportes" className="rp-volver-hero"><Icono nombre="colapsar" /> Reportes</Link>
            <BotonesExportacion total={datos?.total ?? 0} maximoExcel={opciones.data?.maximoFilasExcel ?? 0} maximoPdf={opciones.data?.maximoFilasPdf ?? 0}
              deshabilitado={!datos || resultado.isFetching} onExportar={exportar} />
          </div>
        )} />

      <section className="ad-tarjeta rp-filtros" aria-label="Filtros">
        {opciones.isLoading && <div className="ad-cargando" aria-busy="true" aria-label="Cargando filtros"><div /></div>}
        {opciones.error && <EstadoConsulta loading={false} error={opciones.error} empty={false} vacio="" />}
        {opciones.data && (
          <PanelFiltros opciones={opciones.data} borrador={borrador} cargando={resultado.isFetching} pendiente={!mismos(borrador, aplicados)}
            onCambiar={(cambios) => setBorrador((b) => ({ ...b, ...cambios }))} onConsultar={consultar} onLimpiar={limpiar} />
        )}
        {resultado.error instanceof ApiError && resultado.error.status === 400 && (
          <p className="ad-mensaje" role="alert">{mensajeError(resultado.error, 'Revisa los filtros.')}</p>
        )}
        {errorExportacion !== null && (
          <p className="ad-mensaje" role="alert">{mensajeError(errorExportacion, 'No se pudo generar el archivo. Inténtalo de nuevo.')}</p>
        )}
        {aviso}
      </section>

      {datos && datos.indicadores.length > 0 && (
        <div className="rp-kpis" role="group" aria-label={`Indicadores de ${definicion.nombre.toLowerCase()}`}>
          {datos.indicadores.map((x, i) => {
            const estilo = estiloIndicador(x, i === 0 ? (ICONOS[definicion.icono] ?? 'reportes') : undefined)
            return (
              <div key={x.clave} className="rp-kpi" data-tono={estilo.tono}>
                <span className="rp-kpi-icono" aria-hidden="true"><Icono nombre={estilo.icono} /></span>
                <span className="rp-kpi-texto">
                  <span>{x.etiqueta}</span>
                  <strong>{formatearIndicador(x.valor, x.formato)}</strong>
                </span>
              </div>
            )
          })}
        </div>
      )}

      {datos?.grafico && datos.grafico.categorias.length > 0 && (
        <section className="ad-tarjeta" aria-label="Gráfico comparativo"><GraficoBarras grafico={datos.grafico} /></section>
      )}

      <section className="ad-tarjeta rp-resultados" aria-label="Resultados" aria-busy={resultado.isFetching || undefined}>
        <div className="rp-resultados-cabecera">
          <h2>Resultados {datos && <span className="ad-tab-conteo">{datos.total.toLocaleString('es-CO')}</span>}</h2>
          <div className="rp-tamano">
            <Selector etiqueta="Registros por página" valor={String(tamano)} onChange={(v) => actualizar({ tamano: v, pagina: undefined })}
              opciones={TAMANOS.map((t) => ({ valor: t, texto: `${t} por página` }))} />
          </div>
        </div>
        {datos?.nota && <p className="rp-nota"><Icono nombre="info" /> {datos.nota}</p>}
        <EstadoConsulta loading={resultado.isLoading} error={errorConsulta} empty={Boolean(datos) && datos!.total === 0}
          vacio={Object.keys(aplicados).length > 0 ? 'No hay registros para los filtros aplicados.' : 'Aún no hay registros para este reporte.'} />
        {datos && datos.total > 0 && (
          <>
            <TablaReporte resultado={datos} onOrdenar={ordenar} />
            {paginas > 1 && (
              <Paginacion total={datos.total} pagina={datos.pagina} paginas={paginas} unidad={['registro', 'registros']} etiqueta="Paginación del reporte"
                onCambiar={(p) => actualizar({ pagina: String(p) })} />
            )}
          </>
        )}
      </section>
    </div>
  )
}
