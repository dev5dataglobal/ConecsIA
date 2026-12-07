import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useId, useRef, useState, type ReactNode } from 'react'
import { Link } from 'react-router'
import { Icono, type NombreIcono } from '../../shared/ui/Icono'
import { Selector } from '../../shared/ui/Selector'
import { AccessCard } from '../carnet/AccessCard'
import {
  cargarLogoSede, consultarMarca, consultarMarcaSede, consultarMarcaSedes, guardarMarca, guardarMarcaSede, quitarLogoSede, restablecerMarcaSede,
  vistaPreviaMarca, vistaPreviaMarcaSede,
  type MarcaOrganizacion, type MarcaSede, type MarcaSedeEntrada, type VistaPreviaMarca,
} from '../carnet/apiCarnet'
import { useAcciones } from '../modulos/apiModulos'
import { Confirmar, Estado, EstadoConsulta, Marco } from './componentes'
import { mensajeError, useAviso, useDiferido } from './utilidades'
import type { SeccionProps } from './secciones'
import './administracion.css'
import '../carnet/carnet.css'

const HEX = /^#[0-9A-Fa-f]{6}$/
const CORREO = /^[^\s@]+@[^\s@]+\.[^\s@]+$/
const TIPOS_LOGO = ['image/png', 'image/jpeg', 'image/webp']
const MAX_LOGO = 2 * 1024 * 1024

/** Combinaciones sugeridas (primario, secundario). Solo atajos de edición: el usuario puede elegir cualquier color. */
const PALETAS: { nombre: string; primario: string; secundario: string }[] = [
  { nombre: 'ConecsIA', primario: '#6953DA', secundario: '#131315' },
  { nombre: 'Lila', primario: '#9C8BE7', secundario: '#261B6B' },
  { nombre: 'Azul', primario: '#0B5FFF', secundario: '#0F172A' },
  { nombre: 'Verde', primario: '#1F9D6A', secundario: '#12352A' },
  { nombre: 'Coral', primario: '#D1435B', secundario: '#2B1418' },
  { nombre: 'Grafito', primario: '#3F3F46', secundario: '#131315' },
]

type CampoTexto = 'nombreComercial' | 'remitenteNombre' | 'remitenteCorreo' | 'piePagina' | 'textoBienvenida' | 'textoInstrucciones'
type Ambito = 'general' | number

/** Valida la marca; devuelve los problemas por campo (vacío = válida). */
function validarMarca(m: MarcaOrganizacion): Partial<Record<keyof MarcaOrganizacion, string>> {
  const errores: Partial<Record<keyof MarcaOrganizacion, string>> = {}
  if (!HEX.test(m.colorPrimario)) errores.colorPrimario = 'Usa el formato #RRGGBB.'
  if (!HEX.test(m.colorSecundario)) errores.colorSecundario = 'Usa el formato #RRGGBB.'
  if (m.remitenteCorreo && !CORREO.test(m.remitenteCorreo)) errores.remitenteCorreo = 'El correo del remitente no es válido.'
  if (!m.terminologiaDestino.trim()) errores.terminologiaDestino = 'Indica cómo se llama el destino (Apartamento, Oficina…).'
  return errores
}

/** Valida la personalización de una sede: los campos vacíos heredan, así que solo se revisa lo que tiene valor. */
function validarSede(m: MarcaSedeEntrada): Partial<Record<keyof MarcaSedeEntrada, string>> {
  const errores: Partial<Record<keyof MarcaSedeEntrada, string>> = {}
  if (m.colorPrimario !== null && !HEX.test(m.colorPrimario)) errores.colorPrimario = 'Usa el formato #RRGGBB.'
  if (m.colorSecundario !== null && !HEX.test(m.colorSecundario)) errores.colorSecundario = 'Usa el formato #RRGGBB.'
  if (m.remitenteCorreo?.trim() && !CORREO.test(m.remitenteCorreo.trim())) errores.remitenteCorreo = 'El correo del remitente no es válido.'
  return errores
}

/** Personalización comparable: los textos vacíos o en blanco cuentan como «hereda» (null), igual que en el servidor. */
function normalizarSede(m: MarcaSedeEntrada): MarcaSedeEntrada {
  const t = (v: string | null) => (v && v.trim() ? v.trim() : null)
  return {
    nombreComercial: t(m.nombreComercial), colorPrimario: t(m.colorPrimario)?.toUpperCase() ?? null, colorSecundario: t(m.colorSecundario)?.toUpperCase() ?? null,
    remitenteNombre: t(m.remitenteNombre), remitenteCorreo: t(m.remitenteCorreo), piePagina: t(m.piePagina), textoBienvenida: t(m.textoBienvenida),
    textoInstrucciones: t(m.textoInstrucciones), terminologiaDestino: t(m.terminologiaDestino),
  }
}

/**
 * Marca del correo de acceso y del carnet digital, en dos niveles con herencia: la configuración **general** (base de todas
 * las sedes; sin ella rige la marca de ConecsIA) y la **personalización por sede**, que solo guarda lo que cambia y prevalece
 * sobre la general. La herencia la resuelve el servidor; aquí solo se edita y se muestra de dónde viene cada valor.
 */
export function MarcaSeccion({ pestanas }: SeccionProps) {
  const acciones = useAcciones('organizaciones')
  const { avisar, aviso } = useAviso()
  const [ambito, setAmbito] = useState<Ambito>('general')
  const [pendiente, setPendiente] = useState(false)
  const [cambiarA, setCambiarA] = useState<Ambito | null>(null)
  const sedes = useQuery({ queryKey: ['marca', 'sedes'], queryFn: consultarMarcaSedes, enabled: acciones.consultar })

  if (!acciones.consultar) {
    return <Marco titulo="Marca y correo" descripcion="" pestanas={pestanas}><Estado tipo="permiso" texto="Tu perfil no tiene permiso para consultar la marca." /></Marco>
  }

  function elegir(nuevo: Ambito) {
    if (nuevo === ambito) return
    if (pendiente) setCambiarA(nuevo)
    else setAmbito(nuevo)
  }

  const lista = sedes.data ?? []
  const personalizadas = lista.filter((s) => s.personalizada).length
  const sedeActual = typeof ambito === 'number' ? lista.find((s) => s.idSede === ambito) : undefined

  return (
    <Marco titulo="Marca y correo" migas="Administración" icono="imagen" pestanas={pestanas}
      descripcion="Logo, colores, remitente y textos del correo de acceso y del carnet digital: una configuración general y, si hace falta, una personalizada por sede">
      {aviso}
      <div className="mr-ambito" role="group" aria-label="Qué configuración editas">
        <button type="button" className="mr-ambito-opcion" aria-pressed={ambito === 'general'} onClick={() => elegir('general')}>
          <span className="mr-ambito-icono" aria-hidden="true"><Icono nombre="configuracion" /></span>
          <span><strong>Configuración general</strong><small>Base para todas las sedes{lista.length ? ` · ${lista.length - personalizadas} la usan completa` : ''}</small></span>
        </button>
        <div className="mr-ambito-opcion" data-activa={ambito !== 'general' || undefined}>
          <span className="mr-ambito-icono" aria-hidden="true"><Icono nombre="sede" /></span>
          <span className="mr-ambito-sede">
            <strong>Personalizar una sede</strong>
            <Selector className="sel-campo" etiqueta="Sede a personalizar" buscable placeholderBusqueda="Buscar sede…"
              valor={typeof ambito === 'number' ? String(ambito) : ''} deshabilitado={sedes.isLoading || lista.length === 0}
              onChange={(v) => elegir(Number(v))}
              opciones={[
                { valor: '', texto: sedes.isLoading ? 'Cargando sedes…' : lista.length ? 'Elige una sede…' : 'No hay sedes en tu alcance', deshabilitada: true },
                ...lista.map((s) => ({ valor: String(s.idSede), texto: `${s.sede}${s.sedeActiva ? '' : ' (inactiva)'}${s.personalizada ? ' · personalizada' : ''}` })),
              ]} />
          </span>
        </div>
      </div>
      <p className="mr-ambito-nota" role="status">
        {ambito === 'general'
          ? <>Editas la <b>configuración general</b>. Las sedes sin personalización la usan completa; las personalizadas ({personalizadas}) solo heredan los campos que no cambiaron.</>
          : <>Editas la sede <b>{sedeActual?.sede ?? '…'}</b>. Lo que dejes vacío se hereda de la configuración general; tus cambios no afectan a la general ni a otras sedes.</>}
      </p>
      {sedes.error && <p className="ad-mensaje" role="alert">{mensajeError(sedes.error, 'No se pudieron cargar las sedes.')}</p>}

      {ambito === 'general'
        ? <MarcaGeneral key="general" puedeEditar={acciones.editar} avisar={avisar} onPendiente={setPendiente} />
        : <MarcaSedeEditor key={ambito} idSede={ambito} puedeEditar={acciones.editar} avisar={avisar} onPendiente={setPendiente} />}

      {cambiarA !== null && (
        <Confirmar titulo="¿Descartar los cambios sin guardar?" texto="Tienes cambios sin guardar en esta configuración. Si cambias de configuración se perderán."
          accion="Descartar y cambiar" peligro pendiente={false}
          onConfirmar={() => { setPendiente(false); setAmbito(cambiarA); setCambiarA(null) }} onCancelar={() => setCambiarA(null)} />
      )}
    </Marco>
  )
}

// ---------- Configuración general ----------

function MarcaGeneral({ puedeEditar, avisar, onPendiente }: { puedeEditar: boolean; avisar: (m: string) => void; onPendiente: (p: boolean) => void }) {
  const queryClient = useQueryClient()
  const marca = useQuery({ queryKey: ['marca'], queryFn: consultarMarca })
  // El formulario edita una copia; mientras no se toque, muestra lo guardado (sin copiar con un efecto).
  const [edicion, setEdicion] = useState<MarcaOrganizacion | null>(null)
  const form = edicion ?? marca.data ?? null
  const [intentoGuardar, setIntentoGuardar] = useState(false)

  const errores = form ? validarMarca(form) : {}
  const valida = Object.keys(errores).length === 0
  const sinGuardar = edicion !== null && marca.data !== undefined && JSON.stringify(edicion) !== JSON.stringify(marca.data)
  useAvisarPendiente(sinGuardar, onPendiente)

  // Vista previa en vivo: se pide al servidor con los valores ya «asentados» (pausa al escribir) y solo si son válidos.
  const diferida = useDiferido(form, 600)
  const previa = useQuery({
    queryKey: ['marca', 'vista-previa', 'general', diferida],
    queryFn: () => vistaPreviaMarca(diferida!),
    enabled: puedeEditar && diferida !== null && Object.keys(validarMarca(diferida)).length === 0,
    placeholderData: keepPreviousData,
    staleTime: Infinity,
  })

  const guardar = useMutation({
    mutationFn: (m: MarcaOrganizacion) => guardarMarca(m),
    onSuccess: (m) => {
      queryClient.setQueryData(['marca'], m)
      // Las sedes heredan de la general: su vista efectiva cambia.
      void queryClient.invalidateQueries({ queryKey: ['marca', 'sede'] })
      setEdicion(null); setIntentoGuardar(false)
      avisar('Configuración general guardada. Rige desde el próximo correo y carnet en las sedes que la heredan.')
    },
  })

  const cambiar = <K extends keyof MarcaOrganizacion>(k: K, v: MarcaOrganizacion[K]) => setEdicion((e) => { const base = e ?? marca.data; return base ? { ...base, [k]: v } : e })
  const texto = (k: CampoTexto) => form?.[k] ?? ''
  const soloLectura = !puedeEditar
  const errorDe = (k: keyof MarcaOrganizacion) => (intentoGuardar || k === 'colorPrimario' || k === 'colorSecundario' ? errores[k] : undefined)

  function enviar() {
    setIntentoGuardar(true)
    if (form && valida) guardar.mutate(form)
  }

  return (
    <>
      <EstadoConsulta loading={marca.isLoading} error={marca.error} empty={false} vacio="" />
      {form && (
        <div className="mr-rejilla">
          <form className="mr-formulario" onSubmit={(e) => { e.preventDefault(); enviar() }} noValidate>
            <div className="mr-estado">
              <span className="mr-chip" data-tono={form.personalizada ? 'ok' : 'neutro'}>
                <Icono nombre={form.personalizada ? 'check' : 'imagen'} /> {form.personalizada ? 'Marca personalizada' : 'Usando la marca de ConecsIA'}
              </span>
              <span className="mr-chip" data-tono={form.tieneLogo ? 'ok' : 'aviso'}>
                <Icono nombre={form.tieneLogo ? 'check' : 'alertas'} /> {form.tieneLogo ? 'Logo cargado' : 'Sin logo'}
              </span>
              {!form.tieneLogo && <Link className="mr-enlace" to="/administracion/organizaciones">Cargar logo en Organizaciones <Icono nombre="flecha" /></Link>}
            </div>

            <Bloque icono="imagen" titulo="Identidad visual" descripcion="Nombre y colores con los que tu organización aparece en el carnet y el correo.">
              <CampoTexto etiqueta="Nombre comercial" opcional valor={texto('nombreComercial')} max={150} onChange={(v) => cambiar('nombreComercial', v)} deshabilitado={soloLectura}
                placeholder="Ej.: Torre Empresarial Norte" />
              <div className="mr-colores">
                <SelectorColor etiqueta="Color primario" ayuda="Encabezado del carnet y botones del correo" valor={form.colorPrimario}
                  error={errorDe('colorPrimario')} deshabilitado={soloLectura} onChange={(v) => cambiar('colorPrimario', v)} />
                <SelectorColor etiqueta="Color secundario" ayuda="Nombre de la persona y textos destacados" valor={form.colorSecundario}
                  error={errorDe('colorSecundario')} deshabilitado={soloLectura} onChange={(v) => cambiar('colorSecundario', v)} />
              </div>
              {!soloLectura && (
                <Paletas primario={form.colorPrimario} secundario={form.colorSecundario}
                  onElegir={(p) => setEdicion((e) => { const base = e ?? marca.data; return base ? { ...base, colorPrimario: p.primario, colorSecundario: p.secundario } : e })} />
              )}
            </Bloque>

            <Bloque icono="mensaje" titulo="Remitente" descripcion="Quién firma el correo de acceso que reciben las personas autorizadas.">
              <div className="mr-dos">
                <CampoTexto etiqueta="Nombre del remitente" valor={texto('remitenteNombre')} max={150} onChange={(v) => cambiar('remitenteNombre', v)} deshabilitado={soloLectura}
                  placeholder="Ej.: Recepción Torre Norte" />
                <CampoTexto etiqueta="Correo del remitente" opcional tipo="email" valor={texto('remitenteCorreo')} max={254} onChange={(v) => cambiar('remitenteCorreo', v)}
                  deshabilitado={soloLectura} placeholder="recepcion@empresa.com" error={errorDe('remitenteCorreo')} />
              </div>
              <CampoTexto etiqueta="Cómo se llama el destino" valor={form.terminologiaDestino} max={40} onChange={(v) => cambiar('terminologiaDestino', v)} deshabilitado={soloLectura}
                placeholder="Apartamento, Oficina, Bloque…" error={errorDe('terminologiaDestino')} ayuda="Se usa como rótulo en el carnet y el correo (p. ej. «Apartamento 101»)." />
            </Bloque>

            <Bloque icono="documento" titulo="Textos del mensaje" descripcion="Se muestran en el correo; el pie también aparece en el carnet.">
              <CampoTexto etiqueta="Texto de bienvenida" area valor={texto('textoBienvenida')} max={1000} onChange={(v) => cambiar('textoBienvenida', v)} deshabilitado={soloLectura}
                placeholder="Ej.: Tu acceso ya está listo." />
              <CampoTexto etiqueta="Instrucciones de uso" area valor={texto('textoInstrucciones')} max={1000} onChange={(v) => cambiar('textoInstrucciones', v)} deshabilitado={soloLectura}
                placeholder="Ej.: Presenta este QR en portería junto con tu documento." />
              <CampoTexto etiqueta="Pie del correo y del carnet" area valor={texto('piePagina')} max={1000} onChange={(v) => cambiar('piePagina', v)} deshabilitado={soloLectura}
                placeholder="Ej.: Cra 7 # 1-23 · Bogotá · (601) 000 0000" />
            </Bloque>

            <Bloque icono="campana" titulo="Avisos de cambios" descripcion="Qué recibe la persona si un acceso ya aprobado cambia o se revoca. Rige para todas las sedes.">
              <div className="mr-opciones" role="radiogroup" aria-label="Si un acceso aprobado cambia o se revoca">
                {([
                  { valor: 'Reenviar', titulo: 'Enviar QR nuevo y avisar', texto: 'Ante un cambio de horario se envía un QR nuevo; al revocar o cancelar, un aviso sin QR.', icono: 'mensaje' },
                  { valor: 'Ninguno', titulo: 'No notificar', texto: 'No se envían correos; el QR vigente sigue mostrando el estado real.', icono: 'cerrar' },
                ] as const).map((o) => (
                  <label key={o.valor} className="mr-opcion" data-activa={form.notificarCambios === o.valor || undefined}>
                    <input type="radio" name="notificarCambios" value={o.valor} checked={form.notificarCambios === o.valor} disabled={soloLectura}
                      onChange={() => cambiar('notificarCambios', o.valor)} />
                    <span className="mr-opcion-icono" aria-hidden="true"><Icono nombre={o.icono} /></span>
                    <span><strong>{o.titulo}</strong><small>{o.texto}</small></span>
                  </label>
                ))}
              </div>
            </Bloque>

            {guardar.error && <p className="ad-mensaje" role="alert">{mensajeError(guardar.error)}</p>}
            {intentoGuardar && !valida && <p className="ad-mensaje" role="alert">Revisa los campos marcados antes de guardar.</p>}

            {puedeEditar && (
              <div className="mr-barra" data-pendiente={sinGuardar || undefined}>
                <span className="mr-barra-estado" role="status">
                  {sinGuardar ? <><i aria-hidden="true" /> Cambios sin guardar</> : <><Icono nombre="check" /> Todo guardado</>}
                </span>
                <button type="button" className="ad-boton-fantasma" disabled={!sinGuardar || guardar.isPending} onClick={() => { setEdicion(null); setIntentoGuardar(false); guardar.reset() }}>Descartar</button>
                <button type="submit" className="ad-boton" disabled={!sinGuardar || guardar.isPending} aria-busy={guardar.isPending || undefined}>{guardar.isPending ? 'Guardando…' : 'Guardar configuración general'}</button>
              </div>
            )}
          </form>

          <VistaPrevia previa={previa} puedeEditar={puedeEditar} valida={valida} pendiente={form !== diferida && valida}
            primario={form.colorPrimario} secundario={form.colorSecundario} remitente={form.remitenteNombre} remitenteCorreo={form.remitenteCorreo} />
        </div>
      )}
    </>
  )
}

// ---------- Personalización de una sede ----------

function MarcaSedeEditor({ idSede, puedeEditar, avisar, onPendiente }: { idSede: number; puedeEditar: boolean; avisar: (m: string) => void; onPendiente: (p: boolean) => void }) {
  const queryClient = useQueryClient()
  const marca = useQuery({ queryKey: ['marca', 'sede', idSede], queryFn: () => consultarMarcaSede(idSede) })
  const [edicion, setEdicion] = useState<MarcaSedeEntrada | null>(null)
  const datos = marca.data
  const form = edicion ?? datos?.personalizacion ?? null
  const general = datos?.general
  const [intentoGuardar, setIntentoGuardar] = useState(false)
  const [restablecer, setRestablecer] = useState(false)
  const [errorLogo, setErrorLogo] = useState<string | null>(null)
  const archivoRef = useRef<HTMLInputElement>(null)

  const errores = form ? validarSede(form) : {}
  const valida = Object.keys(errores).length === 0
  const sinGuardar = edicion !== null && datos !== undefined && JSON.stringify(normalizarSede(edicion)) !== JSON.stringify(normalizarSede(datos.personalizacion))
  useAvisarPendiente(sinGuardar, onPendiente)

  const diferida = useDiferido(form, 600)
  const previa = useQuery({
    queryKey: ['marca', 'vista-previa', 'sede', idSede, diferida],
    queryFn: () => vistaPreviaMarcaSede(idSede, normalizarSede(diferida!)),
    enabled: puedeEditar && diferida !== null && Object.keys(validarSede(diferida)).length === 0,
    placeholderData: keepPreviousData,
    staleTime: Infinity,
  })

  function aplicar(m: MarcaSede, mensaje: string) {
    queryClient.setQueryData(['marca', 'sede', idSede], m)
    void queryClient.invalidateQueries({ queryKey: ['marca', 'sedes'] })
    void queryClient.invalidateQueries({ queryKey: ['marca', 'vista-previa', 'sede', idSede] })
    avisar(mensaje)
  }
  const guardar = useMutation({
    mutationFn: (m: MarcaSedeEntrada) => guardarMarcaSede(idSede, normalizarSede(m)),
    onSuccess: (m) => {
      setEdicion(null); setIntentoGuardar(false)
      aplicar(m, m.personalizada ? `Personalización de ${m.sede} guardada. Rige desde el próximo correo y carnet de la sede.` : `${m.sede} no tiene campos propios: usa la configuración general.`)
    },
  })
  const quitarPersonalizacion = useMutation({
    mutationFn: () => restablecerMarcaSede(idSede),
    onSuccess: (m) => { setEdicion(null); setRestablecer(false); aplicar(m, `${m.sede} vuelve a usar la configuración general.`) },
  })
  const logo = useMutation({
    mutationFn: (archivo: File | null) => (archivo ? cargarLogoSede(idSede, archivo) : quitarLogoSede(idSede)),
    onSuccess: (m, archivo) => aplicar(m, archivo ? `Logo propio de ${m.sede} cargado.` : `${m.sede} vuelve a usar el logo de la organización.`),
  })

  if (marca.isLoading || marca.error || !datos || !form || !general) return <EstadoConsulta loading={marca.isLoading} error={marca.error} empty={false} vacio="" />

  const soloLectura = !puedeEditar
  const cambiar = <K extends keyof MarcaSedeEntrada>(k: K, v: MarcaSedeEntrada[K]) => setEdicion((e) => ({ ...(e ?? datos.personalizacion), [k]: v }))
  const errorDe = (k: keyof MarcaSedeEntrada) => (intentoGuardar || k === 'colorPrimario' || k === 'colorSecundario' ? errores[k] : undefined)
  const efectivo = (k: keyof MarcaSedeEntrada & keyof MarcaOrganizacion) => (form[k]?.trim() ? form[k]! : general[k] ?? '')
  const propios = Object.values(normalizarSede(form)).filter((v) => v !== null).length

  function enviar() {
    setIntentoGuardar(true)
    if (form && valida) guardar.mutate(form)
  }

  function elegirLogo(archivo: File | undefined) {
    setErrorLogo(null)
    if (!archivo) return
    if (!TIPOS_LOGO.includes(archivo.type)) { setErrorLogo('El logo debe ser una imagen PNG, JPEG o WebP.'); return }
    if (archivo.size > MAX_LOGO) { setErrorLogo('El logo no puede superar 2 MB.'); return }
    logo.mutate(archivo)
  }

  const heredable = (k: CampoTexto | 'terminologiaDestino', etiqueta: string, extra: Partial<Parameters<typeof CampoTexto>[0]> = {}) => (
    <CampoTexto etiqueta={etiqueta} valor={form[k] ?? ''} onChange={(v) => cambiar(k, v === '' ? null : v)} deshabilitado={soloLectura}
      max={extra.max ?? 150} heredado={general[k] ?? ''} error={errorDe(k)} onHeredar={form[k] !== null && !soloLectura ? () => cambiar(k, null) : undefined} {...extra} />
  )

  return (
    <div className="mr-rejilla">
      <form className="mr-formulario" onSubmit={(e) => { e.preventDefault(); enviar() }} noValidate>
        <div className="mr-estado">
          <span className="mr-chip" data-tono={datos.personalizada ? 'ok' : 'neutro'}>
            <Icono nombre={datos.personalizada ? 'check' : 'configuracion'} /> {datos.personalizada ? `Personalizada · ${propios} campo${propios === 1 ? '' : 's'} propio${propios === 1 ? '' : 's'}` : 'Hereda la configuración general'}
          </span>
          <span className="mr-chip" data-tono={datos.tieneLogoPropio ? 'ok' : general.tieneLogo ? 'neutro' : 'aviso'}>
            <Icono nombre={datos.tieneLogoPropio || general.tieneLogo ? 'check' : 'alertas'} /> {datos.tieneLogoPropio ? 'Logo propio' : general.tieneLogo ? 'Logo de la organización' : 'Sin logo'}
          </span>
        </div>

        <Bloque icono="imagen" titulo="Identidad visual" descripcion="Nombre, logo y colores de esta sede. Lo que no cambies se toma de la configuración general.">
          {heredable('nombreComercial', 'Nombre comercial')}
          <div className="mr-logo-sede">
            <div>
              <strong>Logo</strong>
              <small>{datos.tieneLogoPropio ? 'Esta sede usa su propio logo.' : 'Usa el logo de la organización (Organizaciones).'} PNG, JPEG o WebP, máximo 2 MB.</small>
            </div>
            {!soloLectura && (
              <div className="mr-logo-acciones">
                <input ref={archivoRef} type="file" accept={TIPOS_LOGO.join(',')} hidden aria-label="Logo propio de la sede"
                  onChange={(e) => { elegirLogo(e.target.files?.[0]); e.target.value = '' }} />
                <button type="button" className="ad-boton-sec" disabled={logo.isPending} onClick={() => archivoRef.current?.click()}>
                  <Icono nombre="imagen" /> {logo.isPending ? 'Subiendo…' : datos.tieneLogoPropio ? 'Cambiar logo' : 'Usar un logo propio'}
                </button>
                {datos.tieneLogoPropio && <button type="button" className="ad-boton-fantasma" disabled={logo.isPending} onClick={() => logo.mutate(null)}>Usar el de la organización</button>}
              </div>
            )}
            {(errorLogo || logo.error) && <small className="ad-campo-error" role="alert">{errorLogo ?? mensajeError(logo.error)}</small>}
          </div>
          <div className="mr-colores">
            <ColorHeredable etiqueta="Color primario" ayuda="Encabezado del carnet y botones del correo" valor={form.colorPrimario} heredado={general.colorPrimario}
              error={errorDe('colorPrimario')} deshabilitado={soloLectura} onChange={(v) => cambiar('colorPrimario', v)} />
            <ColorHeredable etiqueta="Color secundario" ayuda="Nombre de la persona y textos destacados" valor={form.colorSecundario} heredado={general.colorSecundario}
              error={errorDe('colorSecundario')} deshabilitado={soloLectura} onChange={(v) => cambiar('colorSecundario', v)} />
          </div>
          {!soloLectura && (
            <Paletas primario={efectivo('colorPrimario')} secundario={efectivo('colorSecundario')}
              onElegir={(p) => setEdicion((e) => ({ ...(e ?? datos.personalizacion), colorPrimario: p.primario, colorSecundario: p.secundario }))} />
          )}
        </Bloque>

        <Bloque icono="mensaje" titulo="Remitente" descripcion="Quién firma el correo de acceso de esta sede.">
          <div className="mr-dos">
            {heredable('remitenteNombre', 'Nombre del remitente')}
            {heredable('remitenteCorreo', 'Correo del remitente', { tipo: 'email', max: 254 })}
          </div>
          {heredable('terminologiaDestino', 'Cómo se llama el destino', { max: 40, ayuda: 'Rótulo del destino en el carnet y el correo de esta sede (p. ej. «Apartamento 101»).' })}
        </Bloque>

        <Bloque icono="documento" titulo="Textos e instrucciones" descripcion="Instrucciones e información propias de la sede (horarios, portería, parqueadero…).">
          {heredable('textoBienvenida', 'Texto de bienvenida', { area: true, max: 1000 })}
          {heredable('textoInstrucciones', 'Instrucciones de uso', { area: true, max: 1000 })}
          {heredable('piePagina', 'Pie del correo y del carnet', { area: true, max: 1000 })}
        </Bloque>

        <p className="mr-ambito-nota">Los <b>avisos de cambios</b> (enviar QR nuevo o no notificar) se definen en la configuración general y rigen para todas las sedes.</p>

        {guardar.error && <p className="ad-mensaje" role="alert">{mensajeError(guardar.error)}</p>}
        {intentoGuardar && !valida && <p className="ad-mensaje" role="alert">Revisa los campos marcados antes de guardar.</p>}

        {puedeEditar && (
          <div className="mr-barra" data-pendiente={sinGuardar || undefined}>
            <span className="mr-barra-estado" role="status">
              {sinGuardar ? <><i aria-hidden="true" /> Cambios sin guardar</> : <><Icono nombre="check" /> Todo guardado</>}
            </span>
            {datos.personalizada && !sinGuardar && (
              <button type="button" className="ad-boton-fantasma" disabled={quitarPersonalizacion.isPending} onClick={() => { quitarPersonalizacion.reset(); setRestablecer(true) }}>Restablecer a la general</button>
            )}
            <button type="button" className="ad-boton-fantasma" disabled={!sinGuardar || guardar.isPending} onClick={() => { setEdicion(null); setIntentoGuardar(false); guardar.reset() }}>Descartar</button>
            <button type="submit" className="ad-boton" disabled={!sinGuardar || guardar.isPending} aria-busy={guardar.isPending || undefined}>{guardar.isPending ? 'Guardando…' : 'Guardar personalización'}</button>
          </div>
        )}
      </form>

      <VistaPrevia previa={previa} puedeEditar={puedeEditar} valida={valida} pendiente={form !== diferida && valida}
        primario={efectivo('colorPrimario')} secundario={efectivo('colorSecundario')}
        remitente={efectivo('remitenteNombre') || null} remitenteCorreo={efectivo('remitenteCorreo') || null} />

      {restablecer && (
        <Confirmar titulo={`¿Restablecer ${datos.sede}?`} accion="Restablecer" peligro pendiente={quitarPersonalizacion.isPending}
          texto="Se elimina la personalización de esta sede (incluido su logo propio) y vuelve a usar la configuración general desde el próximo correo y carnet. La configuración general y las demás sedes no cambian."
          error={quitarPersonalizacion.error ? mensajeError(quitarPersonalizacion.error) : null}
          onConfirmar={() => quitarPersonalizacion.mutate()} onCancelar={() => setRestablecer(false)} />
      )}
    </div>
  )
}

/** Informa al contenedor si hay cambios sin guardar (para confirmar antes de cambiar de configuración). */
function useAvisarPendiente(sinGuardar: boolean, onPendiente: (p: boolean) => void) {
  useEffect(() => { onPendiente(sinGuardar) }, [sinGuardar, onPendiente])
  useEffect(() => () => onPendiente(false), [onPendiente])
}

// ---------- Vista previa ----------

function VistaPrevia({ previa, puedeEditar, valida, pendiente, primario, secundario, remitente, remitenteCorreo }: {
  previa: { data?: VistaPreviaMarca; error: unknown; isFetching: boolean }
  puedeEditar: boolean
  valida: boolean
  pendiente: boolean
  primario: string
  secundario: string
  remitente: string | null
  remitenteCorreo: string | null
}) {
  const [vista, setVista] = useState<'carnet' | 'correo'>('carnet')
  const datos = previa.data
  // Los colores se aplican de inmediato sobre el último carnet generado; el resto llega con la siguiente vista previa.
  const carnet = datos ? {
    ...datos.carnet,
    marca: { ...datos.carnet.marca, colorPrimario: HEX.test(primario) ? primario : datos.carnet.marca.colorPrimario, colorSecundario: HEX.test(secundario) ? secundario : datos.carnet.marca.colorSecundario },
  } : null
  const actualizando = previa.isFetching || pendiente

  return (
    <aside className="mr-previa" aria-label="Vista previa">
      <header className="mr-previa-cab">
        <div>
          <strong>Vista previa en vivo</strong>
          <small>{actualizando ? 'Actualizando…' : 'Datos de muestra · no se guarda nada'}</small>
        </div>
        <div className="mr-segmento" role="tablist" aria-label="Qué previsualizar">
          <button type="button" role="tab" aria-selected={vista === 'carnet'} onClick={() => setVista('carnet')}><Icono nombre="perfil" /> Carnet</button>
          <button type="button" role="tab" aria-selected={vista === 'correo'} onClick={() => setVista('correo')}><Icono nombre="mensaje" /> Correo</button>
        </div>
      </header>
      <div className="mr-previa-cuerpo" data-actualizando={actualizando || undefined}>
        {!puedeEditar && <div className="mr-previa-vacia">La vista previa requiere permiso para editar la marca.</div>}
        {Boolean(previa.error) && <p className="ad-mensaje" role="alert">{mensajeError(previa.error, 'No se pudo generar la vista previa.')}</p>}
        {puedeEditar && !datos && !previa.error && (
          <div className="mr-previa-vacia">{valida ? <><span className="mr-girando" aria-hidden="true" /> Generando vista previa…</> : 'Corrige los campos marcados para ver la vista previa.'}</div>
        )}
        {datos && vista === 'carnet' && carnet && (
          <div className="mr-telefono"><AccessCard carnet={carnet} logoUrl={datos.logoDataUri} reloj={false} /></div>
        )}
        {datos && vista === 'correo' && (
          <div className="mr-correo-marco">
            <div className="mr-correo-cab">
              <span><b>De:</b> {remitente || 'Remitente predeterminado'}{remitenteCorreo ? ` <${remitenteCorreo}>` : ''}</span>
              <span><b>Asunto:</b> {datos.asunto}</span>
            </div>
            <CorreoPrevio html={datos.correoHtml} enlaceCarnet={datos.enlaceCarnet} onVerCarnet={() => setVista('carnet')} />
            <p className="mr-correo-enlace">
              <Icono nombre="flecha" /> «Ver mi carnet de acceso» apunta a <code>{datos.enlaceCarnet.replace(/vista-previa$/, '…')}</code>, la dirección configurada para
              este entorno. En la vista previa abre el carnet de muestra.
            </p>
          </div>
        )}
      </div>
    </aside>
  )
}

/**
 * Correo de muestra aislado en un iframe sin scripts ni formularios. `allow-same-origin` (sin `allow-scripts`) solo permite que
 * esta página escuche los clics: el enlace al carnet no navega el iframe (la app responde X-Frame-Options: DENY y el
 * navegador mostraría «rechazó la conexión»), sino que muestra el carnet de muestra; otros enlaces se abren en una pestaña nueva.
 */
function CorreoPrevio({ html, enlaceCarnet, onVerCarnet }: { html: string; enlaceCarnet: string; onVerCarnet: () => void }) {
  const marco = useRef<HTMLIFrameElement>(null)
  const destino = useRef({ enlaceCarnet, onVerCarnet })
  useEffect(() => { destino.current = { enlaceCarnet, onVerCarnet } })

  function alCargar() {
    const documento = marco.current?.contentDocument
    if (!documento) return
    documento.addEventListener('click', (event) => {
      // El objetivo vive en otro documento: se usa closest en lugar de instanceof.
      const enlace = (event.target as { closest?: (s: string) => Element | null } | null)?.closest?.('a[href]')
      if (!enlace) return
      event.preventDefault()
      const href = enlace.getAttribute('href') ?? ''
      if (href === destino.current.enlaceCarnet || href.includes('/acceso/v/')) destino.current.onVerCarnet()
      else if (/^(https?:|mailto:)/i.test(href)) window.open(href, '_blank', 'noopener,noreferrer')
    })
  }

  return <iframe ref={marco} className="mr-correo" title="Vista previa del correo" sandbox="allow-same-origin" srcDoc={html} onLoad={alCargar} />
}

// ---------- Piezas del formulario ----------

function Bloque({ icono, titulo, descripcion, children }: { icono: NombreIcono; titulo: string; descripcion: string; children: ReactNode }) {
  const id = useId()
  return (
    <section className="mr-bloque" aria-labelledby={id}>
      <header>
        <span className="mr-bloque-icono" aria-hidden="true"><Icono nombre={icono} /></span>
        <div><h3 id={id}>{titulo}</h3><p>{descripcion}</p></div>
      </header>
      <div className="mr-bloque-cuerpo">{children}</div>
    </section>
  )
}

function Paletas({ primario, secundario, onElegir }: { primario: string; secundario: string; onElegir: (p: { primario: string; secundario: string }) => void }) {
  return (
    <div className="mr-paletas" role="group" aria-label="Combinaciones sugeridas">
      <span>Combinaciones sugeridas</span>
      <div>
        {PALETAS.map((p) => {
          const activa = primario.toUpperCase() === p.primario && secundario.toUpperCase() === p.secundario
          return (
            <button key={p.nombre} type="button" className="mr-paleta" aria-pressed={activa} title={`${p.nombre}: ${p.primario} · ${p.secundario}`} onClick={() => onElegir(p)}>
              <span className="mr-paleta-muestra" aria-hidden="true"><i style={{ background: p.primario }} /><i style={{ background: p.secundario }} /></span>
              {p.nombre}
            </button>
          )
        })}
      </div>
    </div>
  )
}

/**
 * Campo de texto o área con contador de caracteres, ayuda y error. Con `heredado` (personalización de sede) el campo vacío
 * hereda ese valor de la configuración general: se muestra como sugerencia y con la etiqueta «Heredado».
 */
function CampoTexto({ etiqueta, valor, onChange, max, area, tipo = 'text', opcional, placeholder, ayuda, error, deshabilitado, heredado, onHeredar }: {
  etiqueta: string; valor: string; onChange: (v: string) => void; max: number; area?: boolean; tipo?: string; opcional?: boolean
  placeholder?: string; ayuda?: string; error?: string; deshabilitado?: boolean
  /** Valor de la configuración general (solo en sedes). */
  heredado?: string
  /** Vuelve a heredar (borra el valor propio). */
  onHeredar?: () => void
}) {
  const id = useId()
  const cerca = valor.length > max * 0.9
  const enSede = heredado !== undefined
  const hereda = enSede && !valor.trim()
  const sugerencia = enSede ? (heredado ? `General: ${heredado}` : 'Vacío en la configuración general') : placeholder
  return (
    <div className="mr-campo" data-error={error ? true : undefined} data-hereda={hereda || undefined}>
      <div className="mr-campo-cab">
        <label htmlFor={id}>{etiqueta}{opcional && <em> · opcional</em>}</label>
        {enSede && (hereda
          ? <span className="mr-origen">Heredado</span>
          : <span className="mr-origen" data-propio="true">Propio de la sede{onHeredar && <> · <button type="button" onClick={onHeredar}>usar el general</button></>}</span>)}
        <small className="mr-contador" data-cerca={cerca || undefined} aria-hidden="true">{valor.length}/{max}</small>
      </div>
      {area
        ? <textarea id={id} value={valor} maxLength={max} rows={3} placeholder={sugerencia} disabled={deshabilitado} aria-invalid={error ? true : undefined} onChange={(e) => onChange(e.target.value)} />
        : <input id={id} type={tipo} value={valor} maxLength={max} placeholder={sugerencia} disabled={deshabilitado} aria-invalid={error ? true : undefined} onChange={(e) => onChange(e.target.value)} />}
      {error ? <small className="ad-campo-error" role="alert">{error}</small> : (ayuda || hereda) && <small className="mr-ayuda">{hereda ? 'Déjalo vacío para usar el de la configuración general.' : ayuda}</small>}
    </div>
  )
}

/** Color con muestra clicable (selector nativo) y código hexadecimal editable. */
function SelectorColor({ etiqueta, ayuda, valor, onChange, error, deshabilitado }: { etiqueta: string; ayuda: string; valor: string; onChange: (v: string) => void; error?: string; deshabilitado?: boolean }) {
  const id = useId()
  const valido = HEX.test(valor)
  return (
    <div className="mr-color" data-error={error ? true : undefined}>
      <label htmlFor={`${id}-hex`}>{etiqueta}</label>
      <div className="mr-color-control">
        <label className="mr-color-muestra" style={{ background: valido ? valor : 'transparent' }} title="Elegir color">
          <span className="sr-only">{`${etiqueta}: elegir en la paleta`}</span>
          <input type="color" value={valido ? valor.toLowerCase() : '#6953da'} disabled={deshabilitado} onChange={(e) => onChange(e.target.value.toUpperCase())} />
        </label>
        <input id={`${id}-hex`} className="mr-color-hex" value={valor} maxLength={7} spellCheck={false} disabled={deshabilitado} aria-invalid={error ? true : undefined}
          onChange={(e) => { const v = e.target.value.trim().toUpperCase(); onChange(v.startsWith('#') ? v : `#${v}`) }} />
      </div>
      {error ? <small className="ad-campo-error" role="alert">{error}</small> : <small className="mr-ayuda">{ayuda}</small>}
    </div>
  )
}

/** Color de una sede: hereda el de la configuración general (null) o usa uno propio. */
function ColorHeredable({ etiqueta, ayuda, valor, heredado, onChange, error, deshabilitado }: {
  etiqueta: string; ayuda: string; valor: string | null; heredado: string; onChange: (v: string | null) => void; error?: string; deshabilitado?: boolean
}) {
  const hereda = valor === null
  return (
    <div className="mr-color-heredable" data-hereda={hereda || undefined}>
      {hereda ? (
        <div className="mr-color">
          <span className="mr-color-titulo">{etiqueta} <span className="mr-origen">Heredado</span></span>
          <div className="mr-color-control">
            <span className="mr-color-muestra" style={{ background: heredado }} aria-hidden="true" />
            <code className="mr-color-hex mr-color-fijo">{heredado}</code>
          </div>
          <small className="mr-ayuda">Color de la configuración general.</small>
        </div>
      ) : (
        <SelectorColor etiqueta={etiqueta} ayuda={ayuda} valor={valor} error={error} deshabilitado={deshabilitado} onChange={onChange} />
      )}
      {!deshabilitado && (
        <label className="mr-interruptor">
          <input type="checkbox" checked={!hereda} onChange={(e) => onChange(e.target.checked ? heredado : null)} />
          Color propio de la sede
        </label>
      )}
    </div>
  )
}
