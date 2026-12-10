import type { ReactNode } from 'react'

/**
 * Diagramas arquitectónicos propios (sin fotos ni marcas) para el carrusel «Para quién»: líneas finas
 * sobre noche, con ventanas en lima y lila de marca. Decorativos (aria-hidden).
 */
export type EscenaSector =
  'empresas' | 'residencial' | 'educacion' | 'club' | 'coworking' | 'industrial' | 'otras'

const MORADO = '#6953da'
const LILA = '#9c8be7'
const LAVANDA = '#bdb6e6'
const LIMA = '#d5f379'

/** Fila de ventanas iguales. */
function Fila({
  x,
  y,
  n,
  paso,
  w = 10,
  h = 7,
  color,
}: {
  x: number
  y: number
  n: number
  paso: number
  w?: number
  h?: number
  color: string
}) {
  return (
    <g fill={color}>
      {Array.from({ length: n }, (_, i) => (
        <rect key={i} x={x + i * paso} y={y} width={w} height={h} rx={1.5} />
      ))}
    </g>
  )
}

/** Señal de punto de acceso: anillo con núcleo lima. */
function Punto({
  x,
  y,
  r = 13,
  check = false,
}: {
  x: number
  y: number
  r?: number
  check?: boolean
}) {
  return (
    <g>
      <circle
        cx={x}
        cy={y}
        r={r}
        fill={MORADO}
        fillOpacity={0.25}
        stroke={LIMA}
        strokeWidth={1.5}
      />
      {check ? (
        <path
          d={`M${x - 4} ${y}l3 3 5-6`}
          stroke={LIMA}
          strokeWidth={1.8}
          strokeLinecap="round"
          strokeLinejoin="round"
        />
      ) : (
        <circle cx={x} cy={y} r={4.2} fill={LIMA} />
      )}
    </g>
  )
}

const ESCENAS: Record<EscenaSector, ReactNode> = {
  empresas: (
    <>
      <rect
        x="108"
        y="24"
        width="78"
        height="116"
        rx="4"
        fill="#181530"
        stroke={LILA}
        strokeWidth="1.4"
      />
      <line x1="108" y1="24" x2="186" y2="24" stroke={LIMA} strokeWidth="2.5" />
      <rect
        x="194"
        y="48"
        width="68"
        height="92"
        rx="4"
        fill="#141228"
        stroke={MORADO}
        strokeWidth="1.2"
      />
      <g fill={LAVANDA}>
        {[38, 52, 66, 80, 94].map((y) => (
          <rect key={y} x="122" y={y} width="50" height="4.5" rx="1.5" />
        ))}
      </g>
      <Fila x={206} y={62} n={3} paso={16} w={9} color={LILA} />
      <Fila x={206} y={78} n={3} paso={16} w={9} color={LIMA} />
      <rect
        x="133"
        y="114"
        width="28"
        height="26"
        rx="3"
        fill={LIMA}
        fillOpacity="0.22"
        stroke={LIMA}
        strokeWidth="1.5"
      />
      <Punto x={298} y={46} r={12} check />
      <line
        x1="161"
        y1="126"
        x2="290"
        y2="56"
        stroke={LIMA}
        strokeWidth="1.6"
        strokeDasharray="4 3"
      />
    </>
  ),
  residencial: (
    <>
      <rect
        x="54"
        y="34"
        width="94"
        height="106"
        rx="4"
        fill="#181530"
        stroke={LILA}
        strokeWidth="1.4"
      />
      <Fila x={68} y={48} n={4} paso={18} color={LIMA} />
      <Fila x={68} y={64} n={4} paso={18} color={LIMA} />
      <Fila x={68} y={80} n={4} paso={18} color={LIMA} />
      <rect
        x="178"
        y="54"
        width="84"
        height="86"
        rx="4"
        fill="#141228"
        stroke={LIMA}
        strokeOpacity="0.55"
        strokeWidth="1.2"
      />
      <Fila x={192} y={68} n={4} paso={17} w={9} color={LAVANDA} />
      <Fila x={192} y={84} n={4} paso={17} w={9} color={LAVANDA} />
      <rect
        x="276"
        y="104"
        width="44"
        height="36"
        rx="3"
        fill="#1d1840"
        stroke={LILA}
        strokeWidth="1.2"
      />
      <line x1="270" y1="140" x2="330" y2="140" stroke={LILA} strokeWidth="1.4" />
      <Punto x={294} y={52} r={14} />
      <line
        x1="148"
        y1="124"
        x2="284"
        y2="62"
        stroke={LIMA}
        strokeWidth="2"
        strokeDasharray="4 3"
      />
    </>
  ),
  educacion: (
    <>
      <polygon
        points="180,22 76,58 284,58"
        fill="#191636"
        stroke={LIMA}
        strokeWidth="2.2"
        strokeLinejoin="round"
      />
      <circle cx="180" cy="43" r="6.5" fill={LIMA} />
      <rect x="92" y="58" width="176" height="82" fill="#141228" stroke={LILA} strokeWidth="1.3" />
      <g fill="#28234a">
        {[108, 142, 176, 210, 244].map((x) => (
          <rect key={x} x={x} y="58" width="8" height="82" />
        ))}
      </g>
      <Fila x={122} y={74} n={4} paso={34} w={12} h={9} color={LIMA} />
      <Fila x={122} y={92} n={4} paso={34} w={12} h={9} color={LAVANDA} />
      <rect
        x="164"
        y="114"
        width="32"
        height="26"
        rx="2"
        fill="#221d45"
        stroke={LIMA}
        strokeOpacity="0.6"
      />
      <Punto x={52} y={118} r={11} />
      <Punto x={308} y={118} r={11} />
    </>
  ),
  club: (
    <>
      <polygon points="102,36 42,66 162,66" fill="#181530" stroke={LILA} strokeWidth="1.4" />
      <rect
        x="52"
        y="66"
        width="100"
        height="68"
        fill="#141228"
        stroke={MORADO}
        strokeWidth="1.1"
      />
      <Fila x={64} y={78} n={5} paso={17} h={8} color={LIMA} />
      <Fila x={64} y={94} n={5} paso={17} h={8} color={LAVANDA} />
      <line x1="186" y1="82" x2="186" y2="134" stroke={LILA} strokeWidth="2" />
      <circle cx="186" cy="80" r="4" fill={LIMA} />
      <rect
        x="208"
        y="68"
        width="110"
        height="32"
        rx="6"
        fill="#161330"
        stroke={LILA}
        strokeWidth="1.4"
      />
      <line
        x1="222"
        y1="84"
        x2="298"
        y2="84"
        stroke={LAVANDA}
        strokeWidth="2"
        strokeLinecap="round"
      />
      <rect
        x="208"
        y="110"
        width="110"
        height="24"
        rx="12"
        fill="#191637"
        stroke={LIMA}
        strokeWidth="1.5"
      />
      <circle cx="224" cy="122" r="4" fill={LIMA} />
      <line
        x1="236"
        y1="122"
        x2="302"
        y2="122"
        stroke={LIMA}
        strokeWidth="2"
        strokeLinecap="round"
      />
    </>
  ),
  coworking: (
    <>
      <rect
        x="60"
        y="30"
        width="240"
        height="110"
        rx="6"
        fill="#141228"
        stroke={LILA}
        strokeWidth="1.3"
      />
      {[0, 1, 2].map((c) => (
        <g key={c}>
          <rect
            x={84 + c * 70}
            y="52"
            width="52"
            height="22"
            rx="4"
            fill="#1d1840"
            stroke={c === 1 ? LIMA : LILA}
            strokeWidth="1.3"
          />
          <circle cx={98 + c * 70} cy="86" r="5" fill={c === 1 ? LIMA : LAVANDA} />
          <circle cx={122 + c * 70} cy="86" r="5" fill={LAVANDA} fillOpacity="0.6" />
          <rect
            x={84 + c * 70}
            y="100"
            width="52"
            height="22"
            rx="4"
            fill="#1d1840"
            stroke={LILA}
            strokeOpacity="0.6"
            strokeWidth="1.1"
          />
        </g>
      ))}
      <Punto x={300} y={32} r={12} check />
    </>
  ),
  industrial: (
    <>
      <polygon
        points="68,68 118,44 118,68 168,44 168,68 218,44 218,68 218,140 68,140"
        fill="#171430"
      />
      <polyline
        points="68,68 118,44 118,68 168,44 168,68 218,44 218,68"
        stroke={LIMA}
        strokeWidth="2.2"
        fill="none"
      />
      <rect
        x="232"
        y="34"
        width="20"
        height="106"
        rx="3"
        fill="#201b42"
        stroke={LILA}
        strokeWidth="1.3"
      />
      <rect
        x="88"
        y="94"
        width="46"
        height="46"
        rx="3"
        fill="#100e22"
        stroke={LIMA}
        strokeWidth="1.5"
      />
      <rect
        x="150"
        y="94"
        width="46"
        height="46"
        rx="3"
        fill="#100e22"
        stroke={LILA}
        strokeWidth="1.4"
      />
      <line
        x1="262"
        y1="128"
        x2="326"
        y2="128"
        stroke={LILA}
        strokeWidth="1.4"
        strokeDasharray="5 4"
      />
      <Punto x={288} y={54} />
    </>
  ),
  otras: (
    <>
      <path d="M136 56 A44 36 0 0 1 224 56 Z" fill="#1c1838" stroke={LIMA} strokeWidth="2.1" />
      <line x1="180" y1="14" x2="180" y2="20" stroke={LIMA} strokeWidth="2.2" />
      <rect x="86" y="56" width="188" height="84" fill="#141228" stroke={LILA} strokeWidth="1.3" />
      <g fill={LAVANDA}>
        {[104, 132, 174, 216, 244].map((x) => (
          <rect key={x} x={x} y="72" width="12" height="18" rx="6" />
        ))}
      </g>
      <rect x="114" y="132" width="132" height="8" rx="2" fill={LIMA} fillOpacity="0.35" />
      <Punto x={306} y={110} r={12} check />
    </>
  ),
}

export function IlustracionSector({ escena }: { escena: EscenaSector }) {
  return (
    <svg
      className="lp-cs-dibujo"
      viewBox="0 0 360 164"
      fill="none"
      aria-hidden="true"
      focusable="false"
    >
      <rect
        x="12"
        y="12"
        width="336"
        height="140"
        rx="14"
        fill="#0c0a1c"
        stroke={MORADO}
        strokeOpacity="0.35"
      />
      {ESCENAS[escena]}
    </svg>
  )
}
