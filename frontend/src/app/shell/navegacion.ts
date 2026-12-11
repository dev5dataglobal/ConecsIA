import type { AppModulo } from '../../features/modulos/apiModulos'
import { SECCIONES } from '../../features/administracion/secciones'
import type { NombreIcono } from '../../shared/ui/Icono'

export interface ItemNavegacion {
  /** Clave única del ítem en el menú (un módulo puede aportar más de una sección). */
  codigo: string
  etiqueta: string
  icono: NombreIcono
  /** Ruta implementada. `null` = módulo autorizado pero aún sin pantalla (se muestra como «Pronto»). */
  ruta: string | null
}

export interface GrupoNavegacion {
  titulo: string
  /** Icono del grupo en el menú lateral (solo presentación). */
  icono: NombreIcono
  items: ItemNavegacion[]
}

/** Agrupación visual por código de módulo (solo presentación; el acceso lo decide el backend). */
const GRUPO_POR_CODIGO: Record<string, string> = {
  dashboard: 'General',
  control_accesos: 'Operación',
  registro: 'Gestión',
  personas: 'Gestión',
  reportes: 'Gestión',
  visitas: 'Operación',
  autorizaciones: 'Operación',
  vehiculos: 'Operación',
  dispositivos: 'Operación',
  alertas: 'Operación',
}
const ORDEN_GRUPOS = ['General', 'Operación', 'Gestión', 'Administración']
const ICONO_GRUPO: Record<string, NombreIcono> = { General: 'dashboard', Operación: 'accesos', Gestión: 'reportes', Administración: 'administracion' }

const ICONOS: Record<string, NombreIcono> = {
  dashboard: 'dashboard', accesos: 'accesos', visitas: 'visitas', autorizaciones: 'autorizaciones',
  personas: 'personas', vehiculos: 'vehiculos', dispositivos: 'dispositivos', alertas: 'alertas',
  sede: 'sede', qr: 'qr', reportes: 'reportes', configuracion: 'configuracion', administracion: 'administracion',
}

/**
 * Módulos que solo conservan permisos (ADR-029): Visitas y Autorizaciones se unificaron en Control de accesos.
 * «Autorizaciones · Editar» sigue habilitando aprobar y revocar, pero ya no tienen pantalla propia en el menú.
 */
const SOLO_PERMISO = new Set(['visitas', 'autorizaciones'])

/**
 * Módulos que se muestran como secciones de otro ítem del menú (ADR-033): los de administración (y «sedes», que
 * habilita Sedes y áreas y Puntos de acceso) se listan por sección según `SECCIONES`, de modo que cada opción
 * (incluida «Marca y correo») tenga su propio acceso en el menú. Personas es un ítem propio de Gestión (ADR-036).
 */
const COMO_SECCION = new Set(SECCIONES.map((s) => s.codigo))

/** Rutas con pantalla en este frontend; un módulo con otra ruta se muestra como «Pronto». */
const RUTAS_IMPLEMENTADAS = new Set(['/dashboard', '/control-accesos', '/registro', '/personas', '/vehiculos', '/dispositivos', '/alertas', '/reportes'])

export function construirNavegacion(modulos: AppModulo[]): GrupoNavegacion[] {
  const grupos = new Map<string, ItemNavegacion[]>()
  const codigos = new Set(modulos.map((m) => m.codigo))
  const agregar = (titulo: string, item: ItemNavegacion) => grupos.set(titulo, [...(grupos.get(titulo) ?? []), item])

  for (const modulo of [...modulos].filter((m) => !SOLO_PERMISO.has(m.codigo) && !COMO_SECCION.has(m.codigo)).sort((a, b) => a.orden - b.orden)) {
    agregar(GRUPO_POR_CODIGO[modulo.codigo] ?? 'Gestión', {
      codigo: modulo.codigo,
      etiqueta: modulo.nombre,
      icono: ICONOS[modulo.icono ?? ''] ?? 'dashboard',
      ruta: modulo.ruta && RUTAS_IMPLEMENTADAS.has(modulo.ruta) ? modulo.ruta : null,
    })
  }

  for (const seccion of SECCIONES.filter((s) => codigos.has(s.codigo)))
    agregar('Administración', { codigo: `administracion:${seccion.id}`, etiqueta: seccion.etiqueta, icono: seccion.icono, ruta: `/administracion/${seccion.id}` })

  return ORDEN_GRUPOS.filter((t) => grupos.has(t)).map((titulo) => ({ titulo, icono: ICONO_GRUPO[titulo] ?? 'dashboard', items: grupos.get(titulo)! }))
}
