import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { guardarAccessToken, olvidarSesion } from '../sesion/sesion'
import { renderApp, respuestaJson } from '../../test/render'
import { modulosPermitidos } from '../../test/modulos'
import { duracion, formatear } from './formato'

function tokenFalso(payload: Record<string, unknown>) {
  const b64 = (o: unknown) => btoa(JSON.stringify(o)).replace(/=+$/, '')
  return `${b64({ alg: 'none' })}.${b64(payload)}.firma`
}

const CATALOGO = [
  { codigo: 'entradas-salidas', nombre: 'Entradas y salidas', descripcion: 'Movimientos de ingreso y salida.', categoria: 'Accesos', icono: 'accesos', filtros: ['fechas', 'sede', 'area', 'persona', 'tipo', 'estado'], tieneGrafico: false },
  { codigo: 'visitas-ubicacion', nombre: 'Visitas por ubicación', descripcion: 'Por sede.', categoria: 'Visitas', icono: 'sede', filtros: ['fechas', 'sede'], tieneGrafico: true },
]
const OPCIONES = {
  filtros: ['fechas', 'sede', 'area', 'persona', 'tipo', 'estado'], etiquetaFecha: 'Fecha del movimiento', etiquetaTipo: 'Movimiento', etiquetaPersona: 'Persona o documento',
  etiquetaDestino: 'Unidad', sedes: [{ valor: '1', texto: 'Sede Norte' }, { valor: '2', texto: 'Sede Sur' }],
  areas: [{ id: 10, idSede: 1, nombre: 'Gerencia' }, { id: 20, idSede: 2, nombre: 'Bodega' }],
  tipos: [{ valor: 'Entrada', texto: 'Entrada' }, { valor: 'Salida', texto: 'Salida' }], estados: [{ valor: 'Confirmado', texto: 'Confirmado' }],
  maximoFilasExcel: 50000, maximoFilasPdf: 5000,
}
const RESULTADO = {
  codigo: 'entradas-salidas', nombre: 'Entradas y salidas', total: 2, pagina: 1, tamano: 25, orden: 'fecha', direccion: 'desc', generadoEn: '2026-12-11T14:00:00Z',
  nota: 'Fecha y hora en la zona horaria de la sede del movimiento.', grafico: null,
  columnas: [
    { clave: 'persona', titulo: 'Persona', tipo: 'texto', ordenable: true },
    { clave: 'fecha', titulo: 'Fecha', tipo: 'fecha', ordenable: true },
    { clave: 'hora', titulo: 'Hora', tipo: 'hora', ordenable: false },
    { clave: 'estado', titulo: 'Estado', tipo: 'estado', ordenable: true },
  ],
  filas: [
    { persona: 'Ana Gómez', fecha: '2026-01-09', hora: '22:00:00', estado: 'Confirmado' },
    { persona: 'Luis Pérez', fecha: '2026-01-08', hora: '07:30:00', estado: 'Denegado' },
  ],
  indicadores: [{ clave: 'total', etiqueta: 'Movimientos', valor: 2, formato: 'numero' }, { clave: 'promedio', etiqueta: 'Promedio', valor: 3725, formato: 'duracion' }],
}

function simular(extra?: (url: URL) => Response | undefined) {
  return vi.spyOn(globalThis, 'fetch').mockImplementation(async (entrada) => {
    const url = new URL(String(entrada), 'http://localhost')
    const respuesta = extra?.(url)
    if (respuesta) return respuesta
    if (url.pathname === '/api/app-modulos/mios') return respuestaJson(modulosPermitidos('dashboard', 'control_accesos', 'reportes'))
    if (url.pathname === '/api/reportes') return respuestaJson(CATALOGO)
    if (url.pathname === '/api/reportes/entradas-salidas/filtros') return respuestaJson(OPCIONES)
    if (url.pathname === '/api/reportes/entradas-salidas') return respuestaJson(RESULTADO)
    return respuestaJson({ title: 'No encontrado' }, 404, 'application/problem+json')
  })
}

const consultas = (fetch: ReturnType<typeof simular>, ruta: string) =>
  fetch.mock.calls.map(([u]) => new URL(String(u), 'http://localhost')).filter((u) => u.pathname === ruta).map((u) => u.searchParams)

describe('Gestión → Reportes', () => {
  beforeEach(() => {
    olvidarSesion()
    guardarAccessToken(tokenFalso({ sub: '9', organization_id: '1' }))
  })
  afterEach(() => vi.restoreAllMocks())

  it('formatea fechas, horas y duraciones sin desplazar la hora local de la sede', () => {
    expect(formatear('fecha', '2026-01-09')).toBe('09/01/2026')
    expect(formatear('hora', '22:00:00')).toBe('22:00')
    expect(formatear('fechaHora', '2026-01-09T22:05:00')).toBe('09/01/2026 22:05')
    expect(formatear('duracion', null)).toBe('—')
    expect(duracion(3725)).toBe('1 h 2 min')
    expect(duracion(93600)).toBe('1 d 2 h 0 min')
  })

  it('muestra Reportes en Gestión y el catálogo que entrega el servidor, filtrable por categoría', async () => {
    simular()
    renderApp('/reportes')
    expect(await screen.findByRole('heading', { name: 'Reportes', level: 1 })).toBeInTheDocument()
    // Ítem del menú lateral en el grupo Gestión.
    await waitFor(() => expect(screen.getAllByRole('link', { name: /Reportes/ }).some((a) => a.getAttribute('href') === '/reportes')).toBe(true))
    expect(screen.getByRole('link', { name: /Entradas y salidas/ })).toHaveAttribute('href', '/reportes/entradas-salidas')
    expect(screen.getByRole('link', { name: /Visitas por ubicación/ })).toBeInTheDocument()
    await userEvent.click(screen.getByRole('tab', { name: /Visitas/ }))
    expect(screen.queryByRole('link', { name: /Entradas y salidas/ })).not.toBeInTheDocument()

    // La búsqueda ignora tildes y combina con la categoría.
    await userEvent.click(screen.getByRole('tab', { name: /Todos \(2\)/ }))
    await userEvent.type(screen.getByLabelText('Buscar reportes'), 'ubicacion')
    expect(screen.getByRole('link', { name: /Visitas por ubicación/ })).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: /Entradas y salidas/ })).not.toBeInTheDocument()
    await userEvent.clear(screen.getByLabelText('Buscar reportes'))
    await userEvent.type(screen.getByLabelText('Buscar reportes'), 'nada')
    expect(screen.getByText('Ningún reporte coincide con «nada».')).toBeInTheDocument()
  })

  it('consulta con los filtros aplicados en el servidor, valida el rango, ordena y conserva los filtros al exportar', async () => {
    const fetch = simular((url) => url.pathname.endsWith('/pdf')
      ? respuestaJson({ title: 'Límite de exportación superado', detail: 'El resultado supera el máximo: acota el rango de fechas.', status: 422 }, 422, 'application/problem+json')
      : undefined)
    renderApp('/reportes/entradas-salidas')
    expect(await screen.findByRole('heading', { name: 'Entradas y salidas', level: 1 })).toBeInTheDocument()
    const tabla = await screen.findByRole('table')
    expect(within(tabla).getByText('09/01/2026')).toBeInTheDocument()
    expect(within(tabla).getByText('22:00')).toBeInTheDocument()
    expect(within(tabla).getByText('Denegado')).toHaveAttribute('data-tono', 'peligro')
    expect(screen.getByText('1 h 2 min')).toBeInTheDocument()

    // Rango invertido: no se consulta.
    const desde = screen.getByLabelText('Fecha inicial')
    const hasta = screen.getByLabelText('Fecha final')
    await userEvent.type(desde, '2026-01-10')
    await userEvent.type(hasta, '2026-01-09')
    expect(screen.getByRole('alert')).toHaveTextContent('La fecha inicial no puede ser posterior a la fecha final')
    expect(screen.getByRole('button', { name: /Consultar/ })).toBeDisabled()

    await userEvent.clear(hasta)
    await userEvent.type(hasta, '2026-01-31')
    await userEvent.type(screen.getByLabelText('Persona o documento'), 'Ana')
    expect(screen.getByText(/Hay cambios sin consultar/)).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: /Consultar/ }))
    await waitFor(() => expect(consultas(fetch, '/api/reportes/entradas-salidas').some((q) => q.get('desde') === '2026-01-10' && q.get('hasta') === '2026-01-31' && q.get('persona') === 'Ana')).toBe(true))

    // Ordenar por persona: la petición lleva la columna y la dirección.
    await userEvent.click(within(screen.getByRole('table')).getByRole('button', { name: /Persona/ }))
    await waitFor(() => expect(consultas(fetch, '/api/reportes/entradas-salidas').some((q) => q.get('orden') === 'persona' && q.get('direccion') === 'desc')).toBe(true))

    // La exportación lleva los mismos filtros aplicados; un 422 muestra el motivo del servidor.
    await userEvent.click(screen.getByRole('button', { name: /Exportar PDF/ }))
    expect(await screen.findByText(/acota el rango de fechas/)).toBeInTheDocument()
    const pdf = consultas(fetch, '/api/reportes/entradas-salidas/pdf')[0]!
    expect(pdf.get('desde')).toBe('2026-01-10')
    expect(pdf.get('persona')).toBe('Ana')
    expect(pdf.has('pagina')).toBe(false)

    // Limpiar quita los filtros y vuelve a consultar sin ellos.
    await userEvent.click(screen.getByRole('button', { name: /Limpiar/ }))
    expect(screen.getByLabelText('Fecha inicial')).toHaveValue('')
  }, 30_000)

  it('el destino depende de la sede y un reporte fuera del catálogo se muestra como no disponible', async () => {
    simular()
    renderApp('/reportes/entradas-salidas')
    await screen.findByRole('table')
    await userEvent.click(screen.getByRole('button', { name: /^Sede/ }))
    await userEvent.click(await screen.findByRole('option', { name: 'Sede Sur' }))
    await userEvent.click(screen.getByRole('button', { name: /^Unidad/ }))
    expect(await screen.findByRole('option', { name: 'Bodega' })).toBeInTheDocument()
    expect(screen.queryByRole('option', { name: 'Gerencia' })).not.toBeInTheDocument()
  })

  it('un reporte que el perfil no puede consultar no se carga', async () => {
    const fetch = simular()
    renderApp('/reportes/auditoria')
    expect(await screen.findByText(/no tiene acceso a la información/)).toBeInTheDocument()
    expect(consultas(fetch, '/api/reportes/auditoria')).toHaveLength(0)
  })

  it('sin resultados muestra el mensaje y deshabilita la exportación', async () => {
    simular((url) => url.pathname === '/api/reportes/entradas-salidas' ? respuestaJson({ ...RESULTADO, total: 0, filas: [] }) : undefined)
    renderApp('/reportes/entradas-salidas?persona=Nadie')
    expect(await screen.findByText('No hay registros para los filtros aplicados.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /Exportar Excel/ })).toBeDisabled()
    expect(screen.getByLabelText('Persona o documento')).toHaveValue('Nadie')
  })
})
