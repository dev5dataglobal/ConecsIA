import type { ReactNode } from 'react'
import type { NombreIcono } from '../../shared/ui/Icono'

export type Seccion = 'usuarios' | 'perfiles' | 'organizaciones' | 'zonas-empresariales' | 'sedes' | 'puntos-acceso' | 'marca' | 'notificaciones'

export interface SeccionProps {
  /** Pestañas de navegación entre secciones (se muestran dentro de la cabecera). */
  pestanas: ReactNode
}

/**
 * Secciones de Administración. Cada una se autoriza con un módulo (app_modulos): la pestaña y su ítem del menú lateral solo
 * aparecen si el servidor lo concede y sus endpoints exigen el mismo módulo. «Sedes y áreas» y «Puntos de acceso» usan
 * el módulo «sedes»; «Marca y correo», el módulo «organizaciones» (los mismos que validan sus endpoints).
 */
export const SECCIONES: { id: Seccion; codigo: string; etiqueta: string; icono: NombreIcono }[] = [
  { id: 'usuarios', codigo: 'usuarios', etiqueta: 'Usuarios', icono: 'personas' },
  { id: 'perfiles', codigo: 'perfiles', etiqueta: 'Perfiles', icono: 'autorizaciones' },
  { id: 'organizaciones', codigo: 'organizaciones', etiqueta: 'Organizaciones', icono: 'organizacion' },
  { id: 'zonas-empresariales', codigo: 'zonas_empresariales', etiqueta: 'Zonas empresariales', icono: 'administracion' },
  { id: 'sedes', codigo: 'sedes', etiqueta: 'Sedes y áreas', icono: 'sede' },
  { id: 'puntos-acceso', codigo: 'sedes', etiqueta: 'Puntos de acceso', icono: 'ubicacion' },
  { id: 'marca', codigo: 'organizaciones', etiqueta: 'Marca y correo', icono: 'correo' },
  { id: 'notificaciones', codigo: 'config_notificaciones', etiqueta: 'Alertas y notificaciones', icono: 'alertas' },
]
