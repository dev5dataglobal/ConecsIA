import { useEffect, type RefObject } from 'react'

/** Consulta de medios segura (jsdom no implementa matchMedia). */
export const preferencia = (q: string) =>
  typeof window.matchMedia === 'function' && window.matchMedia(q).matches

/**
 * Aparición al entrar en pantalla para los elementos con `data-revelar`. Sin IntersectionObserver (o
 * con movimiento reducido) todo queda visible desde el inicio.
 */
export function useRevelar(raiz: RefObject<HTMLElement | null>) {
  useEffect(() => {
    const el = raiz.current
    if (
      !el ||
      typeof IntersectionObserver === 'undefined' ||
      preferencia('(prefers-reduced-motion: reduce)')
    )
      return
    const io = new IntersectionObserver(
      (entradas) => {
        for (const e of entradas)
          if (e.isIntersecting) {
            e.target.setAttribute('data-visible', '')
            io.unobserve(e.target)
          }
      },
      { threshold: 0.14, rootMargin: '0px 0px -40px 0px' },
    )
    el.querySelectorAll('[data-revelar]').forEach((n) => io.observe(n))
    el.setAttribute('data-revelando', '')
    return () => {
      io.disconnect()
      el.removeAttribute('data-revelando')
    }
  }, [raiz])
}

/** Botones magnéticos: se desplazan levemente hacia el puntero (solo ratón, sin movimiento reducido). */
export function useMagnetico(raiz: RefObject<HTMLElement | null>) {
  useEffect(() => {
    const el = raiz.current
    if (!el || !preferencia('(pointer: fine)') || preferencia('(prefers-reduced-motion: reduce)'))
      return
    const mover = (e: PointerEvent) => {
      const b = (e.target as Element | null)?.closest?.<HTMLElement>('.lp-magnetico')
      if (!b) return
      const r = b.getBoundingClientRect()
      b.style.transform = `translate(${(e.clientX - r.left - r.width / 2) * 0.16}px, ${(e.clientY - r.top - r.height / 2) * 0.22}px)`
    }
    const salir = (e: PointerEvent) => {
      const b = (e.target as Element | null)?.closest?.<HTMLElement>('.lp-magnetico')
      if (b && !b.contains(e.relatedTarget as Node | null)) b.style.transform = ''
    }
    el.addEventListener('pointermove', mover)
    el.addEventListener('pointerout', salir)
    return () => {
      el.removeEventListener('pointermove', mover)
      el.removeEventListener('pointerout', salir)
    }
  }, [raiz])
}
