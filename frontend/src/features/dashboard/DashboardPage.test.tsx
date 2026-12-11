import { screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { guardarAccessToken, olvidarSesion } from '../sesion/sesion'
import { renderApp, respuestaJson } from '../../test/render'
import { modulosPermitidos } from '../../test/modulos'

function tokenFalso(payload: Record<string, unknown>) {
  const b64 = (o: unknown) => btoa(JSON.stringify(o)).replace(/=+$/, '')
  return `${b64({ alg: 'none' })}.${b64(payload)}.firma`
}

const dashboardVacio = {
  organizacion: { idOrganizacion: 7, nombre: 'Organización de prueba' },
  sedes: [{ idSede: 1, nombre: 'Sede de prueba' }],
  resumen: {
    personasDentro: 3, visitas: 12, autorizacionesActivas: 5, autorizacionesPendientes: 0, autorizacionesRechazadas: 0,
    autorizacionesPorVencer: 0, personasSinSalida: 0, alertasPendientes: 0,
  },
  visitasPorDia: [],
  distribucionPorTipo: [],
  personasDentro: [],
  actividadReciente: [],
  entradasPorHora: Array.from({ length: 24 }, (_, hora) => ({ hora, total: 0 })),
  porVencer: [],
  sinSalida: [],
  ventanaPorVencerHoras: 72,
}

function simularApi(modulos: ReturnType<typeof modulosPermitidos>) {
  vi.spyOn(globalThis, 'fetch').mockImplementation(async (entrada) =>
    String(entrada).includes('/api/app-modulos/mios') ? respuestaJson(modulos) : respuestaJson(dashboardVacio),
  )
}

describe('Shell y dashboard', () => {
  beforeEach(() => {
    olvidarSesion()
    guardarAccessToken(tokenFalso({ sub: '9', email: 'operador@ejemplo.test' }))
  })

  it('construye el menú con los módulos que autoriza el servidor y marca la sección activa', async () => {
    simularApi(modulosPermitidos('dashboard', 'visitas', 'vehiculos'))
    renderApp('/dashboard')

    const nav = await screen.findByRole('navigation', { name: 'Navegación principal' })
    expect(await within(nav).findByRole('link', { name: 'Dashboard' })).toHaveAttribute('aria-current', 'page')
    // Visitas solo conserva permisos (ADR-029): se unificó en Control de accesos y no aparece en el menú.
    expect(within(nav).queryByText('Visitas')).not.toBeInTheDocument()
    // Vehículos ya tiene pantalla propia (ADR-035): enlaza a /vehiculos en lugar de mostrarse como «Pronto».
    expect(within(nav).getByRole('link', { name: 'Vehículos' })).toHaveAttribute('href', '/vehiculos')
    expect(within(nav).queryByText('Pronto')).not.toBeInTheDocument()
    expect(within(nav).queryByText('Administración')).not.toBeInTheDocument()
    expect(within(nav).queryByText('Personas')).not.toBeInTheDocument()
  })

  it('presenta los indicadores reales, el contexto y los estados vacíos', async () => {
    simularApi(modulosPermitidos('dashboard'))
    renderApp('/dashboard')

    expect(await screen.findByText('Organización de prueba')).toBeInTheDocument()
    const metricas = screen.getByRole('region', { name: 'Indicadores principales' })
    expect(within(metricas).getByText('12')).toBeInTheDocument()
    expect(within(metricas).getByText('Sin pendientes')).toBeInTheDocument()
    expect(screen.getByText('No hay visitas en este periodo')).toBeInTheDocument()
    expect(screen.getByText('No hay actividad reciente')).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: /Administración/ })).not.toBeInTheDocument()
  })

  it('muestra pendientes, rechazadas, por vencer, sin salida y la franja horaria con datos', async () => {
    const datos = {
      ...dashboardVacio,
      resumen: { ...dashboardVacio.resumen, autorizacionesPendientes: 4, autorizacionesRechazadas: 2, autorizacionesPorVencer: 1, personasSinSalida: 1 },
      entradasPorHora: dashboardVacio.entradasPorHora.map((f) => (f.hora === 9 ? { hora: 9, total: 6 } : f.hora === 14 ? { hora: 14, total: 2 } : f)),
      porVencer: [{ idAutorizacion: 7, persona: 'Ana Pérez', sede: 'Sede de prueba', modalidad: 'Temporal', venceLocal: '2026-12-13T23:59:59' }],
      sinSalida: [{ idPermanencia: 3, idPersona: 5, persona: 'Luis Gómez', sede: 'Sede de prueba', entradaEn: '2026-12-10T08:00:00Z' }],
    }
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (entrada) =>
      String(entrada).includes('/api/app-modulos/mios') ? respuestaJson(modulosPermitidos('dashboard')) : respuestaJson(datos),
    )
    renderApp('/dashboard')

    const seguimiento = await screen.findByRole('region', { name: 'Autorizaciones y seguimiento' })
    expect(within(seguimiento).getByText('Autorizaciones pendientes').closest('article')).toHaveTextContent('4')
    expect(within(seguimiento).getByText('Autorizaciones rechazadas').closest('article')).toHaveTextContent('2')
    expect(within(seguimiento).getByText('Por vencer').closest('article')).toHaveTextContent('Terminan en las próximas 72 h')
    expect(within(seguimiento).getByText('Sin salida registrada').closest('article')).toHaveTextContent('Pasó su horario autorizado')
    expect(screen.getByText('Ana Pérez')).toBeInTheDocument()
    expect(screen.getByText('Luis Gómez')).toBeInTheDocument()
    expect(screen.getByText(/mayor afluencia 09:00/)).toBeInTheDocument()
    expect(screen.getByRole('img', { name: 'Entradas por hora: 9:00 6, 14:00 2' })).toBeInTheDocument()
  })

  it('muestra los estados vacíos de las secciones nuevas', async () => {
    simularApi(modulosPermitidos('dashboard'))
    renderApp('/dashboard')

    expect(await screen.findByText('No hay entradas en este periodo')).toBeInTheDocument()
    expect(screen.getByText('Ninguna autorización por vencer')).toBeInTheDocument()
    expect(screen.getByText('Nadie fuera de horario')).toBeInTheDocument()
  })

  it('muestra acceso denegado si el servidor no concede el módulo de la ruta', async () => {
    simularApi(modulosPermitidos('visitas'))
    renderApp('/dashboard')

    expect(await screen.findByRole('heading', { name: 'Acceso denegado' })).toBeInTheDocument()
    expect(screen.queryByRole('region', { name: 'Indicadores principales' })).not.toBeInTheDocument()
  })
})
