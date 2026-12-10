import type { EstadoPase, usePaseDemo } from './estadoPase'

const TEXTO_ESTADO: Record<EstadoPase, string> = {
  listo: 'Listo para lectura',
  validando: 'Validando…',
  concedido: 'Acceso concedido',
}

/** Patrón decorativo tipo QR (sin datos). */
function QrDecorativo() {
  return (
    <svg viewBox="0 0 36 36" fill="currentColor" aria-hidden="true">
      {[
        [2, 2],
        [24, 2],
        [2, 24],
      ].map(([x, y]) => (
        <g key={`${x}-${y}`}>
          <rect
            x={x}
            y={y}
            width="10"
            height="10"
            rx="1.5"
            fill="none"
            stroke="currentColor"
            strokeWidth="2.5"
          />
          <rect x={x! + 3} y={y! + 3} width="4" height="4" rx="0.5" />
        </g>
      ))}
      <rect x="15" y="3" width="3" height="3" />
      <rect x="19" y="7" width="3" height="3" />
      <rect x="15" y="12" width="4" height="4" />
      <rect x="3" y="15" width="4" height="3" />
      <rect x="10" y="16" width="3" height="5" />
      <rect x="22" y="15" width="4" height="4" />
      <rect x="29" y="16" width="5" height="3" />
      <rect x="16" y="21" width="5" height="3" />
      <rect x="24" y="24" width="4" height="4" />
      <rect x="30" y="24" width="4" height="4" />
      <rect x="16" y="28" width="4" height="6" />
      <rect x="24" y="30" width="10" height="4" />
    </svg>
  )
}

/** Pase de ingreso tangible: el único objeto «físico» de la escena, con muescas y láser sobre el QR. */
export function PaseDemo({ demo }: { demo: ReturnType<typeof usePaseDemo> }) {
  const { estado, pase, ondas, validar } = demo
  return (
    <div className="lp-pase-zona">
      <div className="lp-sonar" aria-hidden="true">
        {ondas > 0 && <span key={ondas} />}
      </div>
      <article
        className="lp-pase"
        data-estado={estado}
        aria-label="Pase de ingreso de demostración con datos de ejemplo"
      >
        <div className="lp-pase-sup">
          <span className="lp-pase-ranura" aria-hidden="true" />
          <div className="lp-pase-cab">
            <div>
              <span className="lp-pase-etq">Pase de ingreso</span>
              <h2 className="lp-pase-titulo">Acceso inteligente</h2>
              <p className="lp-pase-meta">
                {pase.nombre} · {pase.destino}
              </p>
            </div>
            <span className="lp-pase-qr">
              <span className="lp-laser" aria-hidden="true" />
              <QrDecorativo />
            </span>
          </div>
        </div>

        <div className="lp-pase-inf">
          <div className="lp-pase-cuerpo">
            <div className="lp-pase-fila">
              <span>Estado del pase</span>
              <span className="lp-pase-estado" role="status">
                <i aria-hidden="true" />
                {TEXTO_ESTADO[estado]}
              </span>
            </div>
            <button
              type="button"
              className="lp-pase-btn"
              onClick={validar}
              disabled={estado !== 'listo'}
              aria-describedby="lp-pase-aviso"
            >
              {estado === 'validando'
                ? 'Validando pase…'
                : estado === 'concedido'
                  ? 'Entrada registrada'
                  : 'Validar pase en vivo'}
              <svg
                viewBox="0 0 24 24"
                fill="none"
                stroke="currentColor"
                strokeWidth="2.2"
                aria-hidden="true"
              >
                {estado === 'concedido' ? (
                  <path strokeLinecap="round" strokeLinejoin="round" d="m5 12 5 5 9-10" />
                ) : (
                  <path
                    strokeLinecap="round"
                    strokeLinejoin="round"
                    d="M13 3 4 14h7l-1 7 9-11h-7l1-7Z"
                  />
                )}
              </svg>
            </button>
          </div>

          <div className="lp-pase-pie">
            <span id="lp-pase-aviso">
              <i aria-hidden="true" />
              Demostración · datos de ejemplo
            </span>
            <b>CNX-01</b>
          </div>
        </div>
      </article>
    </div>
  )
}
