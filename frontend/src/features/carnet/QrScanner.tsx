import { useEffect, useId, useRef, useState, type FormEvent } from 'react'
import { extraerToken } from './apiCarnet'
import './carnet.css'

/**
 * Lector de QR para portería: cámara del dispositivo (html5-qrcode, se carga solo al activarla) o lector físico/teclado.
 * Un lector físico escribe el contenido del QR en el campo y envía Enter. Devuelve siempre el token (acepta la URL completa).
 * No decide nada: el servidor valida el token.
 */
export function QrScanner({ onToken, deshabilitado = false }: { onToken: (token: string) => void; deshabilitado?: boolean }) {
  const idVisor = `qr-visor-${useId().replace(/[^a-zA-Z0-9_-]/g, '')}`
  const [camara, setCamara] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [manual, setManual] = useState('')
  const ultimo = useRef('')
  const alLeer = useRef(onToken)
  alLeer.current = onToken

  function emitir(lectura: string) {
    const token = extraerToken(lectura)
    if (!token || token === ultimo.current) return
    ultimo.current = token
    window.setTimeout(() => { ultimo.current = '' }, 3000) // evita repetir la misma lectura mientras el QR sigue frente a la cámara
    alLeer.current(token)
  }

  useEffect(() => {
    if (!camara) return
    let activo = true
    let detener: (() => Promise<void>) | null = null
    void (async () => {
      try {
        const { Html5Qrcode } = await import('html5-qrcode')
        const lector = new Html5Qrcode(idVisor)
        await lector.start({ facingMode: 'environment' }, { fps: 10, qrbox: { width: 240, height: 240 } }, (texto) => emitir(texto), () => undefined)
        detener = async () => { try { await lector.stop(); lector.clear() } catch { /* ya detenido */ } }
        if (!activo) await detener()
      } catch {
        if (activo) { setError('No se pudo usar la cámara. Revisa el permiso del navegador o usa el campo de texto.'); setCamara(false) }
      }
    })()
    return () => { activo = false; void detener?.() }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [camara, idVisor])

  function enviarManual(e: FormEvent) {
    e.preventDefault()
    emitir(manual)
    setManual('')
  }

  return (
    <section className="vq-escaner" aria-label="Lector de código QR">
      <div className="vq-acciones">
        <button type="button" className={camara ? 'ad-boton-sec' : 'ad-boton'} disabled={deshabilitado}
          onClick={() => { setError(null); setCamara((v) => !v) }}>
          {camara ? 'Detener cámara' : 'Escanear con la cámara'}
        </button>
      </div>
      <div id={idVisor} className="vq-visor" hidden={!camara} />
      {error && <p className="ad-mensaje" role="alert">{error}</p>}
      <form className="vq-manual" onSubmit={enviarManual}>
        <input type="text" value={manual} onChange={(e) => setManual(e.target.value)} disabled={deshabilitado} autoComplete="off" spellCheck={false}
          aria-label="Código leído por un lector o pegado" placeholder="Lector físico: escanea aquí, o pega el código" />
        <button type="submit" className="ad-boton-sec" disabled={deshabilitado || !manual.trim()}>Validar</button>
      </form>
    </section>
  )
}
