/*
 * Piezas gráficas de la marca (solo presentación, decorativas). Los colores salen de los tokens de
 * styles/tokens.css (`var(--marca-*)`), así que cambiar la paleta también cambia el logo y la mascota.
 */

import { useId } from 'react'

/** Isotipo de ConecsIA: tres lazos entrelazados (conexión entre personas, sedes y accesos). */
export function LogoConecsia({ className }: { className?: string }) {
  const id = `logo-${useId().replace(/:/g, '')}`
  return (
    <svg className={className} viewBox="0 0 48 48" width="1em" height="1em" fill="none" aria-hidden="true">
      <defs>
        <linearGradient id={id} x1="6" y1="6" x2="42" y2="42" gradientUnits="userSpaceOnUse">
          <stop offset="0" stopColor="var(--marca-lila)" />
          <stop offset="1" stopColor="var(--marca-morado)" />
        </linearGradient>
      </defs>
      <g stroke={`url(#${id})`} strokeWidth="4.2" strokeLinecap="round">
        <path d="M24 9.5c5.2-4.3 13-1.8 14.4 4.8 1 4.6-1.6 8.4-5.4 10.2" />
        <path d="M33 24.5c4.2 3.4 4.8 10.6-.6 13.8-3.8 2.3-8.3 1.2-10.9-1.6" />
        <path d="M21.5 36.7c-3.8 4.6-11.6 3.6-14-2.4-1.7-4.4.4-8.6 4.1-10.8" />
        <path d="M11.6 23.5C7.2 20.3 6.3 13 11.6 9.6 15.5 7.2 20.4 8 23.2 11" />
      </g>
      <circle cx="24" cy="24" r="4.2" fill="var(--marca-lima)" />
    </svg>
  )
}

/**
 * Mascota de ConecsIA (asistente robot). Ilustración original y decorativa para banners; no transmite
 * información, por eso va oculta a lectores de pantalla.
 */
export function MascotaConecsia({ className }: { className?: string }) {
  return (
    <svg className={className} viewBox="0 0 220 200" fill="none" aria-hidden="true">
      <defs>
        <linearGradient id="masc-casco" x1="40" y1="20" x2="170" y2="150" gradientUnits="userSpaceOnUse">
          <stop offset="0" stopColor="#ffffff" />
          <stop offset="0.6" stopColor="var(--marca-lila-tenue)" />
          <stop offset="1" stopColor="var(--marca-lila)" />
        </linearGradient>
        <linearGradient id="masc-visor" x1="60" y1="60" x2="150" y2="120" gradientUnits="userSpaceOnUse">
          <stop offset="0" stopColor="#2a2350" />
          <stop offset="1" stopColor="var(--marca-negro)" />
        </linearGradient>
        <radialGradient id="masc-brillo" cx="0" cy="0" r="1" gradientUnits="userSpaceOnUse" gradientTransform="translate(110 92) scale(70)">
          <stop offset="0" stopColor="var(--marca-lima)" stopOpacity="0.45" />
          <stop offset="1" stopColor="var(--marca-lima)" stopOpacity="0" />
        </radialGradient>
      </defs>
      <circle cx="110" cy="92" r="70" fill="url(#masc-brillo)" />
      {/* Antena */}
      <path d="M110 30V14" stroke="var(--marca-lila-tenue)" strokeWidth="4" strokeLinecap="round" />
      <circle cx="110" cy="11" r="6" fill="var(--marca-lima)" />
      {/* Cuerpo */}
      <path d="M62 200c0-34 21-56 48-56s48 22 48 56Z" fill="url(#masc-casco)" />
      <circle cx="110" cy="176" r="8" fill="var(--marca-morado)" />
      <circle cx="110" cy="176" r="3.5" fill="var(--marca-lima)" />
      {/* Brazo que saluda */}
      <path d="M150 168c14-6 24-22 26-40" stroke="url(#masc-casco)" strokeWidth="15" strokeLinecap="round" />
      <circle cx="178" cy="118" r="11" fill="#ffffff" />
      <path d="M183 108c3-6 7-8 10-6" stroke="#ffffff" strokeWidth="7" strokeLinecap="round" />
      {/* Cabeza */}
      <ellipse cx="62" cy="88" rx="9" ry="15" fill="var(--marca-lila)" />
      <ellipse cx="158" cy="88" rx="9" ry="15" fill="var(--marca-lila)" />
      <rect x="58" y="30" width="104" height="112" rx="52" fill="url(#masc-casco)" />
      <rect x="68" y="58" width="84" height="58" rx="29" fill="url(#masc-visor)" />
      {/* Ojos y sonrisa */}
      <path d="M86 88c3-7 12-7 15 0M119 88c3-7 12-7 15 0" stroke="var(--marca-lila)" strokeWidth="5" strokeLinecap="round" />
      <path d="M100 100c5 5 15 5 20 0" stroke="var(--marca-lila)" strokeWidth="4" strokeLinecap="round" />
      <path d="M76 52c8-10 20-15 32-15" stroke="#ffffff" strokeWidth="5" strokeLinecap="round" opacity="0.8" />
    </svg>
  )
}
