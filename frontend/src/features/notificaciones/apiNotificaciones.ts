import { apiFetch } from '../../shared/api/http'

/** Contratos del motor de alertas y notificaciones (RF-21/RF-22, ADR-038). La lógica y los permisos viven en el backend. */

export type Prioridad = 'Baja' | 'Media' | 'Alta' | 'Critica'
export type EstadoAlerta = 'Nueva' | 'Revisada' | 'Cerrada'

export interface Notificacion {
  idNotificacion: number
  codigoEvento: string
  evento: string
  categoria: string
  prioridad: Prioridad
  titulo: string
  mensaje: string
  enlace: string | null
  idAlerta: number | null
  conteo: number
  esRecordatorio: boolean
  creadoEn: string
  ultimoEventoEn: string
  leidaEn: string | null
}

export interface EventoIncluido {
  idEvento: number
  codigoEvento: string
  evento: string
  ocurridoEn: string
  idAlerta: number | null
  estadoAlerta: EstadoAlerta | null
  descripcion: string | null
  enlace: string
  secuencia: number
}

export interface Alerta {
  idAlerta: number
  idEvento: number | null
  codigoEvento: string
  evento: string
  categoria: string
  prioridad: Prioridad
  titulo: string
  descripcion: string
  estado: EstadoAlerta
  idSede: number | null
  sede: string | null
  entidad: string | null
  idEntidad: string | null
  idAutorizacion: number | null
  enlace: string | null
  generadaEn: string
  revisadaEn: string | null
  revisadaPor: string | null
  cerradaEn: string | null
  cerradaPor: string | null
  version: number
  soyDestinatario: boolean
  leidaPorMi: boolean
  puedeGestionar: boolean
}

export interface EnvioResumen {
  idEnvio: number
  idUsuario: number
  destino: string
  codigoEvento: string
  evento: string
  estado: 'Pendiente' | 'EnProceso' | 'Enviado' | 'Reintentando' | 'Error' | 'Omitido'
  intentos: number
  conteo: number
  esRecordatorio: boolean
  asunto: string | null
  idPlantilla: number | null
  versionPlantilla: number | null
  respuestaProveedor: string | null
  ultimoError: string | null
  creadoEn: string
  programadoPara: string
  enviadoEn: string | null
}

export interface EventoResumen {
  idEvento: number
  codigoEvento: string
  claveDeduplicacion: string
  ocurridoEn: string
  actor: string | null
  estado: string
  procesadoEn: string | null
  resultado: string | null
  destinatarios: number
  recordatorios: number
  entidad: string | null
  idEntidad: string | null
}

export interface AlertaDetalle {
  alerta: Alerta
  seguimiento: { estadoAnterior: string; estadoNuevo: string; actor: string; observacion: string | null; ocurridoEn: string }[]
  destinatarios: { idUsuario: number; usuario: string; notificadoEn: string; leidaEn: string | null; secuencia: number }[]
  correos: EnvioResumen[]
  evento: EventoResumen | null
  estadoRegistro: string | null
}

export interface EventoCatalogo {
  codigo: string
  categoria: string
  nombre: string
  descripcion: string
  obligatorio: boolean
  correoDisponible: boolean
  requiereUmbral: boolean
  admiteRecordatorio: boolean
  variables: string[]
  /** Texto estándar del catálogo: se usa mientras la notificación no tenga plantilla propia. */
  asuntoDefecto: string
  cuerpoDefecto: string
}

export interface ReglasDestinatarios {
  permisos: { modulo: string; accion: string }[]
  responsable: boolean
  solicitante: boolean
  responsablesArea: boolean
  responsableSede: boolean
  usuarios: number[]
}

export interface ConfiguracionEvento {
  evento: EventoCatalogo
  personalizada: boolean
  activo: boolean
  alertaInterna: boolean
  correo: boolean
  prioridad: Prioridad
  reglas: ReglasDestinatarios
  umbralMinutos: number | null
  recordatorioMinutos: number | null
  maximoRecordatorios: number
  agruparMinutos: number
  idPlantilla: number | null
  version: number
}

export interface OpcionesConfiguracion {
  modulos: { codigo: string; nombre: string }[]
  acciones: string[]
  usuarios: { id: number; nombre: string }[]
  prioridades: Prioridad[]
  variables: { nombre: string; descripcion: string; ejemplo: string; sensible: boolean; opcional: boolean; etiqueta: string; grupo: string }[]
  correoConfigurado: boolean
}

export interface Plantilla {
  idPlantilla: number
  nombre: string
  evento: string
  nombreEvento: string
  asunto: string
  cuerpo: string
  activo: boolean
  versionActual: number
  previsualizada: boolean
  actualizadoEn: string
  actualizadoPor: string | null
  eventosQueLaUsan: string[]
  versiones: { version: number; asunto: string; creadoEn: string; creadoPor: string | null }[]
}

export interface VistaPrevia {
  asunto: string
  html: string
  texto: string
  errores: string[]
}

const json = (method: string, data?: unknown): RequestInit => ({ method, body: data === undefined ? undefined : JSON.stringify(data) })
const consulta = (params: Record<string, string | number | boolean | undefined | null>) =>
  new URLSearchParams(Object.entries(params).filter(([, v]) => v !== undefined && v !== null && v !== '').map(([k, v]) => [k, String(v)])).toString()

// Centro de notificaciones (propio)
export const consultarNotificaciones = (params: { soloNoLeidas?: boolean; pagina?: number; tamano?: number } = {}) =>
  apiFetch<{ items: Notificacion[]; total: number; noLeidas: number }>(`/api/notificaciones?${consulta(params)}`)
export const consultarResumenNotificaciones = () => apiFetch<{ noLeidas: number }>('/api/notificaciones/resumen')
export const consultarEventosNotificacion = (id: number) => apiFetch<EventoIncluido[]>(`/api/notificaciones/${id}/eventos`)
export const marcarLeida = (id: number) => apiFetch<void>(`/api/notificaciones/${id}/leer`, json('POST'))
export const marcarTodasLeidas = () => apiFetch<{ marcadas: number }>('/api/notificaciones/leer-todas', json('POST'))

// Alertas
export interface FiltroAlertas {
  estado?: string
  prioridad?: string
  evento?: string
  categoria?: string
  idSede?: string
  desde?: string
  hasta?: string
  buscar?: string
  soloMias?: boolean
  pagina?: number
  tamano?: number
}
export const consultarAlertas = (filtro: FiltroAlertas) =>
  apiFetch<{ items: Alerta[]; total: number; porEstado: Record<string, number>; puedeVerTodas: boolean }>(`/api/alertas?${consulta({ ...filtro })}`)
export const consultarOpcionesAlertas = () =>
  apiFetch<{ eventos: EventoCatalogo[]; sedes: { id: number; nombre: string }[]; prioridades: Prioridad[] }>('/api/alertas/opciones')
export const consultarAlerta = (id: number) => apiFetch<AlertaDetalle>(`/api/alertas/${id}`)
export const transicionarAlerta = (id: number, accion: 'revisar' | 'cerrar', data: { observacion: string | null; version: number }) =>
  apiFetch<Alerta>(`/api/alertas/${id}/${accion}`, json('POST', data))

// Configuración
const BASE = '/api/notificaciones/configuracion'
export const consultarConfiguracionEventos = () => apiFetch<ConfiguracionEvento[]>(`${BASE}/eventos`)
/** Página del catálogo con su configuración, filtrada por categoría (vacía = todas) y con el conteo por categoría. */
export const consultarEventosPagina = (params: { categoria?: string; pagina: number; tamano: number }) =>
  apiFetch<{ items: ConfiguracionEvento[]; total: number; pagina: number; tamano: number; porCategoria: Record<string, number> }>(`${BASE}/eventos/pagina?${consulta(params)}`)
export const consultarOpcionesConfiguracion = () => apiFetch<OpcionesConfiguracion>(`${BASE}/opciones`)
export const guardarConfiguracionEvento = (codigo: string, data: Omit<ConfiguracionEvento, 'evento' | 'personalizada' | 'maximoRecordatorios' | 'agruparMinutos'> & { maximoRecordatorios: number | null; agruparMinutos: number | null }) =>
  apiFetch<ConfiguracionEvento>(`${BASE}/eventos/${encodeURIComponent(codigo)}`, json('PUT', data))
export const restablecerConfiguracionEvento = (codigo: string) => apiFetch<ConfiguracionEvento>(`${BASE}/eventos/${encodeURIComponent(codigo)}/restablecer`, json('POST'))

export const consultarPlantillas = (evento?: string) => apiFetch<Plantilla[]>(`${BASE}/plantillas?${consulta({ evento })}`)
export const consultarPlantilla = (id: number) => apiFetch<Plantilla>(`${BASE}/plantillas/${id}`)
export const crearPlantilla = (data: { nombre: string; evento: string; asunto: string; cuerpo: string }) => apiFetch<Plantilla>(`${BASE}/plantillas`, json('POST', data))
export const editarPlantilla = (id: number, data: { nombre: string; asunto: string; cuerpo: string; version: number }) =>
  apiFetch<Plantilla>(`${BASE}/plantillas/${id}`, json('PUT', data))
export const vistaPreviaBorrador = (data: { evento: string; asunto: string; cuerpo: string }) => apiFetch<VistaPrevia>(`${BASE}/plantillas/vista-previa`, json('POST', data))
export const vistaPreviaPlantilla = (id: number) => apiFetch<VistaPrevia>(`${BASE}/plantillas/${id}/vista-previa`, json('POST'))
export const cambiarEstadoPlantilla = (id: number, activo: boolean) => apiFetch<Plantilla>(`${BASE}/plantillas/${id}/${activo ? 'activar' : 'inactivar'}`, json('POST'))

export const consultarEnvios = (params: { estado?: string; evento?: string; pagina?: number; tamano?: number }) =>
  apiFetch<{ items: EnvioResumen[]; total: number; porEstado: Record<string, number> }>(`${BASE}/envios?${consulta(params)}`)
export const consultarEnvio = (id: number) =>
  apiFetch<{ envio: EnvioResumen; intentos: { intento: number; iniciadoEn: string; finalizadoEn: string; resultado: string; respuestaProveedor: string | null; error: string | null }[]; eventos: EventoIncluido[] }>(`${BASE}/envios/${id}`)
export const reintentarEnvio = (id: number) => apiFetch<EnvioResumen>(`${BASE}/envios/${id}/reintentar`, json('POST'))
export const consultarHistorialEventos = (params: { evento?: string; estado?: string; pagina?: number; tamano?: number }) =>
  apiFetch<{ items: EventoResumen[]; total: number }>(`${BASE}/historial?${consulta(params)}`)

// Presentación
export const TEXTO_PRIORIDAD: Record<Prioridad, string> = { Baja: 'Baja', Media: 'Media', Alta: 'Alta', Critica: 'Crítica' }
export const TONO_PRIORIDAD: Record<Prioridad, 'inactivo' | 'otro' | 'aviso' | 'peligro'> = { Baja: 'inactivo', Media: 'otro', Alta: 'aviso', Critica: 'peligro' }
export const TONO_ESTADO_ALERTA: Record<EstadoAlerta, 'aviso' | 'otro' | 'activo'> = { Nueva: 'aviso', Revisada: 'otro', Cerrada: 'activo' }
export const TEXTO_ESTADO_ENVIO: Record<EnvioResumen['estado'], string> = {
  Pendiente: 'Pendiente', EnProceso: 'En proceso', Enviado: 'Enviado', Reintentando: 'Reintentando', Error: 'Error', Omitido: 'Omitido',
}
export const TONO_ESTADO_ENVIO: Record<EnvioResumen['estado'], 'inactivo' | 'otro' | 'activo' | 'aviso' | 'peligro'> = {
  Pendiente: 'inactivo', EnProceso: 'otro', Enviado: 'activo', Reintentando: 'aviso', Error: 'peligro', Omitido: 'inactivo',
}

export function fechaHora(iso: string | null | undefined) {
  if (!iso) return '—'
  return new Date(iso).toLocaleString('es-CO', { day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit' })
}

/** «hace 5 min», «hace 2 h»… para la campana. */
export function haceCuanto(iso: string, ahora = Date.now()) {
  const minutos = Math.max(0, Math.round((ahora - new Date(iso).getTime()) / 60000))
  if (minutos < 1) return 'ahora'
  if (minutos < 60) return `hace ${minutos} min`
  const horas = Math.round(minutos / 60)
  if (horas < 24) return `hace ${horas} h`
  return `hace ${Math.round(horas / 24)} d`
}
