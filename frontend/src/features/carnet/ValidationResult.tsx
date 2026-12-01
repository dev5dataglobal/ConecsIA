import { useState } from 'react'
import { AccessCard } from './AccessCard'
import type { ValidacionQr } from './apiCarnet'

export interface PuntoOpcion { id: number; idSede: number; nombre: string; modoAcceso: 'Entrada' | 'Salida' | 'Ambos' }

/**
 * Resultado de escanear un QR en portería: el carnet con su estado, los últimos movimientos y las acciones Registrar
 * entrada / salida. Entrada solo si el acceso está ACTIVO y la persona no está dentro; salida solo si está dentro.
 * El servidor vuelve a validar todo al registrar: estos botones solo evitan pasos inútiles.
 */
export function ValidationResult({ validacion, puntos, puedeEntrada, puedeSalida, pendiente, error, mensaje, onEntrada, onSalida }: {
  validacion: ValidacionQr
  puntos: PuntoOpcion[]
  puedeEntrada: boolean
  puedeSalida: boolean
  pendiente?: boolean
  error?: string | null
  mensaje?: string | null
  onEntrada: (idPuntoAcceso: number) => void
  onSalida: (idPuntoAcceso: number) => void
}) {
  const delaSede = puntos.filter((p) => p.idSede === validacion.idSede)
  const [elegido, setElegido] = useState(0)
  const idPunto = elegido || (delaSede.length === 1 ? delaSede[0]!.id : 0)
  const dentro = validacion.idPermanenciaAbierta !== null
  const activo = validacion.carnet.estado === 'ACTIVO'
  const entradas = delaSede.filter((p) => p.modoAcceso !== 'Salida')
  const salidas = delaSede.filter((p) => p.modoAcceso !== 'Entrada')

  return (
    <section className="vq-resultado" aria-label="Resultado de la validación">
      <AccessCard carnet={validacion.carnet} reloj={false} />
      {dentro && <p className="ad-estatus" data-tono="activo">La persona está dentro de la instalación.</p>}
      {validacion.idAutorizacion !== null && (
        <div className="vq-acciones">
          <label className="ad-campo">
            <span>Punto de acceso</span>
            <select value={idPunto} onChange={(e) => setElegido(Number(e.target.value))}>
              <option value={0}>Selecciona…</option>
              {delaSede.map((p) => <option key={p.id} value={p.id}>{p.nombre}</option>)}
            </select>
          </label>
          {puedeEntrada && (
            <button type="button" className="ad-boton" disabled={pendiente || !activo || dentro || !idPunto || !entradas.some((p) => p.id === idPunto)} onClick={() => onEntrada(idPunto)}>
              Registrar entrada
            </button>
          )}
          {puedeSalida && (
            <button type="button" className="ad-boton-sec" disabled={pendiente || !dentro || !idPunto || !salidas.some((p) => p.id === idPunto)} onClick={() => onSalida(idPunto)}>
              Registrar salida
            </button>
          )}
        </div>
      )}
      {mensaje && <p className="ad-estatus" data-tono="activo" role="status">{mensaje}</p>}
      {error && <p className="ad-mensaje" role="alert">{error}</p>}
      {validacion.ultimosMovimientos.length > 0 && (
        <div>
          <strong>Últimos movimientos</strong>
          <ul className="vq-movimientos">
            {validacion.ultimosMovimientos.map((m) => (
              <li key={m.idMovimiento}>{m.tipoMovimiento}{m.resultado === 'Denegado' ? ' denegada' : ''} · {m.puntoAcceso ?? '—'} · {new Date(m.ocurridoEn).toLocaleString('es-CO')}</li>
            ))}
          </ul>
        </div>
      )}
    </section>
  )
}
