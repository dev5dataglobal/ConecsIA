/**
 * Enlace entre la interfaz y el núcleo 3D del fondo. El núcleo se carga de forma diferida y puede no
 * existir (sin WebGL, en pruebas o mientras carga): las llamadas se ignoran en silencio.
 */
export type ControlUniverso = {
  /** Onda lima de «acceso concedido». */
  pulso(): void
  /** Tono del núcleo según el sector activo del carrusel. */
  tinte(indice: number): void
}

let actual: ControlUniverso | undefined

export const universo = {
  registrar(control: ControlUniverso | undefined) {
    actual = control
  },
  pulso() {
    actual?.pulso()
  },
  tinte(indice: number) {
    actual?.tinte(indice)
  },
}
