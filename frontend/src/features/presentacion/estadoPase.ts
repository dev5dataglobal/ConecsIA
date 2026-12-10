import { useEffect, useRef, useState } from 'react'
import { PASES_DEMO } from './contenido'
import { universo } from './universoBus'

export type EstadoPase = 'listo' | 'validando' | 'concedido'

const hora = () =>
  new Date().toLocaleTimeString('es-CO', { hour: '2-digit', minute: '2-digit', hour12: false })

/**
 * Estado de la demostración del hero: «Validar pase» simula la lectura del QR y el acceso concedido
 * con datos ficticios (no llama a la API). Al terminar, el pase vuelve a estar listo con otra persona.
 */
export function usePaseDemo() {
  const [estado, setEstado] = useState<EstadoPase>('listo')
  const [indice, setIndice] = useState(0)
  const [ultimo, setUltimo] = useState<{ hora: string; punto: string } | null>(null)
  const [ondas, setOndas] = useState(0)
  const temporizadores = useRef<number[]>([])

  useEffect(() => () => temporizadores.current.forEach((t) => window.clearTimeout(t)), [])

  function validar() {
    if (estado !== 'listo') return
    setEstado('validando')
    const pase = PASES_DEMO[indice]!
    temporizadores.current.push(
      window.setTimeout(() => {
        setEstado('concedido')
        setUltimo({ hora: hora(), punto: pase.punto })
        setOndas((n) => n + 1)
        universo.pulso()
      }, 650),
      window.setTimeout(() => {
        setEstado('listo')
        setIndice((i) => (i + 1) % PASES_DEMO.length)
      }, 3200),
    )
  }

  return { estado, pase: PASES_DEMO[indice]!, ultimo, ondas, validar }
}
