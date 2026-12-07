import { useState } from 'react'
import { Icono } from '../../shared/ui/Icono'
import { AccessCard } from './AccessCard'
import type { ValidacionQr } from './apiCarnet'

export interface PuntoOpcion { id: number; idSede: number; nombre: string; modoAcceso: 'Entrada' | 'Salida' | 'Ambos' }

type Veredicto = 'ingresar' | 'dentro' | 'denegado' | 'desconocido'

const VEREDICTO: Record<Veredicto, { titulo: string; icono: 'check' | 'salida' | 'cerrar' | 'alertas' }> = {
  ingresar: { titulo: 'Puede ingresar', icono: 'check' },
  dentro: { titulo: 'La persona está dentro de la instalación', icono: 'salida' },
  denegado: { titulo: 'No puede ingresar', icono: 'cerrar' },
  desconocido: { titulo: 'Código no reconocido', icono: 'alertas' },
}

/**
 * Resultado de escanear un QR en portería: veredicto operativo, carnet, punto de acceso y una sola acción principal según
 * el estado (entrada si está fuera y ACTIVO; salida si está dentro), más los últimos movimientos. El servidor vuelve a
 * validar todo al registrar: la pantalla solo evita pasos inútiles.
 */
export function ValidationResult({ validacion, puntos, puedeEntrada, puedeSalida, pendiente, error, mensaje, onEntrada, onSalida, onNuevo }: {
  validacion: ValidacionQr
  puntos: PuntoOpcion[]
  puedeEntrada: boolean
  puedeSalida: boolean
  pendiente?: boolean
  error?: string | null
  mensaje?: string | null
  onEntrada: (idPuntoAcceso: number) => void
  onSalida: (idPuntoAcceso: number) => void
  onNuevo?: () => void
}) {
  const dentro = validacion.idPermanenciaAbierta !== null
  const activo = validacion.carnet.estado === 'ACTIVO'
  const conocido = validacion.idAutorizacion !== null
  const veredicto: Veredicto = !conocido ? 'desconocido' : dentro ? 'dentro' : activo ? 'ingresar' : 'denegado'
  // Solo los puntos de la sede del acceso que sirven para la acción que toca (entrada o salida).
  const disponibles = puntos.filter((p) => p.idSede === validacion.idSede && p.modoAcceso !== (dentro ? 'Entrada' : 'Salida'))
  const [elegido, setElegido] = useState(0)
  const idPunto = disponibles.some((p) => p.id === elegido) ? elegido : disponibles.length === 1 ? disponibles[0]!.id : 0
  const puede = dentro ? puedeSalida : puedeEntrada
  const motivo = veredicto === 'denegado' || veredicto === 'desconocido' ? validacion.carnet.motivoTexto : null

  return (
    <section className="rg-resultado" aria-label="Resultado de la validación" data-veredicto={veredicto}>
      <header className="rg-veredicto">
        <span className="rg-veredicto-icono" aria-hidden="true"><Icono nombre={VEREDICTO[veredicto].icono} /></span>
        <div>
          <strong>{VEREDICTO[veredicto].titulo}</strong>
          {motivo && <small>{motivo}</small>}
          {veredicto === 'ingresar' && <small>El acceso está vigente. Confirma el punto y registra la entrada.</small>}
          {veredicto === 'dentro' && <small>Registra la salida cuando la persona se retire</small>}
        </div>
        {onNuevo && (
          <button type="button" className="ad-boton-sec rg-nuevo" onClick={onNuevo}><Icono nombre="qr" /> Nuevo escaneo</button>
        )}
      </header>

      <div className="rg-resultado-cuerpo">
        <div className="rg-carnet"><AccessCard carnet={validacion.carnet} reloj={false} /></div>

        <div className="rg-gestion">
          {conocido && puede && (
            <>
              <fieldset className="rg-puntos" disabled={pendiente}>
                <legend>{dentro ? 'Punto de salida' : 'Punto de entrada'}</legend>
                {disponibles.length === 0 && <p className="rg-nota">La sede del acceso no tiene puntos de {dentro ? 'salida' : 'entrada'} activos.</p>}
                <div className="rg-chips" role="radiogroup" aria-label={dentro ? 'Punto de salida' : 'Punto de entrada'}>
                  {disponibles.map((p) => (
                    <button key={p.id} type="button" role="radio" aria-checked={idPunto === p.id} className="rg-chip" onClick={() => setElegido(p.id)}>
                      <Icono nombre={p.modoAcceso === 'Ambos' ? 'accesos' : dentro ? 'salida' : 'entrada'} /> {p.nombre}
                    </button>
                  ))}
                </div>
              </fieldset>
              {dentro ? (
                <button type="button" className="ad-boton rg-accion" data-tipo="salida" disabled={pendiente || !idPunto} onClick={() => onSalida(idPunto)}>
                  <Icono nombre="salida" /> {pendiente ? 'Registrando…' : 'Registrar salida'}
                </button>
              ) : (
                <button type="button" className="ad-boton rg-accion" disabled={pendiente || !activo || !idPunto} onClick={() => onEntrada(idPunto)}>
                  <Icono nombre="entrada" /> {pendiente ? 'Registrando…' : 'Registrar entrada'}
                </button>
              )}
            </>
          )}
          {conocido && !puede && <p className="rg-nota">Tu perfil no puede registrar la {dentro ? 'salida' : 'entrada'} en este módulo.</p>}
          {mensaje && <p className="rg-confirmacion"><Icono nombre="check" /> {mensaje}</p>}
          {error && <p className="ad-mensaje" role="alert">{error}</p>}

          {validacion.ultimosMovimientos.length > 0 && (
            <div className="rg-movimientos">
              <strong>Últimos movimientos</strong>
              <ol>
                {validacion.ultimosMovimientos.map((m) => (
                  <li key={m.idMovimiento} data-tipo={m.tipoMovimiento} data-denegado={m.resultado === 'Denegado' || undefined}>
                    <span className="rg-mov-icono" aria-hidden="true"><Icono nombre={m.tipoMovimiento === 'Salida' ? 'salida' : 'entrada'} /></span>
                    <span>
                      <b>{m.tipoMovimiento}{m.resultado === 'Denegado' ? ' denegada' : ''}</b>
                      <small>{m.puntoAcceso ?? '—'} · {new Date(m.ocurridoEn).toLocaleString('es-CO', { dateStyle: 'medium', timeStyle: 'short' })}</small>
                    </span>
                  </li>
                ))}
              </ol>
            </div>
          )}
        </div>
      </div>
    </section>
  )
}
