import { useEffect, useId, useRef, useState, type ChangeEvent, type DragEvent } from 'react'
import { Icono } from '../../shared/ui/Icono'
import { extraerToken } from './apiCarnet'
import './carnet.css'

/**
 * Lector de QR para portería: cámara del dispositivo o imagen del código (captura o foto), ambas con html5-qrcode
 * cargado bajo demanda. Devuelve siempre el token (acepta la URL completa). No decide nada: el servidor valida el token.
 */
export function QrScanner({ onToken, deshabilitado = false }: { onToken: (token: string) => void; deshabilitado?: boolean }) {
  const idVisor = `qr-visor-${useId().replace(/[^a-zA-Z0-9_-]/g, '')}`
  const [camara, setCamara] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const idArchivo = `qr-archivo-${useId().replace(/[^a-zA-Z0-9_-]/g, '')}`
  const [leyendo, setLeyendo] = useState(false)
  const [arrastrando, setArrastrando] = useState(false)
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
        if (activo) { setError('No se pudo usar la cámara. Revisa el permiso del navegador o usa la carga de imagen.'); setCamara(false) }
      }
    })()
    return () => { activo = false; void detener?.() }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [camara, idVisor])

  async function leerImagen(archivo: File | undefined) {
    if (!archivo || deshabilitado || leyendo) return
    setError(null)
    if (!archivo.type.startsWith('image/')) { setError('El archivo no es una imagen. Carga una captura o foto del código QR.'); return }
    setLeyendo(true)
    try {
      const { Html5Qrcode } = await import('html5-qrcode')
      const lector = new Html5Qrcode(idArchivo)
      try {
        ultimo.current = '' // una imagen cargada a propósito siempre se valida, aunque sea la misma
        emitir(await lector.scanFile(archivo, false))
      } finally {
        try { lector.clear() } catch { /* nada que limpiar */ }
      }
    } catch {
      setError('No se encontró un código QR legible en la imagen. Prueba con una captura más nítida o recortada.')
    } finally {
      setLeyendo(false)
    }
  }

  function alElegir(e: ChangeEvent<HTMLInputElement>) {
    void leerImagen(e.target.files?.[0])
    e.target.value = '' // permite volver a cargar el mismo archivo
  }

  function alSoltar(e: DragEvent<HTMLLabelElement>) {
    e.preventDefault()
    setArrastrando(false)
    void leerImagen(e.dataTransfer.files?.[0])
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
      <div className="vq-separador" aria-hidden="true"><span>o con una imagen</span></div>
      <label className="vq-archivo" data-arrastrando={arrastrando || undefined} data-deshabilitado={deshabilitado || leyendo || undefined}
        onDragOver={(e) => { e.preventDefault(); setArrastrando(true) }} onDragLeave={() => setArrastrando(false)} onDrop={alSoltar}>
        <span className="vq-archivo-icono" aria-hidden="true"><Icono nombre="imagen" /></span>
        <span className="vq-archivo-texto">
          <strong>{leyendo ? 'Leyendo el código…' : 'Cargar imagen del código QR'}</strong>
          <small>Arrastra aquí o elige una captura o foto (PNG, JPG)</small>
        </span>
        <input type="file" accept="image/*" className="vq-archivo-input" onChange={alElegir} disabled={deshabilitado || leyendo}
          aria-label="Imagen del código QR" />
      </label>
      <div id={idArchivo} hidden />
    </section>
  )
}
