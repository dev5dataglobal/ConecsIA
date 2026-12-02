import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { leerAccessToken, olvidarSesion } from './sesion'
import { renderApp, respuestaJson } from '../../test/render'

describe('Inicio de sesión real', () => {
  beforeEach(() => {
    sessionStorage.clear()
    olvidarSesion()
  })

  it('envía las credenciales al contrato de autenticación y conserva la sesión', async () => {
    const user = userEvent.setup()
    const fetch = vi.spyOn(globalThis, 'fetch').mockImplementation(async (entrada) => {
      const url = String(entrada)
      if (url.endsWith('/api/auth/login')) {
        return respuestaJson({
          accessToken: 'jwt-1',
          expiresAtUtc: '2030-01-01T00:00:00Z',
          usuario: { idUsuario: 1, correo: 'ana@ejemplo.test', activo: true },
        })
      }
      return respuestaJson({ status: 404, title: 'No encontrado' }, 404, 'application/problem+json')
    })

    renderApp('/ingresar')
    await user.type(await screen.findByLabelText('Correo electrónico'), 'ana@ejemplo.test')
    await user.type(screen.getByLabelText('Contraseña'), 'una-frase-larga')
    await user.click(screen.getByRole('button', { name: 'Ingresar' }))

    const login = fetch.mock.calls.find(([, init]) => init?.method === 'POST')?.[1]
    expect(String(login?.body)).toBe(
      JSON.stringify({ correo: 'ana@ejemplo.test', password: 'una-frase-larga', recordarme: false }),
    )
    expect(new Headers(login?.headers).get('Authorization')).toBeNull()
    expect(leerAccessToken()).toBe('jwt-1')
    expect(sessionStorage.getItem('conecsia.sesionIniciada')).toBe('1')
  })

  it('envía «Recordarme» y renueva el token vencido con la cookie de sesión', async () => {
    const user = userEvent.setup()
    let token = 'jwt-1'
    const fetch = vi.spyOn(globalThis, 'fetch').mockImplementation(async (entrada, init) => {
      const url = String(entrada)
      if (url.endsWith('/api/auth/login')) return respuestaJson({ accessToken: token, expiresAtUtc: '2030-01-01T00:00:00Z', usuario: { idUsuario: 2, correo: 'b@ejemplo.test', activo: true } })
      if (url.endsWith('/api/auth/renovar')) {
        token = 'jwt-2'
        return respuestaJson({ accessToken: token, expiresAtUtc: '2030-01-01T00:00:00Z', usuario: { idUsuario: 2, correo: 'b@ejemplo.test', activo: true } })
      }
      // El primer token "vence": el servidor responde 401 hasta que llegue el renovado.
      const autorizacion = new Headers(init?.headers).get('Authorization')
      if (autorizacion !== 'Bearer jwt-2') return respuestaJson({ status: 401, title: 'No autorizado' }, 401, 'application/problem+json')
      return respuestaJson([])
    })

    renderApp('/ingresar')
    await user.type(await screen.findByLabelText('Correo electrónico'), 'b@ejemplo.test')
    await user.type(screen.getByLabelText('Contraseña'), 'una-frase-larga')
    await user.click(screen.getByRole('checkbox', { name: 'Recordarme' }))
    await user.click(screen.getByRole('button', { name: 'Ingresar' }))

    const login = fetch.mock.calls.find(([url]) => String(url).endsWith('/api/auth/login'))?.[1]
    expect(JSON.parse(String(login?.body))).toMatchObject({ recordarme: true })
    await vi.waitFor(() => expect(leerAccessToken()).toBe('jwt-2'))
    const renovar = fetch.mock.calls.find(([url]) => String(url).endsWith('/api/auth/renovar'))?.[1]
    expect(new Headers(renovar?.headers).get('X-Conecsia-Sesion')).toBe('1')
    expect(localStorage.length + sessionStorage.length).toBeLessThanOrEqual(2)
    expect(JSON.stringify({ ...localStorage, ...sessionStorage })).not.toContain('jwt-')
  })

  it('presenta el error genérico y limpia la contraseña', async () => {
    const user = userEvent.setup()
    vi.spyOn(globalThis, 'fetch').mockImplementation(async () => {
      return respuestaJson({ status: 401, title: 'Error', detail: 'Credenciales incorrectas.' }, 401, 'application/problem+json')
    })

    renderApp('/ingresar')
    await user.type(await screen.findByLabelText('Correo electrónico'), 'x@ejemplo.test')
    await user.type(screen.getByLabelText('Contraseña'), 'incorrecta')
    await user.click(screen.getByRole('button', { name: 'Ingresar' }))

    expect(await screen.findByText('Credenciales incorrectas.')).toBeInTheDocument()
    expect(screen.getByLabelText('Contraseña')).toHaveValue('')
  })
})

describe('Recuperación de contraseña', () => {
  const GENERICO = 'Si el correo electrónico se encuentra registrado, recibirás instrucciones para restablecer tu contraseña.'
  const sinContenido = () => new Response(null, { status: 204 })
  const problema = (code: string, title: string, detail: string) =>
    respuestaJson({ status: 400, title, detail, code }, 400, 'application/problem+json')

  beforeEach(() => {
    sessionStorage.clear()
    olvidarSesion()
    window.history.replaceState(null, '', '/')
  })

  it('el enlace del login solicita el correo y muestra el mensaje genérico', async () => {
    const user = userEvent.setup()
    const fetch = vi.spyOn(globalThis, 'fetch').mockImplementation(async () => respuestaJson({ mensaje: GENERICO }, 202))

    renderApp('/ingresar')
    await user.click(await screen.findByRole('link', { name: '¿Olvidaste tu contraseña?' }))
    await user.type(await screen.findByLabelText('Correo electrónico'), ' x@ejemplo.test ')
    await user.click(screen.getByRole('button', { name: /Enviar instrucciones/ }))

    expect(await screen.findByRole('status')).toHaveTextContent(GENERICO)
    const solicitud = fetch.mock.calls.find(([url]) => String(url).endsWith('/api/auth/recuperar-contrasena'))?.[1]
    expect(String(solicitud?.body)).toBe(JSON.stringify({ correo: 'x@ejemplo.test' }))
    expect(screen.getByRole('link', { name: 'Volver al inicio de sesión' })).toHaveAttribute('href', '/ingresar')
  })

  it('no envía un correo con formato inválido', async () => {
    const user = userEvent.setup()
    const fetch = vi.spyOn(globalThis, 'fetch').mockImplementation(async () => respuestaJson({ mensaje: GENERICO }, 202))

    renderApp('/recuperar-contrasena')
    await user.type(await screen.findByLabelText('Correo electrónico'), 'no-es-correo')
    await user.click(screen.getByRole('button', { name: /Enviar instrucciones/ }))

    expect(await screen.findByRole('alert')).toHaveTextContent('formato válido')
    expect(fetch.mock.calls.some(([url]) => String(url).endsWith('/api/auth/recuperar-contrasena'))).toBe(false)
  })

  it('informa el límite de solicitudes', async () => {
    const user = userEvent.setup()
    vi.spyOn(globalThis, 'fetch').mockImplementation(async () =>
      respuestaJson({ status: 429, title: 'Demasiadas solicitudes' }, 429, 'application/problem+json'))

    renderApp('/recuperar-contrasena')
    await user.type(await screen.findByLabelText('Correo electrónico'), 'x@ejemplo.test')
    await user.click(screen.getByRole('button', { name: /Enviar instrucciones/ }))

    expect(await screen.findByRole('alert')).toHaveTextContent('demasiadas solicitudes')
  })

  it('valida el enlace al cargar, muestra los requisitos y confirma el restablecimiento', async () => {
    const user = userEvent.setup()
    window.history.replaceState(null, '', '/restablecer-contrasena#token=tok-123')
    const fetch = vi.spyOn(globalThis, 'fetch').mockImplementation(async () => sinContenido())

    renderApp('/restablecer-contrasena')
    const nueva = await screen.findByLabelText('Nueva contraseña')
    // El token se validó al cargar y se retiró de la barra de direcciones.
    const validar = fetch.mock.calls.find(([url]) => String(url).endsWith('/api/auth/restablecer-contrasena/validar'))?.[1]
    expect(String(validar?.body)).toBe(JSON.stringify({ token: 'tok-123' }))
    expect(window.location.hash).toBe('')

    const requisitos = screen.getByRole('list', { name: 'Requisitos de la contraseña' })
    await user.type(nueva, 'abc')
    expect(within(requisitos).getByText('Una letra minúscula').closest('li')).toHaveAttribute('data-ok')
    expect(within(requisitos).getByText('Una letra mayúscula').closest('li')).not.toHaveAttribute('data-ok')

    // Contraseñas distintas: no se envía.
    await user.clear(nueva)
    await user.type(nueva, 'Nueva-Clave-1')
    await user.type(screen.getByLabelText('Confirmar nueva contraseña'), 'Otra-Clave-1')
    await user.click(screen.getByRole('button', { name: /Restablecer contraseña/ }))
    expect(await screen.findByRole('alert')).toHaveTextContent('no coincide')
    expect(fetch.mock.calls.filter(([url]) => String(url).endsWith('/api/auth/restablecer-contrasena'))).toHaveLength(0)

    await user.clear(screen.getByLabelText('Confirmar nueva contraseña'))
    await user.type(screen.getByLabelText('Confirmar nueva contraseña'), 'Nueva-Clave-1')
    expect(within(requisitos).getByText('Las contraseñas coinciden').closest('li')).toHaveAttribute('data-ok')
    await user.click(screen.getByRole('button', { name: /Restablecer contraseña/ }))

    expect(await screen.findByRole('heading', { name: 'Contraseña restablecida' })).toBeInTheDocument()
    expect(screen.getByRole('status')).toHaveTextContent('se restableció correctamente')
    expect(screen.getByRole('link', { name: 'Volver al inicio de sesión' })).toHaveAttribute('href', '/ingresar')
    const envio = fetch.mock.calls.find(([url]) => String(url).endsWith('/api/auth/restablecer-contrasena'))?.[1]
    expect(JSON.parse(String(envio?.body))).toEqual({ token: 'tok-123', nuevaContrasena: 'Nueva-Clave-1', confirmacionContrasena: 'Nueva-Clave-1' })
  })

  it.each([
    ['ENLACE_RECUPERACION_VENCIDO', 'Enlace vencido', 'El enlace de recuperación venció. Solicita uno nuevo.'],
    ['ENLACE_RECUPERACION_UTILIZADO', 'Enlace ya utilizado', 'Este enlace ya se usó para restablecer la contraseña.'],
    ['ENLACE_RECUPERACION_INVALIDO', 'Enlace no válido', 'El enlace de recuperación no es válido.'],
  ])('muestra un mensaje claro cuando el enlace es %s', async (code, title, detail) => {
    window.history.replaceState(null, '', '/restablecer-contrasena#token=tok-x')
    vi.spyOn(globalThis, 'fetch').mockImplementation(async () => problema(code, title, detail))

    renderApp('/restablecer-contrasena')

    const alerta = await screen.findByRole('alert')
    expect(alerta).toHaveTextContent(title)
    expect(alerta).toHaveTextContent(detail)
    expect(screen.queryByLabelText('Nueva contraseña')).not.toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Solicitar un enlace nuevo' })).toHaveAttribute('href', '/recuperar-contrasena')
  })

  it('si el enlace vence mientras se llena el formulario, lo informa al enviar', async () => {
    const user = userEvent.setup()
    window.history.replaceState(null, '', '/restablecer-contrasena#token=tok-y')
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (entrada) =>
      String(entrada).endsWith('/validar') ? sinContenido() : problema('ENLACE_RECUPERACION_VENCIDO', 'Enlace vencido', 'El enlace de recuperación venció.'))

    renderApp('/restablecer-contrasena')
    await user.type(await screen.findByLabelText('Nueva contraseña'), 'Nueva-Clave-1')
    await user.type(screen.getByLabelText('Confirmar nueva contraseña'), 'Nueva-Clave-1')
    await user.click(screen.getByRole('button', { name: /Restablecer contraseña/ }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Enlace vencido')
    expect(screen.getByRole('link', { name: 'Solicitar un enlace nuevo' })).toBeInTheDocument()
  })

  it('sin token en el enlace no consulta al servidor', async () => {
    const fetch = vi.spyOn(globalThis, 'fetch').mockImplementation(async () => sinContenido())

    renderApp('/restablecer-contrasena')

    expect(await screen.findByRole('alert')).toHaveTextContent('Enlace no válido')
    expect(fetch.mock.calls.some(([url]) => String(url).includes('/restablecer-contrasena'))).toBe(false)
  })
})
