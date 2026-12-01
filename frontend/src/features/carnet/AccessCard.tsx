import { useEffect, useState, type CSSProperties } from 'react'
import type { Carnet } from './apiCarnet'
import './carnet.css'

/** Reloj en vivo: una captura de pantalla reutilizada se delata porque la hora no avanza. */
function useReloj(activo: boolean) {
  const [ahora, setAhora] = useState(() => new Date())
  useEffect(() => {
    if (!activo) return
    const id = window.setInterval(() => setAhora(new Date()), 1000)
    return () => window.clearInterval(id)
  }, [activo])
  return ahora
}

function fecha(valor: string) {
  const [a, m, d] = valor.split('-')
  return `${d}/${m}/${a}`
}

function textoVigencia(c: Carnet) {
  const v = c.vigencia
  if (!v) return null
  const desde = `${fecha(v.desde)}${v.horaInicio ? ` ${v.horaInicio}` : ''}`
  const hasta = v.hasta ? `${fecha(v.hasta)}${v.horaFin ? ` ${v.horaFin}` : ''}` : 'sin fecha final'
  return { desde, hasta }
}

/**
 * Carnet digital de acceso (vista móvil primero). Muestra el estado en grande —ACTIVO o INACTIVO con su motivo—, la marca
 * de la organización y los datos mínimos del acceso. `logoUrl` y `fotoUrl` son opcionales; sin ellos no se muestran.
 */
export function AccessCard({ carnet, logoUrl, fotoUrl, reloj = true }: { carnet: Carnet; logoUrl?: string | null; fotoUrl?: string | null; reloj?: boolean }) {
  const ahora = useReloj(reloj)
  const [logoRoto, setLogoRoto] = useState(false)
  const [fotoRota, setFotoRota] = useState(false)
  const activo = carnet.estado === 'ACTIVO'
  const vigencia = textoVigencia(carnet)
  const estilo = { '--cn-primario': carnet.marca.colorPrimario, '--cn-secundario': carnet.marca.colorSecundario } as CSSProperties
  const consulta = reloj
    ? ahora.toLocaleTimeString('es-CO', { timeZone: carnet.zonaHoraria ?? undefined, hour12: false })
    : (carnet.consultadoLocal ?? '').slice(11)

  return (
    <article className="cn" style={estilo} data-estado={carnet.estado} aria-label="Carnet digital de acceso">
      <header className="cn-marca">
        {logoUrl && !logoRoto && carnet.marca.tieneLogo && <img className="cn-logo" src={logoUrl} alt="" onError={() => setLogoRoto(true)} />}
        <strong>{carnet.marca.nombreComercial}</strong>
      </header>

      <div className="cn-estado" role="status" aria-live="polite">
        <span className="cn-estado-punto" aria-hidden="true" />
        <span className="cn-estado-texto">{carnet.estado}</span>
        {!activo && carnet.motivoTexto && <span className="cn-motivo" data-motivo={carnet.motivo ?? undefined}>{carnet.motivoTexto}</span>}
      </div>

      {carnet.nombre && (
        <div className="cn-cuerpo">
          {fotoUrl && !fotoRota && carnet.tieneFoto && <img className="cn-foto" src={fotoUrl} alt={`Foto de ${carnet.nombre}`} onError={() => setFotoRota(true)} />}
          <div className="cn-persona">
            <h1>{carnet.nombre}</h1>
            {carnet.tipoPersona && <p className="cn-tipo">{carnet.tipoPersona}</p>}
            {carnet.documentoEnmascarado && <p className="cn-doc">Documento {carnet.documentoEnmascarado}</p>}
          </div>
        </div>
      )}

      {carnet.destino && (
        <dl className="cn-datos">
          <div><dt>{carnet.etiquetaDestino ?? 'Destino'}</dt><dd>{carnet.destino}</dd></div>
          {carnet.sede && <div><dt>Sede</dt><dd>{carnet.sede}</dd></div>}
          {vigencia && <div><dt>Vigencia ({carnet.vigencia!.modalidad})</dt><dd>{vigencia.desde} → {vigencia.hasta}</dd></div>}
          {carnet.vigencia && carnet.vigencia.franjas.length > 0 && (
            <div><dt>Días y horarios</dt><dd>{carnet.vigencia.franjas.map((f) => `${f.dia.slice(0, 3)} ${f.horaInicio}–${f.horaFin}`).join(' · ')}</dd></div>
          )}
          {carnet.autorizador && <div><dt>Autorizó</dt><dd>{carnet.autorizador}</dd></div>}
        </dl>
      )}

      <footer className="cn-pie">
        <span>Consultado a las <time className="cn-hora" dateTime={carnet.consultadoEn}>{consulta}</time>{carnet.zonaHoraria ? ` (${carnet.zonaHoraria})` : ''}</span>
        {carnet.marca.piePagina && <small>{carnet.marca.piePagina}</small>}
      </footer>
    </article>
  )
}
