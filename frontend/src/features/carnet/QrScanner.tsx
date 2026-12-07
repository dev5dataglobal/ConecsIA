import { useEffect, useId, useRef, useState, type FormEvent } from 'react'
import { Icono } from '../../shared/ui/Icono'
import { extraerToken } from './apiCarnet'
import './carnet.css'

/**
 * Lector de QR para portería: cámara del dispositivo (html5-qrcode, se carga solo al activarla) o lector físico/teclado.
 * Un lector físico escribe el contenido del QR en el campo y envía Enter: el campo toma el foco al abrir la pantalla.
 * Devuelve siempre el token (acepta la URL completa). No decide nada: el servidor valida el token.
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
        await lector.start({ facingMode: 'environment' }, { fps: 10, qrbox: { width: 220, height: 220 } }, (texto) => emitir(texto), () => undefined)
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
      <div className="vq-camara" data-activa={camara || undefined}>
        <div id={idVisor} className="vq-visor" hidden={!camara} />
        {!camara && (
          <div className="vq-reposo">
            <span className="vq-reposo-icono" aria-hidden="true"><Icono nombre="qr" /></span>
            <strong>Cámara apagada</strong>
            <small>Actívala para leer el QR del carnet desde el celular de la persona</small>
          </div>
        )}
        {camara && <span className="vq-en-vivo" aria-hidden="true">En vivo</span>}
      </div>
      <button type="button" className={`vq-boton-camara ${camara ? 'ad-boton-sec' : 'ad-boton'}`} disabled={deshabilitado}
        onClick={() => { setError(null); setCamara((v) => !v) }}>
        <Icono nombre="camara" /> {camara ? 'Detener cámara' : 'Escanear con la cámara'}
      </button>
      {error && <p className="ad-mensaje" role="alert">{error}</p>}
      <div className="vq-separador" aria-hidden="true"><span>o con lector físico</span></div>
      <form className="vq-manual" onSubmit={enviarManual}>
        <span className="vq-manual-icono" aria-hidden="true"><Icono nombre="buscar" /></span>
        {/* eslint-disable-next-line jsx-a11y/no-autofocus -- el lector físico escribe donde esté el foco */}
        <input type="text" value={manual} onChange={(e) => setManual(e.target.value)} disabled={deshabilitado} autoComplete="off" spellCheck={false} autoFocus
          aria-label="Código leído por un lector o pegado" placeholder="Escanea aquí o pega el código" />
        <button type="submit" className="ad-boton" disabled={deshabilitado || !manual.trim()}>Validar</button>
      </form>
    </section>
  )
}
