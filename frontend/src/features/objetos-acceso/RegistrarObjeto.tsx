import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { CeldaPersona, Dialogo, EstadoConsulta } from '../administracion/componentes'
import { useDiferido } from '../administracion/utilidades'
import { useAcciones } from '../modulos/apiModulos'
import { leerOrganizacionActiva } from '../sesion/sesion'
import { consultarCatalogosPersona, consultarPersona, consultarPersonas } from '../personas/apiPersonas'
import { DispositivosPersona } from '../personas/DispositivosPersona'
import { VehiculosPersona } from '../personas/PersonasPage'
import type { ModuloObjeto } from './apiObjetosAcceso'

/*
 * Registrar o editar vehículos y dispositivos desde su módulo. Reutiliza los mismos formularios y endpoints de Personas
 * (el objeto siempre queda asociado a una persona, con las mismas validaciones y permisos: Personas·Editar más Añadir o
 * Editar del módulo). Al cerrar se refresca la tabla del módulo.
 */
export function RegistrarObjeto({ modulo, idPersonaInicial, onClose }: { modulo: ModuloObjeto; idPersonaInicial: number | null; onClose: () => void }) {
  const queryClient = useQueryClient()
  const [idPersona, setIdPersona] = useState<number | null>(idPersonaInicial)
  const cerrar = () => { void queryClient.invalidateQueries({ queryKey: ['accesos', 'gestion-objetos', modulo] }); onClose() }
  const nombreObjeto = modulo === 'vehiculos' ? 'vehículo' : 'dispositivo'
  return (
    <Dialogo titulo={idPersonaInicial ? `Editar ${nombreObjeto}` : `Registrar ${nombreObjeto}`} eyebrow={modulo === 'vehiculos' ? 'Vehículos' : 'Dispositivos'}
      icono={modulo} ancho="amplio" onClose={cerrar} onSubmit={(e) => e.preventDefault()}
      pie={<button type="button" className="ad-boton-sec" onClick={cerrar}>Cerrar</button>}>
      {idPersona === null
        ? <ElegirPersona onElegir={setIdPersona} />
        : <ObjetosDePersona modulo={modulo} idPersona={idPersona} onCambiarPersona={idPersonaInicial ? null : () => setIdPersona(null)} />}
    </Dialogo>
  )
}

function ElegirPersona({ onElegir }: { onElegir: (id: number) => void }) {
  const [buscar, setBuscar] = useState('')
  const texto = useDiferido(buscar.trim())
  const personas = useQuery({
    queryKey: ['personas', 'busqueda-objetos', leerOrganizacionActiva(), texto],
    queryFn: () => consultarPersonas({ buscar: texto, estado: 'Activo' }),
    enabled: texto.length >= 2,
  })
  return (
    <div className="au-buscador-persona">
      <p className="ob-texto">Busca a la persona responsable. Si aún no está registrada, créala primero en Registro › Personas.</p>
      <label className="ad-campo">
        <span>Persona (nombre o documento)</span>
        <input type="search" value={buscar} autoFocus onChange={(e) => setBuscar(e.target.value)} placeholder="Escribe al menos 2 caracteres…" />
      </label>
      {texto.length >= 2 && <EstadoConsulta loading={personas.isLoading} error={personas.error} empty={personas.data?.length === 0} vacio="Ninguna persona coincide." />}
      {(personas.data ?? []).length > 0 && (
        <ul aria-label="Personas encontradas">
          {personas.data!.slice(0, 20).map((p) => (
            <li key={p.idPersona}>
              <button type="button" onClick={() => onElegir(p.idPersona)}>
                <CeldaPersona nombre={`${p.nombres} ${p.apellidos}`} detalle={`${p.tipoDocumento ?? ''} ${p.numeroDocumento}`} />
              </button>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}

function ObjetosDePersona({ modulo, idPersona, onCambiarPersona }: { modulo: ModuloObjeto; idPersona: number; onCambiarPersona: (() => void) | null }) {
  const personas = useAcciones('personas')
  const acciones = useAcciones(modulo)
  const detalle = useQuery({ queryKey: ['persona', idPersona], queryFn: () => consultarPersona(idPersona) })
  const catalogos = useQuery({ queryKey: ['catalogos-persona', leerOrganizacionActiva()], queryFn: consultarCatalogosPersona, staleTime: 60_000, enabled: modulo === 'vehiculos' })
  const p = detalle.data
  const nombre = p ? `${p.nombres} ${p.apellidos}` : 'la persona'
  return (
    <>
      <EstadoConsulta loading={detalle.isLoading} error={detalle.error} empty={false} vacio="" />
      {p && (
        <div className="ob-persona">
          <CeldaPersona nombre={nombre} detalle={`${p.tipoDocumento ?? ''} ${p.numeroDocumento}${p.activo ? '' : ' · inactiva'}`} />
          {onCambiarPersona && <button type="button" className="ad-enlace" onClick={onCambiarPersona}>Cambiar persona</button>}
        </div>
      )}
      {p && modulo === 'vehiculos' && (
        <VehiculosPersona idPersona={idPersona} nombre={nombre} vehiculos={p.vehiculos} catalogos={catalogos.data}
          puedeAnadir={personas.editar && acciones.anadir} puedeEditar={personas.editar && acciones.editar} />
      )}
      {p && modulo === 'dispositivos' && (
        <DispositivosPersona idPersona={idPersona} nombre={nombre} puedeAnadir={personas.editar && acciones.anadir} puedeEditar={personas.editar && acciones.editar} />
      )}
    </>
  )
}
