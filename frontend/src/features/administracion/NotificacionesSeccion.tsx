import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState, type FormEvent } from 'react'
import { useAcciones } from '../modulos/apiModulos'
import { leerOrganizacionActiva } from '../sesion/sesion'
import {
  cambiarEstadoPlantilla,
  consultarConfiguracionEventos,
  consultarEnvio,
  consultarEnvios,
  consultarEventosPagina,
  consultarHistorialEventos,
  consultarOpcionesConfiguracion,
  consultarPlantilla,
  crearPlantilla,
  editarPlantilla,
  fechaHora,
  guardarConfiguracionEvento,
  reintentarEnvio,
  restablecerConfiguracionEvento,
  TEXTO_ESTADO_ENVIO,
  TEXTO_PRIORIDAD,
  TONO_ESTADO_ENVIO,
  TONO_PRIORIDAD,
  vistaPreviaBorrador,
  vistaPreviaPlantilla,
  type ConfiguracionEvento,
  type OpcionesConfiguracion,
  type Plantilla,
  type Prioridad,
  type ReglasDestinatarios,
} from '../notificaciones/apiNotificaciones'
import { Icono } from '../../shared/ui/Icono'
import { BotonIcono, Buscador, Campo, Dialogo, Estado, EstadoConsulta, Filtro, Interruptor, Marco, Paginacion } from './componentes'
import { mensajeError, useAviso } from './utilidades'
import type { SeccionProps } from './secciones'
import '../notificaciones/notificaciones.css'

type Vista = 'eventos' | 'historial'
const VISTAS: { id: Vista; texto: string }[] = [
  { id: 'eventos', texto: 'Qué se notifica' },
  { id: 'historial', texto: 'Historial' },
]
/** Nombres visibles de las categorías del catálogo (el código lo define el backend). */
const CATEGORIAS: Record<string, string> = { Autorizaciones: 'Autorizaciones', Visitas: 'Visitas', Objetos: 'Vehículos y dispositivos', Seguridad: 'Seguridad' }
const nombreCategoria = (c: string) => CATEGORIAS[c] ?? c
const POR_PAGINA = 7

/**
 * Configuración de alertas y notificaciones por organización (ADR-038). La lista se consulta por categoría en páginas de 7
 * (paginada en el servidor). Cada notificación se configura en un solo modal con dos secciones: su comportamiento y la
 * plantilla de su correo, que queda asociada a la notificación. Las reglas (permisos, alcance por sede, variables válidas
 * por evento, revisión antes de activar una plantilla) viven en el backend.
 */
export function NotificacionesSeccion({ pestanas }: SeccionProps) {
  const acciones = useAcciones('config_notificaciones')
  const [vista, setVista] = useState<Vista>('eventos')
  const { avisar, aviso } = useAviso()
  const opciones = useQuery({ queryKey: ['notif-opciones', leerOrganizacionActiva()], queryFn: consultarOpcionesConfiguracion, enabled: acciones.consultar })
  // Misma consulta (y caché) que la primera página de «Todas»: solo se usa para el contador de la pestaña.
  const resumen = useQuery({
    queryKey: ['notif-eventos', 'pagina', leerOrganizacionActiva(), '', 1],
    queryFn: () => consultarEventosPagina({ categoria: '', pagina: 1, tamano: POR_PAGINA }),
    enabled: acciones.consultar,
  })
  const conteo: Partial<Record<Vista, number>> = { eventos: resumen.data ? Object.values(resumen.data.porCategoria).reduce((a, b) => a + b, 0) : undefined }
  return (
    <Marco titulo="Alertas y notificaciones" icono="alertas" pestanas={pestanas}
      descripcion="Elige qué situaciones te avisan, a quién y con qué correo.">
      {!acciones.consultar ? <Estado tipo="permiso" texto="Tu perfil no tiene permiso para consultar la configuración de notificaciones." /> : (
        <>
          <div className="ad-tabs nc-vistas" role="tablist" aria-label="Vistas de notificaciones">
            {VISTAS.map((v) => (
              <button key={v.id} type="button" role="tab" aria-selected={vista === v.id} onClick={() => setVista(v.id)}>
                {v.texto}{conteo[v.id] !== undefined && <span className="ad-tab-conteo">{conteo[v.id]}</span>}
              </button>
            ))}
          </div>
          {opciones.data && !opciones.data.correoConfigurado && (
            <p className="ad-mensaje" role="status">El servidor de correo no está configurado en este entorno: los correos quedarán en error hasta configurarlo (los avisos en la app funcionan igual).</p>
          )}
          {vista === 'eventos' && <EventosVista editar={acciones.editar} opciones={opciones.data} avisar={avisar} />}
          {vista === 'historial' && <HistorialVista editar={acciones.editar} avisar={avisar} />}
        </>
      )}
      {aviso}
    </Marco>
  )
}

// ---------- Utilidades compartidas ----------

type CambiosConfig = Partial<Pick<ConfiguracionEvento, 'activo' | 'alertaInterna' | 'correo'>>

/** Cuerpo para guardar una configuración a partir de la vigente, con cambios puntuales (lo demás se conserva). */
function cuerpoConfiguracion(c: ConfiguracionEvento, cambios: CambiosConfig = {}) {
  const obligatorio = c.evento.obligatorio
  return {
    activo: obligatorio || (cambios.activo ?? c.activo),
    alertaInterna: obligatorio || (cambios.alertaInterna ?? c.alertaInterna),
    correo: c.evento.correoDisponible && (cambios.correo ?? c.correo),
    prioridad: c.prioridad, reglas: c.reglas,
    umbralMinutos: c.umbralMinutos, recordatorioMinutos: c.recordatorioMinutos,
    maximoRecordatorios: c.recordatorioMinutos ? c.maximoRecordatorios : null,
    agruparMinutos: c.agruparMinutos || null,
    idPlantilla: c.idPlantilla,
    version: c.version,
  }
}

function resumenDestinatarios(r: ReglasDestinatarios) {
  const partes = [
    r.responsable && 'Anfitrión',
    r.solicitante && 'Quien lo solicitó',
    r.responsablesArea && 'Responsables del área',
    r.responsableSede && 'Responsable de la sede',
    r.permisos.length > 0 && 'Usuarios con permiso',
    r.usuarios.length > 0 && `${r.usuarios.length} ${r.usuarios.length === 1 ? 'persona específica' : 'personas específicas'}`,
  ].filter(Boolean)
  return partes.length ? partes.join(' · ') : 'Nadie'
}

/** Interruptor compacto para tablas (nombre accesible por aria-label). */
function Conmutador({ etiqueta, checked, disabled, onChange }: { etiqueta: string; checked: boolean; disabled?: boolean; onChange: (v: boolean) => void }) {
  return (
    <label className="nc-switch">
      <input type="checkbox" role="switch" aria-label={etiqueta} checked={checked} disabled={disabled} onChange={(ev) => onChange(ev.target.checked)} />
      <span className="ad-interruptor-pista" aria-hidden="true" />
    </label>
  )
}

const UNIDADES = [{ factor: 1, texto: 'minutos' }, { factor: 60, texto: 'horas' }, { factor: 1440, texto: 'días' }]

/** Duración que se guarda en minutos y se escribe en minutos, horas o días. `null` = sin valor. */
function Duracion({ etiqueta, minutos, onChange, vacio, ayuda }: { etiqueta: string; minutos: number | null; onChange: (m: number | null) => void; vacio: string; ayuda?: string }) {
  const [factor, setFactor] = useState(() => (minutos && minutos % 1440 === 0 ? 1440 : minutos && minutos % 60 === 0 ? 60 : 1))
  const [cantidad, setCantidad] = useState(minutos ? String(minutos / factor) : '')
  const emitir = (c: string, f: number) => {
    const n = Number(c)
    onChange(c.trim() === '' || !Number.isFinite(n) || n <= 0 ? null : Math.round(n * f))
  }
  return (
    <div className="ad-campo-grupo">
      <div className="ad-campo">
        <span>{etiqueta}</span>
        {/* div y no span: `.ad-campo > span` es el rótulo del campo y se muestra en bloque. */}
        <div className="nc-duracion">
          <input type="number" min={0} inputMode="decimal" aria-label={etiqueta} value={cantidad} placeholder={vacio}
            onChange={(ev) => { setCantidad(ev.target.value); emitir(ev.target.value, factor) }} />
          <select className="ad-select" aria-label={`Unidad de ${etiqueta.toLowerCase()}`} value={factor}
            onChange={(ev) => { const f = Number(ev.target.value); setFactor(f); emitir(cantidad, f) }}>
            {UNIDADES.map((u) => <option key={u.factor} value={u.factor}>{u.texto}</option>)}
          </select>
        </div>
      </div>
      {ayuda && <small className="ad-tenue">{ayuda}</small>}
    </div>
  )
}

function etiquetaUmbral(codigo: string) {
  if (codigo === 'autorizacion.proxima_vencer') return 'Avisar con esta anticipación'
  if (codigo === 'visita.sin_salida') return 'Avisar si no sale después de'
  return 'Avisar cuando la permanencia supere'
}

/** Valor que se estabiliza tras una pausa al escribir (para la vista previa en vivo). */
function useEstable<T>(valor: T, ms = 450) {
  const [estable, setEstable] = useState(valor)
  useEffect(() => {
    const t = window.setTimeout(() => setEstable(valor), ms)
    return () => window.clearTimeout(t)
  }, [valor, ms])
  return estable
}

/** Ajusta el iframe de la vista previa al alto del correo para que solo se desplace el formulario. */
function ajustarAlto(ev: { currentTarget: HTMLIFrameElement }) {
  const marco = ev.currentTarget
  const alto = marco.contentDocument?.documentElement.scrollHeight
  if (alto) marco.style.height = `${alto}px`
}

class ErrorPlantilla extends Error {}

// ---------- Qué se notifica ----------

function EventosVista({ editar, opciones, avisar }: { editar: boolean; opciones?: OpcionesConfiguracion; avisar: (m: string) => void }) {
  const queryClient = useQueryClient()
  const [edicion, setEdicion] = useState<ConfiguracionEvento | null>(null)
  const [categoria, setCategoria] = useState('')
  const [pagina, setPagina] = useState(1)
  const eventos = useQuery({
    queryKey: ['notif-eventos', 'pagina', leerOrganizacionActiva(), categoria, pagina],
    queryFn: () => consultarEventosPagina({ categoria, pagina, tamano: POR_PAGINA }),
    placeholderData: keepPreviousData,
  })
  const porCategoria = eventos.data?.porCategoria ?? {}
  const categorias = [...Object.keys(CATEGORIAS).filter((c) => c in porCategoria), ...Object.keys(porCategoria).filter((c) => !(c in CATEGORIAS))]
  const totalTodas = Object.values(porCategoria).reduce((a, b) => a + b, 0)
  const items = eventos.data?.items ?? []
  const total = eventos.data?.total ?? 0
  const paginas = Math.max(1, Math.ceil(total / POR_PAGINA))
  const elegirCategoria = (c: string) => { setCategoria(c); setPagina(1) }
  // En «Todas» la página se separa por categoría, en el orden en que llega del servidor.
  const grupos = items.reduce<{ categoria: string; items: ConfiguracionEvento[] }[]>((acc, c) => {
    const ultimo = acc[acc.length - 1]
    if (ultimo && ultimo.categoria === c.evento.categoria) ultimo.items.push(c)
    else acc.push({ categoria: c.evento.categoria, items: [c] })
    return acc
  }, [])
  const cambiar = useMutation({
    mutationFn: ({ c, cambios }: { c: ConfiguracionEvento; cambios: CambiosConfig; texto: string }) =>
      guardarConfiguracionEvento(c.evento.codigo, cuerpoConfiguracion(c, cambios)),
    onSuccess: (_, { c, texto }) => {
      void queryClient.invalidateQueries({ queryKey: ['notif-eventos'] })
      avisar(`«${c.evento.nombre}»: ${texto}.`)
    },
  })
  return (
    <>
      <div className="ad-info nc-intro" role="note">
        <Icono nombre="info" />
        <p>Activa o desactiva cada notificación y sus canales. Con <strong>Configurar</strong> eliges quién la recibe, los tiempos y el correo que se envía.</p>
      </div>
      {categorias.length > 0 && (
        <div className="nc-filtros" role="group" aria-label="Filtrar por categoría">
          <button type="button" className="nc-filtro" aria-pressed={!categoria} onClick={() => elegirCategoria('')}>Todas <span>{totalTodas}</span></button>
          {categorias.map((c) => (
            <button key={c} type="button" className="nc-filtro" aria-pressed={categoria === c} onClick={() => elegirCategoria(c)}>
              {nombreCategoria(c)} <span>{porCategoria[c]}</span>
            </button>
          ))}
        </div>
      )}
      {cambiar.error && <p className="ad-mensaje" role="alert">{mensajeError(cambiar.error, 'No se pudo guardar el cambio.')}</p>}
      <EstadoConsulta loading={eventos.isLoading} error={eventos.error} empty={!eventos.isLoading && total === 0} vacio="No hay notificaciones en esta categoría." />
      {items.length > 0 && (
        <>
          <div className="ad-tabla-wrap">
            <table className="ad-tabla nc-tabla" aria-busy={eventos.isFetching || undefined}>
              <thead>
                <tr>
                  <th scope="col" rowSpan={2}>Situación</th>
                  <th scope="col" rowSpan={2}>Quién la recibe</th>
                  <th scope="colgroup" colSpan={3} className="nc-centro nc-grupo-col">Canales</th>
                  <th scope="col" rowSpan={2} className="nc-acciones-col">Acciones</th>
                </tr>
                <tr className="nc-subencabezado">
                  <th scope="col" className="nc-centro">Activa</th>
                  <th scope="col" className="nc-centro">Aviso en la app</th>
                  <th scope="col" className="nc-centro">Correo</th>
                </tr>
              </thead>
              {grupos.map((g, i) => (
                <tbody key={`${g.categoria}-${i}`}>
                  {!categoria && <tr className="nc-categoria"><th scope="rowgroup" colSpan={6}>{nombreCategoria(g.categoria)}</th></tr>}
                  {g.items.map((c) => {
                    const e = c.evento
                    const sinUmbral = e.requiereUmbral && !c.umbralMinutos && c.activo
                    const ocupado = cambiar.isPending && cambiar.variables?.c.evento.codigo === e.codigo
                    const bloqueado = !editar || ocupado
                    return (
                      <tr key={e.codigo} data-inactivo={!c.activo || undefined}>
                        <td>
                          <strong className="nc-nombre">{e.nombre}</strong>
                          <small className="nc-descripcion">{e.descripcion}</small>
                          {(e.obligatorio || sinUmbral || c.prioridad === 'Alta' || c.prioridad === 'Critica' || (c.correo && c.idPlantilla)) && (
                            <span className="nc-notas">
                              {(c.prioridad === 'Alta' || c.prioridad === 'Critica') && <span className="ad-estatus" data-tono={TONO_PRIORIDAD[c.prioridad]}>Prioridad {TEXTO_PRIORIDAD[c.prioridad].toLowerCase()}</span>}
                              {e.obligatorio && <span className="ad-estatus" data-tono="peligro">Obligatoria</span>}
                              {sinUmbral && <span className="ad-estatus" data-tono="aviso">Falta definir el tiempo: aún no avisa</span>}
                              {c.correo && c.idPlantilla && <span className="ad-estatus" data-tono="otro">Correo personalizado</span>}
                            </span>
                          )}
                        </td>
                        <td className="nc-destinatarios"><span className="ad-chip"><Icono nombre="personas" />{resumenDestinatarios(c.reglas)}</span></td>
                        <td className="nc-centro">
                          <Conmutador etiqueta={`Activa: ${e.nombre}`} checked={c.activo} disabled={bloqueado || e.obligatorio}
                            onChange={(v) => cambiar.mutate({ c, cambios: { activo: v }, texto: v ? 'activada' : 'desactivada' })} />
                        </td>
                        <td className="nc-centro">
                          <Conmutador etiqueta={`Aviso en la app: ${e.nombre}`} checked={c.alertaInterna} disabled={bloqueado || e.obligatorio}
                            onChange={(v) => cambiar.mutate({ c, cambios: { alertaInterna: v }, texto: `aviso en la app ${v ? 'activado' : 'desactivado'}` })} />
                        </td>
                        <td className="nc-centro">
                          {e.correoDisponible
                            ? <Conmutador etiqueta={`Correo: ${e.nombre}`} checked={c.correo} disabled={bloqueado}
                                onChange={(v) => cambiar.mutate({ c, cambios: { correo: v }, texto: `correo ${v ? 'activado' : 'desactivado'}` })} />
                            : <span className="nc-canal" data-estado="na" title="Este correo lo envía otro proceso del sistema.">Automático</span>}
                        </td>
                        <td className="nc-acciones-col">{editar && <button type="button" className="ad-boton-editar nc-configurar" aria-label={`Configurar ${e.nombre}`} onClick={() => setEdicion(c)}><Icono nombre="configuracion" />Configurar</button>}</td>
                      </tr>
                    )
                  })}
                </tbody>
              ))}
            </table>
          </div>
          <Paginacion total={total} pagina={pagina} paginas={paginas} unidad={['notificación', 'notificaciones']} onCambiar={setPagina} etiqueta="Páginas de notificaciones" />
        </>
      )}
      {edicion && opciones && (
        <EventoFormulario config={edicion} opciones={opciones} onClose={() => setEdicion(null)} onGuardado={(m) => { setEdicion(null); avisar(m) }} />
      )}
    </>
  )
}

// ---------- Configurar una notificación (comportamiento + plantilla del correo) ----------

interface FormularioProps {
  config: ConfiguracionEvento
  opciones: OpcionesConfiguracion
  onClose: () => void
  onGuardado: (m: string) => void
}

/** Carga la plantilla asociada (si la hay) antes de abrir el formulario, para que este arranque con el texto real. */
function EventoFormulario(props: FormularioProps) {
  const id = props.config.idPlantilla
  const plantilla = useQuery({ queryKey: ['notif-plantilla', id], queryFn: () => consultarPlantilla(id!), enabled: id !== null })
  if (id !== null && !plantilla.data) {
    return (
      <Dialogo titulo={props.config.evento.nombre} eyebrow="Notificación" icono="alertas" onClose={props.onClose} onSubmit={(e) => e.preventDefault()}
        pie={<button type="button" className="ad-boton-sec" onClick={props.onClose}>Cerrar</button>}>
        <EstadoConsulta loading={plantilla.isLoading} error={plantilla.error} empty={false} vacio="" />
      </Dialogo>
    )
  }
  return <FormularioNotificacion {...props} plantilla={plantilla.data ?? null} />
}

type Seccion = 'configuracion' | 'plantilla'

function FormularioNotificacion({ config, opciones, plantilla, onClose, onGuardado }: FormularioProps & { plantilla: Plantilla | null }) {
  const queryClient = useQueryClient()
  const e = config.evento
  const [seccion, setSeccion] = useState<Seccion>('configuracion')
  // --- A. Configuración de la notificación
  const [activo, setActivo] = useState(config.activo || e.obligatorio)
  const [alerta, setAlerta] = useState(config.alertaInterna || e.obligatorio)
  const [correo, setCorreo] = useState(config.correo)
  const [prioridad, setPrioridad] = useState<Prioridad>(config.prioridad)
  const [reglas, setReglas] = useState<ReglasDestinatarios>(config.reglas)
  const [umbral, setUmbral] = useState<number | null>(config.umbralMinutos)
  const [recordatorio, setRecordatorio] = useState<number | null>(config.recordatorioMinutos)
  const [maximo, setMaximo] = useState(config.maximoRecordatorios.toString())
  const [agrupar, setAgrupar] = useState<number | null>(config.agruparMinutos || null)
  const [buscar, setBuscar] = useState('')
  const [nuevoModulo, setNuevoModulo] = useState('')
  const [nuevaAccion, setNuevaAccion] = useState('Editar')
  const [abrirPersonas] = useState(config.reglas.usuarios.length > 0)
  const [abrirAvanzadas] = useState(config.reglas.permisos.length > 0 || Boolean(config.recordatorioMinutos) || Boolean(config.agruparMinutos))
  // --- B. Plantilla del correo: la asociada a la notificación o, sin ella, el texto estándar del catálogo.
  const estandar = { asunto: e.asuntoDefecto, cuerpo: e.cuerpoDefecto }
  const [actual, setActual] = useState<Plantilla | null>(plantilla)
  const base = actual ? { asunto: actual.asunto, cuerpo: actual.cuerpo } : estandar
  const [asunto, setAsunto] = useState(base.asunto)
  const [cuerpo, setCuerpo] = useState(base.cuerpo)
  const [usarEstandar, setUsarEstandar] = useState(false)
  const [campo, setCampo] = useState<'asunto' | 'cuerpo'>('cuerpo')
  const asuntoRef = useRef<HTMLInputElement>(null)
  const cuerpoRef = useRef<HTMLTextAreaElement>(null)

  const correoEditable = e.correoDisponible && correo
  const textoCambiado = asunto !== base.asunto || cuerpo !== base.cuerpo
  const esEstandar = asunto === estandar.asunto && cuerpo === estandar.cuerpo
  // Hay que guardar la plantilla si cambió el texto, o si la asociada quedó inactiva (p. ej. un borrador anterior).
  const plantillaPorGuardar = correoEditable && !usarEstandar && (actual ? textoCambiado || !actual.activo : !esEstandar)

  const borrador = useEstable({ evento: e.codigo, asunto, cuerpo })
  const vista = useQuery({
    queryKey: ['notif-vista-borrador', borrador.evento, borrador.asunto, borrador.cuerpo],
    queryFn: () => vistaPreviaBorrador(borrador),
    enabled: correoEditable,
    placeholderData: keepPreviousData,
  })
  const vigente = Boolean(vista.data) && !vista.isFetching && borrador.asunto === asunto && borrador.cuerpo === cuerpo
  const plantillaValida = vigente && vista.data!.errores.length === 0
  const bloqueadoPorPlantilla = plantillaPorGuardar && !plantillaValida

  /**
   * Guarda la plantilla de la notificación y devuelve el id que debe quedar asociado. ADR-038: solo se activa una versión
   * revisada; la revisión se registra sobre la versión guardada, que es la que el usuario ve en la vista previa en vivo.
   */
  async function guardarPlantilla(): Promise<number | null> {
    if (!correoEditable) return config.idPlantilla
    if (usarEstandar) return null
    if (!plantillaPorGuardar) return actual?.idPlantilla ?? null
    let p = actual
      ? (textoCambiado ? await editarPlantilla(actual.idPlantilla, { nombre: actual.nombre, asunto, cuerpo, version: actual.versionActual }) : actual)
      : await crearPlantilla({ nombre: `Correo · ${e.nombre}`, evento: e.codigo, asunto, cuerpo })
    setActual(p)
    const revision = await vistaPreviaPlantilla(p.idPlantilla)
    if (revision.errores.length) throw new ErrorPlantilla(revision.errores.join(' '))
    if (!p.activo) p = await cambiarEstadoPlantilla(p.idPlantilla, true)
    setActual(p)
    return p.idPlantilla
  }

  const guardar = useMutation({
    mutationFn: async () => {
      const idPlantilla = await guardarPlantilla()
      await guardarConfiguracionEvento(e.codigo, {
        activo: e.obligatorio || activo, alertaInterna: e.obligatorio || alerta, correo: e.correoDisponible && correo, prioridad, reglas,
        umbralMinutos: e.requiereUmbral ? umbral : null,
        recordatorioMinutos: e.admiteRecordatorio ? recordatorio : null,
        maximoRecordatorios: e.admiteRecordatorio && recordatorio ? Math.round(Number(maximo)) || null : null,
        agruparMinutos: agrupar, idPlantilla, version: config.version,
      })
      return { plantilla: plantillaPorGuardar, estandar: correoEditable && usarEstandar && config.idPlantilla !== null }
    },
    onSuccess: (r) => {
      void queryClient.invalidateQueries({ queryKey: ['notif-eventos'] })
      void queryClient.invalidateQueries({ queryKey: ['notif-plantilla'] })
      onGuardado(`«${e.nombre}» guardada${r.plantilla ? ' con su plantilla de correo' : r.estandar ? ' con el texto estándar de correo' : ''}.`)
    },
  })
  const restablecer = useMutation({
    mutationFn: () => restablecerConfiguracionEvento(e.codigo),
    onSuccess: () => { void queryClient.invalidateQueries({ queryKey: ['notif-eventos'] }); onGuardado(`«${e.nombre}» volvió a los valores predeterminados.`) },
  })

  const nombreModulo = (codigo: string) => opciones.modulos.find((m) => m.codigo === codigo)?.nombre ?? codigo
  const textoAccion: Record<string, string> = { Consultar: 'Consultar', Anadir: 'Añadir', Editar: 'Editar' }
  const sinDestinatarios = !reglas.permisos.length && !reglas.responsable && !reglas.solicitante && !reglas.responsablesArea && !reglas.responsableSede && !reglas.usuarios.length
  const usuarios = opciones.usuarios.filter((u) => !buscar.trim() || u.nombre.toLowerCase().includes(buscar.trim().toLowerCase()))
  // Solo las variables del evento, agrupadas como las define el backend.
  const variables = opciones.variables.filter((v) => e.variables.includes(v.nombre))
  const grupos = [...new Set(variables.map((v) => v.grupo))].map((g) => ({ titulo: g, variables: variables.filter((v) => v.grupo === g) }))

  function escribir(fijar: (t: string) => void, valor: string) { fijar(valor); setUsarEstandar(false) }

  function insertar(variable: string) {
    const marca = `{{${variable}}}`
    const elemento = campo === 'asunto' ? asuntoRef.current : cuerpoRef.current
    const fijar = campo === 'asunto' ? setAsunto : setCuerpo
    setUsarEstandar(false)
    if (!elemento) { fijar((t) => t + marca); return }
    const i = elemento.selectionStart ?? elemento.value.length
    const f = elemento.selectionEnd ?? i
    fijar((t) => t.slice(0, i) + marca + t.slice(f))
    requestAnimationFrame(() => { elemento.focus(); elemento.setSelectionRange(i + marca.length, i + marca.length) })
  }

  function volverAEstandar() {
    setAsunto(estandar.asunto); setCuerpo(estandar.cuerpo); setUsarEstandar(Boolean(actual))
  }

  function enviar(event: FormEvent) {
    event.preventDefault()
    if (guardar.isPending) return
    if (bloqueadoPorPlantilla) { setSeccion('plantilla'); return }
    guardar.mutate()
  }

  const error = guardar.error ?? restablecer.error
  const origenTexto = usarEstandar || !actual ? 'Texto estándar del sistema' : `Plantilla propia · versión ${actual.versionActual}${actual.activo ? '' : ' (sin activar)'}`

  return (
    <Dialogo titulo={e.nombre} eyebrow={`Notificación · ${nombreCategoria(e.categoria)}`} icono="alertas" ancho="matriz" onClose={onClose} onSubmit={enviar}
      pie={(
        <>
          {config.personalizada && <button type="button" className="ad-boton-fantasma" onClick={() => restablecer.mutate()} disabled={restablecer.isPending}>Volver a lo predeterminado</button>}
          <button type="button" className="ad-boton-sec" onClick={onClose}>Cancelar</button>
          <button type="submit" className="ad-boton" disabled={guardar.isPending || (bloqueadoPorPlantilla && seccion === 'plantilla')}
            title={bloqueadoPorPlantilla ? 'Corrige la plantilla del correo para poder guardar.' : undefined}>
            {guardar.isPending ? 'Guardando…' : 'Guardar'}
          </button>
        </>
      )}>
      <div className="nc-secciones" role="tablist" aria-label="Secciones de la notificación">
        <button type="button" role="tab" aria-selected={seccion === 'configuracion'} className="nc-seccion" onClick={() => setSeccion('configuracion')}>
          <span>1</span> Configuración de la notificación
        </button>
        <button type="button" role="tab" aria-selected={seccion === 'plantilla'} className="nc-seccion" disabled={!correoEditable} onClick={() => setSeccion('plantilla')}
          title={!correoEditable ? 'Activa el correo electrónico para configurar su plantilla.' : undefined}>
          <span>2</span> Plantilla del correo electrónico
          {plantillaPorGuardar && <small className="nc-cambios">{plantillaValida ? 'Cambios por guardar' : 'Revisar'}</small>}
        </button>
      </div>

      {seccion === 'configuracion' && (
        <div role="tabpanel" aria-label="Configuración de la notificación">
          <dl className="al-datos nc-ficha">
            <div><dt>Situación</dt><dd>{e.nombre}</dd></div>
            <div><dt>Categoría</dt><dd>{nombreCategoria(e.categoria)}</dd></div>
            <div className="nc-ficha-ancha"><dt>Descripción</dt><dd>{e.descripcion}{e.obligatorio && ' Es una notificación obligatoria de seguridad: siempre está activa y con aviso en la app.'}</dd></div>
          </dl>

          <h3 className="ad-sub">Estado y canales</h3>
          <div className="ad-rejilla">
            <Interruptor etiqueta="Notificación activa" ayuda="Si se desactiva, no genera avisos ni correos." checked={activo} disabled={e.obligatorio} onChange={setActivo} />
            <Interruptor etiqueta="Aviso en la app" ayuda="Aparece en la campana y en la bandeja de alertas." checked={alerta} disabled={e.obligatorio} onChange={setAlerta} />
            {e.correoDisponible
              ? <Interruptor etiqueta="Correo electrónico" ayuda="Habilita la plantilla del correo (sección 2)." checked={correo} onChange={setCorreo} />
              : <p className="ad-ayuda">El correo de esta notificación lo envía otro proceso del sistema.</p>}
            <Campo etiqueta="Prioridad">
              <select className="ad-select" value={prioridad} onChange={(ev) => setPrioridad(ev.target.value as Prioridad)}>
                {opciones.prioridades.map((p) => <option key={p} value={p}>{TEXTO_PRIORIDAD[p]}</option>)}
              </select>
            </Campo>
            {e.requiereUmbral && (
              <Duracion etiqueta={etiquetaUmbral(e.codigo)} minutos={umbral} onChange={setUmbral} vacio="Sin definir"
                ayuda="Obligatorio: sin este tiempo la notificación no se genera." />
            )}
          </div>

          <h3 className="ad-sub">¿Quién la recibe?</h3>
          <p className="ad-ayuda">Marca una o varias opciones. Quien realiza la acción no recibe su propio aviso, y cada usuario solo recibe avisos de las sedes a las que tiene acceso.</p>
          <div className="ad-rejilla">
            <Interruptor etiqueta="Anfitrión" ayuda="La persona que recibe la visita." checked={reglas.responsable} onChange={(v) => setReglas({ ...reglas, responsable: v })} />
            <Interruptor etiqueta="Quien hizo la solicitud" checked={reglas.solicitante} onChange={(v) => setReglas({ ...reglas, solicitante: v })} />
            <Interruptor etiqueta="Responsables del área" ayuda="Designados en el destino." checked={reglas.responsablesArea} onChange={(v) => setReglas({ ...reglas, responsablesArea: v })} />
            <Interruptor etiqueta="Responsable de la sede" checked={reglas.responsableSede} onChange={(v) => setReglas({ ...reglas, responsableSede: v })} />
          </div>
          <details className="nc-plegable" open={abrirPersonas}>
            <summary>Personas específicas {reglas.usuarios.length > 0 && <span className="nc-contador">{reglas.usuarios.length}</span>}</summary>
            {opciones.usuarios.length > 8 && <Buscador valor={buscar} onChange={setBuscar} placeholder="Buscar usuario" etiqueta="Buscar usuario" />}
            <span className="nc-usuarios">
              {usuarios.length === 0 && <span className="ad-tenue">No hay usuarios que coincidan.</span>}
              {usuarios.map((u) => (
                <label key={u.id}>
                  <input type="checkbox" checked={reglas.usuarios.includes(u.id)}
                    onChange={(ev) => setReglas({ ...reglas, usuarios: ev.target.checked ? [...reglas.usuarios, u.id] : reglas.usuarios.filter((x) => x !== u.id) })} />
                  {u.nombre}
                </label>
              ))}
            </span>
          </details>
          {sinDestinatarios && <p className="ad-mensaje" role="status">Con estas opciones nadie recibirá esta notificación.</p>}

          <details className="nc-plegable" open={abrirAvanzadas}>
            <summary>Reglas adicionales</summary>
            <section className="nc-regla" aria-label="Permisos requeridos">
              <header>
                <h4>Permisos requeridos</h4>
                <p>Recibe la notificación quien tenga <strong>todos</strong> estos permisos.</p>
              </header>
              <div className="nc-chips">
                {reglas.permisos.length === 0 && <span className="ad-tenue">Ninguno: no se notifica por permiso.</span>}
                {reglas.permisos.map((p, i) => (
                  <span key={`${p.modulo}-${p.accion}`} className="nc-chip">
                    {nombreModulo(p.modulo)} · {textoAccion[p.accion] ?? p.accion}
                    <button type="button" aria-label={`Quitar ${nombreModulo(p.modulo)}`} onClick={() => setReglas({ ...reglas, permisos: reglas.permisos.filter((_, j) => j !== i) })}>×</button>
                  </span>
                ))}
              </div>
              <div className="nc-permiso">
                <Filtro etiqueta="Módulo" valor={nuevoModulo} onChange={setNuevoModulo} opciones={[{ valor: '', texto: 'Elegir módulo' }, ...opciones.modulos.map((m) => ({ valor: m.codigo, texto: m.nombre }))]} />
                <Filtro etiqueta="Acción" valor={nuevaAccion} onChange={setNuevaAccion} opciones={opciones.acciones.map((a) => ({ valor: a, texto: textoAccion[a] ?? a }))} />
                <button type="button" className="ad-boton-sec" disabled={!nuevoModulo}
                  onClick={() => { setReglas({ ...reglas, permisos: [...reglas.permisos.filter((p) => !(p.modulo === nuevoModulo && p.accion === nuevaAccion)), { modulo: nuevoModulo, accion: nuevaAccion }] }); setNuevoModulo('') }}>
                  Agregar permiso
                </button>
              </div>
            </section>
            {e.admiteRecordatorio && (
              <section className="nc-regla" aria-label="Recordatorios">
                <header>
                  <h4>Recordatorios</h4>
                  <p>Se detienen cuando alguien gestiona la solicitud; leer el aviso no cuenta.</p>
                </header>
                <div className="ad-rejilla">
                  <Duracion etiqueta="Recordar cada" minutos={recordatorio} onChange={setRecordatorio} vacio="Sin recordatorios" />
                  <Campo etiqueta="Máximo de recordatorios">
                    <input type="number" min={1} max={20} inputMode="numeric" value={maximo} disabled={!recordatorio} onChange={(ev) => setMaximo(ev.target.value)} />
                  </Campo>
                </div>
              </section>
            )}
            <section className="nc-regla" aria-label="Agrupar avisos repetidos">
              <header>
                <h4>Agrupar avisos repetidos</h4>
                <p>Envía un solo aviso por las situaciones iguales que ocurran en ese tiempo.</p>
              </header>
              <div className="ad-rejilla">
                <Duracion etiqueta="Juntar durante" minutos={agrupar} onChange={setAgrupar} vacio="No juntar" />
              </div>
            </section>
          </details>
          {correoEditable && (
            <p className="nc-siguiente">
              Correo: <strong>{origenTexto}</strong>.{' '}
              <button type="button" className="nt-enlace" onClick={() => setSeccion('plantilla')}>Editar la plantilla del correo</button>
            </p>
          )}
        </div>
      )}

      {seccion === 'plantilla' && correoEditable && (
        <div role="tabpanel" aria-label="Plantilla del correo electrónico">
          <p className="nc-origen">
            <span>Este correo usa: <strong>{origenTexto}</strong></span>
            {!esEstandar && <button type="button" className="nt-enlace" onClick={volverAEstandar}>Volver al texto estándar</button>}
          </p>
          <div className="nc-editor">
            <div className="nc-editor-texto">
              <h3 className="nc-editor-titulo">Texto del correo</h3>
              <Campo etiqueta="Asunto">
                <input ref={asuntoRef} maxLength={200} value={asunto} onFocus={() => setCampo('asunto')} onChange={(ev) => escribir(setAsunto, ev.target.value)} />
              </Campo>
              <Campo etiqueta="Mensaje">
                <textarea ref={cuerpoRef} rows={8} maxLength={10000} value={cuerpo} onFocus={() => setCampo('cuerpo')} onChange={(ev) => escribir(setCuerpo, ev.target.value)} />
              </Campo>
              <p className="ad-ayuda nc-pista">Cada línea es un párrafo. El botón «Abrir en ConecsIA», el logo y el pie se agregan solos.</p>
              <div className="nc-insertar" role="group" aria-label="Insertar datos de la notificación">
                <p className="nc-insertar-titulo">Insertar un dato en el <strong>{campo === 'asunto' ? 'asunto' : 'mensaje'}</strong></p>
                {grupos.map((g) => (
                  <div key={g.titulo} className="nc-grupo">
                    <span className="nc-grupo-titulo">{g.titulo}</span>
                    <div className="nc-variables">
                      {g.variables.map((v) => (
                        <button key={v.nombre} type="button" className="nc-variable" data-sensible={v.sensible || undefined} disabled={campo === 'asunto' && v.sensible}
                          title={`${v.descripcion} · Ejemplo: ${v.ejemplo}${v.sensible ? ' · Dato personal: no se permite en el asunto' : ''}${v.opcional ? ' · Si no hay dato se muestra «No aplica»' : ''}`}
                          onClick={() => insertar(v.nombre)}>
                          {v.etiqueta}
                        </button>
                      ))}
                    </div>
                  </div>
                ))}
              </div>
            </div>

            <section className="nc-editor-vista" aria-label="Vista previa del correo">
              <header>
                <h3 className="nc-editor-titulo">Así lo verá quien lo reciba</h3>
                <small>{vista.isFetching ? 'Actualizando…' : 'Con datos de ejemplo'}</small>
              </header>
              {vista.error && <p className="ad-mensaje" role="alert">{mensajeError(vista.error, 'No se pudo generar la vista previa.')}</p>}
              {vista.data && vista.data.errores.length > 0 && (
                <div className="nc-errores" role="alert">
                  <strong>Corrige esto para poder guardar:</strong>
                  <ul>{vista.data.errores.map((x) => <li key={x}>{x}</li>)}</ul>
                </div>
              )}
              {vista.data && (
                <div className="nc-correo">
                  <p className="nc-asunto"><span>Asunto</span> {vista.data.asunto}</p>
                  {/* Sin scripts (sandbox); allow-same-origin solo para medir el alto y evitar una segunda barra de desplazamiento. */}
                  <iframe className="nc-vista" title="Vista previa del correo" sandbox="allow-same-origin" srcDoc={vista.data.html} onLoad={ajustarAlto} />
                </div>
              )}
            </section>
          </div>
          {actual?.activo && textoCambiado && <p className="ad-ayuda">Al guardar se crea una nueva versión de la plantilla; los correos siguientes usarán este texto.</p>}
        </div>
      )}
      {error && <p className="ad-mensaje" role="alert">{error instanceof ErrorPlantilla ? error.message : mensajeError(error, 'No se pudo guardar la notificación.')}</p>}
      {bloqueadoPorPlantilla && seccion === 'configuracion' && vigente && <p className="ad-mensaje" role="status">La plantilla del correo tiene errores: revísala en la sección 2 antes de guardar.</p>}
    </Dialogo>
  )
}

// ---------- Historial ----------

function HistorialVista({ editar, avisar }: { editar: boolean; avisar: (m: string) => void }) {
  const [tipo, setTipo] = useState<'correos' | 'eventos'>('correos')
  const eventos = useQuery({ queryKey: ['notif-eventos', 'todos', leerOrganizacionActiva()], queryFn: consultarConfiguracionEventos, enabled: tipo === 'eventos' })
  const nombreEvento = (codigo: string) => eventos.data?.find((x) => x.evento.codigo === codigo)?.evento.nombre ?? codigo
  return (
    <>
      <div className="nc-filtros" role="group" aria-label="Tipo de historial">
        <button type="button" className="nc-filtro" aria-pressed={tipo === 'correos'} onClick={() => setTipo('correos')}>Correos enviados</button>
        <button type="button" className="nc-filtro" aria-pressed={tipo === 'eventos'} onClick={() => setTipo('eventos')}>Situaciones registradas</button>
      </div>
      {tipo === 'correos' ? <EnviosVista editar={editar} avisar={avisar} /> : <EventosRegistradosVista nombreEvento={nombreEvento} />}
    </>
  )
}

function EnviosVista({ editar, avisar }: { editar: boolean; avisar: (m: string) => void }) {
  const queryClient = useQueryClient()
  const [estado, setEstado] = useState('')
  const [pagina, setPagina] = useState(1)
  const [detalle, setDetalle] = useState<number | null>(null)
  const envios = useQuery({
    queryKey: ['notif-envios', leerOrganizacionActiva(), estado, pagina],
    queryFn: () => consultarEnvios({ estado, pagina, tamano: 25 }),
    placeholderData: keepPreviousData,
  })
  const reintentar = useMutation({
    mutationFn: reintentarEnvio,
    onSuccess: () => { void queryClient.invalidateQueries({ queryKey: ['notif-envios'] }); avisar('Correo reprogramado: se intentará de nuevo en segundos.') },
  })
  const total = envios.data?.total ?? 0
  const porEstado = envios.data?.porEstado ?? {}
  return (
    <>
      <div className="ad-herramientas">
        <Filtro etiqueta="Estado" valor={estado} onChange={(v) => { setEstado(v); setPagina(1) }}
          opciones={[{ valor: '', texto: 'Todos los estados' }, ...(Object.keys(TEXTO_ESTADO_ENVIO) as (keyof typeof TEXTO_ESTADO_ENVIO)[]).map((k) => ({ valor: k, texto: `${TEXTO_ESTADO_ENVIO[k]} (${porEstado[k] ?? 0})` }))]} />
      </div>
      {reintentar.error && <p className="ad-mensaje" role="alert">{mensajeError(reintentar.error)}</p>}
      <EstadoConsulta loading={envios.isLoading} error={envios.error} empty={total === 0} vacio="No hay correos con estos filtros." />
      {total > 0 && (
        <>
          <div className="ad-tabla-wrap">
            <table className="ad-tabla">
              <thead><tr><th scope="col">Destinatario</th><th scope="col">Notificación</th><th scope="col">Estado</th><th scope="col">Fecha</th><th scope="col"><span className="sr-only">Acciones</span></th></tr></thead>
              <tbody>
                {envios.data!.items.map((s) => (
                  <tr key={s.idEnvio}>
                    <td>{s.destino}</td>
                    <td>{s.evento}{s.conteo > 1 ? ` · ${s.conteo} avisos juntos` : ''}{s.esRecordatorio ? ' · recordatorio' : ''}</td>
                    <td>
                      <span className="ad-estatus" data-tono={TONO_ESTADO_ENVIO[s.estado]}>{TEXTO_ESTADO_ENVIO[s.estado]}</span>
                      {s.estado === 'Error' && s.ultimoError && <><br /><small className="ad-tenue">{s.ultimoError}</small></>}
                    </td>
                    <td>{fechaHora(s.creadoEn)}</td>
                    <td>
                      <span className="ad-perfil-acciones">
                        <BotonIcono etiqueta={`Ver detalle del envío ${s.idEnvio}`} icono="documento" onClick={() => setDetalle(s.idEnvio)} />
                        {editar && s.estado === 'Error' && <BotonIcono etiqueta={`Reintentar envío ${s.idEnvio}`} icono="actualizar" tono="exito" onClick={() => reintentar.mutate(s.idEnvio)} />}
                      </span>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <Paginacion total={total} pagina={pagina} paginas={Math.max(1, Math.ceil(total / 25))} unidad={['correo', 'correos']} onCambiar={setPagina} etiqueta="Páginas de envíos" />
        </>
      )}
      {detalle && <DetalleEnvio id={detalle} onClose={() => setDetalle(null)} />}
    </>
  )
}

function DetalleEnvio({ id, onClose }: { id: number; onClose: () => void }) {
  const d = useQuery({ queryKey: ['notif-envio', id], queryFn: () => consultarEnvio(id) })
  return (
    <Dialogo titulo={`Envío #${id}`} eyebrow="Historial de envío" icono="correo" ancho="amplio" onClose={onClose} onSubmit={(e) => e.preventDefault()}
      pie={<button type="button" className="ad-boton-sec" onClick={onClose}>Cerrar</button>}>
      <EstadoConsulta loading={d.isLoading} error={d.error} empty={false} vacio="" />
      {d.data && (
        <div className="al-detalle">
          <dl className="al-datos">
            <div><dt>Destinatario</dt><dd>{d.data.envio.destino}</dd></div>
            <div><dt>Estado</dt><dd>{TEXTO_ESTADO_ENVIO[d.data.envio.estado]}</dd></div>
            <div><dt>Asunto</dt><dd>{d.data.envio.asunto ?? '—'}</dd></div>
            <div><dt>Texto usado</dt><dd>{d.data.envio.versionPlantilla === null ? '—' : d.data.envio.idPlantilla ? `Plantilla propia (versión ${d.data.envio.versionPlantilla})` : 'Texto estándar'}</dd></div>
            <div><dt>Programado para</dt><dd>{fechaHora(d.data.envio.programadoPara)}</dd></div>
            <div><dt>Enviado</dt><dd>{fechaHora(d.data.envio.enviadoEn)}</dd></div>
            <div><dt>Respuesta del proveedor</dt><dd>{d.data.envio.respuestaProveedor ?? '—'}</dd></div>
          </dl>
          <section className="al-seccion">
            <h3>Intentos</h3>
            {d.data.intentos.length === 0 ? <p className="ad-tenue">Aún sin intentos.</p> : (
              <ol className="al-linea">
                {d.data.intentos.map((i) => (
                  <li key={i.intento}><span>Intento {i.intento} · {i.resultado}</span><small>{fechaHora(i.iniciadoEn)}{i.respuestaProveedor ? ` · ${i.respuestaProveedor}` : ''}{i.error ? ` · ${i.error}` : ''}</small></li>
                ))}
              </ol>
            )}
          </section>
          <section className="al-seccion">
            <h3>Avisos incluidos ({d.data.eventos.length})</h3>
            <ul className="al-linea">
              {d.data.eventos.map((e) => <li key={`${e.idEvento}-${e.secuencia}`}><span>{e.descripcion ?? e.evento}</span><small>{fechaHora(e.ocurridoEn)}{e.estadoAlerta ? ` · alerta ${e.estadoAlerta.toLowerCase()}` : ''}</small></li>)}
            </ul>
          </section>
        </div>
      )}
    </Dialogo>
  )
}

const TEXTO_ESTADO_EVENTO: Record<string, string> = { Pendiente: 'Pendiente', Procesado: 'Procesado', Omitido: 'Omitido', Error: 'Con error' }

function EventosRegistradosVista({ nombreEvento }: { nombreEvento: (codigo: string) => string }) {
  const [estado, setEstado] = useState('')
  const [pagina, setPagina] = useState(1)
  const historial = useQuery({
    queryKey: ['notif-historial', leerOrganizacionActiva(), estado, pagina],
    queryFn: () => consultarHistorialEventos({ estado, pagina, tamano: 25 }),
    placeholderData: keepPreviousData,
  })
  const total = historial.data?.total ?? 0
  return (
    <>
      <div className="ad-herramientas">
        <Filtro etiqueta="Estado" valor={estado} onChange={(v) => { setEstado(v); setPagina(1) }}
          opciones={[{ valor: '', texto: 'Todos' }, { valor: 'Pendiente', texto: 'Pendientes' }, { valor: 'Procesado', texto: 'Procesados' }, { valor: 'Omitido', texto: 'Omitidos' }, { valor: 'Error', texto: 'Con error' }]} />
      </div>
      <EstadoConsulta loading={historial.isLoading} error={historial.error} empty={total === 0} vacio="Aún no se han registrado situaciones." />
      {total > 0 && (
        <>
          <div className="ad-tabla-wrap">
            <table className="ad-tabla">
              <thead><tr><th scope="col">Situación</th><th scope="col">Fecha</th><th scope="col">Originada por</th><th scope="col">Estado</th><th scope="col">Resultado</th></tr></thead>
              <tbody>
                {historial.data!.items.map((e) => (
                  <tr key={e.idEvento}>
                    <td><strong>{nombreEvento(e.codigoEvento)}</strong><br /><small className="ad-tenue">#{e.idEvento}</small></td>
                    <td>{fechaHora(e.ocurridoEn)}</td>
                    <td>{e.actor ?? 'Sistema'}</td>
                    <td>{TEXTO_ESTADO_EVENTO[e.estado] ?? e.estado}</td>
                    <td>{e.resultado ?? '—'}{e.recordatorios > 0 ? ` · ${e.recordatorios} recordatorio(s)` : ''}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <Paginacion total={total} pagina={pagina} paginas={Math.max(1, Math.ceil(total / 25))} unidad={['situación', 'situaciones']} onCambiar={setPagina} etiqueta="Páginas del historial" />
        </>
      )}
    </>
  )
}
