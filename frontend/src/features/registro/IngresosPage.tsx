import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Icono } from '../../shared/ui/Icono'
import { Estado, EstadoConsulta, Filtro, Marco } from '../administracion/componentes'
import { useAviso } from '../administracion/utilidades'
import { consultarOpcionesAcceso, consultarPresencia, type Presencia } from '../control-accesos/apiControlAccesos'
import { duracion, enSede, useAhora } from '../control-accesos/formato'
import { SalidaPersona } from '../control-accesos/SalidaPersona'
import { useAcciones } from '../modulos/apiModulos'
import { leerOrganizacionActiva } from '../sesion/sesion'
import { PestanasRegistro } from './PestanasRegistro'
import '../administracion/administracion.css'
import '../personas/personas.css'
import '../control-accesos/visitas.css'
import './registro.css'

/**
 * Sección «Ingresos» del módulo Registro (ADR-036): quién está dentro (permanencias abiertas) y registro manual de su
 * salida. Mismos permisos del módulo «registro»: Consultar = ver la lista; Editar = registrar salidas. El servidor
 * vuelve a validar cada salida (Idempotency-Key).
 */
export function IngresosPage() {
  const acciones = useAcciones('registro')
  const { avisar, aviso } = useAviso()
  const opciones = useQuery({ queryKey: ['accesos', 'opciones', leerOrganizacionActiva()], queryFn: consultarOpcionesAcceso, enabled: acciones.consultar, staleTime: 60_000 })

  return (
    <Marco titulo="Ingresos" migas="Gestión · Registro" icono="personas" pestanas={<PestanasRegistro actual="ingresos" />}
      descripcion="Personas que están dentro de las instalaciones. Registra su salida cuando se retiren.">
      {aviso}
      {acciones.consultar
        ? <PersonasDentro puedeSalida={acciones.editar} avisar={avisar} opciones={opciones.data} />
        : <Estado tipo="permiso" texto="Tu perfil no tiene permiso para consultar quién está dentro." />}
    </Marco>
  )
}

/** Personas con permanencia abierta: el operador registra aquí la salida. Se vuelve a consultar cada 30 s (sin tiempo real). */
function PersonasDentro({ puedeSalida, avisar, opciones }: { puedeSalida: boolean; avisar: (m: string) => void; opciones: Awaited<ReturnType<typeof consultarOpcionesAcceso>> | undefined }) {
  const [idSede, setIdSede] = useState('')
  const [buscar, setBuscar] = useState('')
  const [saliendo, setSaliendo] = useState<Presencia | null>(null)
  const ahora = useAhora()
  const presencia = useQuery({
    queryKey: ['accesos', 'presencia', leerOrganizacionActiva(), idSede],
    queryFn: () => consultarPresencia(idSede),
    refetchInterval: 30_000, refetchOnWindowFocus: true, refetchOnReconnect: true,
  })
  const texto = buscar.trim().toLocaleLowerCase('es')
  const filas = (presencia.data ?? []).filter((p) => !texto || `${p.persona} ${p.documentoPersona}`.toLocaleLowerCase('es').includes(texto))
  const total = presencia.data?.length

  return (
    <section className="rg-panel rg-dentro" aria-labelledby="rg-dentro">
      <header className="rg-panel-cab">
        <span className="rg-paso" data-tono="lima" aria-hidden="true"><Icono nombre="personas" /></span>
        <div>
          <h2 id="rg-dentro">Personas dentro</h2>
          <p>Registra la salida cuando la persona se retire. Se actualiza cada 30 segundos.</p>
        </div>
        <span className="rg-contador" role="status">{total === undefined ? '' : `${total} dentro`}</span>
      </header>
      <div className="ad-herramientas au-filtros">
        <label className="rg-buscar">
          <Icono nombre="buscar" />
          <input type="search" value={buscar} onChange={(e) => setBuscar(e.target.value)} placeholder="Buscar por nombre o documento" aria-label="Buscar persona dentro" />
        </label>
        {(opciones?.sedes?.length ?? 0) > 1 && (
          <Filtro etiqueta="Filtrar por sede" valor={idSede} onChange={setIdSede} icono="sede"
            opciones={[{ valor: '', texto: 'Todas las sedes' }, ...(opciones?.sedes ?? []).map((s) => ({ valor: String(s.id), texto: s.nombre }))]} />
        )}
      </div>
      <EstadoConsulta loading={presencia.isLoading} error={presencia.error} empty={!presencia.isLoading && !filas.length}
        vacio={texto ? 'Nadie dentro coincide con la búsqueda.' : 'No hay personas dentro en este momento.'} />
      {filas.length > 0 && (
        <ul className="rg-lista">
          {filas.map((p) => (
            <li key={p.idPermanencia} data-abierto={saliendo?.idPermanencia === p.idPermanencia || undefined}>
              <span className="rg-avatar" aria-hidden="true">{iniciales(p.persona)}</span>
              <div className="rg-lista-datos">
                <strong>{p.persona}</strong>
                <small>{p.documentoPersona}{p.categoria ? ` · ${p.categoria}` : ''}</small>
                <span>{p.sede} · {p.area}{p.anfitrion ? ` · recibe ${p.anfitrion}` : ''}</span>
                {p.objetosDentro.length > 0 && <span className="ca-objetos-presentes">Con {p.objetosDentro.join(' · ')}</span>}
              </div>
              <div className="rg-lista-tiempo">
                <b>{duracion((ahora - new Date(p.entradaEn).getTime()) / 1000)}</b>
                <small>Entró {enSede(p.entradaEn, p.zonaHoraria, { timeStyle: 'short' })} · {p.puntoEntrada}</small>
              </div>
              {puedeSalida && saliendo?.idPermanencia !== p.idPermanencia && (
                <button type="button" className="ad-boton-sec" onClick={() => setSaliendo(p)}><Icono nombre="salida" /> Registrar salida</button>
              )}
              {saliendo?.idPermanencia === p.idPermanencia && (
                <div className="rg-lista-salida">
                  <SalidaPersona presencia={p} opciones={opciones} onClose={() => setSaliendo(null)}
                    onRegistrada={(pendientes) => { setSaliendo(null); avisar(pendientes.length ? `Salida registrada. Siguen dentro: ${pendientes.join(' · ')}.` : `Salida de ${p.persona} registrada.`) }} />
                </div>
              )}
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}

function iniciales(nombre: string) {
  return nombre.split(/\s+/).filter(Boolean).slice(0, 2).map((p) => p[0]!.toLocaleUpperCase('es')).join('')
}
