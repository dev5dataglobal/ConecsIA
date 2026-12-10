import { useEffect, useRef } from 'react'
import { preferencia } from './efectos'
import { universo } from './universoBus'

/**
 * Fondo fijo de la presentación: núcleo 3D (three.js, carga diferida) y viñeta de profundidad.
 * Sin WebGL (o en pruebas) queda solo la viñeta con los halos de marca, que ya es un fondo completo.
 */
export function UniversoFondo() {
  const ref = useRef<HTMLCanvasElement>(null)

  useEffect(() => {
    const canvas = ref.current
    if (!canvas || !('WebGLRenderingContext' in window)) return
    let destruir: (() => void) | undefined
    let cancelado = false
    import('./universo')
      .then(({ crearUniverso }) => {
        if (cancelado) return
        const u = crearUniverso(canvas, {
          movimiento: !preferencia('(prefers-reduced-motion: reduce)'),
          seguirPuntero: preferencia('(pointer: fine)'),
        })
        destruir = u.destruir
        universo.registrar(u)
        canvas.dataset.listo = 'true'
      })
      .catch(() => {
        /* Sin WebGL utilizable: se conserva el fondo estático. */
      })
    return () => {
      cancelado = true
      universo.registrar(undefined)
      destruir?.()
    }
  }, [])

  return (
    <div className="lp-universo" aria-hidden="true">
      <canvas ref={ref} />
      <div className="lp-vineta" />
    </div>
  )
}

const MORADO = { r: 123, g: 102, b: 234 }
const LIMA = { r: 213, g: 243, b: 121 }
const INTERACTIVO = 'a, button, input, select, textarea, [role="button"], .lp-cs-tarjeta'

/**
 * Halo luminoso que sigue al ratón con una estela de partículas; cambia de morado a lima sobre los
 * elementos interactivos. Acompaña al cursor nativo (no lo reemplaza) y solo existe con puntero de
 * precisión y sin `prefers-reduced-motion`. El bucle se detiene cuando no hay nada que animar.
 */
export function CursorOrbe() {
  const ref = useRef<HTMLCanvasElement>(null)

  useEffect(() => {
    const canvas = ref.current
    if (
      !canvas ||
      !preferencia('(pointer: fine)') ||
      preferencia('(prefers-reduced-motion: reduce)')
    )
      return
    const ctx = canvas.getContext('2d')
    if (!ctx) return

    const dpr = Math.min(window.devicePixelRatio || 1, 2)
    let w = 0
    let h = 0
    const ajustar = () => {
      w = window.innerWidth
      h = window.innerHeight
      canvas.width = w * dpr
      canvas.height = h * dpr
      ctx.setTransform(dpr, 0, 0, dpr, 0, 0)
    }
    ajustar()

    const raton = { x: -100, y: -100, activo: false }
    const orbe = { x: -100, y: -100, r: 10, objetivo: 10 }
    let mezcla = 0
    let mezclaObjetivo = 0
    type Particula = {
      x: number
      y: number
      r: number
      a: number
      c: typeof MORADO
      vx: number
      vy: number
    }
    const estela: Particula[] = []
    let raf = 0

    const color = () => ({
      r: Math.round(MORADO.r + (LIMA.r - MORADO.r) * mezcla),
      g: Math.round(MORADO.g + (LIMA.g - MORADO.g) * mezcla),
      b: Math.round(MORADO.b + (LIMA.b - MORADO.b) * mezcla),
    })

    function esfera(
      x: number,
      y: number,
      r: number,
      c: typeof MORADO,
      a: number,
      principal: boolean,
    ) {
      const g = ctx!.createRadialGradient(x, y, 0, x, y, r * 2.2)
      if (principal) g.addColorStop(0, `rgba(255,255,255,${Math.min(1, a * 0.9)})`)
      g.addColorStop(principal ? 0.28 : 0, `rgba(${c.r},${c.g},${c.b},${a})`)
      g.addColorStop(0.6, `rgba(${c.r},${c.g},${c.b},${a * 0.32})`)
      g.addColorStop(1, `rgba(${c.r},${c.g},${c.b},0)`)
      ctx!.fillStyle = g
      ctx!.beginPath()
      ctx!.arc(x, y, r * 2.2, 0, Math.PI * 2)
      ctx!.fill()
    }

    function cuadro() {
      ctx!.clearRect(0, 0, w, h)
      orbe.x += (raton.x - orbe.x) * 0.25
      orbe.y += (raton.y - orbe.y) * 0.25
      orbe.r += (orbe.objetivo - orbe.r) * 0.16
      mezcla += (mezclaObjetivo - mezcla) * 0.12
      ctx!.globalCompositeOperation = 'lighter'
      for (let i = estela.length - 1; i >= 0; i--) {
        const p = estela[i]!
        p.x += p.vx
        p.y += p.vy
        p.r *= 0.96
        p.a *= 0.9
        if (p.a < 0.015 || p.r < 1) estela.splice(i, 1)
        else esfera(p.x, p.y, p.r, p.c, p.a, false)
      }
      if (raton.activo) esfera(orbe.x, orbe.y, orbe.r, color(), 0.55, true)
      ctx!.globalCompositeOperation = 'source-over'

      const quieto =
        Math.abs(raton.x - orbe.x) < 0.3 &&
        Math.abs(raton.y - orbe.y) < 0.3 &&
        Math.abs(orbe.objetivo - orbe.r) < 0.2
      raf =
        estela.length || !quieto || Math.abs(mezclaObjetivo - mezcla) > 0.01
          ? requestAnimationFrame(cuadro)
          : 0
    }
    const animar = () => {
      if (!raf) raf = requestAnimationFrame(cuadro)
    }

    const mover = (e: MouseEvent) => {
      if (!raton.activo) {
        orbe.x = e.clientX
        orbe.y = e.clientY
      }
      raton.x = e.clientX
      raton.y = e.clientY
      raton.activo = true
      estela.push({
        x: orbe.x,
        y: orbe.y,
        r: orbe.r * 0.8,
        a: 0.32,
        c: color(),
        vx: (Math.random() - 0.5) * 0.45,
        vy: (Math.random() - 0.5) * 0.45,
      })
      if (estela.length > 24) estela.shift()
      animar()
    }
    const salir = () => {
      raton.activo = false
      animar()
    }
    const sobre = (e: MouseEvent) => {
      const interactivo = !!(e.target as Element | null)?.closest?.(INTERACTIVO)
      orbe.objetivo = interactivo ? 20 : 10
      mezclaObjetivo = interactivo ? 1 : 0
      animar()
    }

    window.addEventListener('mousemove', mover, { passive: true })
    document.addEventListener('mouseleave', salir)
    document.addEventListener('mouseover', sobre)
    window.addEventListener('resize', ajustar)
    return () => {
      cancelAnimationFrame(raf)
      window.removeEventListener('mousemove', mover)
      document.removeEventListener('mouseleave', salir)
      document.removeEventListener('mouseover', sobre)
      window.removeEventListener('resize', ajustar)
    }
  }, [])

  return <canvas ref={ref} className="lp-cursor" aria-hidden="true" />
}
