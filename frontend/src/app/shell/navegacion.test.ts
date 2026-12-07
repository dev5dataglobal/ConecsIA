import { describe, expect, it } from 'vitest'
import { modulosPermitidos } from '../../test/modulos'
import { construirNavegacion } from './navegacion'

const items = (grupos: ReturnType<typeof construirNavegacion>, titulo: string) =>
  grupos.find((g) => g.titulo === titulo)?.items.map((i) => `${i.etiqueta} ${i.ruta ?? 'Pronto'}`) ?? []

describe('Navegación (ADR-033)', () => {
  it('Personas es un ítem propio de Gestión (ADR-036), fuera de Operación y fuera de Registro', () => {
    const grupos = construirNavegacion(modulosPermitidos('dashboard', 'control_accesos', 'registro', 'personas', 'vehiculos'))
    expect(items(grupos, 'Operación')).toEqual(['Control de accesos /control-accesos', 'Vehículos /vehiculos'])
    expect(items(grupos, 'Gestión')).toEqual(['Registro /registro', 'Personas /personas'])
  })

  it('con solo el módulo de personas aparece únicamente Personas', () => {
    const grupos = construirNavegacion(modulosPermitidos('personas'))
    expect(items(grupos, 'Gestión')).toEqual(['Personas /personas'])
  })

  it('Administración agrupa Sedes y áreas, Puntos de acceso y Marca y correo según los módulos concedidos, sin duplicados', () => {
    const todo = construirNavegacion(modulosPermitidos('usuarios', 'perfiles', 'organizaciones', 'zonas_empresariales', 'sedes'))
    expect(items(todo, 'Administración')).toEqual([
      'Usuarios /administracion/usuarios', 'Perfiles /administracion/perfiles', 'Organizaciones /administracion/organizaciones',
      'Zonas empresariales /administracion/zonas-empresariales', 'Sedes y áreas /administracion/sedes', 'Puntos de acceso /administracion/puntos-acceso',
      'Marca y correo /administracion/marca',
    ])
    // «sedes» ya no aparece como módulo «Pronto» en Gestión.
    expect(todo.find((g) => g.titulo === 'Gestión')).toBeUndefined()
    const claves = todo.flatMap((g) => g.items.map((i) => i.codigo))
    expect(new Set(claves).size).toBe(claves.length)

    // Solo «sedes»: Sedes y áreas y Puntos de acceso, sin Marca y correo (que exige «organizaciones»).
    expect(items(construirNavegacion(modulosPermitidos('sedes')), 'Administración')).toEqual(['Sedes y áreas /administracion/sedes', 'Puntos de acceso /administracion/puntos-acceso'])
    // Sin módulos de administración no hay grupo.
    expect(construirNavegacion(modulosPermitidos('dashboard')).some((g) => g.titulo === 'Administración')).toBe(false)
  })
})
