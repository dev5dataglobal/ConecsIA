import { useEffect, useState } from 'react'
import { ApiError } from '../../shared/api/problemDetails'
import { mensajeError } from '../administracion/utilidades'
import { DIAS, type EstadoAcceso, type Franja, type RegistroAcceso, type VigenciaAcceso } from './apiControlAccesos'

/** Instante en la zona horaria de la sede (los instantes viajan en UTC). */
export function enSede(iso: string, zona: string, opciones: Intl.DateTimeFormatOptions = { dateStyle: 'medium', timeStyle: 'short' }) {
  try { return new Date(iso).toLocaleString('es-CO', { ...opciones, timeZone: zona }) } catch { return new Date(iso).toLocaleString('es-CO', opciones) }
}
export const fecha = (iso: string) => new Date(`${iso}T00:00:00`).toLocaleDateString('es-CO', { day: '2-digit', month: 'short', year: 'numeric' })
export const instante = (iso: string) => new Date(iso).toLocaleString('es-CO', { dateStyle: 'medium', timeStyle: 'short' })
export const hora = (valor: string | null) => valor?.slice(0, 5) ?? ''
export const hoyIso = () => {
  const d = new Date()
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`
}
export function duracion(segundos: number) {
  const s = Math.max(0, Math.floor(segundos))
  const h = Math.floor(s / 3600)
  const m = Math.floor((s % 3600) / 60)
  return h > 0 ? `${h} h ${m} min` : `${m} min`
}

/** Motivos de una denegación (lista del servidor) o el mensaje general. */
export function motivosError(error: unknown): string[] {
  if (error instanceof ApiError && error.problem.motivos?.length) return error.problem.motivos
  return [mensajeError(error)]
}

export const TEXTO_ESTADO: Record<EstadoAcceso, string> = {
  Pendiente: 'Pendiente', Aprobada: 'Aprobado', Rechazada: 'Rechazado', Cancelada: 'Cancelado', Revocada: 'Revocado', Vencida: 'Vencido', Agotada: 'Agotado',
}
export const TEXTO_VIGENCIA: Record<VigenciaAcceso, string> = {
  Vigente: 'Vigente', Programada: 'Programado', FueraDeHorario: 'Fuera de horario', Vencida: 'Vencido', Consumida: 'Utilizado', NoAplica: '',
}

/** Franjas agrupadas por día: «L 07:00–12:00, 13:00–17:00 · M …». */
export function textoHorario(franjas: Franja[]) {
  return DIAS.filter((d) => franjas.some((f) => f.diaSemana === d.valor))
    .map((d) => `${d.corto} ${franjas.filter((f) => f.diaSemana === d.valor).map((f) => `${hora(f.horaInicio)}–${hora(f.horaFin)}`).join(', ')}`)
    .join(' · ')
}

/** Resumen legible de las condiciones según el tipo de permanencia. */
export function condiciones(a: Pick<RegistroAcceso, 'modalidad' | 'fechaInicio' | 'fechaFin' | 'horaInicio' | 'horaFin' | 'horario' | 'usaHorarioBase'>) {
  const franja = a.horaInicio ? ` · ${hora(a.horaInicio)} a ${hora(a.horaFin)}` : ''
  const horario = a.horario.length ? ` · ${textoHorario(a.horario)}` : a.usaHorarioBase ? ' · horario base (sin definir)' : ''
  switch (a.modalidad) {
    case 'Unica':
    case 'Diaria':
      return `${fecha(a.fechaInicio)}${franja || horario || ' · todo el día'}`
    case 'Temporal':
      return `${fecha(a.fechaInicio)} ${hora(a.horaInicio)} → ${a.fechaFin ? fecha(a.fechaFin) : ''} ${hora(a.horaFin)}`
    case 'Recurrente':
      return `Desde ${fecha(a.fechaInicio)}${a.fechaFin ? ` hasta ${fecha(a.fechaFin)}` : ''}${horario}`
    default:
      return `Desde ${fecha(a.fechaInicio)}, sin fecha final${horario || ' · cualquier hora'}`
  }
}

// ---------- Formato compacto para tablas (2026-12-10) ----------
// La tabla muestra un resumen corto en dos líneas (fechas + horario); el texto completo queda en `title` y en el detalle.

const DIA_CORTO = ['Lun', 'Mar', 'Mié', 'Jue', 'Vie', 'Sáb', 'Dom']
const MES_CORTO = ['ene', 'feb', 'mar', 'abr', 'may', 'jun', 'jul', 'ago', 'sep', 'oct', 'nov', 'dic']
// Fecha ISO (AAAA-MM-DD) sin pasar por Date: no depende de la zona del navegador ni de la variante del locale.
const diaMes = (iso: string) => `${iso.slice(8, 10)} ${MES_CORTO[Number(iso.slice(5, 7)) - 1] ?? ''}`
const anio = (iso: string) => iso.slice(0, 4)

/** «01 dic – 31 dic 2026», «27 oct 2026», «01 dic 2026 – 15 ene 2027» o «Desde 01 dic 2026». */
export function rangoFechas(inicio: string, fin: string | null) {
  if (!fin) return `Desde ${diaMes(inicio)} ${anio(inicio)}`
  if (fin === inicio) return `${diaMes(inicio)} ${anio(inicio)}`
  if (anio(inicio) === anio(fin)) return `${diaMes(inicio)} – ${diaMes(fin)} ${anio(fin)}`
  return `${diaMes(inicio)} ${anio(inicio)} – ${diaMes(fin)} ${anio(fin)}`
}

/** Días consecutivos en rango: [1,2,3,4,5] → «Lun – Vie»; [1,3] → «Lun, Mié». */
function textoDias(dias: number[]) {
  const tramos: number[][] = []
  for (const d of [...dias].sort((x, y) => x - y)) {
    const ultimo = tramos[tramos.length - 1]
    if (ultimo && d === ultimo[ultimo.length - 1]! + 1) ultimo.push(d)
    else tramos.push([d])
  }
  return tramos.map((t) => t.length >= 3 ? `${DIA_CORTO[t[0]! - 1]} – ${DIA_CORTO[t[t.length - 1]! - 1]}` : t.map((d) => DIA_CORTO[d - 1]).join(', ')).join(', ')
}

/** Franjas agrupadas por horas iguales: «Lun – Vie, 07:00 – 17:00»; si hay varios grupos, el primero y «+N». */
export function resumenFranjas(franjas: Franja[]) {
  const porDia = new Map<number, string>()
  for (const d of DIAS) {
    const del = franjas.filter((f) => f.diaSemana === d.valor)
    if (del.length) porDia.set(d.valor, del.map((f) => `${hora(f.horaInicio)} – ${hora(f.horaFin)}`).join(', '))
  }
  const grupos = new Map<string, number[]>()
  for (const [dia, horas] of porDia) grupos.set(horas, [...(grupos.get(horas) ?? []), dia])
  const lista = [...grupos.entries()]
  if (!lista.length) return ''
  const [horas, dias] = lista[0]!
  return `${textoDias(dias)}, ${horas}${lista.length > 1 ? ` +${lista.length - 1}` : ''}`
}

/** Condiciones de un registro en dos piezas cortas para la tabla. `completo` va en el `title`. */
export function condicionesCortas(a: Pick<RegistroAcceso, 'modalidad' | 'fechaInicio' | 'fechaFin' | 'horaInicio' | 'horaFin' | 'horario' | 'usaHorarioBase'>) {
  const unDia = a.modalidad === 'Unica' || a.modalidad === 'Diaria'
  const fechas = rangoFechas(a.fechaInicio, unDia ? a.fechaInicio : a.fechaFin)
  const franjas = a.horario.length ? resumenFranjas(a.horario) : a.usaHorarioBase ? 'Horario base sin definir' : ''
  let horario: string
  if (a.modalidad === 'Temporal') horario = `${hora(a.horaInicio) || '00:00'} → ${hora(a.horaFin) || '23:59'}`
  else if (unDia && a.horaInicio) horario = `${hora(a.horaInicio)} – ${hora(a.horaFin)}`
  else horario = franjas || (unDia ? 'Todo el día' : 'Cualquier hora')
  return { fechas, horario, completo: condiciones(a) }
}

/** Instante actual que se renueva cada `ms` (para mostrar «hace cuánto» sin volver a consultar). */
export function useAhora(ms = 30_000) {
  const [ahora, setAhora] = useState(() => Date.now())
  useEffect(() => {
    const id = window.setInterval(() => setAhora(Date.now()), ms)
    return () => window.clearInterval(id)
  }, [ms])
  return ahora
}
