import type { jsPDF as JsPdf } from 'jspdf'
import type { ReporteHistorial } from './apiControlAccesos'

/*
 * Reporte PDF «Historial de Control de Acceso» (ADR-034). Los datos (movimientos filtrados, marca, filtros aplicados e
 * instante de generación) los entrega y audita el servidor; aquí solo se componen. A4 horizontal, encabezado con logo y
 * nombre de la organización en cada página, tabla con encabezado repetido en cada salto de página y «Página X de Y».
 * jsPDF y jspdf-autotable se cargan a demanda para no pesar en el resto de la aplicación.
 */

const TITULO = 'Historial de Control de Acceso'
const MARGEN = 12
const ALTO_ENCABEZADO = 30
const MARCADOR_TOTAL = '{total_paginas}'

type Rgb = [number, number, number]

function rgb(hex: string, respaldo: Rgb = [11, 95, 255]): Rgb {
  const m = /^#?([0-9a-f]{6})$/i.exec(hex.trim())
  if (!m) return respaldo
  const n = Number.parseInt(m[1]!, 16)
  return [(n >> 16) & 255, (n >> 8) & 255, n & 255]
}

/** Fecha y hora en la zona horaria de la sede del movimiento (la del lugar donde ocurrió). */
export function fechaEnSede(iso: string, zona: string) {
  const opciones: Intl.DateTimeFormatOptions = { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit', hour12: false }
  try {
    return new Intl.DateTimeFormat('es-CO', { ...opciones, timeZone: zona }).format(new Date(iso))
  } catch {
    return new Intl.DateTimeFormat('es-CO', opciones).format(new Date(iso))
  }
}

/** Texto seguro para las fuentes estándar del PDF (WinAnsi): se reemplazan los caracteres que no se pueden representar. */
function texto(valor: string | null | undefined) {
  return (valor ?? '').replace(/[–—]/g, '-').replace(/[‘’]/g, "'").replace(/[“”]/g, '"').split('').filter((c) => c.charCodeAt(0) <= 0xff).join('')
}

interface Logo { datos: string; formato: 'PNG' | 'JPEG'; ancho: number; alto: number }

/** PNG y JPEG se insertan tal cual; WebP se convierte a PNG con un canvas del navegador. Si falla, el reporte sale sin logo. */
async function prepararLogo(doc: JsPdf, dataUri: string | null): Promise<Logo | null> {
  if (!dataUri) return null
  try {
    if (/^data:image\/(png|jpe?g);/i.test(dataUri)) {
      const formato = /^data:image\/png;/i.test(dataUri) ? 'PNG' : 'JPEG'
      const p = doc.getImageProperties(dataUri)
      return { datos: dataUri, formato, ancho: p.width, alto: p.height }
    }
    const imagen = await new Promise<HTMLImageElement>((resolver, rechazar) => {
      const img = new Image()
      const espera = setTimeout(() => rechazar(new Error('tiempo agotado')), 4000)
      img.onload = () => { clearTimeout(espera); resolver(img) }
      img.onerror = () => { clearTimeout(espera); rechazar(new Error('logo ilegible')) }
      img.src = dataUri
    })
    const canvas = document.createElement('canvas')
    canvas.width = imagen.naturalWidth
    canvas.height = imagen.naturalHeight
    const contexto = canvas.getContext('2d')
    if (!contexto || !canvas.width || !canvas.height) return null
    contexto.drawImage(imagen, 0, 0)
    return { datos: canvas.toDataURL('image/png'), formato: 'PNG', ancho: canvas.width, alto: canvas.height }
  } catch {
    return null
  }
}

export function nombreArchivoReporte(generadoEn: Date) {
  const dos = (n: number) => String(n).padStart(2, '0')
  return `historial-control-acceso-${generadoEn.getFullYear()}${dos(generadoEn.getMonth() + 1)}${dos(generadoEn.getDate())}-${dos(generadoEn.getHours())}${dos(generadoEn.getMinutes())}.pdf`
}

/** Construye el documento (sin descargarlo); lo usan la descarga y las pruebas. */
export async function construirPdfHistorial(reporte: ReporteHistorial): Promise<JsPdf> {
  const [{ jsPDF }, { autoTable }] = await Promise.all([import('jspdf'), import('jspdf-autotable')])
  const doc = new jsPDF({ orientation: 'landscape', unit: 'mm', format: 'a4', compress: true })
  const ancho = doc.internal.pageSize.getWidth()
  const alto = doc.internal.pageSize.getHeight()
  const primario = rgb(reporte.colorPrimario)
  const logo = await prepararLogo(doc, reporte.logoDataUri)
  const generado = new Date(reporte.generadoEn)
  const generadoTexto = new Intl.DateTimeFormat('es-CO', { dateStyle: 'long', timeStyle: 'short' }).format(generado)

  doc.setProperties({ title: `${TITULO} - ${texto(reporte.organizacion)}`, subject: TITULO, author: texto(reporte.organizacion), creator: 'ConecsIA' })

  function encabezado() {
    let x = MARGEN
    if (logo) {
      // Se conserva la proporción dentro de una caja de 38 × 16 mm.
      const escala = Math.min(38 / logo.ancho, 16 / logo.alto)
      const w = logo.ancho * escala
      const h = logo.alto * escala
      doc.addImage(logo.datos, logo.formato, MARGEN, MARGEN + (16 - h) / 2, w, h, undefined, 'FAST')
      x = MARGEN + w + 5
    }
    doc.setTextColor(15, 23, 42)
    doc.setFont('helvetica', 'bold').setFontSize(13)
    doc.text(texto(reporte.organizacion), x, MARGEN + 6, { maxWidth: ancho / 2 - x })
    doc.setFont('helvetica', 'normal').setFontSize(8).setTextColor(100, 116, 139)
    const datos = [reporte.identificacion ? `NIT / ID: ${reporte.identificacion}` : null, reporte.contacto].filter(Boolean).join('   ')
    if (datos) doc.text(texto(datos), x, MARGEN + 11, { maxWidth: ancho / 2 - x })

    doc.setFont('helvetica', 'bold').setFontSize(14).setTextColor(...primario)
    doc.text(TITULO, ancho - MARGEN, MARGEN + 6, { align: 'right' })
    doc.setFont('helvetica', 'normal').setFontSize(8).setTextColor(100, 116, 139)
    doc.text(texto(`Generado el ${generadoTexto}${reporte.generadoPor ? ` por ${reporte.generadoPor}` : ''}`), ancho - MARGEN, MARGEN + 11, { align: 'right' })

    doc.setDrawColor(...primario).setLineWidth(0.6)
    doc.line(MARGEN, MARGEN + 19, ancho - MARGEN, MARGEN + 19)
  }

  function pie(pagina: number) {
    doc.setDrawColor(226, 232, 240).setLineWidth(0.2)
    doc.line(MARGEN, alto - 10, ancho - MARGEN, alto - 10)
    doc.setFont('helvetica', 'normal').setFontSize(7.5).setTextColor(100, 116, 139)
    doc.text(texto(reporte.piePagina ?? `${reporte.organizacion} - Control de accesos`), MARGEN, alto - 6, { maxWidth: ancho / 2 })
    doc.text(`Página ${pagina} de ${MARCADOR_TOTAL}`, ancho - MARGEN, alto - 6, { align: 'right' })
  }

  // Primera página: filtros aplicados y resumen, debajo del encabezado.
  encabezado()
  let y = MARGEN + ALTO_ENCABEZADO - 4
  doc.setFont('helvetica', 'bold').setFontSize(9).setTextColor(15, 23, 42)
  doc.text('Filtros aplicados', MARGEN, y)
  y += 2
  autoTable(doc, {
    startY: y,
    margin: { left: MARGEN, right: MARGEN },
    theme: 'plain',
    styles: { fontSize: 8, cellPadding: { top: 1, bottom: 1, left: 2, right: 2 }, textColor: [51, 65, 85] },
    columnStyles: { 0: { fontStyle: 'bold', cellWidth: 38, textColor: [100, 116, 139] }, 2: { fontStyle: 'bold', cellWidth: 38, textColor: [100, 116, 139] } },
    body: pares(reporte.filtros.map((f) => [texto(f.etiqueta), texto(f.valor)])),
  })
  const entradas = reporte.registros.filter((r) => r.tipoMovimiento === 'Entrada' && r.resultado !== 'Denegado').length
  const salidas = reporte.registros.filter((r) => r.tipoMovimiento === 'Salida' && r.resultado !== 'Denegado').length
  const denegados = reporte.registros.filter((r) => r.resultado === 'Denegado').length
  y = (doc as JsPdf & { lastAutoTable: { finalY: number } }).lastAutoTable.finalY + 3
  doc.setFillColor(248, 250, 252).setDrawColor(226, 232, 240).roundedRect(MARGEN, y, ancho - 2 * MARGEN, 8, 1.5, 1.5, 'FD')
  doc.setFont('helvetica', 'bold').setFontSize(8.5).setTextColor(15, 23, 42)
  doc.text(`${reporte.total} movimiento${reporte.total === 1 ? '' : 's'}   ·   Entradas: ${entradas}   ·   Salidas: ${salidas}   ·   Intentos denegados: ${denegados}`, MARGEN + 3, y + 5.2)
  y += 12

  autoTable(doc, {
    startY: y,
    margin: { top: MARGEN + ALTO_ENCABEZADO - 6, left: MARGEN, right: MARGEN, bottom: 14 },
    showHead: 'everyPage',
    rowPageBreak: 'avoid',
    head: [['Fecha y hora', 'Movimiento', 'Persona', 'Documento', 'Sede / destino', 'Anfitrión', 'Punto de acceso', 'Operador', 'Vehículo', 'Motivo / observación']],
    body: reporte.registros.length
      ? reporte.registros.map((m) => [
          fechaEnSede(m.ocurridoEn, m.zonaHoraria ?? 'UTC'),
          `${m.tipoMovimiento}${m.resultado === 'Denegado' ? ' denegada' : ''}`,
          texto(m.persona),
          texto(m.documentoPersona),
          texto(m.area ? `${m.sede} / ${m.area}` : m.sede),
          texto(m.anfitrion ?? '-'),
          texto(m.puntoAcceso),
          texto(m.operador ?? '-'),
          texto(m.vehiculos?.length ? m.vehiculos.join(', ') : '-'),
          texto(m.motivo ?? ''),
        ])
      : [[{ content: 'No hay movimientos con los filtros aplicados.', colSpan: 10, styles: { halign: 'center', textColor: [100, 116, 139] } }]],
    styles: { font: 'helvetica', fontSize: 7.5, cellPadding: 1.6, overflow: 'linebreak', valign: 'top', textColor: [30, 41, 59], lineColor: [226, 232, 240], lineWidth: 0.1 },
    headStyles: { fillColor: primario, textColor: [255, 255, 255], fontStyle: 'bold', fontSize: 7.8 },
    alternateRowStyles: { fillColor: [248, 250, 252] },
    columnStyles: {
      0: { cellWidth: 25 }, 1: { cellWidth: 22 }, 2: { cellWidth: 32 }, 3: { cellWidth: 22 }, 4: { cellWidth: 32 },
      5: { cellWidth: 30 }, 6: { cellWidth: 24 }, 7: { cellWidth: 30 }, 8: { cellWidth: 20 }, 9: { cellWidth: 'auto' },
    },
    didParseCell: (celda) => {
      if (celda.section === 'body' && celda.column.index === 1 && String(celda.cell.raw).includes('denegada')) celda.cell.styles.textColor = [162, 31, 56]
    },
    didDrawPage: (datos) => {
      if (datos.pageNumber > 1) encabezado()
    },
  })

  const paginas = doc.getNumberOfPages()
  for (let i = 1; i <= paginas; i++) {
    doc.setPage(i)
    pie(i)
  }
  doc.putTotalPages(MARCADOR_TOTAL)
  return doc
}

/** Genera y descarga el PDF. */
export async function descargarPdfHistorial(reporte: ReporteHistorial) {
  const doc = await construirPdfHistorial(reporte)
  doc.save(nombreArchivoReporte(new Date(reporte.generadoEn)))
}

/** Filtros en dos columnas (etiqueta, valor, etiqueta, valor) para ocupar menos alto. */
function pares(filas: string[][]) {
  const resultado: string[][] = []
  for (let i = 0; i < filas.length; i += 2) resultado.push([...filas[i]!, ...(filas[i + 1] ?? ['', ''])])
  return resultado.length ? resultado : [['Filtros', 'Ninguno', '', '']]
}
