import type { EscenaSector } from './IlustracionSector'

/**
 * Textos de la página pública (diseño «experiencia espacial», 2026-12-10). Solo describen capacidades
 * presentes en el producto; no se publican cifras, certificaciones, integraciones ni tiempos de
 * respuesta sin respaldo. Pendiente de revisión comercial (wiki: Página pública de presentación).
 */

export const SECCIONES_NAV = [
  { id: 'experiencia', texto: 'Experiencia' },
  { id: 'para-quien', texto: 'Para quién' },
  { id: 'dataglobal', texto: 'Dataglobal' },
] as const

/** Los tres momentos de la narrativa al desplazarse. */
export const MOMENTOS = [
  {
    numero: '01',
    etiqueta: 'Preautorización',
    titulo: 'Menos filas en portería',
    texto:
      'Tus anfitriones envían una invitación con código QR antes de la visita. Al llegar, el operador valida el pase y registra la entrada sin volver a capturar los datos.',
    acento: 'lima',
  },
  {
    numero: '02',
    etiqueta: 'Visibilidad',
    titulo: 'Trazabilidad de cada movimiento',
    texto:
      'Consulta quién está dentro, a qué sede y zona ingresó, desde qué punto de acceso, quién autorizó su ingreso y quién registró cada entrada y salida.',
    acento: 'lila',
  },
  {
    numero: '03',
    etiqueta: 'Escala',
    titulo: 'Varias sedes, una sola base',
    texto:
      'Organizaciones aisladas entre sí, sedes con sus áreas, zonas y puntos de acceso, y roles con permisos configurables para cada equipo.',
    acento: 'azul',
  },
] as const

export type Acento = (typeof MOMENTOS)[number]['acento']

/** Ejemplos de uso (PRD §1): el núcleo es común y se ajusta por configuración. */
export const SECTORES: {
  nombre: string
  ejemplo: string
  flujo: [string, string, string]
  escena: EscenaSector
}[] = [
  {
    nombre: 'Empresas y centros empresariales',
    ejemplo: 'Visitantes, proveedores y contratistas hacia áreas, torres y pisos.',
    flujo: ['Invitación', 'Punto de acceso', 'Piso o área'],
    escena: 'empresas',
  },
  {
    nombre: 'Conjuntos residenciales',
    ejemplo: 'Visitas autorizadas por el residente y registradas en portería.',
    flujo: ['Residente autoriza', 'Portería', 'Historial'],
    escena: 'residencial',
  },
  {
    nombre: 'Universidades e instituciones educativas',
    ejemplo: 'Ingresos por varias sedes y puntos de acceso.',
    flujo: ['Pase QR', 'Varias sedes', 'Quién está dentro'],
    escena: 'educacion',
  },
  {
    nombre: 'Clubes',
    ejemplo: 'Invitados de los miembros con fecha y horario definidos.',
    flujo: ['Invitado', 'Fecha y horario', 'Ingreso'],
    escena: 'club',
  },
  {
    nombre: 'Coworkings',
    ejemplo: 'Invitados de un solo día o recurrentes.',
    flujo: ['Invitación', 'Única o recurrente', 'Registro'],
    escena: 'coworking',
  },
  {
    nombre: 'Parques industriales',
    ejemplo: 'Contratistas y proveedores con acceso a zonas restringidas.',
    flujo: ['Contratista', 'Zonas autorizadas', 'Salida registrada'],
    escena: 'industrial',
  },
  {
    nombre: 'Otras organizaciones',
    ejemplo: 'Cualquier instalación que necesite controlar quién entra y quién sale.',
    flujo: ['Autorización', 'Validación', 'Historial'],
    escena: 'otras',
  },
]

/** Atributos de respaldo de la sección Dataglobal: capacidades, no cifras. */
export const RESPALDO = [
  { valor: 'Aislada', texto: 'Cada organización con sus datos' },
  { valor: 'Multi-sede', texto: 'Sedes, zonas y puntos de acceso' },
  { valor: 'Trazable', texto: 'Quién, cuándo y dónde' },
] as const

/** Pases ficticios de la demostración del hero. */
export const PASES_DEMO = [
  { nombre: 'Visitante de ejemplo', destino: 'Torre A', punto: 'Torniquete 01 · Sede central' },
  { nombre: 'Contratista de ejemplo', destino: 'Bodega 2', punto: 'Acceso norte · Planta' },
  { nombre: 'Invitada de ejemplo', destino: 'Piso 12', punto: 'Recepción · Lobby' },
] as const

/** Catálogo cerrado que valida el backend (ContactoDto). */
export const TIPOS_ORGANIZACION = [
  'Empresa o centro empresarial',
  'Conjunto residencial',
  'Club',
  'Universidad o institución educativa',
  'Coworking',
  'Parque industrial',
  'Otra',
]

/** Motivo de la solicitud: viaja al inicio del mensaje (el backend no tiene campo propio). */
export const TIPOS_SOLICITUD = [
  'Adquirir ConecsIA',
  'Demostración personalizada',
  'Otra consulta',
] as const
export type TipoSolicitud = (typeof TIPOS_SOLICITUD)[number]
