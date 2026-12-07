import { apiFetch } from '../../shared/api/http'

/*
 * Módulos Vehículos y Dispositivos. Las solicitudes de acceso son las mismas autorizaciones de objeto que muestra Control de
 * accesos (un solo mecanismo en el servidor): por eso las consultas cuelgan de la clave ['accesos', …] y cualquier cambio
 * hecho en Control de accesos refresca estas pantallas, y viceversa.
 */

export type ModuloObjeto = 'vehiculos' | 'dispositivos'
export type EstadoSolicitud = 'Pendiente' | 'Aprobada' | 'Rechazada' | 'Revocada'
export type EstadoObjeto = EstadoSolicitud | 'SinSolicitud'
export type AccionSolicitud = 'aprobar' | 'rechazar' | 'revocar'

export interface ObjetoGestion {
  tipoObjeto: 'Vehiculo' | 'Dispositivo'
  idObjeto: number
  idPersona: number
  persona: string
  documentoPersona: string
  personaActiva: boolean
  activo: boolean
  placa: string | null
  tipoVehiculo: string | null
  relacion: string | null
  idTipoDispositivo: number | null
  tipoDispositivo: string | null
  codigoIdentificador: string | null
  serial: string | null
  descripcion: string | null
  marca: string | null
  modelo: string | null
  color: string | null
  estado: EstadoObjeto
  vencida: boolean
  idAutorizacionObjeto: number | null
  idAutorizacion: number | null
  estadoRegistro: string | null
  sede: string | null
  area: string | null
  solicitadoEn: string | null
  decididoEn: string | null
  motivoDecision: string | null
  solicitudes: number
  dentro: boolean
}

export interface PaginaObjetos {
  registros: ObjetoGestion[]
  total: number
  pagina: number
  tamano: number
  porEstado: Partial<Record<EstadoObjeto, number>>
}

export interface TransicionSolicitud { estadoAnterior: string | null; estadoNuevo: string; motivo: string | null; actor: string | null; ocurridoEn: string }

export interface SolicitudObjeto {
  idAutorizacionObjeto: number
  tipoObjeto: 'Vehiculo' | 'Dispositivo'
  idObjeto: number
  objeto: string | null
  idPersona: number
  persona: string
  documentoPersona: string
  estado: EstadoSolicitud
  vencida: boolean
  idAutorizacion: number | null
  estadoRegistro: string | null
  categoria: string | null
  sede: string
  area: string | null
  encargado: string | null
  fechaInicio: string
  fechaFin: string | null
  motivo: string | null
  motivoDecision: string | null
  solicitadoPor: string | null
  solicitadoEn: string
  decididoPor: string | null
  decididoEn: string | null
  idAutorizacionObjetoAnterior: number | null
  reenviadaComo: number | null
  transiciones: TransicionSolicitud[]
}

export interface RegistroDisponible {
  idAutorizacion: number
  estado: string
  categoria: string | null
  modalidad: string
  sede: string
  area: string
  encargado: string | null
  fechaInicio: string
  fechaFin: string | null
}

export interface FiltrosObjetos { buscar?: string; estado?: string; incluirInactivos?: boolean; pagina?: number; tamano?: number }

/** Identifica el objeto en las rutas: un vehículo puede estar asociado a varias personas, un dispositivo tiene un responsable. */
export interface RefObjeto { idObjeto: number; idPersona: number }

const json = (method: string, body: unknown): RequestInit => ({ method, body: JSON.stringify(body) })
const consulta = (params: Record<string, string | number | boolean | undefined>) =>
  new URLSearchParams(Object.entries(params).filter(([, v]) => v !== undefined && v !== '' && v !== false).map(([k, v]) => [k, String(v)])).toString()
const rutaObjeto = (modulo: ModuloObjeto, o: RefObjeto) =>
  modulo === 'vehiculos' ? `/api/vehiculos/${o.idObjeto}/personas/${o.idPersona}` : `/api/dispositivos/${o.idObjeto}`

/** Clave base de las consultas del módulo (bajo ['accesos'] para compartir la invalidación con Control de accesos). */
export const claveObjetos = (modulo: ModuloObjeto) => ['accesos', 'gestion-objetos', modulo] as const

export const consultarObjetos = (modulo: ModuloObjeto, filtros: FiltrosObjetos = {}) =>
  apiFetch<PaginaObjetos>(`/api/${modulo}?${consulta({ ...filtros })}`)
export const consultarSolicitudes = (modulo: ModuloObjeto, o: RefObjeto) => apiFetch<SolicitudObjeto[]>(`${rutaObjeto(modulo, o)}/solicitudes`)
export const consultarRegistrosDisponibles = (modulo: ModuloObjeto, o: RefObjeto) =>
  apiFetch<RegistroDisponible[]>(`${rutaObjeto(modulo, o)}/registros-disponibles`)
export const solicitarAcceso = (modulo: ModuloObjeto, o: RefObjeto, idAutorizacion: number, motivo: string | null) =>
  apiFetch<SolicitudObjeto>(`${rutaObjeto(modulo, o)}/solicitudes`, json('POST', { idAutorizacion, motivo }))
export const decidirSolicitud = (modulo: ModuloObjeto, idSolicitud: number, accion: AccionSolicitud, motivo: string | null) =>
  apiFetch<SolicitudObjeto>(`/api/${modulo}/solicitudes/${idSolicitud}/${accion}`, json('POST', { motivo }))
export const reenviarSolicitud = (modulo: ModuloObjeto, idSolicitud: number, idAutorizacion: number | null, motivo: string | null) =>
  apiFetch<SolicitudObjeto>(`/api/${modulo}/solicitudes/${idSolicitud}/reenviar`, json('POST', { idAutorizacion, motivo }))
