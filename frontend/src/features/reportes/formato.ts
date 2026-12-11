import type { FiltrosReporte, TipoColumna, ValorCelda } from './apiReportes'

const numero = new Intl.NumberFormat('es-CO')

/** Duración legible (mismo formato que los archivos exportados): «45 s», «1 h 2 min», «1 d 2 h 0 min». */
export function duracion(segundos: number): string {
  if (segundos < 60) return `${Math.max(0, Math.round(segundos))} s`
  const minutosTotales = Math.floor(segundos / 60)
  const horas = Math.floor(minutosTotales / 60)
  const minutos = minutosTotales % 60
  if (horas >= 24) return `${Math.floor(horas / 24)} d ${horas % 24} h ${minutos} min`
  return horas > 0 ? `${horas} h ${minutos} min` : `${minutos} min`
}

/**
 * Valor de una celda como texto. Las fechas y horas ya vienen en la hora local de la sede (sin zona): se formatean sin
 * convertir para no desplazarlas a la zona del navegador.
 */
export function formatear(tipo: TipoColumna, valor: ValorCelda): string {
  if (valor === null || valor === undefined || valor === '') return '—'
  const texto = String(valor)
  switch (tipo) {
    case 'fecha': {
      const [a, m, d] = texto.slice(0, 10).split('-')
      return a && m && d ? `${d}/${m}/${a}` : texto
    }
    case 'hora':
      return texto.slice(0, 5)
    case 'fechaHora': {
      const [fecha, hora = ''] = texto.split('T')
      return `${formatear('fecha', fecha ?? '')} ${hora.slice(0, 5)}`.trim()
    }
    case 'duracion':
      return duracion(Number(valor))
    case 'numero':
      return typeof valor === 'number' ? numero.format(valor) : texto
    default:
      return texto
  }
}

export function formatearIndicador(valor: number | null, formato: 'numero' | 'duracion'): string {
  if (valor === null) return 'Sin datos'
  return formato === 'duracion' ? duracion(valor) : numero.format(valor)
}

const TONOS: Record<string, 'activo' | 'aviso' | 'peligro' | 'inactivo' | 'otro'> = {
  Confirmado: 'activo', Finalizada: 'activo', Aprobada: 'activo', Vigente: 'activo', Exitoso: 'activo', 'Con salida': 'activo', 'Salida registrada': 'inactivo',
  'En curso': 'aviso', Pendiente: 'aviso', Programada: 'aviso', Autorizada: 'aviso', Dentro: 'otro', Entrada: 'otro', Salida: 'inactivo',
  Denegado: 'peligro', Rechazada: 'peligro', Revocada: 'peligro', Vencida: 'peligro', 'Aprobada · vencida': 'peligro', Consumida: 'inactivo',
  Fallido: 'peligro', Denegada: 'peligro', Alerta: 'aviso', Cancelada: 'inactivo', Agotada: 'inactivo',
}

/** Tono de la etiqueta de estado (la etiqueta siempre lleva el texto: el color no es la única señal). */
export const tonoEstado = (texto: string) => TONOS[texto] ?? 'otro'

/** Fecha local AAAA-MM-DD (para los atajos de rango). */
export function isoLocal(fecha: Date): string {
  const mes = String(fecha.getMonth() + 1).padStart(2, '0')
  const dia = String(fecha.getDate()).padStart(2, '0')
  return `${fecha.getFullYear()}-${mes}-${dia}`
}

export const rangoInvalido = (f: FiltrosReporte) => Boolean(f.desde && f.hasta && f.desde > f.hasta)
