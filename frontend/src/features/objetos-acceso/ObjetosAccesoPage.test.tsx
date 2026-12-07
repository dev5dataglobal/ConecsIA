import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { guardarAccessToken, olvidarSesion } from '../sesion/sesion'
import { renderApp, respuestaJson } from '../../test/render'
import { moduloConAcciones, modulosPermitidos } from '../../test/modulos'
import type { ObjetoGestion, PaginaObjetos, SolicitudObjeto } from './apiObjetosAcceso'

function tokenFalso(payload: Record<string, unknown>) {
  const b64 = (o: unknown) => btoa(JSON.stringify(o)).replace(/=+$/, '')
  return `${b64({ alg: 'none' })}.${b64(payload)}.firma`
}

const MIS_MODULOS = '/api/app-modulos/mios'
const BASE: ObjetoGestion = {
  tipoObjeto: 'Vehiculo', idObjeto: 21, idPersona: 11, persona: 'Ana Gómez', documentoPersona: '1020304050', personaActiva: true, activo: true,
  placa: 'ABC123', tipoVehiculo: 'Automóvil', relacion: 'Propietario', idTipoDispositivo: null, tipoDispositivo: null, codigoIdentificador: null, serial: null,
  descripcion: null, marca: 'Mazda', modelo: '2022', color: 'Rojo', estado: 'Pendiente', vencida: false, idAutorizacionObjeto: 60, idAutorizacion: 40,
  estadoRegistro: 'Aprobada', sede: 'Sede Norte', area: 'Gerencia', solicitadoEn: '2026-12-01T13:00:00Z', decididoEn: null, motivoDecision: null, solicitudes: 1, dentro: false,
}
const pagina = (registros: ObjetoGestion[], porEstado: PaginaObjetos['porEstado'] = { Pendiente: registros.length }): PaginaObjetos =>
  ({ registros, total: registros.length, pagina: 1, tamano: 20, porEstado })
const SOLICITUD: SolicitudObjeto = {
  idAutorizacionObjeto: 60, tipoObjeto: 'Vehiculo', idObjeto: 21, objeto: 'Vehículo ABC123 · Mazda · Rojo', idPersona: 11, persona: 'Ana Gómez', documentoPersona: '1020304050',
  estado: 'Revocada', vencida: false, idAutorizacion: 40, estadoRegistro: 'Aprobada', categoria: 'Contratista', sede: 'Sede Norte', area: 'Gerencia', encargado: 'gerente@ejemplo.test',
  fechaInicio: '2026-12-01', fechaFin: '2026-12-31', motivo: null, motivoDecision: 'Vehículo vendido', solicitadoPor: 'porteria@ejemplo.test', solicitadoEn: '2026-12-01T13:00:00Z',
  decididoPor: 'gerente@ejemplo.test', decididoEn: '2026-12-02T13:00:00Z', idAutorizacionObjetoAnterior: null, reenviadaComo: null,
  transiciones: [
    { estadoAnterior: null, estadoNuevo: 'Pendiente', motivo: null, actor: 'porteria@ejemplo.test', ocurridoEn: '2026-12-01T13:00:00Z' },
    { estadoAnterior: 'Pendiente', estadoNuevo: 'Aprobada', motivo: null, actor: 'gerente@ejemplo.test', ocurridoEn: '2026-12-01T14:00:00Z' },
    { estadoAnterior: 'Aprobada', estadoNuevo: 'Revocada', motivo: 'Vehículo vendido', actor: 'gerente@ejemplo.test', ocurridoEn: '2026-12-02T13:00:00Z' },
  ],
}
const REGISTRO_DISPONIBLE = {
  idAutorizacion: 40, estado: 'Aprobada', categoria: 'Contratista', modalidad: 'Temporal', sede: 'Sede Norte', area: 'Gerencia',
  encargado: 'gerente@ejemplo.test', fechaInicio: '2026-12-01', fechaFin: '2026-12-31',
}

describe('Módulos Vehículos y Dispositivos', () => {
  beforeEach(() => {
    olvidarSesion()
    guardarAccessToken(tokenFalso({ sub: '9', organization_id: '1' }))
  })
  afterEach(() => vi.restoreAllMocks())

  it('muestra la tabla con sus columnas y combina el texto y el estado en la consulta', async () => {
    const user = userEvent.setup()
    const consultas: string[] = []
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (entrada) => {
      const url = String(entrada)
      if (url.includes(MIS_MODULOS)) return respuestaJson(modulosPermitidos('vehiculos', 'autorizaciones', 'personas'))
      if (url.includes('/api/vehiculos?')) { consultas.push(url); return respuestaJson(pagina([BASE], { Pendiente: 1, Aprobada: 2 })) }
      return respuestaJson([])
    })
    renderApp('/vehiculos')

    const tabla = await screen.findByRole('table', {}, { timeout: 5000 })
    for (const columna of ['Placa', 'Modelo', 'Marca', 'Color', 'Persona', 'Identificación', 'Estado', 'Acciones'])
      expect(within(tabla).getByRole('columnheader', { name: columna })).toBeInTheDocument()
    const fila = within(tabla).getByRole('row', { name: /ABC123/ })
    expect(within(fila).getByText('Pendiente de aprobación')).toBeInTheDocument()
    expect(within(fila).getByText('1020304050')).toBeInTheDocument()
    expect(within(fila).getByRole('button', { name: /Aprobar solicitud de ABC123/ })).toBeInTheDocument()
    expect(within(fila).getByRole('button', { name: /Rechazar solicitud de ABC123/ })).toBeInTheDocument()

    await user.type(screen.getByRole('searchbox'), 'mazda')
    await user.click(screen.getByRole('button', { name: /^Filtrar por estado de acceso/ }))
    await user.click(await screen.findByRole('option', { name: 'Aprobados' }))
    await waitFor(() => expect(consultas.some((u) => u.includes('buscar=mazda') && u.includes('estado=Aprobada'))).toBe(true))
  }, 20_000)

  it('rechazar exige el motivo y lo envía al servidor', async () => {
    const user = userEvent.setup()
    const decisiones: { url: string; cuerpo: unknown }[] = []
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (entrada, init) => {
      const url = String(entrada)
      if (url.includes(MIS_MODULOS)) return respuestaJson(modulosPermitidos('vehiculos', 'autorizaciones'))
      if (url.includes('/api/vehiculos/solicitudes/60/rechazar')) { decisiones.push({ url, cuerpo: JSON.parse(String(init?.body)) }); return respuestaJson({ ...SOLICITUD, estado: 'Rechazada' }) }
      if (url.includes('/api/vehiculos?')) return respuestaJson(pagina([BASE]))
      return respuestaJson([])
    })
    renderApp('/vehiculos')

    await user.click(await screen.findByRole('button', { name: /Rechazar solicitud de ABC123/ }, { timeout: 5000 }))
    const dialogo = await screen.findByRole('dialog', { name: 'Rechazar solicitud' })
    await user.click(within(dialogo).getByRole('button', { name: /Confirmar: rechazar/ }))
    expect(await within(dialogo).findByText(/Indica el motivo del rechazo/)).toBeInTheDocument()
    expect(decisiones).toHaveLength(0)

    await user.type(within(dialogo).getByLabelText('Motivo del rechazo'), 'Sin SOAT vigente')
    await user.click(within(dialogo).getByRole('button', { name: /Confirmar: rechazar/ }))
    expect(await screen.findByText(/Solicitud rechazada/)).toBeInTheDocument()
    expect(decisiones[0]!.cuerpo).toEqual({ motivo: 'Sin SOAT vigente' })
  }, 20_000)

  it('reenvía una solicitud revocada en el registro elegido sin habilitar el acceso', async () => {
    const user = userEvent.setup()
    const reenvios: unknown[] = []
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (entrada, init) => {
      const url = String(entrada)
      if (url.includes(MIS_MODULOS)) return respuestaJson(modulosPermitidos('vehiculos', 'control_accesos'))
      if (url.includes('/registros-disponibles')) return respuestaJson([REGISTRO_DISPONIBLE])
      if (url.includes('/api/vehiculos/solicitudes/60/reenviar')) {
        reenvios.push(JSON.parse(String(init?.body)))
        return respuestaJson({ ...SOLICITUD, idAutorizacionObjeto: 61, estado: 'Pendiente', idAutorizacionObjetoAnterior: 60 }, 201)
      }
      if (url.includes('/api/vehiculos?')) return respuestaJson(pagina([{ ...BASE, estado: 'Revocada' }], { Revocada: 1 }))
      return respuestaJson([])
    })
    renderApp('/vehiculos')

    // Sin Autorizaciones·Editar no se ofrece revocar ni aprobar.
    const fila = await screen.findByRole('row', { name: /ABC123/ }, { timeout: 5000 })
    expect(within(fila).queryByRole('button', { name: /Revocar/ })).not.toBeInTheDocument()
    await user.click(within(fila).getByRole('button', { name: /Reenviar solicitud de ABC123/ }))
    const dialogo = await screen.findByRole('dialog', { name: 'Reenviar solicitud de acceso' })
    expect(await within(dialogo).findByRole('radio', { name: /Sede Norte · Gerencia/ })).toBeChecked()
    expect(within(dialogo).getByText(/vinculada a la revocada #60/)).toBeInTheDocument()
    await user.click(within(dialogo).getByRole('button', { name: 'Reenviar solicitud' }))

    expect(await screen.findByText(/Solicitud reenviada a gerente@ejemplo.test/)).toBeInTheDocument()
    expect(reenvios[0]).toEqual({ idAutorizacion: 40, motivo: null })
  }, 20_000)

  it('sin registro de acceso activo ofrece crearlo en Control de accesos', async () => {
    const user = userEvent.setup()
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (entrada) => {
      const url = String(entrada)
      if (url.includes(MIS_MODULOS)) return respuestaJson(modulosPermitidos('vehiculos', 'control_accesos'))
      if (url.includes('/registros-disponibles')) return respuestaJson([])
      if (url.includes('/api/vehiculos?')) return respuestaJson(pagina([{ ...BASE, estado: 'SinSolicitud', idAutorizacionObjeto: null }], { SinSolicitud: 1 }))
      return respuestaJson([])
    })
    renderApp('/vehiculos')

    await user.click(await screen.findByRole('button', { name: /Solicitar acceso de ABC123/ }, { timeout: 5000 }))
    const dialogo = await screen.findByRole('dialog', { name: 'Solicitar acceso' })
    expect(await within(dialogo).findByText(/no tiene un registro de acceso activo/)).toBeInTheDocument()
    expect(within(dialogo).getByRole('link', { name: /Crear un registro de acceso/ })).toHaveAttribute('href', '/control-accesos?persona=11')
    expect(within(dialogo).queryByRole('button', { name: 'Enviar solicitud' })).not.toBeInTheDocument()
  }, 20_000)

  it('el historial muestra solicitudes, actores, motivos y transiciones', async () => {
    const user = userEvent.setup()
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (entrada) => {
      const url = String(entrada)
      if (url.includes(MIS_MODULOS)) return respuestaJson(modulosPermitidos('vehiculos'))
      if (url.endsWith('/api/vehiculos/21/personas/11/solicitudes'))
        return respuestaJson([{ ...SOLICITUD, idAutorizacionObjeto: 61, estado: 'Pendiente', idAutorizacionObjetoAnterior: 60, decididoPor: null, transiciones: [] }, { ...SOLICITUD, reenviadaComo: 61 }])
      if (url.includes('/api/vehiculos?')) return respuestaJson(pagina([BASE]))
      return respuestaJson([])
    })
    renderApp('/vehiculos')

    await user.click(await screen.findByRole('button', { name: /Ver historial de ABC123/ }, { timeout: 5000 }))
    const dialogo = await screen.findByRole('dialog', { name: 'ABC123' })
    expect(await within(dialogo).findByText('Solicitud #61')).toBeInTheDocument()
    expect(within(dialogo).getByText(/Reenvío de la solicitud revocada #60/)).toBeInTheDocument()
    expect(within(dialogo).getByText(/Se reenvió como la solicitud #61/)).toBeInTheDocument()
    expect(within(dialogo).getAllByText(/Vehículo vendido/).length).toBeGreaterThan(0)
    expect(within(dialogo).getAllByText('gerente@ejemplo.test').length).toBeGreaterThan(0)
  }, 20_000)

  it('dispositivos usa sus propias columnas y sin permiso de consulta no muestra datos', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (entrada) => {
      const url = String(entrada)
      if (url.includes(MIS_MODULOS)) return respuestaJson([moduloConAcciones('dispositivos', { consultar: true })])
      if (url.includes('/api/dispositivos?')) return respuestaJson(pagina([{
        ...BASE, tipoObjeto: 'Dispositivo', idObjeto: 31, placa: null, tipoDispositivo: 'Portátil', codigoIdentificador: 'INV-9', serial: 'SN123', marca: 'Lenovo', estado: 'Aprobada',
      }], { Aprobada: 1 }))
      return respuestaJson([])
    })
    renderApp('/dispositivos')

    const tabla = await screen.findByRole('table', {}, { timeout: 5000 })
    for (const columna of ['Tipo de dispositivo', 'Marca', 'Serial', 'Persona', 'Identificación', 'Estado', 'Acciones'])
      expect(within(tabla).getByRole('columnheader', { name: columna })).toBeInTheDocument()
    const fila = within(tabla).getByRole('row', { name: /SN123/ })
    expect(within(fila).getByText('Aprobado')).toBeInTheDocument()
    // Solo consulta: ni revocar, ni solicitar, ni registrar.
    expect(within(fila).queryByRole('button', { name: /Revocar|Solicitar|Editar/ })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Registrar dispositivo/ })).not.toBeInTheDocument()
  }, 20_000)
})
