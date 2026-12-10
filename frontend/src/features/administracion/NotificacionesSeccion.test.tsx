import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { guardarAccessToken, olvidarSesion } from '../sesion/sesion'
import { renderApp, respuestaJson } from '../../test/render'
import { modulosPermitidos } from '../../test/modulos'

function tokenFalso(payload: Record<string, unknown>) {
  const b64 = (o: unknown) => btoa(JSON.stringify(o)).replace(/=+$/, '')
  return `${b64({ alg: 'none' })}.${b64(payload)}.firma`
}

const VARIABLES = ['organizacion', 'evento', 'descripcion', 'fecha_evento', 'hora_evento', 'nombre_visitante', 'identificacion_visitante', 'usuario_accion']
const REGLAS = { permisos: [], responsable: false, solicitante: false, responsablesArea: false, responsableSede: false, usuarios: [] }
function evento(codigo: string, categoria: string, nombre: string, extra: Record<string, unknown> = {}, catalogo: Record<string, unknown> = {}) {
  return {
    evento: {
      codigo, categoria, nombre, descripcion: `Descripción de ${nombre}`, obligatorio: false, correoDisponible: true, requiereUmbral: false, admiteRecordatorio: false,
      variables: VARIABLES, asuntoDefecto: `${nombre} · {{organizacion}}`, cuerpoDefecto: 'Hola,\n{{descripcion}}', ...catalogo,
    },
    personalizada: false, activo: true, alertaInterna: true, correo: false, prioridad: 'Media', reglas: { ...REGLAS, responsable: true },
    umbralMinutos: null, recordatorioMinutos: null, maximoRecordatorios: 3, agruparMinutos: 0, idPlantilla: null, version: 1, ...extra,
  }
}
// 9 de Visitas (dos páginas de 7), 2 de Autorizaciones, 1 de Seguridad.
const CATALOGO = [
  evento('autorizacion.solicitada', 'Autorizaciones', 'Solicitud de autorización', { prioridad: 'Alta', reglas: { ...REGLAS, permisos: [{ modulo: 'autorizaciones', accion: 'Editar' }], responsable: true } }),
  evento('autorizacion.proxima_vencer', 'Autorizaciones', 'Autorización próxima a vencer', {}, { requiereUmbral: true }),
  ...Array.from({ length: 9 }, (_, i) => evento(`visita.e${i + 1}`, 'Visitas', `Visita ${i + 1}`)),
  evento('ingreso.sin_autorizacion', 'Seguridad', 'Intento sin autorización', { correo: true }, { obligatorio: true }),
]
const OPCIONES = {
  correoConfigurado: true, modulos: [], usuarios: [], prioridades: ['Baja', 'Media', 'Alta', 'Critica'], acciones: ['Consultar', 'Anadir', 'Editar'],
  variables: VARIABLES.map((n) => ({
    nombre: n, descripcion: n, ejemplo: 'x', sensible: n === 'identificacion_visitante', opcional: false,
    etiqueta: n === 'nombre_visitante' ? 'Nombre de la persona' : n === 'identificacion_visitante' ? 'Documento (enmascarado)' : n,
    grupo: n.includes('visitante') ? 'Persona y visita' : 'Detalle del aviso',
  })),
}
type Escritura = { metodo: string; ruta: string; body?: Record<string, unknown> }

/** Simula el backend: paginación por categoría como el endpoint real y registro de las escrituras. */
function simularApi(escrituras: Escritura[] = []) {
  const consultas: URLSearchParams[] = []
  vi.spyOn(globalThis, 'fetch').mockImplementation(async (entrada, init) => {
    const url = new URL(String(entrada), 'http://x')
    const metodo = init?.method ?? 'GET'
    const ruta = url.pathname.replace('/api/notificaciones/configuracion', '')
    if (url.pathname.includes('/api/app-modulos/mios')) return respuestaJson(modulosPermitidos('config_notificaciones'))
    if (metodo !== 'GET') escrituras.push({ metodo, ruta, body: init?.body ? JSON.parse(String(init.body)) : undefined })
    if (ruta === '/eventos/pagina') {
      consultas.push(url.searchParams)
      const categoria = url.searchParams.get('categoria') ?? ''
      const pagina = Number(url.searchParams.get('pagina'))
      const tamano = Number(url.searchParams.get('tamano'))
      const filtrados = CATALOGO.filter((e) => !categoria || e.evento.categoria === categoria)
      const porCategoria = CATALOGO.reduce<Record<string, number>>((a, e) => ({ ...a, [e.evento.categoria]: (a[e.evento.categoria] ?? 0) + 1 }), {})
      return respuestaJson({ items: filtrados.slice((pagina - 1) * tamano, pagina * tamano), total: filtrados.length, pagina, tamano, porCategoria })
    }
    if (ruta === '/opciones') return respuestaJson(OPCIONES)
    if (ruta === '/plantillas/vista-previa') {
      const b = JSON.parse(String(init!.body))
      return respuestaJson({ asunto: `[ej] ${b.asunto}`, html: '<p>ok</p>', texto: 'ok', errores: b.cuerpo.includes('{{inexistente}}') ? ['La variable {{inexistente}} no existe.'] : [] })
    }
    const plantilla = { idPlantilla: 7, nombre: 'Correo', evento: 'autorizacion.solicitada', nombreEvento: '', asunto: '', cuerpo: '', activo: false, versionActual: 1,
      previsualizada: false, actualizadoEn: '2026-12-10T10:00:00Z', actualizadoPor: null, eventosQueLaUsan: [], versiones: [] }
    if (ruta === '/plantillas' && metodo === 'POST') return respuestaJson({ ...plantilla, ...JSON.parse(String(init!.body)) }, 201)
    if (ruta === '/plantillas/7/vista-previa') return respuestaJson({ asunto: 'x', html: '', texto: '', errores: [] })
    if (ruta === '/plantillas/7/activar') return respuestaJson({ ...plantilla, activo: true, previsualizada: true })
    if (metodo === 'PUT') return respuestaJson(CATALOGO[0])
    return respuestaJson([])
  })
  guardarAccessToken(tokenFalso({ sub: '9', organization_id: '1' }))
  renderApp('/administracion/notificaciones')
  return { consultas, u: userEvent.setup() }
}

const filas = () => screen.getAllByRole('row').filter((r) => within(r).queryAllByRole('switch').length > 0)
const sinVistaPrevia = (e: Escritura[]) => e.filter((x) => x.ruta !== '/plantillas/vista-previa')

describe('Configuración de alertas y notificaciones', () => {
  beforeEach(() => olvidarSesion())

  it('consulta por categoría en páginas de 7, con contadores, y reinicia la página al cambiar de categoría', async () => {
    const { consultas, u } = simularApi()
    const fila = (await screen.findByText('Solicitud de autorización', {}, { timeout: 5000 })).closest('tr')!
    expect(within(fila).getByText('Anfitrión · Usuarios con permiso')).toBeInTheDocument()
    expect(within(fila).getByRole('switch', { name: 'Correo: Solicitud de autorización' })).not.toBeChecked()
    expect(screen.getByText('Falta definir el tiempo: aún no avisa')).toBeInTheDocument()
    expect(consultas.at(-1)!.get('tamano')).toBe('7')
    expect(filas()).toHaveLength(7)
    expect(screen.getByRole('button', { name: /^Todas/ })).toHaveTextContent('12')
    expect(screen.getByRole('button', { name: /^Visitas/ })).toHaveTextContent('9')

    await u.click(screen.getByRole('button', { name: /^Visitas/ }))
    await screen.findByText('Visita 7')
    expect(consultas.at(-1)!.get('categoria')).toBe('Visitas')
    expect(filas()).toHaveLength(7)
    expect(screen.queryByText('Solicitud de autorización')).not.toBeInTheDocument()
    const paginacion = screen.getByRole('navigation', { name: 'Páginas de notificaciones' })
    expect(within(paginacion).getByText(/Página 1 de 2/)).toBeInTheDocument()
    expect(within(paginacion).getByRole('button', { name: 'Anterior' })).toBeDisabled()

    await u.click(within(paginacion).getByRole('button', { name: 'Siguiente' }))
    await screen.findByText('Visita 9')
    expect(filas()).toHaveLength(2)
    expect(within(screen.getByRole('navigation', { name: 'Páginas de notificaciones' })).getByRole('button', { name: 'Siguiente' })).toBeDisabled()

    await u.click(screen.getByRole('button', { name: /^Seguridad/ }))
    await screen.findByText('Intento sin autorización')
    expect(consultas.at(-1)!.get('pagina')).toBe('1')
    expect(filas()).toHaveLength(1)
  })

  it('activa el correo desde la tabla conservando el resto de la configuración', async () => {
    const escrituras: Escritura[] = []
    const { u } = simularApi(escrituras)
    await u.click(await screen.findByRole('switch', { name: 'Correo: Solicitud de autorización' }, { timeout: 5000 }))
    await screen.findByText(/correo activado/)
    expect(escrituras).toHaveLength(1)
    expect(escrituras[0]!.ruta).toBe('/eventos/autorizacion.solicitada')
    expect(escrituras[0]!.body).toMatchObject({ activo: true, alertaInterna: true, correo: true, prioridad: 'Alta', version: 1, idPlantilla: null,
      reglas: { permisos: [{ modulo: 'autorizaciones', accion: 'Editar' }], responsable: true } })
  })

  it('configura la notificación y su plantilla en el mismo modal y guarda ambas asociadas', async () => {
    const escrituras: Escritura[] = []
    const { u } = simularApi(escrituras)
    await u.click(await screen.findByRole('button', { name: 'Configurar Solicitud de autorización' }, { timeout: 5000 }))
    const dialogo = await screen.findByRole('dialog')
    expect(within(dialogo).getByText('Autorizaciones')).toBeInTheDocument()
    const pestanaPlantilla = within(dialogo).getByRole('tab', { name: /Plantilla del correo/ })
    // Sin correo, la plantilla no está disponible.
    expect(pestanaPlantilla).toBeDisabled()
    await u.click(within(dialogo).getByRole('switch', { name: /Correo electrónico/ }))
    expect(pestanaPlantilla).toBeEnabled()

    await u.click(pestanaPlantilla)
    // Parte del texto estándar del catálogo (no de textos fijos en el frontend).
    expect(within(dialogo).getByLabelText('Asunto')).toHaveValue('Solicitud de autorización · {{organizacion}}')
    expect(within(dialogo).getByText(/Texto estándar del sistema/)).toBeInTheDocument()
    // Variables del evento con su nombre legible; las sensibles no se permiten en el asunto.
    await u.click(within(dialogo).getByLabelText('Asunto'))
    expect(within(dialogo).getByRole('button', { name: 'Documento (enmascarado)' })).toBeDisabled()
    await u.click(within(dialogo).getByLabelText('Mensaje'))
    await u.click(within(dialogo).getByRole('button', { name: 'Nombre de la persona' }))
    expect((within(dialogo).getByLabelText('Mensaje') as HTMLTextAreaElement).value).toContain('{{nombre_visitante}}')

    await waitFor(() => expect(within(dialogo).getByRole('button', { name: 'Guardar' })).toBeEnabled(), { timeout: 3000 })
    await waitFor(() => expect(within(dialogo).getByText(/Cambios por guardar/)).toBeInTheDocument(), { timeout: 3000 })
    await u.click(within(dialogo).getByRole('button', { name: 'Guardar' }))
    await screen.findByText(/guardada con su plantilla de correo/)
    // Orden: plantilla creada, revisada (ADR-038), activada y luego asociada en la configuración.
    expect(sinVistaPrevia(escrituras).map((x) => `${x.metodo} ${x.ruta}`)).toEqual([
      'POST /plantillas', 'POST /plantillas/7/vista-previa', 'POST /plantillas/7/activar', 'PUT /eventos/autorizacion.solicitada',
    ])
    expect(escrituras.at(-1)!.body).toMatchObject({ correo: true, idPlantilla: 7, prioridad: 'Alta' })
  })

  it('no deja guardar una plantilla con errores y sin correo no exige plantilla', async () => {
    const escrituras: Escritura[] = []
    const { u } = simularApi(escrituras)
    await u.click(await screen.findByRole('button', { name: 'Configurar Solicitud de autorización' }, { timeout: 5000 }))
    const dialogo = await screen.findByRole('dialog')
    await u.click(within(dialogo).getByRole('switch', { name: /Correo electrónico/ }))
    await u.click(within(dialogo).getByRole('tab', { name: /Plantilla del correo/ }))
    await u.type(within(dialogo).getByLabelText('Mensaje'), ' {{{{inexistente}}')
    await within(dialogo).findByText('La variable {{inexistente}} no existe.', {}, { timeout: 3000 })
    expect(within(dialogo).getByRole('button', { name: 'Guardar' })).toBeDisabled()

    // Al apagar el correo se guarda solo la configuración, sin tocar plantillas.
    await u.click(within(dialogo).getByRole('tab', { name: /Configuración de la notificación/ }))
    await u.click(within(dialogo).getByRole('switch', { name: /Correo electrónico/ }))
    await u.click(within(dialogo).getByRole('button', { name: 'Guardar' }))
    await screen.findByText(/«Solicitud de autorización» guardada\./)
    const guardados = sinVistaPrevia(escrituras)
    expect(guardados.map((x) => `${x.metodo} ${x.ruta}`)).toEqual(['PUT /eventos/autorizacion.solicitada'])
    expect(guardados[0]!.body).toMatchObject({ correo: false, idPlantilla: null })
  })
})
