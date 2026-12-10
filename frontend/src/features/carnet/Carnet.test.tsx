import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { moduloConAcciones } from '../../test/modulos'
import { renderApp, respuestaJson } from '../../test/render'
import { guardarAccessToken, olvidarSesion } from '../sesion/sesion'
import { AccessCard } from './AccessCard'
import { extraerToken, type Carnet, type ValidacionQr } from './apiCarnet'
import { QrScanner } from './QrScanner'

const MARCA = { nombreComercial: 'Torre Norte', colorPrimario: '#12AB34', colorSecundario: '#222222', tieneLogo: true, piePagina: 'Cra 7 # 1-23' }
const ACTIVO: Carnet = {
  estado: 'ACTIVO', motivo: null, motivoTexto: null, consultadoEn: '2026-11-25T15:00:00Z', zonaHoraria: 'America/Bogota', consultadoLocal: '2026-11-25 10:00:00',
  marca: MARCA, nombre: 'Ana Pérez', tipoPersona: 'Visitante', documentoEnmascarado: '****5678', organizacion: 'Torre Norte', sede: 'Sede Norte',
  etiquetaDestino: 'Oficina', destino: '301', autorizador: 'Carlos Gómez', tieneFoto: false,
  vigencia: { modalidad: 'recurrente', desde: '2026-11-25', hasta: '2026-12-25', horaInicio: null, horaFin: null, franjas: [{ diaSemana: 1, dia: 'Lunes', horaInicio: '08:00', horaFin: '17:00' }] },
}
const INACTIVO = (motivo: Carnet['motivo'], motivoTexto: string): Carnet => ({ ...ACTIVO, estado: 'INACTIVO', motivo, motivoTexto })

function tokenFalso(payload: Record<string, unknown>) {
  const b64 = (o: unknown) => btoa(JSON.stringify(o)).replace(/=+$/, '')
  return `${b64({ alg: 'none' })}.${b64(payload)}.firma`
}

describe('AccessCard', () => {
  it('muestra ACTIVO en grande con la marca y los datos mínimos del acceso', () => {
    render(<AccessCard carnet={ACTIVO} reloj={false} />)
    expect(screen.getByRole('status')).toHaveTextContent('ACTIVO')
    expect(screen.getByRole('heading', { name: 'Ana Pérez' })).toBeInTheDocument()
    expect(screen.getByText('Documento ****5678')).toBeInTheDocument()
    expect(screen.getByText('Oficina')).toBeInTheDocument()
    expect(screen.getByText('301')).toBeInTheDocument()
    expect(screen.getByText(/Lun 08:00–17:00/)).toBeInTheDocument()
    expect(screen.getByText('Torre Norte')).toBeInTheDocument()
    expect(screen.getByLabelText('Carnet digital de acceso')).toHaveStyle({ '--cn-primario': '#12AB34' })
    expect(screen.getByText('10:00:00')).toBeInTheDocument() // hora de consulta
  })

  it.each([
    ['Vencido', 'El acceso ya venció.'],
    ['AunNoInicia', 'El acceso aún no inicia.'],
    ['FueraDeHorario', 'Fuera del horario permitido.'],
    ['Revocado', 'El acceso fue revocado, cancelado o reemplazado por uno nuevo.'],
    ['Agotado', 'El acceso ya fue utilizado.'],
  ] as const)('muestra INACTIVO con el motivo %s', (motivo, texto) => {
    render(<AccessCard carnet={INACTIVO(motivo, texto)} reloj={false} />)
    expect(screen.getByRole('status')).toHaveTextContent('INACTIVO')
    expect(screen.getByRole('status')).toHaveTextContent(texto)
  })

  it('con token inválido no muestra datos personales', () => {
    const invalido: Carnet = { ...INACTIVO('TokenInvalido', 'El código no es válido.'), nombre: null, destino: null, documentoEnmascarado: null, vigencia: null, tipoPersona: null }
    render(<AccessCard carnet={invalido} reloj={false} />)
    expect(screen.getByRole('status')).toHaveTextContent('INACTIVO')
    expect(screen.queryByRole('heading')).not.toBeInTheDocument()
    expect(screen.queryByText(/Documento/)).not.toBeInTheDocument()
  })

  it('avanza el reloj en vivo para que una captura de pantalla no sirva de comprobante', () => {
    vi.useFakeTimers()
    try {
      vi.setSystemTime(new Date('2026-11-25T15:00:00Z'))
      render(<AccessCard carnet={ACTIVO} />)
      const antes = screen.getByText(/^\d\d:\d\d:\d\d$/).textContent
      vi.advanceTimersByTime(3000)
      return waitFor(() => expect(screen.getByText(/^\d\d:\d\d:\d\d$/).textContent).not.toBe(antes))
    } finally {
      vi.useRealTimers()
    }
  })
})

describe('Ruta pública del carnet', () => {
  beforeEach(() => olvidarSesion())
  afterEach(() => vi.restoreAllMocks())

  it('abre el carnet con el token de la URL sin enviar credenciales', async () => {
    const fetch = vi.spyOn(globalThis, 'fetch').mockImplementation(async () => respuestaJson(ACTIVO))
    renderApp('/acceso/v/abc.def')

    expect(await screen.findByRole('heading', { name: 'Ana Pérez' })).toBeInTheDocument()
    expect(screen.getByRole('status')).toHaveTextContent('ACTIVO')
    const [url, init] = fetch.mock.calls[0]!
    expect(String(url)).toContain('/api/publico/carnet/abc.def')
    expect(init).toMatchObject({ credentials: 'omit', cache: 'no-store' })
  })

  it('muestra INACTIVO cuando el servidor lo indica', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(async () => respuestaJson(INACTIVO('Revocado', 'El acceso fue revocado, cancelado o reemplazado por uno nuevo.')))
    renderApp('/acceso/v/viejo')
    expect(await screen.findByText('INACTIVO')).toBeInTheDocument()
    expect(screen.getByText(/revocado/i)).toBeInTheDocument()
  })

  it('avisa si el servidor limita las consultas', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(async () => new Response('', { status: 429 }))
    renderApp('/acceso/v/x')
    expect(await screen.findByRole('alert', {}, { timeout: 3000 })).toHaveTextContent(/Demasiadas consultas/)
  })
})

describe('extraerToken', () => {
  it('acepta la URL completa del QR o el token suelto', () => {
    expect(extraerToken('https://app.conecsia.co/acceso/v/abc.def')).toBe('abc.def')
    expect(extraerToken('  abc.def  ')).toBe('abc.def')
    expect(extraerToken('http://x/acceso/v/abc.def?x=1#y')).toBe('abc.def')
  })
})

const camara = vi.hoisted(() => ({ onLectura: null as null | ((texto: string) => void), iniciar: vi.fn(), detener: vi.fn(), fallar: false, imagen: null as string | null }))
vi.mock('html5-qrcode', () => ({
  Html5Qrcode: class {
    async start(_c: unknown, _cfg: unknown, ok: (texto: string) => void) {
      camara.iniciar()
      if (camara.fallar) throw new Error('sin permiso')
      camara.onLectura = ok
    }
    async stop() { camara.detener() }
    clear() { /* nada */ }
    async scanFile() { if (camara.imagen === null) throw new Error('sin QR'); return camara.imagen }
  },
}))

describe('QrScanner', () => {
  beforeEach(() => { camara.onLectura = null; camara.fallar = false; camara.imagen = null; camara.iniciar.mockClear(); camara.detener.mockClear() })
  const png = () => new File(['x'], 'qr.png', { type: 'image/png' })

  it('entrega el token leído de una imagen cargada (URL completa)', async () => {
    camara.imagen = 'https://x.co/acceso/v/tok.123'
    const onToken = vi.fn()
    render(<QrScanner onToken={onToken} />)
    await userEvent.upload(screen.getByLabelText('Imagen del código QR'), png())
    await waitFor(() => expect(onToken).toHaveBeenCalledExactlyOnceWith('tok.123'))
  })

  it('avisa si la imagen no contiene un QR legible', async () => {
    const onToken = vi.fn()
    render(<QrScanner onToken={onToken} />)
    await userEvent.upload(screen.getByLabelText('Imagen del código QR'), png())
    expect(await screen.findByRole('alert')).toHaveTextContent(/No se encontró un código QR/)
    expect(onToken).not.toHaveBeenCalled()
  })

  it('lee con la cámara una sola vez aunque el QR siga a la vista', async () => {
    const onToken = vi.fn()
    render(<QrScanner onToken={onToken} />)
    await userEvent.click(screen.getByRole('button', { name: 'Escanear con la cámara' }))
    await waitFor(() => expect(camara.onLectura).not.toBeNull())
    camara.onLectura!('https://x.co/acceso/v/tok.9')
    camara.onLectura!('https://x.co/acceso/v/tok.9')
    expect(onToken).toHaveBeenCalledExactlyOnceWith('tok.9')
    await userEvent.click(screen.getByRole('button', { name: 'Detener cámara' }))
    await waitFor(() => expect(camara.detener).toHaveBeenCalled())
  })

  it('si la cámara falla avisa y deja la carga de imagen', async () => {
    camara.fallar = true
    render(<QrScanner onToken={vi.fn()} />)
    await userEvent.click(screen.getByRole('button', { name: 'Escanear con la cámara' }))
    expect(await screen.findByRole('alert')).toHaveTextContent(/No se pudo usar la cámara/)
    expect(screen.getByLabelText('Imagen del código QR')).toBeEnabled()
  })
})

describe('Validación operativa', () => {
  beforeEach(() => {
    olvidarSesion()
    guardarAccessToken(tokenFalso({ sub: '9', organization_id: '1' }))
  })
  afterEach(() => vi.restoreAllMocks())

  const VALIDACION = (dentro: boolean, carnet: Carnet = ACTIVO): ValidacionQr => ({
    carnet, idAutorizacion: 40, idSede: 1, idPermanenciaAbierta: dentro ? 77 : null,
    ultimosMovimientos: dentro ? [{ idMovimiento: 5, tipoMovimiento: 'Entrada', resultado: 'Confirmado', puntoAcceso: 'Portería', ocurridoEn: '2026-11-25T15:00:00Z' }] : [],
  })
  const OPCIONES = { categorias: [], sedes: [], areas: [], anfitriones: [], puntosAcceso: [{ id: 9, idSede: 1, nombre: 'Portería', modoAcceso: 'Ambos' }], permitePermanente: false, fueraDeHorario: 'Bloquear' }

  const DENTRO = {
    idPermanencia: 77, idAutorizacion: 40, idPersona: 3, persona: 'Ana Pérez', documentoPersona: '12345678', categoria: 'Visitante', idSede: 1, sede: 'Sede Norte',
    area: '301', anfitrion: null, puntoEntrada: 'Portería', entradaEn: '2026-11-25T15:00:00Z', segundosDentro: 60, zonaHoraria: 'America/Bogota', objetosDentro: [],
  }

  function simular(validaciones: ValidacionQr[], movimientos: { url: string; init?: RequestInit }[], presencia: unknown[] = []) {
    let n = 0
    return vi.spyOn(globalThis, 'fetch').mockImplementation(async (entrada, init) => {
      const url = String(entrada)
      if (url.includes('/api/app-modulos/mios')) return respuestaJson([moduloConAcciones('registro', { consultar: true, anadir: true, editar: true })])
      if (url.includes('/api/accesos/opciones')) return respuestaJson(OPCIONES)
      if (url.includes('/api/accesos/presencia')) return respuestaJson(presencia)
      if (url.includes('/api/accesos/validar-qr')) return respuestaJson(validaciones[Math.min(n++, validaciones.length - 1)])
      if (url.includes('/entrada') || url.includes('/salida')) { movimientos.push({ url, init }); return respuestaJson({ idAutorizacion: 40, idVisita: 1, idMovimiento: 9, idPermanencia: 77, tipoMovimiento: 'Entrada', ocurridoEn: '2026-11-25T15:00:00Z', alertas: [], objetosDentro: [] }) }
      return respuestaJson({})
    })
  }

  it('escanea, muestra ACTIVO y registra la entrada con Idempotency-Key', async () => {
    const movimientos: { url: string; init?: RequestInit }[] = []
    const fetch = simular([VALIDACION(false), VALIDACION(true)], movimientos)
    renderApp('/registro')

    camara.imagen = 'tok.abc'
    await userEvent.upload(await screen.findByLabelText('Imagen del código QR'), new File(['x'], 'qr.png', { type: 'image/png' }))
    const resultado = await screen.findByRole('region', { name: 'Resultado de la validación' })
    expect(within(resultado).getByRole('status')).toHaveTextContent('ACTIVO')
    const validar = fetch.mock.calls.find(([u]) => String(u).includes('validar-qr'))!
    expect(JSON.parse(String(validar[1]!.body))).toMatchObject({ token: 'tok.abc' })

    await userEvent.click(within(resultado).getByRole('button', { name: 'Registrar entrada' }))
    await waitFor(() => expect(movimientos).toHaveLength(1))
    expect(movimientos[0]!.url).toContain('/api/accesos/40/entrada')
    expect(new Headers(movimientos[0]!.init!.headers).get('Idempotency-Key')).toBeTruthy()
    // Tras registrar se vuelve a validar: la persona figura dentro y se habilita la salida.
    expect(await screen.findByText('La persona está dentro de la instalación')).toBeInTheDocument()
    expect(screen.getByText(/Entrada registrada a las/)).toBeInTheDocument()
    // La acción principal pasa a ser la salida (una sola acción según el estado).
    expect(within(resultado).getByRole('button', { name: 'Registrar salida' })).toBeEnabled()
    expect(within(resultado).queryByRole('button', { name: 'Registrar entrada' })).not.toBeInTheDocument()
  })

  it('Registro ya no lista a quienes están dentro: está en la sección Ingresos (ADR-036)', async () => {
    simular([VALIDACION(false)], [], [DENTRO])
    renderApp('/registro')

    const secciones = await screen.findByRole('navigation', { name: 'Secciones de registro' })
    expect(within(secciones).getByRole('link', { name: /Registro/ })).toHaveAttribute('aria-current', 'page')
    expect(within(secciones).getByRole('link', { name: /Ingresos/ })).toHaveAttribute('href', '/registro/ingresos')
    expect(within(secciones).queryByRole('link', { name: /Personas/ })).not.toBeInTheDocument()
    expect(await screen.findByLabelText('Imagen del código QR')).toBeInTheDocument()
    expect(screen.queryByRole('region', { name: 'Personas dentro' })).not.toBeInTheDocument()
  })

  it('Ingresos: registra la salida desde la lista de personas dentro', async () => {
    const movimientos: { url: string; init?: RequestInit }[] = []
    simular([VALIDACION(false)], movimientos, [DENTRO])
    renderApp('/registro/ingresos')

    expect(await screen.findByRole('link', { name: /Ingresos/ })).toHaveAttribute('aria-current', 'page')
    const lista = await screen.findByRole('region', { name: 'Personas dentro' })
    expect(await within(lista).findByText('Ana Pérez')).toBeInTheDocument()
    await userEvent.click(within(lista).getByRole('button', { name: 'Registrar salida' }))
    await userEvent.click(within(lista).getByRole('button', { name: 'Confirmar salida' }))
    await waitFor(() => expect(movimientos).toHaveLength(1))
    expect(movimientos[0]!.url).toContain('/api/accesos/permanencias/77/salida')
    expect(new Headers(movimientos[0]!.init!.headers).get('Idempotency-Key')).toBeTruthy()
  })

  it('con el acceso INACTIVO no permite registrar la entrada', async () => {
    simular([VALIDACION(false, INACTIVO('Vencido', 'El acceso ya venció.'))], [])
    renderApp('/registro')

    camara.imagen = 'viejo'
    await userEvent.upload(await screen.findByLabelText('Imagen del código QR'), new File(['x'], 'qr.png', { type: 'image/png' }))
    const resultado = await screen.findByRole('region', { name: 'Resultado de la validación' })
    expect(within(resultado).getByRole('status')).toHaveTextContent('INACTIVO')
    expect(within(resultado).getByRole('button', { name: 'Registrar entrada' })).toBeDisabled()
  })

  it('sin Consultar no ofrece la pestaña Ingresos ni deja ver la lista', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (entrada) =>
      String(entrada).includes('/api/app-modulos/mios') ? respuestaJson([moduloConAcciones('registro', { anadir: true })]) : respuestaJson({}))
    renderApp('/registro/ingresos')
    expect(await screen.findByText(/no tiene permiso para consultar quién está dentro/)).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: /Ingresos/ })).not.toBeInTheDocument()
    expect(screen.queryByRole('region', { name: 'Personas dentro' })).not.toBeInTheDocument()
  })

  it('sin permiso para añadir no ofrece el lector', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (entrada) =>
      String(entrada).includes('/api/app-modulos/mios') ? respuestaJson([moduloConAcciones('registro', { consultar: true })])
        : String(entrada).includes('/api/accesos/presencia') ? respuestaJson([]) : respuestaJson({}))
    renderApp('/registro')
    expect(await screen.findByText(/no puede escanear códigos/)).toBeInTheDocument()
    expect(screen.queryByLabelText('Imagen del código QR')).not.toBeInTheDocument()
  })
})
