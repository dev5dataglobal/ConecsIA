import * as THREE from 'three'
import type { ControlUniverso } from './universoBus'

/**
 * Núcleo 3D del fondo de la presentación: icosaedro cristalino con corazón lima, anillos orbitales,
 * campo de partículas y esferas periféricas. Reacciona al desplazamiento, al puntero (solo ratón) y
 * a los eventos de la página (pulso al validar el pase, tinte por sector).
 * Se importa de forma diferida (three.js no entra en el paquete del resto de la aplicación).
 */

const MORADO = 0x6953da
const MORADO_CLARO = 0x7b66ea
const LILA = 0xbdb6e6
const LIMA = 0xd5f379
const NOCHE = 0x261b6b
const TINTES = [0x7b66ea, 0x6a7ff0, 0x8b6cf0, 0x6953da, 0x6f6cff, 0x7a5ee6, 0x8577ee]

export type OpcionesUniverso = {
  /** false con `prefers-reduced-motion`: se dibuja un cuadro fijo y solo se redibuja al cambiar. */
  movimiento: boolean
  /** Puntero de precisión: el núcleo sigue al ratón. */
  seguirPuntero: boolean
}

export function crearUniverso(
  canvas: HTMLCanvasElement,
  op: OpcionesUniverso,
): ControlUniverso & { destruir(): void } {
  const renderer = new THREE.WebGLRenderer({
    canvas,
    alpha: true,
    antialias: true,
    powerPreference: 'low-power',
  })
  renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 1.75))

  const scene = new THREE.Scene()
  const camera = new THREE.PerspectiveCamera(42, 1, 0.1, 120)
  camera.position.set(0, 0, 14)

  scene.add(new THREE.AmbientLight(0x211f3b, 1.4))
  const luzMorada = new THREE.PointLight(MORADO, 3.6, 45, 0)
  luzMorada.position.set(-5, 6, 10)
  const luzLima = new THREE.PointLight(LIMA, 2.2, 40, 0)
  luzLima.position.set(6, -5, 8)
  const luzPuntero = new THREE.PointLight(0xffffff, 1.2, 25, 0)
  luzPuntero.position.set(0, 0, 9)
  scene.add(luzMorada, luzLima, luzPuntero)

  // Esferas periféricas, ancladas a los bordes para no invadir el texto.
  const esferas = [
    { color: MORADO, r: 0.62, pos: [-9.2, 4.8, -8], vel: 0.55 },
    { color: 0x4f7df3, r: 0.48, pos: [9.4, 4.6, -7], vel: 0.75 },
    { color: LIMA, r: 0.45, pos: [-9.0, -4.6, -7], vel: 0.65 },
    { color: 0x9c8be7, r: 0.56, pos: [9.1, -4.5, -8], vel: 0.5 },
  ].map((e, i) => {
    const m = new THREE.Mesh(
      new THREE.SphereGeometry(e.r, 28, 28),
      new THREE.MeshStandardMaterial({
        color: e.color,
        roughness: 0.78,
        metalness: 0.08,
        transparent: true,
        opacity: 0.42,
      }),
    )
    const base = new THREE.Vector3(...(e.pos as [number, number, number]))
    m.position.copy(base)
    scene.add(m)
    return { m, base, vel: e.vel, fase: i * 1.7 }
  })

  const nucleo = new THREE.Group()
  scene.add(nucleo)

  const matNucleo = new THREE.MeshPhysicalMaterial({
    color: MORADO_CLARO,
    emissive: NOCHE,
    emissiveIntensity: 0.75,
    roughness: 0.14,
    metalness: 0.22,
    transparent: true,
    opacity: 0.86,
    flatShading: true,
  })
  const matMalla = new THREE.MeshBasicMaterial({
    color: LILA,
    wireframe: true,
    transparent: true,
    opacity: 0.24,
  })
  nucleo.add(new THREE.Mesh(new THREE.IcosahedronGeometry(1.75, 1), matNucleo))
  nucleo.add(new THREE.Mesh(new THREE.IcosahedronGeometry(2.05, 1), matMalla))
  const matCorazon = new THREE.MeshStandardMaterial({
    color: LIMA,
    emissive: 0x7cb518,
    emissiveIntensity: 0.95,
    roughness: 0.2,
    transparent: true,
  })
  const corazon = new THREE.Mesh(new THREE.OctahedronGeometry(0.82, 0), matCorazon)
  nucleo.add(corazon)

  const matAnillo1 = new THREE.MeshBasicMaterial({
    color: MORADO_CLARO,
    transparent: true,
    opacity: 0.8,
  })
  const matAnillo2 = new THREE.MeshBasicMaterial({ color: LIMA, transparent: true, opacity: 0.65 })
  const anillo1 = new THREE.Mesh(new THREE.TorusGeometry(2.85, 0.028, 16, 120), matAnillo1)
  anillo1.rotation.x = Math.PI / 2.5
  const anillo2 = new THREE.Mesh(new THREE.TorusGeometry(3.35, 0.022, 16, 120), matAnillo2)
  anillo2.rotation.set(-Math.PI / 3.2, Math.PI / 4.5, 0)
  nucleo.add(anillo1, anillo2)

  // Partículas alrededor del núcleo (menos en pantallas pequeñas).
  const nEstrellas = window.innerWidth < 640 ? 80 : 140
  const pos = new Float32Array(nEstrellas * 3)
  for (let i = 0; i < nEstrellas; i++) {
    const r = 2.6 + Math.random() * 5.2
    const t = Math.random() * Math.PI * 2
    const p = Math.acos(2 * Math.random() - 1)
    pos[i * 3] = r * Math.sin(p) * Math.cos(t)
    pos[i * 3 + 1] = r * Math.sin(p) * Math.sin(t)
    pos[i * 3 + 2] = r * Math.cos(p)
  }
  const geoEstrellas = new THREE.BufferGeometry()
  geoEstrellas.setAttribute('position', new THREE.BufferAttribute(pos, 3))
  const matEstrellas = new THREE.PointsMaterial({
    color: LIMA,
    size: 0.055,
    transparent: true,
    opacity: 0.65,
  })
  const estrellas = new THREE.Points(geoEstrellas, matEstrellas)
  nucleo.add(estrellas)

  // Onda expansiva lima del pulso.
  const matOnda = new THREE.MeshBasicMaterial({
    color: LIMA,
    side: THREE.DoubleSide,
    transparent: true,
    opacity: 0,
  })
  const onda = new THREE.Mesh(new THREE.RingGeometry(1.7, 1.9, 64), matOnda)
  nucleo.add(onda)

  /** Opacidad base de cada pieza; se multiplica por la intensidad según la zona de la página. */
  const atenuables: [THREE.Material, number][] = [
    [matNucleo, 0.86],
    [matMalla, 0.24],
    [matCorazon, 1],
    [matAnillo1, 0.8],
    [matAnillo2, 0.65],
    [matEstrellas, 0.65],
  ]
  let intensidad = 1
  let onda01 = 0
  let tintado = MORADO_CLARO
  let restaurar: number | undefined
  const puntero = { x: 0, y: 0 }
  const reloj = new THREE.Clock()
  let raf = 0

  /** Tamaño y encuadre: en escritorio el núcleo se desplaza a la derecha; en móvil queda arriba y más pequeño. */
  function ajustar() {
    const w = window.innerWidth
    const h = window.innerHeight
    renderer.setSize(w, h, false)
    camera.aspect = w / h
    camera.updateProjectionMatrix()
  }

  function cuadro() {
    const t = op.movimiento ? reloj.getElapsedTime() : 0
    const max = Math.max(1, document.documentElement.scrollHeight - window.innerHeight)
    const s = Math.min(1, Math.max(0, window.scrollY / max))
    const escritorio = window.innerWidth >= 1024
    const movil = window.innerWidth < 640

    // En la apertura el núcleo acompaña al pase; después se aparta hacia el borde y se atenúa para no
    // competir con el texto (en móvil y tableta queda arriba, detrás del encabezado).
    const enApertura = window.scrollY < window.innerHeight * 0.45
    const objX = escritorio ? (enApertura ? 2.4 : 5.2 + Math.sin(s * Math.PI * 2) * 0.5) : 0
    const objY = escritorio
      ? enApertura
        ? 0.2
        : Math.cos(s * Math.PI * 2) * 1.2
      : movil
        ? 3.4
        : 2.6
    const escala = escritorio ? (enApertura ? 0.88 : 0.7) : movil ? 0.6 : 0.7
    const objIntensidad = escritorio ? (enApertura ? 1 : 0.42) : enApertura ? 0.55 : 0.3
    const k = op.movimiento ? 0.05 : 1
    nucleo.position.x += (objX - nucleo.position.x) * k
    nucleo.position.y += (objY - nucleo.position.y) * k
    nucleo.scale.lerp(new THREE.Vector3(escala, escala, escala), op.movimiento ? 0.06 : 1)
    intensidad += (objIntensidad - intensidad) * (op.movimiento ? 0.06 : 1)
    for (const [m, base] of atenuables) m.opacity = base * intensidad

    nucleo.rotation.y = t * 0.25 + s * Math.PI * 1.8 + puntero.x * 0.45
    nucleo.rotation.x = Math.sin(t * 0.3) * 0.18 - puntero.y * 0.3
    corazon.rotation.y = -t * 1.2
    corazon.rotation.z = t * 0.8
    anillo1.rotation.z = t * 0.45 + s * 2
    anillo2.rotation.z = -t * 0.35 - s * 1.5
    estrellas.rotation.y = t * 0.1

    luzPuntero.position.x = puntero.x * 7
    luzPuntero.position.y = puntero.y * 5
    for (const e of esferas) {
      e.m.position.y = e.base.y + Math.sin(t * e.vel + e.fase) * 0.28
      e.m.position.x = e.base.x + Math.sign(e.base.x) * Math.abs(puntero.x) * 0.25
    }

    if (onda01 > 0) {
      onda01 += 0.028
      const k2 = 1 + onda01 * 2.5
      onda.scale.set(k2, k2, 1)
      matOnda.opacity = Math.max(0, 0.95 * (1 - onda01))
      if (onda01 >= 1) {
        onda01 = 0
        matOnda.opacity = 0
      }
    }

    renderer.render(scene, camera)
  }

  function bucle() {
    cuadro()
    raf = requestAnimationFrame(bucle)
  }
  function iniciar() {
    if (!raf && op.movimiento && !document.hidden) raf = requestAnimationFrame(bucle)
  }
  function detener() {
    cancelAnimationFrame(raf)
    raf = 0
  }

  const alMover = (e: MouseEvent) => {
    puntero.x = (e.clientX / window.innerWidth) * 2 - 1
    puntero.y = -(e.clientY / window.innerHeight) * 2 + 1
  }
  const alRedimensionar = () => {
    ajustar()
    if (!op.movimiento) cuadro()
  }
  const alDesplazar = () => {
    if (!op.movimiento) cuadro()
  }
  const alVisibilidad = () => (document.hidden ? detener() : iniciar())

  ajustar()
  if (op.seguirPuntero && op.movimiento)
    window.addEventListener('mousemove', alMover, { passive: true })
  window.addEventListener('resize', alRedimensionar)
  window.addEventListener('scroll', alDesplazar, { passive: true })
  document.addEventListener('visibilitychange', alVisibilidad)
  if (op.movimiento) iniciar()
  else cuadro()

  return {
    pulso() {
      if (!op.movimiento) return
      onda01 = 0.01
      matNucleo.color.setHex(0xa8f542)
      matNucleo.emissive.setHex(0x4b830d)
      matCorazon.emissiveIntensity = 2.2
      window.clearTimeout(restaurar)
      restaurar = window.setTimeout(() => {
        matNucleo.color.setHex(tintado)
        matNucleo.emissive.setHex(NOCHE)
        matCorazon.emissiveIntensity = 0.95
      }, 1050)
    },
    tinte(i) {
      tintado = TINTES[i % TINTES.length]!
      matNucleo.color.setHex(tintado)
      luzMorada.color.setHex(tintado)
      if (!op.movimiento) cuadro()
    },
    destruir() {
      detener()
      window.clearTimeout(restaurar)
      window.removeEventListener('mousemove', alMover)
      window.removeEventListener('resize', alRedimensionar)
      window.removeEventListener('scroll', alDesplazar)
      document.removeEventListener('visibilitychange', alVisibilidad)
      scene.traverse((o) => {
        const m = o as THREE.Mesh
        m.geometry?.dispose()
        const mat = m.material
        if (Array.isArray(mat)) mat.forEach((x) => x.dispose())
        else mat?.dispose()
      })
      renderer.dispose()
    },
  }
}
