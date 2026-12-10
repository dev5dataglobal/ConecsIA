import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import { rutas } from '../../app/rutas'
import { CONTACTO_VACIO, enviarContacto, validarContacto } from './contacto'

function abrir(ruta = '/presentacion') {
  render(<RouterProvider router={createMemoryRouter(rutas, { initialEntries: [ruta] })} />)
}

// Carga el árbol de rutas completo: en máquinas cargadas supera el límite por defecto de 5 s.
describe('PresentacionPage', { timeout: 20000 }, () => {
  it('se abre sin sesión y enlaza al inicio de sesión', async () => {
    abrir()
    expect(
      await screen.findByRole('heading', { level: 1, name: /Gestiona cada acceso/ }),
    ).toBeInTheDocument()
  })

  it('la raíz muestra la presentación a visitantes sin sesión', async () => {
    abrir('/')
    expect(
      await screen.findByRole('heading', { level: 1, name: /Gestiona cada acceso/ }),
    ).toBeInTheDocument()
    for (const a of screen.getAllByRole('link', { name: 'Iniciar sesión' }))
      expect(a).toHaveAttribute('href', '/ingresar')
  })

  it('valida el formulario del widget y envía al endpoint público con el motivo', async () => {
    const fetchSpy = vi
      .spyOn(globalThis, 'fetch')
      .mockResolvedValue(new Response(null, { status: 202 }))
    abrir()
    const u = userEvent.setup()
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    await u.click(screen.getByRole('button', { name: /Adquirir ConecsIA/ }))
    expect(screen.getByRole('dialog', { name: 'Comunícate con nosotros' })).toBeInTheDocument()
    expect(screen.getByLabelText('Tipo de solicitud')).toHaveValue('Adquirir ConecsIA')

    await u.click(screen.getByRole('button', { name: /Enviar solicitud/ }))
    expect(screen.getByLabelText('Nombre')).toHaveAttribute('aria-invalid', 'true')
    expect(screen.getByLabelText('Nombre')).toHaveFocus()
    expect(fetchSpy).not.toHaveBeenCalled()

    await u.type(screen.getByLabelText('Nombre'), 'Persona demo')
    await u.type(screen.getByLabelText('Organización'), 'Organización demo')
    await u.type(screen.getByLabelText('Correo electrónico'), 'demo@ejemplo.test')
    await u.selectOptions(screen.getByLabelText('Tipo de organización'), 'Coworking')
    await u.selectOptions(screen.getByLabelText('Tipo de solicitud'), 'Demostración personalizada')
    await u.type(screen.getByLabelText('Mensaje'), 'Controlar visitas en dos sedes.')
    await u.click(screen.getByRole('button', { name: /Enviar solicitud/ }))

    expect(await screen.findByText('¡Gracias por escribirnos!')).toBeInTheDocument()
    const [url, init] = fetchSpy.mock.calls[0]!
    expect(url).toBe('/api/publico/contactos')
    expect(JSON.parse(String(init?.body))).toMatchObject({
      organizacion: 'Organización demo',
      nombre: 'Persona demo',
      tipoOrganizacion: 'Coworking',
      mensaje: '[Demostración personalizada] Controlar visitas en dos sedes.',
      telefono: null,
      numeroSedes: null,
      sitioWeb: null,
    })
    fetchSpy.mockRestore()
  })

  it('no da el envío por hecho si el servidor falla y cierra el panel con Escape', async () => {
    const fetchSpy = vi
      .spyOn(globalThis, 'fetch')
      .mockResolvedValue(new Response(null, { status: 500 }))
    abrir()
    const u = userEvent.setup()
    await u.click(screen.getByRole('button', { name: 'Abrir formulario de contacto' }))
    await u.type(screen.getByLabelText('Nombre'), 'Persona demo')
    await u.type(screen.getByLabelText('Organización'), 'Organización demo')
    await u.type(screen.getByLabelText('Correo electrónico'), 'demo@ejemplo.test')
    await u.selectOptions(screen.getByLabelText('Tipo de organización'), 'Club')
    await u.type(screen.getByLabelText('Mensaje'), 'Necesito información.')
    await u.click(screen.getByRole('button', { name: /Enviar solicitud/ }))
    expect(await screen.findByRole('alert')).toHaveTextContent('no se ha enviado')
    expect(screen.getByLabelText('Nombre')).toHaveValue('Persona demo')

    await u.keyboard('{Escape}')
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Abrir formulario de contacto' })).toHaveFocus()
    fetchSpy.mockRestore()
  })

  it('la demostración del pase registra una entrada ficticia sin llamar a la API', async () => {
    const fetchSpy = vi.spyOn(globalThis, 'fetch')
    abrir()
    const u = userEvent.setup()
    await u.click(screen.getByRole('button', { name: 'Validar pase en vivo' }))
    expect(await screen.findByText('Acceso concedido', {}, { timeout: 2000 })).toBeInTheDocument()
    expect(screen.getByText(/Entrada registrada · Torniquete 01/)).toBeInTheDocument()
    expect(fetchSpy).not.toHaveBeenCalledWith(
      expect.stringContaining('/api/accesos'),
      expect.anything(),
    )
  })
})

describe('contacto', () => {
  it('exige los campos obligatorios y acepta opcionales vacíos', () => {
    expect(Object.keys(validarContacto(CONTACTO_VACIO)).sort()).toEqual([
      'correo',
      'mensaje',
      'nombre',
      'organizacion',
      'tipo',
    ])
    expect(validarContacto({ ...CONTACTO_VACIO, telefono: 'abc', sedes: '2,5' })).toMatchObject({
      telefono: expect.any(String),
      sedes: expect.any(String),
    })
  })

  it('traduce 400, 429 y errores de red sin dar el envío por hecho', async () => {
    const spy = vi.spyOn(globalThis, 'fetch')
    spy.mockResolvedValueOnce(new Response(null, { status: 400 }))
    await expect(enviarContacto(CONTACTO_VACIO)).rejects.toBe('datos')
    spy.mockResolvedValueOnce(new Response(null, { status: 429 }))
    await expect(enviarContacto(CONTACTO_VACIO)).rejects.toBe('limite')
    spy.mockResolvedValueOnce(new Response(null, { status: 500 }))
    await expect(enviarContacto(CONTACTO_VACIO)).rejects.toBe('red')
    spy.mockRejectedValueOnce(new TypeError('offline'))
    await expect(enviarContacto(CONTACTO_VACIO)).rejects.toBe('red')
    spy.mockRestore()
  })
})
