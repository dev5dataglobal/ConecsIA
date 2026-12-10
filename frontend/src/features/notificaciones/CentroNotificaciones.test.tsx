import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { respuestaJson } from '../../test/render'
import { CentroNotificaciones } from './CentroNotificaciones'
import type { Notificacion } from './apiNotificaciones'

const AGRUPADA: Notificacion = {
  idNotificacion: 7, codigoEvento: 'autorizacion.solicitada', evento: 'Solicitud de autorización', categoria: 'Autorizaciones', prioridad: 'Alta',
  titulo: '3 eventos: Solicitud de autorización', mensaje: 'Tienes 3 eventos «Solicitud de autorización».', enlace: '/control-accesos?estado=Pendiente',
  idAlerta: 12, conteo: 3, esRecordatorio: false, creadoEn: new Date().toISOString(), ultimoEventoEn: new Date().toISOString(), leidaEn: null,
}

function renderizar() {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={queryClient}>
      <MemoryRouter><CentroNotificaciones /></MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('Centro de notificaciones', () => {
  afterEach(() => vi.restoreAllMocks())

  it('muestra las no leídas, despliega los eventos de una agrupada y marca como leída al abrirla', async () => {
    const fetch = vi.spyOn(globalThis, 'fetch').mockImplementation(async (url, init) => {
      const u = String(url)
      if (u.endsWith('/api/notificaciones/resumen')) return respuestaJson({ noLeidas: 1 })
      if (u.includes('/api/notificaciones/7/eventos')) return respuestaJson([
        { idEvento: 1, codigoEvento: 'autorizacion.solicitada', evento: 'Solicitud de autorización', ocurridoEn: AGRUPADA.creadoEn, idAlerta: 10, estadoAlerta: 'Nueva', descripcion: 'Solicitud de Ana', enlace: '/alertas?alerta=10', secuencia: 0 },
        { idEvento: 2, codigoEvento: 'autorizacion.solicitada', evento: 'Solicitud de autorización', ocurridoEn: AGRUPADA.creadoEn, idAlerta: 11, estadoAlerta: 'Nueva', descripcion: 'Solicitud de Beto', enlace: '/alertas?alerta=11', secuencia: 0 },
      ])
      if (u.endsWith('/api/notificaciones/7/leer') && init?.method === 'POST') return new Response(null, { status: 204 })
      return respuestaJson({ items: [AGRUPADA], total: 1, noLeidas: 1 })
    })
    renderizar()
    const u = userEvent.setup()

    const campana = await screen.findByRole('button', { name: 'Notificaciones: 1 sin leer' })
    await u.click(campana)
    expect(await screen.findByText('3 eventos: Solicitud de autorización')).toBeInTheDocument()
    await u.click(screen.getByRole('button', { name: 'Ver los 3 eventos' }))
    expect(await screen.findByRole('button', { name: 'Solicitud de Beto' })).toBeInTheDocument()

    await u.click(screen.getByRole('button', { name: /3 eventos: Solicitud de autorización/ }))
    expect(fetch.mock.calls.some(([url, init]) => String(url).endsWith('/api/notificaciones/7/leer') && init?.method === 'POST')).toBe(true)
  })

  it('sin notificaciones muestra un estado vacío honesto', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (url) =>
      String(url).endsWith('/resumen') ? respuestaJson({ noLeidas: 0 }) : respuestaJson({ items: [], total: 0, noLeidas: 0 }))
    renderizar()
    await userEvent.setup().click(await screen.findByRole('button', { name: 'Notificaciones' }))
    expect(await screen.findByText('Estás al día')).toBeInTheDocument()
  })
})
