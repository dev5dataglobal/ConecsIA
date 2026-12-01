import { apiFetch } from '../../shared/api/http'

const baseUrl: string = import.meta.env.VITE_API_BASE_URL ?? ''

export type EstadoCarnet = 'ACTIVO' | 'INACTIVO'
export type MotivoCarnet = 'Vencido' | 'AunNoInicia' | 'FueraDeHorario' | 'Revocado' | 'TokenInvalido' | 'Agotado'

export interface MarcaCarnet { nombreComercial: string; colorPrimario: string; colorSecundario: string; tieneLogo: boolean; piePagina: string | null }
export interface FranjaCarnet { diaSemana: number; dia: string; horaInicio: string; horaFin: string }
export interface VigenciaCarnet { modalidad: string; desde: string; hasta: string | null; horaInicio: string | null; horaFin: string | null; franjas: FranjaCarnet[] }

/** Carnet digital: nunca trae documento completo, teléfono ni correo. */
export interface Carnet {
  estado: EstadoCarnet
  motivo: MotivoCarnet | null
  motivoTexto: string | null
  consultadoEn: string
  zonaHoraria: string | null
  consultadoLocal: string | null
  marca: MarcaCarnet
  nombre: string | null
  tipoPersona: string | null
  documentoEnmascarado: string | null
  organizacion: string | null
  sede: string | null
  etiquetaDestino: string | null
  destino: string | null
  autorizador: string | null
  tieneFoto: boolean
  vigencia: VigenciaCarnet | null
}

export interface MovimientoResumen { idMovimiento: number; tipoMovimiento: string; resultado: string; puntoAcceso: string | null; ocurridoEn: string }
export interface ValidacionQr { carnet: Carnet; idAutorizacion: number | null; idSede: number | null; idPermanenciaAbierta: number | null; ultimosMovimientos: MovimientoResumen[] }

/** Extrae el token de lo que lee el escáner: la URL completa del QR o el token suelto. */
export function extraerToken(lectura: string): string {
  const texto = lectura.trim()
  const marca = '/acceso/v/'
  const i = texto.indexOf(marca)
  const crudo = i >= 0 ? texto.slice(i + marca.length) : texto
  return crudo.split(/[?#\s]/)[0] ?? ''
}

/** Lectura pública del carnet: no envía credenciales ni cookies (la persona no tiene sesión). */
export async function consultarCarnetPublico(token: string): Promise<Carnet> {
  const respuesta = await fetch(`${baseUrl}/api/publico/carnet/${encodeURIComponent(token)}`, {
    credentials: 'omit', cache: 'no-store', headers: { Accept: 'application/json' },
  })
  if (!respuesta.ok) throw new Error(respuesta.status === 429 ? 'Demasiadas consultas. Espera un momento e inténtalo de nuevo.' : 'No se pudo consultar el carnet.')
  return (await respuesta.json()) as Carnet
}

export const urlLogoCarnet = (token: string) => `${baseUrl}/api/publico/carnet/${encodeURIComponent(token)}/logo`
export const urlFotoCarnet = (token: string) => `${baseUrl}/api/publico/carnet/${encodeURIComponent(token)}/foto`

/** Validación operativa (portería): autenticada, deja el escaneo en auditoría y no registra la entrada. */
export const validarQr = (token: string, idPuntoAcceso: number | null) =>
  apiFetch<ValidacionQr>('/api/accesos/validar-qr', { method: 'POST', body: JSON.stringify({ token, idPuntoAcceso }) })

// ---------- Marca de la organización ----------

export interface MarcaOrganizacion {
  nombreComercial: string | null
  colorPrimario: string
  colorSecundario: string
  remitenteNombre: string | null
  remitenteCorreo: string | null
  piePagina: string | null
  textoBienvenida: string | null
  textoInstrucciones: string | null
  idioma: string
  terminologiaDestino: string
  notificarCambios: 'Ninguno' | 'Reenviar'
  tieneLogo: boolean
  personalizada: boolean
}
export interface VistaPreviaMarca { asunto: string; correoHtml: string; carnet: Carnet; logoDataUri: string | null }

export const consultarMarca = () => apiFetch<MarcaOrganizacion>('/api/administracion/marca')
export const guardarMarca = (data: MarcaOrganizacion) => apiFetch<MarcaOrganizacion>('/api/administracion/marca', { method: 'PUT', body: JSON.stringify(data) })
export const vistaPreviaMarca = (data: MarcaOrganizacion) => apiFetch<VistaPreviaMarca>('/api/administracion/marca/vista-previa', { method: 'POST', body: JSON.stringify(data) })

// ---------- Correo de acceso ----------

export interface NotificacionAcceso { idNotificacionAcceso: number; tipo: string; estado: 'Pendiente' | 'Enviado' | 'Fallido'; destino: string | null; intentos: number; ultimoError: string | null; creadoEn: string; enviadoEn: string | null }
export const consultarNotificacionesAcceso = (id: number) => apiFetch<NotificacionAcceso[]>(`/api/accesos/${id}/notificaciones`)
export const reenviarCorreoAcceso = (id: number) => apiFetch<NotificacionAcceso>(`/api/accesos/${id}/reenviar-correo`, { method: 'POST' })
