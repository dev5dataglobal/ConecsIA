import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { BotonIcono, BotonNuevo, Buscador, CeldaPersona, Estado, EstadoConsulta, Filtro, Indicador, Marco, Paginacion } from '../administracion/componentes'
import { useAviso, useDiferido } from '../administracion/utilidades'
import { useAcciones } from '../modulos/apiModulos'
import { leerOrganizacionActiva } from '../sesion/sesion'
import '../administracion/administracion.css'
import '../personas/personas.css'
import '../control-accesos/autorizaciones.css'
import '../control-accesos/controlAccesos.css'
import './objetosAcceso.css'
import { claveObjetos, consultarObjetos, type AccionSolicitud, type EstadoObjeto, type ModuloObjeto, type ObjetoGestion } from './apiObjetosAcceso'
import { DecisionSolicitud, EstadoObjetoEtiqueta, HistorialObjeto, SolicitarAcceso, type AccionHistorial } from './DialogosSolicitud'
import { RegistrarObjeto } from './RegistrarObjeto'

/*
 * Módulos Vehículos y Dispositivos (misma pantalla, distinta configuración). Lista los objetos de las personas con el estado
 * de su solicitud de acceso más reciente y permite solicitar, aprobar, rechazar, revocar y reenviar. Todo pasa por el mismo
 * mecanismo del servidor que Control de accesos; los botones siguen los permisos visibles, pero decide el servidor.
 */

const TAMANO = 20
const ESTADOS: { valor: string; texto: string }[] = [
  { valor: '', texto: 'Todos los estados' }, { valor: 'Pendiente', texto: 'Pendientes de aprobación' }, { valor: 'Aprobada', texto: 'Aprobados' },
  { valor: 'Rechazada', texto: 'Rechazados' }, { valor: 'Revocada', texto: 'Revocados' }, { valor: 'SinSolicitud', texto: 'Sin solicitud' },
]

interface Configuracion {
  titulo: string
  singular: string
  descripcion: string
  placeholder: string
  unidad: [string, string]
  vacio: string
}
const CONFIG: Record<ModuloObjeto, Configuracion> = {
  vehiculos: {
    titulo: 'Vehículos', singular: 'vehículo', unidad: ['vehículo', 'vehículos'], placeholder: 'Buscar por placa, marca o persona…',
    descripcion: 'Vehículos de las personas y sus autorizaciones de ingreso. Las solicitudes son las mismas que ves en Control de accesos.',
    vacio: 'Aún no hay vehículos registrados. Asócialos a una persona con «Registrar vehículo».',
  },
  dispositivos: {
    titulo: 'Dispositivos', singular: 'dispositivo', unidad: ['dispositivo', 'dispositivos'], placeholder: 'Buscar por marca, serial o persona…',
    descripcion: 'Dispositivos de las personas y sus autorizaciones de ingreso. Las solicitudes son las mismas que ves en Control de accesos.',
    vacio: 'Aún no hay dispositivos registrados. Asócialos a una persona con «Registrar dispositivo».',
  },
}

/** Nombre corto del objeto para títulos y avisos. */
function nombreObjeto(o: ObjetoGestion) {
  return o.tipoObjeto === 'Vehiculo' ? o.placa ?? `Vehículo #${o.idObjeto}` : `${o.tipoDispositivo ?? 'Dispositivo'} ${o.serial ?? o.codigoIdentificador ?? ''}`.trim()
}

type Dialogo =
  | { tipo: 'historial'; objeto: ObjetoGestion }
  | { tipo: 'solicitar'; objeto: ObjetoGestion; anterior: { idSolicitud: number; idAutorizacion: number | null } | null }
  | { tipo: 'decidir'; objeto: ObjetoGestion; accion: AccionSolicitud; idSolicitud: number }
  | { tipo: 'registrar'; idPersona: number | null }

export function ObjetosAccesoPage({ modulo }: { modulo: ModuloObjeto }) {
  const config = CONFIG[modulo]
  const acciones = useAcciones(modulo)
  const autorizaciones = useAcciones('autorizaciones')
  const personas = useAcciones('personas')
  const { avisar, aviso } = useAviso()
  const [buscar, setBuscarTexto] = useState('')
  const [estado, setEstadoValor] = useState('')
  const [inactivos, setInactivosValor] = useState('')
  const [pagina, setPagina] = useState(1)
  const [dialogo, setDialogo] = useState<Dialogo | null>(null)
  const texto = useDiferido(buscar.trim())
  // Cambiar un filtro vuelve a la primera página.
  const setBuscar = (v: string) => { setBuscarTexto(v); setPagina(1) }
  const setEstado = (v: string) => { setEstadoValor(v); setPagina(1) }
  const setInactivos = (v: string) => { setInactivosValor(v); setPagina(1) }
  const lista = useQuery({
    queryKey: [...claveObjetos(modulo), 'lista', leerOrganizacionActiva(), texto, estado, inactivos, pagina],
    queryFn: () => consultarObjetos(modulo, { buscar: texto, estado, incluirInactivos: inactivos === 'todos', pagina, tamano: TAMANO }),
    placeholderData: keepPreviousData,
    enabled: acciones.consultar,
    // Otros usuarios también deciden desde Control de accesos: la tabla se refresca sola.
    refetchInterval: 30_000,
  })

  // Coherencia visual (el servidor valida): registrar = Personas·Editar + Añadir del módulo; decidir = Autorizaciones·Editar.
  const puedeRegistrar = personas.consultar && personas.editar && acciones.anadir
  const puedeEditar = personas.editar && acciones.editar
  const puedeSolicitar = acciones.anadir
  const puedeDecidir = autorizaciones.editar

  if (!acciones.consultar)
    return <Marco titulo={config.titulo} migas="Operación" icono={modulo} pestanas={null} descripcion=""><Estado tipo="permiso" texto={`Tu perfil no tiene permiso para consultar ${config.unidad[1]}.`} /></Marco>

  const datos = lista.data
  const paginas = datos ? Math.max(1, Math.ceil(datos.total / TAMANO)) : 1
  const filtrando = Boolean(texto || estado || inactivos)
  const conteo = (e: EstadoObjeto) => datos?.porEstado[e] ?? 0
  const total = datos ? Object.values(datos.porEstado).reduce((a, b) => a + (b ?? 0), 0) : undefined
  const alternarEstado = (e: EstadoObjeto) => setEstado(estado === e ? '' : e)
  const cerrar = () => setDialogo(null)
  const hecho = (mensaje: string) => { setDialogo(null); avisar(mensaje) }

  function onAccionHistorial(objeto: ObjetoGestion, a: AccionHistorial) {
    if (a.tipo === 'decidir') setDialogo({ tipo: 'decidir', objeto, accion: a.accion, idSolicitud: a.idSolicitud })
    else if (a.tipo === 'reenviar') setDialogo({ tipo: 'solicitar', objeto, anterior: { idSolicitud: a.idSolicitud, idAutorizacion: a.idAutorizacion } })
    else setDialogo({ tipo: 'solicitar', objeto, anterior: null })
  }

  return (
    <Marco titulo={config.titulo} migas="Operación" icono={modulo} pestanas={null} descripcion={config.descripcion}
      accion={puedeRegistrar && (
        <div className="ad-herramientas">
          <BotonNuevo texto={`Registrar ${config.singular}`} onClick={() => setDialogo({ tipo: 'registrar', idPersona: null })} />
        </div>
      )}
      resumen={(
        <>
          <Indicador icono={modulo} tono="morado" valor={total} etiqueta={`${config.titulo} registrados`} onClick={() => setEstado('')} activo={estado === ''} />
          <Indicador icono="reloj" tono="lila" valor={datos && conteo('Pendiente')} etiqueta="Pendientes de aprobación" onClick={() => alternarEstado('Pendiente')} activo={estado === 'Pendiente'} />
          <Indicador icono="check" tono="lima" valor={datos && conteo('Aprobada')} etiqueta="Aprobados" onClick={() => alternarEstado('Aprobada')} activo={estado === 'Aprobada'} />
          <Indicador icono="alertas" tono="noche" valor={datos && conteo('Revocada')} etiqueta="Revocados" onClick={() => alternarEstado('Revocada')} activo={estado === 'Revocada'} />
        </>
      )}>
      <div className="ad-herramientas au-filtros">
        <Buscador valor={buscar} onChange={setBuscar} etiqueta={`Buscar ${config.unidad[1]}`} placeholder={config.placeholder} />
        <Filtro etiqueta="Filtrar por estado de acceso" valor={estado} onChange={setEstado} opciones={ESTADOS} icono="autorizaciones" />
        <Filtro etiqueta="Filtrar por registro" valor={inactivos} onChange={setInactivos} icono={modulo}
          opciones={[{ valor: '', texto: 'Solo activos' }, { valor: 'todos', texto: 'Incluir inactivos' }]} />
        <span className="ad-herramientas-fin">
          <BotonIcono etiqueta={`Actualizar ${config.unidad[1]}`} icono="actualizar" onClick={() => void lista.refetch()} />
        </span>
      </div>
      <EstadoConsulta loading={lista.isLoading} error={lista.error} empty={!datos?.registros.length}
        vacio={filtrando ? `Ningún ${config.singular} coincide con los filtros.` : config.vacio} />
      {datos && datos.registros.length > 0 && (
        <>
          <div className="ad-tabla-wrap">
            <table className="ad-tabla ob-tabla">
              <thead>
                {modulo === 'vehiculos' ? (
                  <tr>
                    <th scope="col">Placa</th><th scope="col">Modelo</th><th scope="col">Marca</th><th scope="col">Color</th>
                    <th scope="col">Persona</th><th scope="col">Identificación</th><th scope="col">Estado</th><th scope="col">Acciones</th>
                  </tr>
                ) : (
                  <tr>
                    <th scope="col">Tipo de dispositivo</th><th scope="col">Marca</th><th scope="col">Serial</th>
                    <th scope="col">Persona</th><th scope="col">Identificación</th><th scope="col">Estado</th><th scope="col">Acciones</th>
                  </tr>
                )}
              </thead>
              <tbody>
                {datos.registros.map((o) => (
                  <Fila key={`${o.idObjeto}-${o.idPersona}`} modulo={modulo} o={o} puedeSolicitar={puedeSolicitar} puedeDecidir={puedeDecidir} puedeEditar={puedeEditar}
                    onAbrir={setDialogo} />
                ))}
              </tbody>
            </table>
          </div>
          <Paginacion etiqueta={`Paginación de ${config.unidad[1]}`} total={datos.total} pagina={datos.pagina} paginas={paginas} unidad={config.unidad} onCambiar={setPagina} />
        </>
      )}
      {dialogo?.tipo === 'historial' && (
        <HistorialObjeto modulo={modulo} refObjeto={dialogo.objeto} objeto={nombreObjeto(dialogo.objeto)} persona={dialogo.objeto.persona}
          puedeSolicitar={puedeSolicitar && dialogo.objeto.activo && dialogo.objeto.personaActiva} puedeDecidir={puedeDecidir}
          onClose={cerrar} onAccion={(a) => onAccionHistorial(dialogo.objeto, a)} />
      )}
      {dialogo?.tipo === 'solicitar' && (
        <SolicitarAcceso modulo={modulo} refObjeto={dialogo.objeto} objeto={nombreObjeto(dialogo.objeto)} persona={dialogo.objeto.persona}
          anterior={dialogo.anterior} onClose={cerrar} onHecho={hecho} />
      )}
      {dialogo?.tipo === 'decidir' && (
        <DecisionSolicitud modulo={modulo} idSolicitud={dialogo.idSolicitud} accion={dialogo.accion} objeto={nombreObjeto(dialogo.objeto)} persona={dialogo.objeto.persona}
          onClose={cerrar} onHecho={hecho} />
      )}
      {dialogo?.tipo === 'registrar' && <RegistrarObjeto modulo={modulo} idPersonaInicial={dialogo.idPersona} onClose={cerrar} />}
      {aviso}
    </Marco>
  )
}

function Fila({ modulo, o, puedeSolicitar, puedeDecidir, puedeEditar, onAbrir }: {
  modulo: ModuloObjeto; o: ObjetoGestion; puedeSolicitar: boolean; puedeDecidir: boolean; puedeEditar: boolean; onAbrir: (d: Dialogo) => void
}) {
  const nombre = nombreObjeto(o)
  const solicitable = o.activo && o.personaActiva
  const decidir = (accion: AccionSolicitud) => onAbrir({ tipo: 'decidir', objeto: o, accion, idSolicitud: o.idAutorizacionObjeto! })
  const estado = (
    <td>
      <EstadoObjetoEtiqueta estado={o.estado} vencida={o.vencida} dentro={o.dentro} />
      {o.sede && <small className="au-sub">{o.sede}{o.area ? ` · ${o.area}` : ''}</small>}
      {!o.activo && <small className="au-sub">{modulo === 'vehiculos' ? 'Inactivo o desasociado' : 'Inactivo'}</small>}
    </td>
  )
  return (
    <tr data-inactivo={!o.activo || undefined}>
      {modulo === 'vehiculos' ? (
        <>
          <td><strong className="pe-placa">{o.placa}</strong>{o.tipoVehiculo && <small className="au-sub">{o.tipoVehiculo}</small>}</td>
          <td>{o.modelo ?? '—'}</td>
          <td>{o.marca ?? '—'}</td>
          <td>{o.color ?? '—'}</td>
        </>
      ) : (
        <>
          <td>{o.tipoDispositivo ?? '—'}<small className="au-sub ui-sello">{o.codigoIdentificador}</small></td>
          <td>{o.marca ?? '—'}{o.modelo && <small className="au-sub">{o.modelo}</small>}</td>
          <td>{o.serial ?? '—'}</td>
        </>
      )}
      <td><CeldaPersona nombre={o.persona} detalle={o.personaActiva ? (o.relacion ?? undefined) : 'Persona inactiva'} /></td>
      <td>{o.documentoPersona}</td>
      {estado}
      <td className="ad-acciones">
        <span className="ob-acciones">
          {o.estado === 'Pendiente' && puedeDecidir && (
            <>
              <BotonIcono etiqueta={`Aprobar solicitud de ${nombre}`} icono="check" tono="exito" onClick={() => decidir('aprobar')} />
              <BotonIcono etiqueta={`Rechazar solicitud de ${nombre}`} icono="cerrar" peligro onClick={() => decidir('rechazar')} />
            </>
          )}
          {o.estado === 'Aprobada' && puedeDecidir && <BotonIcono etiqueta={`Revocar acceso de ${nombre}`} icono="salida" peligro onClick={() => decidir('revocar')} />}
          {o.estado === 'Revocada' && puedeSolicitar && solicitable && (
            <BotonIcono etiqueta={`Reenviar solicitud de ${nombre}`} icono="actualizar" onClick={() => onAbrir({ tipo: 'solicitar', objeto: o, anterior: { idSolicitud: o.idAutorizacionObjeto!, idAutorizacion: o.idAutorizacion } })} />
          )}
          {(o.estado === 'SinSolicitud' || o.estado === 'Rechazada') && puedeSolicitar && solicitable && (
            <BotonIcono etiqueta={`Solicitar acceso de ${nombre}`} icono="entrada" onClick={() => onAbrir({ tipo: 'solicitar', objeto: o, anterior: null })} />
          )}
          {puedeEditar && <BotonIcono etiqueta={`Editar ${nombre}`} icono="editar" onClick={() => onAbrir({ tipo: 'registrar', idPersona: o.idPersona })} />}
          <BotonIcono etiqueta={`Ver historial de ${nombre}`} icono="reloj" onClick={() => onAbrir({ tipo: 'historial', objeto: o })} />
        </span>
      </td>
    </tr>
  )
}
