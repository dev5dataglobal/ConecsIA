import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type ReactNode } from 'react'
import { useSearchParams } from 'react-router'
import { Icono } from '../../shared/ui/Icono'
import { Selector } from '../../shared/ui/Selector'
import { BotonIcono, BotonNuevo, Buscador, Campo, CeldaPersona, Estado, EstadoConsulta, Filtro, Indicador, Marco, Paginacion } from '../administracion/componentes'
import { mensajeError, useAviso, useDiferido } from '../administracion/utilidades'
import { useAcciones } from '../modulos/apiModulos'
import { leerOrganizacionActiva } from '../sesion/sesion'
import '../administracion/administracion.css'
import '../personas/personas.css'
import './autorizaciones.css'
import './visitas.css'
import './controlAccesos.css'
import {
  ESTADOS_INVITACION, MODALIDADES, consultarAccesos, consultarHistorial, consultarResumenInvitaciones, consultarObjetosDentro, consultarOpcionesAcceso, consultarPresencia, nuevaClave, registrarMovimientoObjeto,
  consultarReporteHistorial, textoModalidad,
  type FiltrosHistorial, type ObjetoDentro, type OpcionesAcceso, type Presencia, type RegistroAcceso,
} from './apiControlAccesos'
import { DetalleAcceso, EstadoAccesoEtiqueta } from './DetalleAcceso'
import { EstadoInvitacionEtiqueta } from './InvitacionAcceso'
import { SalidaPersona } from './SalidaPersona'
import { GestionarAccesoPersona } from './GestionarAccesoPersona'
import { NuevoAcceso } from './NuevoAcceso'
import { condicionesCortas, duracion, enSede, motivosError, useAhora } from './formato'

/*
 * Control de accesos unificado (ADR-029): un solo módulo y un solo punto de creación del registro de acceso. Las
 * «visitas» son una categoría configurable; el episodio de cada ingreso lo crea el servidor al registrar la entrada.
 * Pestañas: registros (listado, aprobación y detalle), personas dentro (salidas) e historial (filtros y reporte PDF).
 */

type Pestana = 'registros' | 'presencia' | 'historial'
const ESTADOS = [
  { valor: '', texto: 'Todos los estados' }, { valor: 'Pendiente', texto: 'Pendientes de aprobación' }, { valor: 'Aprobada', texto: 'Aprobados' },
  { valor: 'Rechazada', texto: 'Rechazados' }, { valor: 'Revocada', texto: 'Revocados' }, { valor: 'Cancelada', texto: 'Cancelados' },
]
const TAMANO = 20

function useOpciones(habilitado: boolean) {
  return useQuery({ queryKey: ['accesos', 'opciones', leerOrganizacionActiva()], queryFn: consultarOpcionesAcceso, enabled: habilitado, staleTime: 60_000 })
}

export function ControlAccesosPage() {
  const acciones = useAcciones('control_accesos')
  const [pestana, setPestana] = useState<Pestana>('registros')
  // El filtro de estado vive aquí para que el indicador «Por aprobar» pueda aplicarlo desde cualquier pestaña.
  const [estado, setEstado] = useState('')
  // RF-12: filtro por estado de la invitación (el indicador de invitaciones lo aplica desde cualquier pestaña).
  const [estadoInvitacion, setEstadoInvitacion] = useState('')
  const opciones = useOpciones(acciones.consultar)
  const { avisar, aviso } = useAviso()
  const resumen = acciones.consultar && (
    <ResumenAccesos pestana={pestana} estado={estado} estadoInvitacion={estadoInvitacion}
      onPendientes={() => { setEstado((e) => (e === 'Pendiente' && pestana === 'registros' ? '' : 'Pendiente')); setPestana('registros') }}
      onInconsistencias={() => { setEstadoInvitacion((e) => (e === 'ConInconsistencias' && pestana === 'registros' ? '' : 'ConInconsistencias')); setPestana('registros') }}
      onDentro={() => setPestana('presencia')} />
  )
  const pestanas = (
    <div className="ad-tabs" role="tablist" aria-label="Secciones de control de accesos">
      <button type="button" role="tab" aria-selected={pestana === 'registros'} onClick={() => setPestana('registros')}><Icono nombre="accesos" /> Registros</button>
      <button type="button" role="tab" aria-selected={pestana === 'presencia'} onClick={() => setPestana('presencia')}><Icono nombre="personas" /> Personas dentro</button>
      <button type="button" role="tab" aria-selected={pestana === 'historial'} onClick={() => setPestana('historial')}><Icono nombre="reportes" /> Historial</button>
    </div>
  )
  if (!acciones.consultar)
    return <Marco titulo="Control de accesos" migas="Operación" pestanas={null} descripcion=""><Estado tipo="permiso" texto="Tu perfil no tiene permiso para consultar el control de accesos." /></Marco>
  return (
    <>
      {pestana === 'registros' && <Registros pestanas={pestanas} resumen={resumen} opciones={opciones.data} avisar={avisar} estado={estado} setEstado={setEstado}
        estadoInvitacion={estadoInvitacion} setEstadoInvitacion={setEstadoInvitacion} />}
      {pestana === 'presencia' && <PersonasDentro pestanas={pestanas} resumen={resumen} opciones={opciones.data} avisar={avisar} />}
      {pestana === 'historial' && <Historial pestanas={pestanas} resumen={resumen} opciones={opciones.data} />}
      {aviso}
    </>
  )
}

// ---------- Resumen (indicadores) ----------

/**
 * Indicadores del módulo, calculados con las mismas consultas de la API que usan las pestañas (sin cifras
 * simuladas). Comparten la clave `['accesos', …]`, así que se refrescan con cada registro, aprobación o salida.
 */
function ResumenAccesos({ pestana, estado, estadoInvitacion, onPendientes, onInconsistencias, onDentro }: {
  pestana: Pestana; estado: string; estadoInvitacion: string; onPendientes: () => void; onInconsistencias: () => void; onDentro: () => void
}) {
  const vehiculos = useAcciones('vehiculos')
  const dispositivos = useAcciones('dispositivos')
  const veObjetos = [vehiculos, dispositivos].some((m) => m.consultar || m.anadir || m.editar)
  const organizacion = leerOrganizacionActiva()
  const total = useQuery({ queryKey: ['accesos', 'resumen', 'total', organizacion], queryFn: () => consultarAccesos({ pagina: 1, tamano: 1 }), staleTime: 30_000 })
  const pendientes = useQuery({ queryKey: ['accesos', 'resumen', 'pendientes', organizacion], queryFn: () => consultarAccesos({ estado: 'Pendiente', pagina: 1, tamano: 1 }), staleTime: 30_000 })
  const invitaciones = useQuery({ queryKey: ['accesos', 'resumen', 'invitaciones', organizacion], queryFn: consultarResumenInvitaciones, staleTime: 30_000 })
  const porEstadoInvitacion = invitaciones.data?.porEstado
  const porAtender = porEstadoInvitacion ? (porEstadoInvitacion.ConInconsistencias ?? 0) + (porEstadoInvitacion.EnCorreccion ?? 0) : undefined
  const presencia = useQuery({ queryKey: ['accesos', 'presencia', organizacion, ''], queryFn: () => consultarPresencia(''), refetchInterval: 30_000 })
  const objetos = useQuery({ queryKey: ['accesos', 'objetos-dentro', organizacion, ''], queryFn: () => consultarObjetosDentro(''), enabled: veObjetos, refetchInterval: 30_000 })
  return (
    <>
      <Indicador icono="documento" tono="morado" valor={total.data?.total} etiqueta="Registros de acceso" />
      <Indicador icono="reloj" tono="lila" valor={pendientes.data?.total} etiqueta="Por aprobar" onClick={onPendientes}
        activo={pestana === 'registros' && estado === 'Pendiente'} />
      {porEstadoInvitacion && (invitaciones.data?.total ?? 0) > 0 && (
        <Indicador icono="correo" tono="lila" valor={porAtender} etiqueta="Invitaciones por corregir"
          onClick={onInconsistencias} activo={pestana === 'registros' && estadoInvitacion === 'ConInconsistencias'} />
      )}
      <Indicador icono="personas" tono="lima" valor={presencia.data?.length} etiqueta="Personas dentro ahora" onClick={onDentro} activo={pestana === 'presencia'} />
      {veObjetos && <Indicador icono="vehiculos" tono="noche" valor={objetos.data?.length} etiqueta="Vehículos y dispositivos dentro" onClick={onDentro} />}
    </>
  )
}

// ---------- Registros ----------

function useFiltro(setPagina: (p: number) => void) {
  const [valor, asignar] = useState('')
  return [valor, (v: string) => { asignar(v); setPagina(1) }] as const
}

function Registros({ pestanas, resumen, opciones, avisar, estado, setEstado: asignarEstado, estadoInvitacion, setEstadoInvitacion: asignarInvitacion }: {
  pestanas: ReactNode; resumen: ReactNode; opciones: OpcionesAcceso | undefined; avisar: (m: string) => void; estado: string; setEstado: (v: string) => void
  estadoInvitacion: string; setEstadoInvitacion: (v: string) => void
}) {
  const acciones = useAcciones('control_accesos')
  const [parametros, setParametros] = useSearchParams()
  const [pagina, setPagina] = useState(1)
  // Cambiar un filtro vuelve a la primera página.
  const [buscar, setBuscar] = useFiltro(setPagina)
  const setEstado = (v: string) => { asignarEstado(v); setPagina(1) }
  const setEstadoInvitacion = (v: string) => { asignarInvitacion(v); setPagina(1) }
  const [idCategoria, setIdCategoria] = useFiltro(setPagina)
  const [modalidad, setModalidad] = useFiltro(setPagina)
  const [nueva, setNueva] = useState(false)
  const [detalle, setDetalle] = useState<number | null>(null)
  const texto = useDiferido(buscar)
  const lista = useQuery({
    queryKey: ['accesos', 'lista', leerOrganizacionActiva(), texto, estado, idCategoria, modalidad, estadoInvitacion, pagina],
    queryFn: () => consultarAccesos({ buscar: texto, estado, idCategoria, modalidad, estadoInvitacion, pagina, tamano: TAMANO }),
    placeholderData: keepPreviousData,
  })

  // Enlace «Gestionar acceso» (?persona=ID): mismo flujo que Registro › Personas. Al cerrar se quita el parámetro para que
  // recargar no lo vuelva a abrir.
  const personaSolicitada = Number(parametros.get('persona')) || null
  function quitarSolicitud() {
    setParametros((p) => { p.delete('persona'); return p }, { replace: true })
  }
  const datos = lista.data
  const paginas = datos ? Math.max(1, Math.ceil(datos.total / TAMANO)) : 1
  const filtrando = Boolean(buscar || estado || idCategoria || modalidad || estadoInvitacion)
  // Enlace del correo de aviso de una invitación (?registro=ID): abre ese detalle; al cerrarlo se quita el parámetro.
  const registroSolicitado = Number(parametros.get('registro')) || null
  const detalleAbierto = detalle ?? registroSolicitado
  function cerrarDetalle() {
    setDetalle(null)
    if (registroSolicitado !== null) setParametros((p) => { p.delete('registro'); return p }, { replace: true })
  }

  return (
    <Marco titulo="Control de accesos" migas="Operación" pestanas={pestanas} resumen={resumen}
      descripcion="Gestión y registro único de acceso para personas, vehículos y dispositivos."
      accion={acciones.anadir && (
        <div className="ad-herramientas">
          <BotonNuevo texto="Nuevo acceso" onClick={() => setNueva(true)} disabled={!opciones} />
        </div>
      )}>
      <div className="ad-herramientas au-filtros">
        <Buscador valor={buscar} onChange={setBuscar} etiqueta="Buscar registros" placeholder="Buscar por persona o documento…" />
        <Filtro etiqueta="Filtrar por estado" valor={estado} onChange={setEstado} opciones={ESTADOS} icono="visitas" />
        <Filtro etiqueta="Filtrar por categoría" valor={idCategoria} onChange={setIdCategoria} icono="dashboard"
          opciones={[{ valor: '', texto: 'Todas las categorías' }, ...(opciones?.categorias ?? []).map((c) => ({ valor: String(c.idCategoriaAcceso), texto: c.nombre }))]} />
        <Filtro etiqueta="Filtrar por tipo de permanencia" valor={modalidad} onChange={setModalidad} icono="reloj"
          opciones={[{ valor: '', texto: 'Todos los tipos' }, ...MODALIDADES.map((m) => ({ valor: m.valor, texto: m.texto }))]} />
        <Filtro etiqueta="Filtrar por invitación" valor={estadoInvitacion} onChange={setEstadoInvitacion} icono="correo"
          opciones={[{ valor: '', texto: 'Con y sin invitación' }, { valor: 'Todas', texto: 'Solo con invitación' }, ...ESTADOS_INVITACION.map((e) => ({ valor: e.valor, texto: `Invitación: ${e.texto.toLowerCase()}` }))]} />
        <span className="ad-herramientas-fin">
          <BotonIcono etiqueta="Actualizar registros" icono="actualizar" onClick={() => void lista.refetch()} />
        </span>
      </div>
      {personaSolicitada !== null && (
        <GestionarAccesoPersona key={personaSolicitada} idPersona={personaSolicitada} onCerrar={quitarSolicitud} avisar={avisar} onVerTodos={setBuscar} />
      )}
      <EstadoConsulta loading={lista.isLoading} error={lista.error} empty={!datos?.registros.length}
        vacio={filtrando ? 'Ningún registro coincide con los filtros.' : 'Aún no hay registros de acceso. Usa «Nuevo acceso».'} />
      {datos && datos.registros.length > 0 && (
        <>
          <div className="ad-tabla-wrap">
            <table className="ad-tabla">
              <thead>
                <tr>
                  <th scope="col">Persona</th>
                  <th scope="col">Categoría</th>
                  <th scope="col">Condiciones</th>
                  <th scope="col">Sede / destino</th>
                  <th scope="col">Estado</th>
                  <th scope="col"><span className="sr-only">Acciones</span></th>
                </tr>
              </thead>
              <tbody>
                {datos.registros.map((a) => (
                  <tr key={a.idAutorizacion}>
                    <td><CeldaPersona nombre={a.persona} detalle={`${a.documentoPersona}${a.personaActiva ? '' : ' · inactiva'}`} /></td>
                    <td>
                      {a.categoria ? <span className="ca-categoria" data-flujo={a.flujoAprobacion ?? ''}><Icono nombre="actualizar" />{a.categoria}</span> : <span className="ad-tenue">—</span>}
                      <small className="au-sub">{textoModalidad(a.modalidad)}</small>
                    </td>
                    <td><CeldaCondiciones a={a} /></td>
                    <td title={a.anfitrion ? `Recibe: ${a.anfitrion}` : undefined}>
                      <span className="ca-celda">
                        <strong className="ca-principal">{a.sede}</strong>
                        {a.area && <span className="ca-chip" data-tono="neutro">{a.area}</span>}
                      </span>
                    </td>
                    <td>
                      <span className="ca-celda">
                        <EstadoAccesoEtiqueta estado={a.estado} vigencia={a.vigencia} />
                        {a.dentro && <small className="au-sub ca-dentro">Dentro</small>}
                        {a.invitacion && <span className="au-sub inv-fila"><EstadoInvitacionEtiqueta estado={a.invitacion.estado} />{a.invitacion.inconsistenciasPendientes > 0 ? ` ${a.invitacion.inconsistenciasPendientes} por corregir` : ''}</span>}
                      </span>
                    </td>
                    <td className="ad-acciones"><BotonIcono etiqueta={`Ver acceso de ${a.persona}`} icono="flecha" onClick={() => setDetalle(a.idAutorizacion)} /></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <Paginacion etiqueta="Paginación de registros" total={datos.total} pagina={datos.pagina} paginas={paginas} unidad={['registro', 'registros']} onCambiar={setPagina} />
        </>
      )}
      {nueva && opciones && (
        <NuevoAcceso key="nuevo" opciones={opciones} idPersonaInicial={null} onClose={() => setNueva(false)}
          onVerExistente={(id) => { setNueva(false); setDetalle(id) }}
          onCreado={(a) => {
            setNueva(false)
            avisar(a.invitacion ? 'Preautorización registrada. La invitación va en camino al visitante.'
              : a.estado === 'Aprobada' ? 'Acceso registrado y aprobado por la política de la categoría.' : 'Acceso registrado. Queda pendiente de aprobación.')
            setDetalle(a.idAutorizacion)
          }} />
      )}
      {detalleAbierto !== null && <DetalleAcceso key={detalleAbierto} id={detalleAbierto} opciones={opciones} onClose={cerrarDetalle} onAviso={avisar} />}
    </Marco>
  )
}

/** Condiciones en dos líneas cortas: fechas y horario. El texto completo queda en el `title`. */
function CeldaCondiciones({ a }: { a: RegistroAcceso }) {
  const c = condicionesCortas(a)
  const n = a.objetos.length
  return (
    <span className="ca-celda" title={c.completo}>
      <span className="ca-principal ca-fechas">{c.fechas}</span>
      <span className="ca-chips">
        <span className="ca-chip"><Icono nombre="calendario" />{c.horario}</span>
        {n > 0 && (
          <span className="ca-chip" title={`${n} vehículo(s) o dispositivo(s)`}>
            <Icono nombre="vehiculos" />{n}<span className="sr-only"> vehículo(s) o dispositivo(s)</span>
          </span>
        )}
      </span>
    </span>
  )
}

// ---------- Personas dentro ----------

function PersonasDentro({ pestanas, resumen, opciones, avisar }: { pestanas: ReactNode; resumen: ReactNode; opciones: OpcionesAcceso | undefined; avisar: (m: string) => void }) {
  const acciones = useAcciones('control_accesos')
  const vehiculos = useAcciones('vehiculos')
  const dispositivos = useAcciones('dispositivos')
  const veObjetos = [vehiculos, dispositivos].some((m) => m.consultar || m.anadir || m.editar)
  const [idSede, setIdSede] = useState('')
  const [detalle, setDetalle] = useState<number | null>(null)
  const [saliendo, setSaliendo] = useState<Presencia | null>(null)
  const ahora = useAhora()
  // Sin SignalR: la API es la fuente persistida; se vuelve a consultar cada 30 s, al enfocar y al reconectar.
  const presencia = useQuery({
    queryKey: ['accesos', 'presencia', leerOrganizacionActiva(), idSede],
    queryFn: () => consultarPresencia(idSede),
    refetchInterval: 30_000, refetchOnWindowFocus: true, refetchOnReconnect: true,
  })
  const objetos = useQuery({
    queryKey: ['accesos', 'objetos-dentro', leerOrganizacionActiva(), idSede],
    queryFn: () => consultarObjetosDentro(idSede),
    enabled: veObjetos, refetchInterval: 30_000, refetchOnWindowFocus: true, refetchOnReconnect: true,
  })
  return (
    <Marco titulo="Personas dentro" migas="Operación" pestanas={pestanas} resumen={resumen}
      descripcion="Personas con una permanencia abierta en cada sede. Se actualiza cada 30 segundos y al volver a la pantalla.">
      <div className="ad-herramientas au-filtros">
        <Filtro etiqueta="Filtrar por sede" valor={idSede} onChange={setIdSede} icono="sede"
          opciones={[{ valor: '', texto: 'Todas las sedes' }, ...(opciones?.sedes ?? []).map((s) => ({ valor: String(s.id), texto: s.nombre }))]} />
        <span className="vi-contador" role="status">{presencia.data ? `${presencia.data.length} persona${presencia.data.length === 1 ? '' : 's'} dentro` : ''}</span>
      </div>
      <EstadoConsulta loading={presencia.isLoading} error={presencia.error} empty={!presencia.data?.length} vacio="No hay personas dentro en este momento." />
      {presencia.data && presencia.data.length > 0 && (
        <ul className="vi-presencia">
          {presencia.data.map((p) => (
            <li key={p.idPermanencia}>
              <button type="button" onClick={() => setDetalle(p.idAutorizacion)} aria-label={`Ver acceso de ${p.persona}`}>
                <strong>{p.persona}</strong>
                <small><span className="ui-sello">{p.documentoPersona}</span>{p.categoria ? ` · ${p.categoria}` : ''}</small>
                <span>{p.sede} · {p.area}{p.anfitrion ? ` · recibe ${p.anfitrion}` : ''}</span>
                <span className="vi-tiempo ui-sello"><i className="ca-punto" aria-hidden="true" />Entró {enSede(p.entradaEn, p.zonaHoraria, { timeStyle: 'short' })} · {p.puntoEntrada} · {duracion((ahora - new Date(p.entradaEn).getTime()) / 1000)}</span>
                {p.objetosDentro.length > 0 && <span className="ca-objetos-presentes">Con {p.objetosDentro.join(' · ')}</span>}
              </button>
              {acciones.editar && <button type="button" className="ad-boton-sec" onClick={() => setSaliendo(p)}>Registrar salida</button>}
            </li>
          ))}
        </ul>
      )}
      {saliendo && (
        <SalidaPersona presencia={saliendo} opciones={opciones} onClose={() => setSaliendo(null)}
          onRegistrada={(pendientes) => { setSaliendo(null); avisar(pendientes.length ? `Salida registrada. Siguen dentro: ${pendientes.join(' · ')}.` : 'Salida registrada.') }} />
      )}
      {veObjetos && (
        <section className="ca-objetos-dentro" aria-label="Vehículos y dispositivos dentro">
          <h2>Vehículos y dispositivos dentro</h2>
          <EstadoConsulta loading={objetos.isLoading} error={objetos.error} empty={!objetos.data?.length} vacio="No hay vehículos ni dispositivos dentro." />
          {objetos.data && objetos.data.length > 0 && (
            <ul className="vi-presencia">
              {objetos.data.map((o) => <ObjetoDentroItem key={o.idMovimientoEntrada} objeto={o} ahora={ahora} opciones={opciones} puedeSalir={acciones.editar}
                onVer={() => setDetalle(o.idAutorizacion)} onRegistrada={avisar} />)}
            </ul>
          )}
        </section>
      )}
      {detalle !== null && <DetalleAcceso id={detalle} opciones={opciones} onClose={() => setDetalle(null)} onAviso={avisar} />}
    </Marco>
  )
}

/** Vehículo o dispositivo con entrada abierta; su salida se registra aparte de la persona (D-10). */
function ObjetoDentroItem({ objeto, ahora, opciones, puedeSalir, onVer, onRegistrada }: {
  objeto: ObjetoDentro; ahora: number; opciones: OpcionesAcceso | undefined; puedeSalir: boolean; onVer: () => void; onRegistrada: (m: string) => void
}) {
  const queryClient = useQueryClient()
  const puntos = (opciones?.puntosAcceso ?? []).filter((p) => p.idSede === objeto.idSede && p.modoAcceso !== 'Entrada')
  const [abierto, setAbierto] = useState(false)
  const [idPunto, setIdPunto] = useState(puntos.length === 1 ? puntos[0]!.id : 0)
  const [clave, setClave] = useState(nuevaClave)
  const salida = useMutation({
    mutationFn: () => registrarMovimientoObjeto(objeto.idAutorizacion, objeto.idAutorizacionObjeto, 'salida', idPunto, null, clave),
    onSuccess: () => { setAbierto(false); void queryClient.invalidateQueries({ queryKey: ['accesos'] }); onRegistrada(`Salida de ${objeto.objeto} registrada.`) },
    onError: () => { setClave(nuevaClave()); void queryClient.invalidateQueries({ queryKey: ['accesos', 'objetos-dentro'] }) },
  })
  return (
    <li data-alerta={!objeto.personaDentro || undefined}>
      <button type="button" onClick={onVer} aria-label={`Ver acceso de ${objeto.persona}`}>
        <strong>{objeto.objeto}</strong>
        <small>{objeto.persona} · {objeto.documentoPersona}</small>
        <span>{objeto.sede}{objeto.personaDentro ? '' : ' · el responsable ya salió'}</span>
        <span className="vi-tiempo ui-sello"><i className="ca-punto" aria-hidden="true" />Entró {enSede(objeto.entradaEn, objeto.zonaHoraria, { timeStyle: 'short' })} · {objeto.puntoEntrada} · {duracion((ahora - new Date(objeto.entradaEn).getTime()) / 1000)}</span>
      </button>
      {puedeSalir && !abierto && <button type="button" className="ad-boton-sec" onClick={() => { salida.reset(); setAbierto(true) }}>Registrar salida</button>}
      {abierto && (
        <div className="pe-subformulario" role="group" aria-label={`Registrar salida de ${objeto.objeto}`}>
          <Campo etiqueta="Punto de salida">
            <Selector className="sel-campo" etiqueta="Punto de salida" valor={String(idPunto || '')} onChange={(v) => setIdPunto(Number(v))}
              opciones={[{ valor: '', texto: puntos.length ? 'Selecciona…' : 'La sede no tiene puntos de salida', deshabilitada: true }, ...puntos.map((p) => ({ valor: String(p.id), texto: p.nombre }))]} />
          </Campo>
          {salida.error && <ul className="ad-mensaje" role="alert">{motivosError(salida.error).map((m) => <li key={m}>{m}</li>)}</ul>}
          <div className="pe-subacciones">
            <button type="button" className="ad-boton-sec" onClick={() => setAbierto(false)}>Volver</button>
            <button type="button" className="ad-boton" disabled={!idPunto || salida.isPending} onClick={() => salida.mutate()}>{salida.isPending ? 'Registrando…' : 'Confirmar salida'}</button>
          </div>
        </div>
      )}
    </li>
  )
}

// ---------- Historial ----------

const normalizarPlaca = (placa: string) => placa.replace(/[\s-]/g, '').toUpperCase()

/** Fecha local (AAAA-MM-DD) desplazada `dias` desde hoy. */
function diaIso(dias = 0) {
  const d = new Date()
  d.setDate(d.getDate() + dias)
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`
}

const RANGOS = [
  { id: 'hoy', texto: 'Hoy', rango: () => ({ desde: diaIso(), hasta: diaIso() }) },
  { id: '7', texto: 'Últimos 7 días', rango: () => ({ desde: diaIso(-6), hasta: diaIso() }) },
  { id: '30', texto: 'Últimos 30 días', rango: () => ({ desde: diaIso(-29), hasta: diaIso() }) },
  { id: 'mes', texto: 'Este mes', rango: () => ({ desde: `${diaIso().slice(0, 8)}01`, hasta: diaIso() }) },
] as const

/**
 * Historial de movimientos. Todos los filtros se combinan y los aplica el servidor: la placa se busca parcial y normalizada
 * (sin espacios ni guiones, sin distinguir mayúsculas) y las fechas son días completos en la hora local de cada sede.
 * «Exportar PDF» envía exactamente los mismos filtros del listado visible (ADR-034).
 */
function Historial({ pestanas, resumen, opciones }: { pestanas: ReactNode; resumen: ReactNode; opciones: OpcionesAcceso | undefined }) {
  const [filtros, setFiltros] = useState<FiltrosHistorial>({})
  const [pagina, setPagina] = useState(1)
  const buscar = useDiferido(filtros.buscar ?? '')
  const placa = useDiferido(normalizarPlaca(filtros.placa ?? ''))
  const rangoInvalido = Boolean(filtros.desde && filtros.hasta && filtros.desde > filtros.hasta)
  // Lo que se consulta y se exporta: sin claves vacías, para que el PDF represente exactamente el listado.
  const efectivos: FiltrosHistorial = Object.fromEntries(Object.entries({ ...filtros, buscar: buscar.trim(), placa }).filter(([, v]) => v !== '' && v !== undefined))
  const historial = useQuery({
    queryKey: ['accesos', 'historial', leerOrganizacionActiva(), efectivos, pagina],
    queryFn: () => consultarHistorial({ ...efectivos, pagina }),
    placeholderData: keepPreviousData,
    enabled: !rangoInvalido,
  })
  const exportar = useMutation({
    mutationFn: async () => {
      const reporte = await consultarReporteHistorial(efectivos)
      const { descargarPdfHistorial } = await import('./reporteHistorialPdf')
      await descargarPdfHistorial(reporte)
      return reporte.total
    },
  })
  const cambiar = (parcial: Partial<FiltrosHistorial>) => { setFiltros((f) => ({ ...f, ...parcial })); setPagina(1); exportar.reset() }
  const datos = rangoInvalido ? undefined : historial.data
  const paginas = datos ? Math.max(1, Math.ceil(datos.total / datos.tamano)) : 1
  const activos = Object.values(filtros).filter(Boolean).length
  const rangoActivo = RANGOS.find((r) => { const v = r.rango(); return v.desde === filtros.desde && v.hasta === filtros.hasta })?.id

  return (
    <Marco titulo="Historial de accesos" migas="Operación" pestanas={pestanas} resumen={resumen}
      descripcion="Entradas, salidas e intentos denegados. Los movimientos no se modifican ni se borran; cada exportación queda auditada."
      accion={(
        <button type="button" className="ad-boton-sec hi-exportar" disabled={exportar.isPending || rangoInvalido || !datos?.total}
          title={!datos?.total ? 'No hay movimientos para exportar con estos filtros' : 'Descargar el historial filtrado en PDF'} onClick={() => exportar.mutate()}>
          <Icono nombre="pdf" /> {exportar.isPending ? 'Generando PDF…' : 'Exportar PDF'}
        </button>
      )}>
      <div className="ad-herramientas au-filtros">
        <Buscador valor={filtros.buscar ?? ''} onChange={(v) => cambiar({ buscar: v })} etiqueta="Buscar persona" placeholder="Persona o documento" />
        <Filtro etiqueta="Filtrar por sede" valor={filtros.idSede ?? ''} onChange={(v) => cambiar({ idSede: v })} icono="sede"
          opciones={[{ valor: '', texto: 'Todas las sedes' }, ...(opciones?.sedes ?? []).map((s) => ({ valor: String(s.id), texto: s.nombre }))]} />
        <Filtro etiqueta="Filtrar por anfitrión" valor={filtros.idAnfitrion ?? ''} onChange={(v) => cambiar({ idAnfitrion: v })} icono="perfil"
          opciones={[{ valor: '', texto: 'Todos los anfitriones' }, ...(opciones?.anfitriones ?? []).map((a) => ({ valor: String(a.id), texto: a.nombre }))]} />
        <Filtro etiqueta="Filtrar por movimiento" valor={filtros.tipo ?? ''} onChange={(v) => cambiar({ tipo: v })} icono="entrada"
          opciones={[{ valor: '', texto: 'Entradas y salidas' }, { valor: 'Entrada', texto: 'Solo entradas' }, { valor: 'Salida', texto: 'Solo salidas' }]} />
        <Filtro etiqueta="Filtrar por resultado" valor={filtros.resultado ?? ''} onChange={(v) => cambiar({ resultado: v })} icono="autorizaciones"
          opciones={[{ valor: '', texto: 'Todos los resultados' }, { valor: 'Confirmado', texto: 'Confirmados' }, { valor: 'Denegado', texto: 'Intentos denegados' }]} />
      </div>

      <fieldset className="hi-panel">
        <legend className="sr-only">Placa y rango de fechas</legend>
        <label className="hi-campo hi-placa">
          <span>Placa del vehículo</span>
          <span className="hi-control">
            <Icono nombre="vehiculos" />
            <input aria-label="Placa del vehículo" value={filtros.placa ?? ''} placeholder="Ej. ABC123" maxLength={12} autoComplete="off" spellCheck={false} aria-describedby="hi-placa-ayuda"
              onChange={(e) => cambiar({ placa: e.target.value.toUpperCase() })} />
            {filtros.placa && <button type="button" className="hi-limpiar-campo" aria-label="Quitar placa" onClick={() => cambiar({ placa: '' })}><Icono nombre="cerrar" /></button>}
          </span>
          <small id="hi-placa-ayuda">Búsqueda parcial: espacios, guiones y mayúsculas no importan.</small>
        </label>
        <div className="hi-campo hi-rango" role="group" aria-labelledby="hi-rango-titulo">
          <span id="hi-rango-titulo">Rango de fechas</span>
          <span className="hi-fechas">
            <label className="hi-control">
              <Icono nombre="calendario" />
              <span className="hi-prefijo">Desde</span>
              <input type="date" aria-label="Fecha inicial" value={filtros.desde ?? ''} max={filtros.hasta || undefined} aria-invalid={rangoInvalido}
                onChange={(e) => cambiar({ desde: e.target.value })} />
            </label>
            <label className="hi-control">
              <Icono nombre="calendario" />
              <span className="hi-prefijo">Hasta</span>
              <input type="date" aria-label="Fecha final" value={filtros.hasta ?? ''} min={filtros.desde || undefined} aria-invalid={rangoInvalido}
                onChange={(e) => cambiar({ hasta: e.target.value })} />
            </label>
          </span>
          <span className="hi-atajos" aria-label="Rangos rápidos">
            {RANGOS.map((r) => (
              <button key={r.id} type="button" aria-pressed={rangoActivo === r.id} onClick={() => cambiar(r.rango())}>{r.texto}</button>
            ))}
          </span>
          {rangoInvalido
            ? <small className="hi-error" role="alert">La fecha inicial no puede ser posterior a la fecha final.</small>
            : <small>Días completos en la hora local de cada sede: «Hasta» incluye todo ese día.</small>}
        </div>
        {activos > 0 && (
          <button type="button" className="ad-boton-fantasma hi-limpiar" onClick={() => { setFiltros({}); setPagina(1); exportar.reset() }}>
            <Icono nombre="cerrar" /> Limpiar filtros ({activos})
          </button>
        )}
      </fieldset>

      {exportar.error && <p className="ad-mensaje" role="alert">{mensajeError(exportar.error, 'No se pudo generar el PDF.')}</p>}
      {exportar.isSuccess && <p className="ad-ayuda" role="status">PDF generado con {exportar.data} movimiento{exportar.data === 1 ? '' : 's'}.</p>}
      {!rangoInvalido && (
        <EstadoConsulta loading={historial.isLoading} error={historial.error} empty={!datos?.registros.length} vacio="No hay movimientos con estos filtros." />
      )}
      {datos && datos.registros.length > 0 && (
        <>
          <p className="hi-total ui-sello" role="status">{datos.total} movimiento{datos.total === 1 ? '' : 's'}{activos ? ' con los filtros aplicados' : ''}</p>
          <div className="ad-tabla-wrap">
            <table className="ad-tabla">
              <thead>
                <tr>
                  <th scope="col">Fecha</th>
                  <th scope="col">Movimiento</th>
                  <th scope="col">Persona</th>
                  <th scope="col">Vehículo</th>
                  <th scope="col">Sede / destino</th>
                  <th scope="col">Punto · operador</th>
                </tr>
              </thead>
              <tbody>
                {datos.registros.map((m) => (
                  <tr key={m.idMovimiento} data-tono={m.resultado === 'Denegado' ? 'rechazo' : undefined}>
                    <td><span className="ui-sello ca-sello">{enSede(m.ocurridoEn, m.zonaHoraria ?? 'UTC')}</span></td>
                    <td>
                      <span className="ad-estatus au-estado" data-estado={m.resultado === 'Denegado' ? 'Rechazada' : 'Aprobada'}>{m.tipoMovimiento}{m.resultado === 'Denegado' ? ' denegada' : ''}</span>
                      {m.motivo && <small className="au-sub">{m.motivo}</small>}
                    </td>
                    <td><CeldaPersona nombre={m.persona} detalle={m.documentoPersona} /></td>
                    <td>
                      {m.vehiculos?.length
                        ? <span className="hi-placas">{m.vehiculos.map((v) => <span key={v} className="hi-placa-tag" data-coincide={(placa && normalizarPlaca(v).includes(placa)) || undefined}>{v}</span>)}</span>
                        : <span className="ad-tenue">—</span>}
                    </td>
                    <td title={m.anfitrion ? `Recibe: ${m.anfitrion}` : undefined}>
                      <span className="ca-celda"><strong className="ca-principal">{m.sede}</strong>{m.area && <span className="ca-chip" data-tono="neutro">{m.area}</span>}</span>
                    </td>
                    <td>{m.puntoAcceso}<small className="au-sub">{m.operador ?? '—'}</small></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <Paginacion etiqueta="Paginación del historial" total={datos.total} pagina={datos.pagina} paginas={paginas} unidad={['movimiento', 'movimientos']} onCambiar={setPagina} />
        </>
      )}
    </Marco>
  )
}
