import { describe, expect, it } from 'vitest'
import type { MovimientoHistorial, ReporteHistorial } from './apiControlAccesos'
import { construirPdfHistorial, fechaEnSede, nombreArchivoReporte } from './reporteHistorialPdf'

function movimiento(i: number): MovimientoHistorial {
  return {
    idMovimiento: i, idAutorizacion: 40, idPersona: 11, persona: `Persona ${i} Gómez`, documentoPersona: `10203${i}`, sede: 'Sede Norte', area: 'Gerencia',
    anfitrion: 'gerente@ejemplo.test', puntoAcceso: 'Portería', tipoMovimiento: i % 2 ? 'Entrada' : 'Salida', resultado: i % 7 ? 'Confirmado' : 'Denegado',
    motivo: i % 7 ? null : 'Fuera de horario', operador: 'porteria@ejemplo.test', ocurridoEn: '2026-01-10T03:00:00Z', zonaHoraria: 'America/Bogota', vehiculos: ['ABC123'],
  }
}

const reporte = (registros: MovimientoHistorial[]): ReporteHistorial => ({
  organizacion: 'Conjunto Los Pinos', identificacion: '900123456-7', contacto: 'admin@pinos.test', piePagina: 'Conjunto Los Pinos · Portería', colorPrimario: '#6953DA',
  logoDataUri: null, generadoEn: '2026-12-02T15:30:00Z', generadoPor: 'porteria@ejemplo.test',
  filtros: [{ etiqueta: 'Fecha inicial', valor: '09/01/2026' }, { etiqueta: 'Fecha final', valor: '09/01/2026' }, { etiqueta: 'Placa', valor: 'ABC123' }],
  registros, total: registros.length,
})

/** Contenido (sin comprimir) de cada página tal como lo dibujó jsPDF. */
const paginas = (doc: Awaited<ReturnType<typeof construirPdfHistorial>>) =>
  (doc.internal as unknown as { pages: (string[] | null)[] }).pages.slice(1).map((p) => (p ?? []).join('\n'))

describe('Reporte PDF del historial (ADR-034)', () => {
  it('pagina los movimientos, repite encabezado y títulos de columna y numera «Página X de Y»', async () => {
    const doc = await construirPdfHistorial(reporte(Array.from({ length: 120 }, (_, i) => movimiento(i + 1))))
    const total = doc.getNumberOfPages()
    expect(total).toBeGreaterThan(2)
    const contenido = paginas(doc)
    contenido.forEach((pagina, i) => {
      expect(pagina).toContain('Historial de Control de Acceso')
      expect(pagina).toContain('Conjunto Los Pinos')
      expect(pagina).toContain('Fecha y hora')
      expect(pagina).toContain(`gina ${i + 1} de ${total}`)
    })
    // Filtros aplicados y resumen solo en la primera página.
    expect(contenido[0]).toContain('Filtros aplicados')
    expect(contenido[0]).toContain('ABC123')
    expect(contenido[1]).not.toContain('Filtros aplicados')
  })

  it('sin resultados genera una sola página con el aviso', async () => {
    const doc = await construirPdfHistorial(reporte([]))
    expect(doc.getNumberOfPages()).toBe(1)
    expect(paginas(doc)[0]).toContain('No hay movimientos con los filtros aplicados.')
  })

  it('usa la hora local de la sede y un nombre de archivo con fecha', () => {
    expect(fechaEnSede('2026-01-10T03:00:00Z', 'America/Bogota')).toMatch(/^09\/01\/2026/)
    expect(nombreArchivoReporte(new Date(2026, 11, 2, 9, 5))).toBe('historial-control-acceso-20261202-0905.pdf')
  })
})
