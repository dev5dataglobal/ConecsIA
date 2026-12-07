import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { renderApp, respuestaJson } from '../../test/render'
import { olvidarSesion } from '../sesion/sesion'
import type { InvitacionPublica } from './apiInvitacionPublica'

const PENDIENTE: InvitacionPublica = {
  estado: 'PendienteConfirmacion', estadoTexto: 'Pendiente de confirmación', puedeResponder: true, mensaje: 'Revisa los datos de tu visita y confírmanos si asistirás.',
  marca: { nombreComercial: 'Torre Norte', colorPrimario: '#6953DA', colorSecundario: '#131315', tieneLogo: false, piePagina: null },
  organizacion: 'Torre Norte', etiquetaDestino: 'Oficina', zonaHoraria: 'America/Bogota', respondidaEn: null, consultadoEn: '2026-12-07T15:00:00Z',
  datos: [
    { campo: 'Nombre', etiqueta: 'Nombre del visitante', valor: 'Laura Gómez' },
    { campo: 'Identificacion', etiqueta: 'Identificación', valor: 'CC ****5678' },
    { campo: 'Fecha', etiqueta: 'Fecha', valor: '08/12/2026' },
    { campo: 'Horario', etiqueta: 'Horario', valor: '08:00 a 10:00' },
    { campo: 'Ubicacion', etiqueta: 'Sede', valor: 'Sede Centro' },
    { campo: 'Unidad', etiqueta: 'Oficina', valor: 'Gerencia' },
    { campo: 'Responsable', etiqueta: 'Responsable', valor: 'Carlos Ruiz' },
    { campo: 'Motivo', etiqueta: 'Motivo', valor: 'Reunión comercial' },
  ],
}

describe('Invitación pública (RF-12)', () => {
  beforeEach(() => olvidarSesion())
  afterEach(() => vi.restoreAllMocks())

  it('muestra la invitación sin credenciales y acepta solo tras confirmar', async () => {
    const fetch = vi.spyOn(globalThis, 'fetch').mockImplementation(async (url) =>
      String(url).endsWith('/aceptar')
        ? respuestaJson({ ...PENDIENTE, estado: 'Aceptada', estadoTexto: 'Aceptada', puedeResponder: false, mensaje: 'Confirmaste la visita.' })
        : respuestaJson(PENDIENTE))
    renderApp('/acceso/invitacion/tok_123')

    expect(await screen.findByRole('heading', { name: 'Laura Gómez' })).toBeInTheDocument()
    expect(screen.getByText('Gerencia')).toBeInTheDocument()
    expect(screen.getByText('CC ****5678')).toBeInTheDocument()
    const [url, init] = fetch.mock.calls[0]!
    expect(String(url)).toContain('/api/publico/invitaciones/tok_123')
    expect(init).toMatchObject({ credentials: 'omit', cache: 'no-store' })

    await userEvent.click(screen.getByRole('button', { name: 'Aceptar visita' }))
    expect(fetch).toHaveBeenCalledTimes(1) // primero pide confirmación
    await userEvent.click(screen.getByRole('button', { name: 'Sí, acepto la visita' }))
    expect(await screen.findByText('Aceptada')).toBeInTheDocument()
    expect(String(fetch.mock.calls[1]![0])).toContain('/tok_123/aceptar')
    expect(screen.queryByRole('button', { name: 'Aceptar visita' })).not.toBeInTheDocument()
  })

  it('el reporte exige marcar datos y escribir el dato correcto, y envía los campos elegidos', async () => {
    const fetch = vi.spyOn(globalThis, 'fetch').mockImplementation(async (url) =>
      String(url).endsWith('/inconsistencias')
        ? respuestaJson({ ...PENDIENTE, estado: 'ConInconsistencias', estadoTexto: 'Con inconsistencias', puedeResponder: false })
        : respuestaJson(PENDIENTE))
    renderApp('/acceso/invitacion/tok_123')
    await userEvent.click(await screen.findByRole('button', { name: 'Reportar inconsistencia' }))
    await userEvent.click(screen.getByRole('button', { name: 'Continuar' }))
    expect(screen.getByRole('alert')).toHaveTextContent('Marca al menos un dato')

    const reporte = screen.getByRole('group', { name: 'Reportar inconsistencia' })
    await userEvent.click(within(reporte).getByRole('checkbox', { name: /Gerencia/ }))
    await userEvent.click(screen.getByRole('button', { name: 'Continuar' }))
    expect(screen.getByRole('alert')).toHaveTextContent('Escribe el dato correcto')
    await userEvent.type(screen.getByRole('textbox', { name: 'Dato correcto u observación' }), 'Sala de juntas')
    await userEvent.click(screen.getByRole('button', { name: 'Continuar' }))
    await userEvent.click(screen.getByRole('button', { name: 'Sí, enviar reporte' }))

    expect(await screen.findByText('Con inconsistencias')).toBeInTheDocument()
    const envio = fetch.mock.calls.find(([u]) => String(u).endsWith('/inconsistencias'))!
    expect(JSON.parse(String(envio[1]!.body))).toEqual({ items: [{ campo: 'Unidad', valorCorrecto: 'Sala de juntas' }], comentario: null })
  })

  it('un enlace inválido o rotado muestra un aviso genérico', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(async () => respuestaJson({ detail: 'La invitación no existe o el enlace ya no es válido.' }, 404))
    renderApp('/acceso/invitacion/viejo')
    expect(await screen.findByRole('alert')).toHaveTextContent('el enlace ya no es válido')
  })
})
