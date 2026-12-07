import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { mensajeError } from '../administracion/utilidades'
import { useAcciones } from '../modulos/apiModulos'
import { leerOrganizacionActiva } from '../sesion/sesion'
import { consultarAccesoPersona, consultarOpcionesAcceso } from './apiControlAccesos'
import { DetalleAcceso } from './DetalleAcceso'
import { NuevoAcceso } from './NuevoAcceso'
import './controlAccesos.css'

/**
 * «Gestionar acceso» de una persona (un solo componente para Registro › Personas y para los enlaces `?persona=` de Control
 * de accesos). El servidor dice si la persona ya tiene un registro de acceso activo: si lo tiene se abre su detalle
 * (consultar y gestionar según permisos, sin crear otro); si no, el formulario de creación con la persona identificada,
 * solo para perfiles con Control de accesos · Añadir. Cada permiso lo vuelve a exigir el servidor.
 */
export function GestionarAccesoPersona({ idPersona, onCerrar, avisar, onVerTodos }: {
  idPersona: number
  onCerrar: () => void
  avisar: (mensaje: string) => void
  /** Si se indica, el aviso de varios registros activos ofrece verlos en un listado (por documento). */
  onVerTodos?: (documento: string) => void
}) {
  const acciones = useAcciones('control_accesos')
  const organizacion = leerOrganizacionActiva()
  const opciones = useQuery({ queryKey: ['accesos', 'opciones', organizacion], queryFn: consultarOpcionesAcceso, staleTime: 60_000 })
  const consulta = useQuery({
    queryKey: ['accesos', 'persona', organizacion, idPersona],
    queryFn: () => consultarAccesoPersona(idPersona),
    staleTime: 0, gcTime: 0, retry: false,
  })
  // Registro abierto en esta gestión (el existente, el recién creado o el que el formulario detectó como duplicado).
  const [abierto, setAbierto] = useState<number | null>(null)
  const solicitud = consulta.data?.idPersona === idPersona ? consulta.data : null
  const existente = solicitud?.idAutorizacion ?? null
  const detalle = abierto ?? existente
  const crear = solicitud !== null && existente === null && abierto === null && acciones.anadir

  return (
    <>
      {consulta.isFetching && !solicitud && <p className="ad-ayuda" role="status">Buscando el registro de acceso de la persona…</p>}
      {consulta.error && (
        <p className="ad-mensaje" role="alert">
          {mensajeError(consulta.error, 'No se pudo consultar el registro de acceso de la persona.')}{' '}
          <button type="button" className="ad-enlace" onClick={onCerrar}>Cerrar</button>
        </p>
      )}
      {solicitud && existente === null && abierto === null && !acciones.anadir && (
        <p className="ad-mensaje" role="alert">
          {solicitud.persona} no tiene un registro de acceso activo y tu perfil no puede crear uno.{' '}
          <button type="button" className="ad-enlace" onClick={onCerrar}>Cerrar</button>
        </p>
      )}
      {solicitud && solicitud.activos.length > 1 && (
        <p className="ad-ayuda ca-aviso-activos" role="note">
          {solicitud.persona} tiene {solicitud.activos.length} registros de acceso activos (en distintas sedes o destinos); se abrió el más relevante.
          {onVerTodos && <>{' '}<button type="button" className="ad-enlace" onClick={() => onVerTodos(solicitud.documentoPersona)}>Ver todos en el listado</button></>}
        </p>
      )}
      {crear && opciones.data && (
        <NuevoAcceso key={idPersona} opciones={opciones.data} idPersonaInicial={idPersona} onClose={onCerrar}
          onVerExistente={(id) => setAbierto(id)}
          onCreado={(a) => {
            avisar(a.estado === 'Aprobada' ? 'Acceso registrado y aprobado por la política de la categoría.' : 'Acceso registrado. Queda pendiente de aprobación.')
            setAbierto(a.idAutorizacion)
          }} />
      )}
      {crear && opciones.error && <p className="ad-mensaje" role="alert">{mensajeError(opciones.error, 'No se pudieron cargar las opciones de acceso.')}</p>}
      {detalle !== null && <DetalleAcceso key={detalle} id={detalle} opciones={opciones.data} onClose={onCerrar} onAviso={avisar} />}
    </>
  )
}
