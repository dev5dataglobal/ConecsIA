import type { MarcaCarnet } from '../carnet/apiCarnet'

/*
 * Invitación pública (RF-12): el visitante consulta y responde con el token de su enlace, sin sesión. Nunca se envían
 * credenciales ni cookies. El servidor decide estado, vigencia y qué acciones caben; aquí solo se presentan.
 */

const baseUrl: string = import.meta.env.VITE_API_BASE_URL ?? ''

export type EstadoInvitacionPublica =
  | 'PendienteEnvio' | 'PendienteConfirmacion' | 'Aceptada' | 'Rechazada' | 'ConInconsistencias' | 'EnCorreccion' | 'Vencida' | 'Cancelada' | 'IngresoRegistrado'

export interface DatoInvitacionPublica { campo: string; etiqueta: string; valor: string }

export interface InvitacionPublica {
  estado: EstadoInvitacionPublica
  estadoTexto: string
  puedeResponder: boolean
  mensaje: string | null
  marca: MarcaCarnet
  organizacion: string
  etiquetaDestino: string
  zonaHoraria: string
  datos: DatoInvitacionPublica[]
  respondidaEn: string | null
  consultadoEn: string
}

export class ErrorInvitacion extends Error {
  readonly status: number
  constructor(status: number, mensaje: string) {
    super(mensaje)
    this.status = status
  }
}

async function solicitar(ruta: string, init: RequestInit = {}): Promise<InvitacionPublica> {
  const respuesta = await fetch(`${baseUrl}/api/publico/invitaciones/${ruta}`, {
    ...init, credentials: 'omit', cache: 'no-store',
    headers: { Accept: 'application/json', ...(init.body ? { 'Content-Type': 'application/json' } : {}) },
  })
  if (respuesta.ok) return (await respuesta.json()) as InvitacionPublica
  const cuerpo = (await respuesta.json().catch(() => null)) as { detail?: string; errors?: Record<string, string[]> } | null
  const validacion = cuerpo?.errors ? Object.values(cuerpo.errors).flat()[0] : undefined
  const mensaje = respuesta.status === 429 ? 'Demasiados intentos. Espera un momento e inténtalo de nuevo.'
    : validacion ?? cuerpo?.detail ?? 'No se pudo completar la solicitud. Inténtalo de nuevo.'
  throw new ErrorInvitacion(respuesta.status, mensaje)
}

const token = (t: string) => encodeURIComponent(t)
export const urlLogoInvitacion = (t: string) => `${baseUrl}/api/publico/invitaciones/${token(t)}/logo`
export const consultarInvitacionPublica = (t: string) => solicitar(token(t))
export const aceptarInvitacion = (t: string) => solicitar(`${token(t)}/aceptar`, { method: 'POST' })
export const rechazarInvitacion = (t: string, motivo: string | null) => solicitar(`${token(t)}/rechazar`, { method: 'POST', body: JSON.stringify({ motivo }) })
export const reportarInconsistencias = (t: string, items: { campo: string; valorCorrecto: string }[], comentario: string | null) =>
  solicitar(`${token(t)}/inconsistencias`, { method: 'POST', body: JSON.stringify({ items, comentario }) })
