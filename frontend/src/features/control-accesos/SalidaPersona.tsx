import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Selector } from '../../shared/ui/Selector'
import { Campo } from '../administracion/componentes'
import { nuevaClave, registrarSalida, type OpcionesAcceso, type Presencia } from './apiControlAccesos'
import { motivosError } from './formato'

/**
 * Confirmación de la salida de una persona dentro (Control de accesos · Personas dentro y Registro). Cierra la permanencia con
 * Idempotency-Key; la salida de la persona no cierra la de sus vehículos o dispositivos (D-10).
 */
export function SalidaPersona({ presencia, opciones, onClose, onRegistrada }: {
  presencia: Presencia
  opciones: OpcionesAcceso | undefined
  onClose: () => void
  onRegistrada: (objetosDentro: string[]) => void
}) {
  const queryClient = useQueryClient()
  const puntos = (opciones?.puntosAcceso ?? []).filter((p) => p.idSede === presencia.idSede && p.modoAcceso !== 'Entrada')
  const [idPunto, setIdPunto] = useState(puntos.length === 1 ? puntos[0]!.id : 0)
  const [clave, setClave] = useState(nuevaClave)
  const salida = useMutation({
    mutationFn: () => registrarSalida(presencia.idPermanencia, idPunto, null, clave),
    onSuccess: (r) => { void queryClient.invalidateQueries({ queryKey: ['accesos'] }); onRegistrada(r.objetosDentro) },
    onError: () => { setClave(nuevaClave()); void queryClient.invalidateQueries({ queryKey: ['accesos', 'presencia'] }) },
  })
  return (
    <div className="pe-subformulario" role="group" aria-label={`Registrar salida de ${presencia.persona}`}>
      <strong>Salida de {presencia.persona}</strong>
      {presencia.objetosDentro.length > 0 && (
        <p className="vi-alerta" role="note">Siguen dentro: {presencia.objetosDentro.join(' · ')}. La salida de la persona no registra la de sus vehículos o dispositivos: regístrala aparte.</p>
      )}
      <Campo etiqueta="Punto de acceso">
        <Selector className="sel-campo" etiqueta="Punto de salida" valor={String(idPunto || '')} onChange={(v) => setIdPunto(Number(v))}
          opciones={[{ valor: '', texto: puntos.length ? 'Selecciona…' : 'La sede no tiene puntos de salida', deshabilitada: true }, ...puntos.map((p) => ({ valor: String(p.id), texto: p.nombre }))]} />
      </Campo>
      {salida.error && <ul className="ad-mensaje" role="alert">{motivosError(salida.error).map((m) => <li key={m}>{m}</li>)}</ul>}
      <div className="pe-subacciones">
        <button type="button" className="ad-boton-sec" onClick={onClose}>Volver</button>
        <button type="button" className="ad-boton" disabled={!idPunto || salida.isPending} onClick={() => salida.mutate()}>{salida.isPending ? 'Registrando…' : 'Confirmar salida'}</button>
      </div>
    </div>
  )
}
