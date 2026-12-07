import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { guardarAccessToken, olvidarSesion } from '../sesion/sesion'
import { renderApp, respuestaJson } from '../../test/render'
import { moduloConAcciones, modulosPermitidos } from '../../test/modulos'

function tokenFalso(payload: Record<string, unknown>) {
  const b64 = (o: unknown) => btoa(JSON.stringify(o)).replace(/=+$/, '')
  return `${b64({ alg: 'none' })}.${b64(payload)}.firma`
}

const MIS_MODULOS = '/api/app-modulos/mios'
const CATALOGOS = {
  tiposPersona: [{ id: 3, nombre: 'Visitante' }],
  tiposDocumento: [{ id: 1, codigo: 'CC', nombre: 'Cédula de ciudadanía', patronValidacion: '^[0-9]{3,10}$' }],
  tiposTelefono: ['Móvil', 'Fijo', 'Trabajo', 'Emergencia', 'Otro'],
  tiposVehiculo: ['Automóvil', 'Motocicleta', 'Otro'],
  relacionesVehiculo: ['Propietario', 'Responsable', 'Conductor'],
}
const PERSONA = {
  idPersona: 11, idOrganizacion: 1, idTipoPersona: 3, tipoPersona: 'Visitante', idTipoDocumento: 1, tipoDocumento: 'CC', numeroDocumento: '1020304050',
  nombres: 'Ana', apellidos: 'Gómez', correo: 'ana@ejemplo.test', empresaProcedencia: null, observacion: null, telefonoPrincipal: '+57 3001234567',
  tieneFoto: false, activo: true, creadoEn: '2026-10-26T12:00:00Z',
  tipoPermiso: 'Recurrente', accesosRecurrentes: [{ idAutorizacion: 40, modalidad: 'Recurrente', idSede: 1, sede: 'Sede Norte', fechaInicio: '2026-10-01', fechaFin: null }],
}
const DETALLE = {
  ...PERSONA,
  registradoPor: 'operador@ejemplo.test',
  telefonos: [{ idTelefono: 5, idPersona: 11, codigoPais: '+57', numero: '3001234567', tipo: 'Móvil', principal: true, activo: true }],
  vehiculos: [{ idVehiculo: 8, idPersona: 11, placa: 'ABC123', tipo: 'Automóvil', marca: 'Renault', modelo: null, color: null, relacion: 'Propietario', activo: true, otrasPersonas: 1 }],
}

const REGISTRO = {
  idAutorizacion: 40, idCategoriaAcceso: 7, categoria: 'Visitante', flujoAprobacion: 'Anfitrion', idPersona: 11, persona: 'Ana Gómez', documentoPersona: '1020304050', personaActiva: true,
  idSede: 1, sede: 'Sede Norte', idArea: 3, area: 'Gerencia', idMembresiaResponsable: 5, anfitrion: 'gerente@ejemplo.test', motivo: 'Reunión', observacion: null,
  modalidad: 'Unica', fechaInicio: '2026-11-05', fechaFin: '2026-11-05', horaInicio: null, horaFin: null, usaHorarioBase: false, cupoIngresos: 1, ingresosConsumidos: 0,
  estado: 'Aprobada', vigencia: 'Vigente', origen: 'Manual', creadoPor: 'porteria@ejemplo.test', creadoEn: '2026-11-04T13:00:00Z', decididoPor: 'gerente@ejemplo.test',
  decididoEn: '2026-11-04T13:05:00Z', motivoDecision: null, dentro: false, zonaHoraria: 'America/Bogota', horario: [], objetos: [], historial: [], movimientos: [], motivosIngreso: [],
}

describe('Personas', () => {
  beforeEach(() => {
    olvidarSesion()
    guardarAccessToken(tokenFalso({ sub: '9', organization_id: '1' }))
  })

  it('lista personas y oculta acciones sin permiso de añadir o editar', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (entrada) => {
      const url = String(entrada)
      if (url.includes(MIS_MODULOS)) return respuestaJson([moduloConAcciones('personas', { consultar: true })])
      if (url.includes('/api/personas/catalogos')) return respuestaJson(CATALOGOS)
      return respuestaJson([PERSONA])
    })
    renderApp('/personas')

    expect(await screen.findByText('Ana Gómez')).toBeInTheDocument()
    expect(screen.getByText('1020304050')).toBeInTheDocument()
    // Tipo de permiso derivado (D-46): pastilla con texto y la sede que lo sustenta.
    const fila = screen.getByText('Ana Gómez').closest('tr')!
    expect(within(fila).getByText('Recurrente')).toBeInTheDocument()
    expect(within(fila).getByText('Sede Norte')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Nueva persona/ })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Inactivar Ana Gómez/ })).not.toBeInTheDocument()
  })

  it('es un ítem propio del menú (ADR-036): la ruta /registro/personas redirige y Registro no muestra Personas', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (entrada) => {
      const url = String(entrada)
      if (url.includes(MIS_MODULOS)) return respuestaJson(modulosPermitidos('registro', 'personas', 'control_accesos'))
      if (url.includes('/api/personas/catalogos')) return respuestaJson(CATALOGOS)
      return respuestaJson([PERSONA])
    })
    renderApp('/registro/personas')

    expect(await screen.findByText('Ana Gómez', {}, { timeout: 5000 })).toBeInTheDocument()
    expect(screen.queryByRole('navigation', { name: 'Secciones de registro' })).not.toBeInTheDocument()
    expect(screen.getByRole('tablist', { name: 'Secciones de personas' })).toBeInTheDocument()
    const menu = screen.getByRole('navigation', { name: 'Navegación principal' })
    expect(within(menu).getByRole('link', { name: 'Personas' })).toHaveAttribute('href', '/personas')
    expect(within(menu).getByRole('link', { name: 'Registro' })).toHaveAttribute('href', '/registro')
  })

  it('«Gestionar acceso» se abre en la misma sección: sin registro activo ofrece crearlo con la persona identificada', async () => {
    const user = userEvent.setup()
    const fetch = vi.spyOn(globalThis, 'fetch').mockImplementation(async (entrada) => {
      const url = String(entrada)
      if (url.includes(MIS_MODULOS)) return respuestaJson(modulosPermitidos('personas', 'control_accesos'))
      if (url.includes('/api/personas/catalogos')) return respuestaJson(CATALOGOS)
      if (url.endsWith('/api/accesos/persona/11')) return respuestaJson({ idPersona: 11, persona: 'Ana Gómez', documentoPersona: '1020304050', personaActiva: true, idAutorizacion: null, activos: [], total: 0 })
      if (url.includes('/api/accesos/opciones')) return respuestaJson({ categorias: [], sedes: [], areas: [], anfitriones: [], puntosAcceso: [], permitePermanente: false, fueraDeHorario: 'Bloquear' })
      if (url.endsWith('/api/personas/11')) return respuestaJson(DETALLE)
      return respuestaJson([PERSONA])
    })
    renderApp('/personas')

    await user.click(await screen.findByRole('button', { name: 'Gestionar acceso de Ana Gómez' }, { timeout: 5000 }))
    const dialogo = await screen.findByRole('dialog', { name: /Nuevo registro de acceso/ }, { timeout: 5000 })
    expect(await within(dialogo).findByText('Ana Gómez')).toBeInTheDocument()
    // Sigue en Personas (no navega a Control de accesos) y consultó primero si ya existía un registro.
    expect(screen.getByRole('tablist', { name: 'Secciones de personas' })).toBeInTheDocument()
    expect(fetch.mock.calls.some(([u]) => String(u).endsWith('/api/accesos/persona/11'))).toBe(true)
  }, 20_000)

  it('«Gestionar acceso» de una persona con registro activo carga ese registro en lugar de crear otro', async () => {
    const user = userEvent.setup()
    const fetch = vi.spyOn(globalThis, 'fetch').mockImplementation(async (entrada) => {
      const url = String(entrada)
      if (url.includes(MIS_MODULOS)) return respuestaJson(modulosPermitidos('personas', 'control_accesos'))
      if (url.includes('/api/personas/catalogos')) return respuestaJson(CATALOGOS)
      if (url.endsWith('/api/accesos/persona/11')) return respuestaJson({ idPersona: 11, persona: 'Ana Gómez', documentoPersona: '1020304050', personaActiva: true, idAutorizacion: 40, activos: [40], total: 1 })
      if (url.includes('/api/accesos/opciones')) return respuestaJson({ categorias: [], sedes: [], areas: [], anfitriones: [], puntosAcceso: [], permitePermanente: false, fueraDeHorario: 'Bloquear' })
      if (url.includes('/api/accesos/40')) return respuestaJson(REGISTRO)
      return respuestaJson([PERSONA])
    })
    renderApp('/personas')

    await user.click(await screen.findByRole('button', { name: 'Gestionar acceso de Ana Gómez' }, { timeout: 5000 }))
    expect(await screen.findByRole('dialog', { name: /Ana Gómez/ }, { timeout: 5000 })).toBeInTheDocument()
    expect(screen.queryByRole('dialog', { name: /Nuevo registro de acceso/ })).not.toBeInTheDocument()
    expect(fetch.mock.calls.some(([u, i]) => String(u).endsWith('/api/accesos') && i?.method === 'POST')).toBe(false)
  }, 20_000)

  it('valida campos obligatorios, correo y formato del documento antes de enviar', async () => {
    const user = userEvent.setup()
    const fetch = vi.spyOn(globalThis, 'fetch').mockImplementation(async (entrada) => {
      const url = String(entrada)
      if (url.includes(MIS_MODULOS)) return respuestaJson(modulosPermitidos('personas'))
      if (url.includes('/api/personas/catalogos')) return respuestaJson(CATALOGOS)
      if (url.includes('buscar-documento')) return new Response(null, { status: 404 })
      return respuestaJson([])
    })
    renderApp('/personas')

    await user.click(await screen.findByRole('button', { name: /Nueva persona/ }))
    const dialogo = await screen.findByRole('dialog', { name: 'Nueva persona' })
    await user.click(within(dialogo).getByRole('button', { name: 'Guardar' }))
    expect(within(dialogo).getByText('Los nombres son obligatorios.')).toBeInTheDocument()
    expect(within(dialogo).getByText('Selecciona el tipo de documento.')).toBeInTheDocument()

    await user.click(within(dialogo).getByRole('button', { name: /^Tipo de documento:/ }))
    await user.click(await screen.findByRole('option', { name: /Cédula de ciudadanía/ }))
    await user.type(within(dialogo).getByLabelText('Número de documento'), '12AB')
    await user.type(within(dialogo).getByLabelText('Correo electrónico'), 'no-es-correo')
    await user.click(within(dialogo).getByRole('button', { name: 'Guardar' }))
    expect(within(dialogo).getByText(/no tiene un formato válido para Cédula/)).toBeInTheDocument()
    expect(within(dialogo).getByText('El correo no es válido.')).toBeInTheDocument()
    expect(fetch.mock.calls.some(([, init]) => init?.method === 'POST')).toBe(false)
  })

  it('muestra en el detalle los teléfonos y vehículos de la persona, sin vehículos si el módulo no está asignado', async () => {
    const user = userEvent.setup()
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (entrada) => {
      const url = String(entrada)
      if (url.includes(MIS_MODULOS)) return respuestaJson(modulosPermitidos('personas'))
      if (url.includes('/api/personas/catalogos')) return respuestaJson(CATALOGOS)
      if (url.endsWith('/api/personas/11')) return respuestaJson(DETALLE)
      return respuestaJson([PERSONA])
    })
    renderApp('/personas')

    await user.click(await screen.findByRole('button', { name: 'Ver detalle de Ana Gómez' }))
    const telefonos = await screen.findByRole('region', { name: 'Teléfonos de Ana Gómez' })
    expect(within(telefonos).getByText('+57 3001234567')).toBeInTheDocument()
    expect(within(telefonos).getByText(/Principal/)).toBeInTheDocument()
    expect(screen.queryByRole('region', { name: 'Vehículos de Ana Gómez' })).not.toBeInTheDocument()
    expect(screen.getByText('El módulo de vehículos no está habilitado para tu perfil.')).toBeInTheDocument()
  })

  it('agrega un teléfono validando el formato colombiano', async () => {
    const user = userEvent.setup()
    const fetch = vi.spyOn(globalThis, 'fetch').mockImplementation(async (entrada, init) => {
      const url = String(entrada)
      if (url.includes(MIS_MODULOS)) return respuestaJson(modulosPermitidos('personas', 'vehiculos'))
      if (url.includes('/api/personas/catalogos')) return respuestaJson(CATALOGOS)
      if (url.endsWith('/api/personas/11/telefonos') && init?.method === 'POST')
        return respuestaJson({ idTelefono: 6, idPersona: 11, codigoPais: '+57', numero: '6015550000', tipo: 'Fijo', principal: false, activo: true }, 201)
      if (url.endsWith('/api/personas/11')) return respuestaJson(DETALLE)
      return respuestaJson([PERSONA])
    })
    renderApp('/personas')

    await user.click(await screen.findByRole('button', { name: 'Ver detalle de Ana Gómez' }))
    expect(await screen.findByRole('region', { name: 'Vehículos de Ana Gómez' })).toBeInTheDocument()
    expect(screen.getByText(/compartido con 1 persona/)).toBeInTheDocument()
    const telefonos = screen.getByRole('region', { name: 'Teléfonos de Ana Gómez' })
    await user.click(within(telefonos).getByRole('button', { name: '+ Agregar teléfono' }))
    const subformulario = within(telefonos).getByRole('group', { name: 'Nuevo teléfono' })
    await user.type(within(subformulario).getByLabelText('Número'), '12345')
    await user.click(within(subformulario).getByRole('button', { name: 'Guardar teléfono' }))
    expect(within(subformulario).getByText(/10 dígitos/)).toBeInTheDocument()

    await user.click(within(subformulario).getByRole('button', { name: /^Tipo de teléfono:/ }))
    await user.click(await screen.findByRole('option', { name: 'Fijo' }))
    await user.clear(within(subformulario).getByLabelText('Número'))
    await user.type(within(subformulario).getByLabelText('Número'), '601 555 0000')
    await user.click(within(subformulario).getByRole('button', { name: 'Guardar teléfono' }))

    const envio = fetch.mock.calls.find(([url, init]) => String(url).endsWith('/api/personas/11/telefonos') && init?.method === 'POST')
    expect(JSON.parse(String(envio?.[1]?.body))).toMatchObject({ codigoPais: '+57', numero: '601 555 0000', tipo: 'Fijo' })
  })

  describe('foto y dispositivos', () => {
    beforeEach(() => {
      let n = 0
      vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: vi.fn(() => `blob:foto-${++n}`), revokeObjectURL: vi.fn() }))
    })
    afterEach(() => vi.unstubAllGlobals())

    const CON_FOTO = { ...PERSONA, tieneFoto: true }
    const DISPOSITIVOS = [
      { idDispositivo: 4, idPersona: 11, idTipoDispositivo: 2, tipoDispositivo: 'Portátil', codigoIdentificador: 'SN-123', serial: null, marca: 'Dell', modelo: null, color: null, descripcion: null, activo: true, creadoEn: '2026-10-26T12:00:00Z' },
    ]

    function simular(modulos = modulosPermitidos('personas', 'vehiculos', 'dispositivos')) {
      return vi.spyOn(globalThis, 'fetch').mockImplementation(async (entrada, init) => {
        const url = String(entrada)
        if (url.includes(MIS_MODULOS)) return respuestaJson(modulos)
        if (url.includes('/api/personas/catalogos')) return respuestaJson(CATALOGOS)
        if (url.endsWith('/api/personas/11/foto')) return new Response('png', { status: 200, headers: { 'Content-Type': 'image/png' } })
        if (url.endsWith('/api/dispositivos/tipos')) return respuestaJson([{ idTipoDispositivo: 2, nombre: 'Portátil', descripcion: null, activo: true }])
        if (url.endsWith('/api/personas/11/dispositivos') && init?.method === 'POST')
          return respuestaJson({ ...DISPOSITIVOS[0], idDispositivo: 5, codigoIdentificador: 'TAB-9' }, 201)
        if (url.endsWith('/api/personas/11/dispositivos')) return respuestaJson(DISPOSITIVOS)
        if (url.endsWith('/api/personas/11')) return respuestaJson({ ...DETALLE, tieneFoto: true })
        return respuestaJson([CON_FOTO])
      })
    }

    it('muestra la foto guardada en el detalle y en la edición, y quién registró a la persona', async () => {
      const user = userEvent.setup()
      simular()
      renderApp('/personas')

      await user.click(await screen.findByRole('button', { name: 'Ver detalle de Ana Gómez' }))
      const dialogo = await screen.findByRole('dialog', { name: 'Ana Gómez' })
      expect(await within(dialogo).findByRole('img', { name: 'Foto de Ana Gómez' })).toHaveAttribute('src', expect.stringMatching(/^blob:/))
      expect(within(dialogo).getByText(/operador@ejemplo\.test/)).toBeInTheDocument()

      await user.click(within(dialogo).getByRole('button', { name: 'Editar datos' }))
      const edicion = await screen.findByRole('dialog', { name: 'Editar persona' })
      expect(await within(edicion).findByRole('img', { name: 'Foto de Ana Gómez' })).toBeInTheDocument()
      expect(within(edicion).getByRole('button', { name: 'Quitar' })).toBeInTheDocument()
    })

    it('previsualiza la nueva foto, valida formato y tamaño y al descartarla conserva la actual', async () => {
      const user = userEvent.setup({ applyAccept: false })
      const fetch = simular()
      renderApp('/personas')

      await user.click(await screen.findByRole('button', { name: 'Editar Ana Gómez' }))
      const edicion = await screen.findByRole('dialog', { name: 'Editar persona' })
      const input = within(edicion).getByLabelText('Seleccionar foto')

      await user.upload(input, new File(['gif'], 'foto.gif', { type: 'image/gif' }))
      expect(within(edicion).getByRole('alert')).toHaveTextContent('La foto debe ser PNG, JPEG o WebP.')
      await user.upload(input, new File([new Uint8Array(2 * 1024 * 1024 + 1)], 'grande.png', { type: 'image/png' }))
      expect(within(edicion).getByRole('alert')).toHaveTextContent('La foto no puede superar 2 MB.')

      await user.upload(input, new File(['png'], 'nueva.png', { type: 'image/png' }))
      expect(within(edicion).getByRole('img', { name: 'Vista previa de la foto' })).toBeInTheDocument()
      await user.click(within(edicion).getByRole('button', { name: 'Descartar selección' }))
      expect(await within(edicion).findByRole('img', { name: 'Foto de Ana Gómez' })).toBeInTheDocument()

      await user.click(within(edicion).getByRole('button', { name: 'Guardar' }))
      await vi.waitFor(() => expect(fetch.mock.calls.some(([u, i]) => String(u).endsWith('/api/personas/11') && i?.method === 'PUT')).toBe(true))
      // Sin reemplazo, la foto actual no se carga de nuevo ni se elimina.
      expect(fetch.mock.calls.some(([u, i]) => String(u).endsWith('/foto') && (i?.method === 'POST' || i?.method === 'DELETE'))).toBe(false)
    })

    it('lista y agrega dispositivos de la persona validando los obligatorios', async () => {
      const user = userEvent.setup()
      const fetch = simular()
      renderApp('/personas')

      await user.click(await screen.findByRole('button', { name: 'Ver detalle de Ana Gómez' }))
      const seccion = await screen.findByRole('region', { name: 'Dispositivos de Ana Gómez' })
      expect(await within(seccion).findByText('SN-123')).toBeInTheDocument()

      await user.click(within(seccion).getByRole('button', { name: '+ Agregar dispositivo' }))
      const formulario = within(seccion).getByRole('group', { name: 'Nuevo dispositivo' })
      await user.click(within(formulario).getByRole('button', { name: 'Guardar dispositivo' }))
      expect(within(formulario).getByText('Selecciona el tipo de dispositivo.')).toBeInTheDocument()
      expect(within(formulario).getByText('El identificador es obligatorio.')).toBeInTheDocument()

      // Autocompletar: se busca sin tildes ni mayúsculas; un nombre que ya existe no ofrece crearlo de nuevo.
      const campoTipo = within(formulario).getByRole('combobox', { name: 'Tipo de dispositivo' })
      await user.type(campoTipo, 'PORTATIL')
      expect(screen.getByRole('option', { name: /Crear nuevo tipo/ })).toBeInTheDocument()
      await user.clear(campoTipo)
      await user.type(campoTipo, ' portátil ')
      expect(screen.queryByRole('option', { name: /Crear nuevo tipo/ })).not.toBeInTheDocument()
      await user.click(await screen.findByRole('option', { name: 'Portátil' }))
      expect(campoTipo).toHaveValue('Portátil')
      await user.type(within(formulario).getByLabelText('Identificador'), 'TAB-9')
      await user.click(within(formulario).getByRole('button', { name: 'Guardar dispositivo' }))

      await vi.waitFor(() => expect(fetch.mock.calls.some(([u, i]) => String(u).endsWith('/api/personas/11/dispositivos') && i?.method === 'POST')).toBe(true))
      const envio = fetch.mock.calls.find(([u, i]) => String(u).endsWith('/api/personas/11/dispositivos') && i?.method === 'POST')
      const cuerpo = JSON.parse(String(envio?.[1]?.body))
      expect(cuerpo).toMatchObject({ idTipoDispositivo: 2, codigoIdentificador: 'TAB-9' })
      expect(cuerpo).not.toHaveProperty('idPersonaResponsable')
      expect(cuerpo).not.toHaveProperty('idOrganizacion')
    })

    function simularTipos(tipos: { idTipoDispositivo: number; nombre: string; descripcion: string | null; activo: boolean }[], alCrear?: (nombre: string) => Response) {
      return vi.spyOn(globalThis, 'fetch').mockImplementation(async (entrada, init) => {
        const url = String(entrada)
        if (url.includes(MIS_MODULOS)) return respuestaJson(modulosPermitidos('personas', 'vehiculos', 'dispositivos'))
        if (url.includes('/api/personas/catalogos')) return respuestaJson(CATALOGOS)
        if (url.endsWith('/api/dispositivos/tipos') && init?.method === 'POST') {
          const nombre = JSON.parse(String(init.body)).nombre as string
          if (alCrear) return alCrear(nombre)
          const creado = { idTipoDispositivo: 7, nombre, descripcion: null, activo: true }
          tipos.push(creado)
          return respuestaJson(creado, 201)
        }
        if (url.endsWith('/api/dispositivos/tipos')) return respuestaJson(tipos)
        if (url.endsWith('/api/personas/11/dispositivos')) return respuestaJson([])
        if (url.endsWith('/api/personas/11')) return respuestaJson(DETALLE)
        return respuestaJson([PERSONA])
      })
    }

    async function abrirNuevoDispositivo(user: ReturnType<typeof userEvent.setup>) {
      renderApp('/personas')
      await user.click(await screen.findByRole('button', { name: 'Ver detalle de Ana Gómez' }))
      const seccion = await screen.findByRole('region', { name: 'Dispositivos de Ana Gómez' })
      await user.click(await within(seccion).findByRole('button', { name: '+ Agregar dispositivo' }))
      return { seccion, campo: await within(seccion).findByRole('combobox', { name: 'Tipo de dispositivo' }) }
    }

    it('crea un tipo nuevo desde el autocompletado sin salir del formulario y lo deja seleccionado', async () => {
      const user = userEvent.setup()
      const fetch = simularTipos([])
      const { seccion, campo } = await abrirNuevoDispositivo(user)

      await user.type(campo, '  Tablet   Pro ')
      await user.click(await screen.findByRole('option', { name: /Crear nuevo tipo de dispositivo: «Tablet Pro»/ }))
      await vi.waitFor(() => expect(fetch.mock.calls.some(([u, i]) => String(u).endsWith('/api/dispositivos/tipos') && i?.method === 'POST')).toBe(true))
      const envio = fetch.mock.calls.find(([u, i]) => String(u).endsWith('/api/dispositivos/tipos') && i?.method === 'POST')!
      // Viaja normalizado (sin espacios sobrantes).
      expect(JSON.parse(String(envio[1]!.body))).toEqual({ nombre: 'Tablet Pro', descripcion: null })
      // El tipo creado queda elegido y el formulario sigue abierto (no se envía el dispositivo).
      await vi.waitFor(() => expect(campo).toHaveValue('Tablet Pro'))
      expect(within(seccion).getByText('Tipo «Tablet Pro» creado y seleccionado.')).toBeInTheDocument()
      expect(within(seccion).getByRole('group', { name: 'Nuevo dispositivo' })).toBeInTheDocument()
      expect(fetch.mock.calls.some(([u, i]) => String(u).endsWith('/api/personas/11/dispositivos') && i?.method === 'POST')).toBe(false)
    })

    it('si el tipo ya existía (otro usuario lo creó) selecciona el existente en lugar de duplicarlo', async () => {
      const user = userEvent.setup()
      const existente = { idTipoDispositivo: 9, nombre: 'Cámara', descripcion: null, activo: true }
      const tipos: typeof existente[] = []
      // El servidor ya lo tiene (lo creó otro usuario): responde 409 con el existente y el catálogo lo incluye.
      simularTipos(tipos, () => { tipos.push(existente); return respuestaJson({ status: 409, title: 'Conflicto', detail: 'Ya existe el tipo de dispositivo «Cámara».', tipoExistente: existente }, 409) })
      const { seccion, campo } = await abrirNuevoDispositivo(user)

      await user.type(campo, 'CÁMARA{Enter}')
      await vi.waitFor(() => expect(campo).toHaveValue('Cámara'))
      expect(within(seccion).getByText('Ya existía el tipo «Cámara»: quedó seleccionado.')).toBeInTheDocument()
      expect(within(seccion).queryByRole('alert')).not.toBeInTheDocument()
    })

    it('sin Dispositivos·Añadir no hay forma de llegar a un selector vacío', async () => {
      const user = userEvent.setup()
      vi.spyOn(globalThis, 'fetch').mockImplementation(async (entrada) => {
        const url = String(entrada)
        if (url.includes(MIS_MODULOS)) return respuestaJson([moduloConAcciones('personas', { consultar: true, editar: true }), moduloConAcciones('dispositivos', { consultar: true }, 2)])
        if (url.includes('/api/personas/catalogos')) return respuestaJson(CATALOGOS)
        if (url.endsWith('/api/dispositivos/tipos')) return respuestaJson([])
        if (url.endsWith('/api/personas/11/dispositivos')) return respuestaJson([])
        if (url.endsWith('/api/personas/11')) return respuestaJson(DETALLE)
        return respuestaJson([PERSONA])
      })
      renderApp('/personas')
      await user.click(await screen.findByRole('button', { name: 'Ver detalle de Ana Gómez' }))
      const seccion = await screen.findByRole('region', { name: 'Dispositivos de Ana Gómez' })
      expect(within(seccion).queryByRole('button', { name: '+ Agregar dispositivo' })).not.toBeInTheDocument()
    })

    it('sin el módulo de dispositivos no muestra la sección', async () => {
      const user = userEvent.setup()
      simular(modulosPermitidos('personas'))
      renderApp('/personas')

      await user.click(await screen.findByRole('button', { name: 'Ver detalle de Ana Gómez' }))
      expect(await screen.findByText('El módulo de dispositivos no está habilitado para tu perfil.')).toBeInTheDocument()
      expect(screen.queryByRole('region', { name: 'Dispositivos de Ana Gómez' })).not.toBeInTheDocument()
    })
  })
})
