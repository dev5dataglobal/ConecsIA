import { NavLink } from 'react-router'
import { Icono, type NombreIcono } from '../../shared/ui/Icono'
import { useMisModulos } from '../modulos/apiModulos'

export type SeccionRegistro = 'registro' | 'ingresos'

/**
 * Secciones del módulo Registro (ADR-036): «Registro» (escanear y registrar entradas y salidas) e «Ingresos» (quién
 * está dentro y su salida). Ambas pertenecen al módulo «registro»; Ingresos solo aparece con la acción Consultar.
 */
const SECCIONES_REGISTRO: { id: SeccionRegistro; ruta: string; etiqueta: string; icono: NombreIcono }[] = [
  { id: 'registro', ruta: '/registro', etiqueta: 'Registro', icono: 'qr' },
  { id: 'ingresos', ruta: '/registro/ingresos', etiqueta: 'Ingresos', icono: 'entrada' },
]

export function PestanasRegistro({ actual }: { actual: SeccionRegistro }) {
  const modulo = useMisModulos().data?.find((m) => m.codigo === 'registro')
  const visibles = SECCIONES_REGISTRO.filter((s) => modulo && (s.id !== 'ingresos' || modulo.consultar))
  return (
    <nav className="ad-tabs" aria-label="Secciones de registro">
      {visibles.map((s) => (
        <NavLink key={s.id} to={s.ruta} end aria-current={s.id === actual ? 'page' : undefined}>
          <Icono nombre={s.icono} />
          {s.etiqueta}
        </NavLink>
      ))}
    </nav>
  )
}
