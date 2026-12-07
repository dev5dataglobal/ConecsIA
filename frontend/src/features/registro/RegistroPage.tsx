import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Icono } from '../../shared/ui/Icono'
import { Estado, Marco } from '../administracion/componentes'
import { mensajeError } from '../administracion/utilidades'
import { QrScanner } from '../carnet/QrScanner'
import { validarQr, type ValidacionQr } from '../carnet/apiCarnet'
import { ValidationResult } from '../carnet/ValidationResult'
import { consultarOpcionesAcceso, nuevaClave, registrarEntrada, registrarSalida } from '../control-accesos/apiControlAccesos'
import { useAcciones } from '../modulos/apiModulos'
import { leerOrganizacionActiva } from '../sesion/sesion'
import { PestanasRegistro } from './PestanasRegistro'
import '../administracion/administracion.css'
import '../personas/personas.css'
import '../control-accesos/visitas.css'
import './registro.css'

/**
 * Sección «Registro» del módulo Registro (ADR-036): escanear el QR del carnet y registrar la entrada o la salida.
 * Quién está dentro y la salida manual están en la sección «Ingresos» (IngresosPage).
 * Escanear solo consulta y deja el escaneo en auditoría: no consume el acceso. Entrada y salida usan los endpoints de
 * movimientos (Idempotency-Key) y el servidor vuelve a validar vigencia, horario, cupo, sede y punto en cada registro.
 * Permisos del módulo «registro»: Añadir = escanear y registrar entradas; Editar = registrar salidas; Consultar = ver Ingresos.
 */
export function RegistroPage() {
  const acciones = useAcciones('registro')
  const queryClient = useQueryClient()
  const organizacion = leerOrganizacionActiva()
  const opciones = useQuery({ queryKey: ['accesos', 'opciones', organizacion], queryFn: consultarOpcionesAcceso, enabled: acciones.consultar, staleTime: 60_000 })
  const [token, setToken] = useState<string | null>(null)
  const [validacion, setValidacion] = useState<ValidacionQr | null>(null)
  const [mensaje, setMensaje] = useState<string | null>(null)
  const [clave, setClave] = useState(nuevaClave)
  const [lector, setLector] = useState(0) // cambia la clave del lector para limpiarlo y devolverle el foco

  const validar = useMutation({ mutationFn: (t: string) => validarQr(t, null), onSuccess: (v) => setValidacion(v) })
  const revalidar = () => { if (token) validar.mutate(token) }
  const despues = (texto: string) => {
    setClave(nuevaClave())
    setMensaje(texto)
    void queryClient.invalidateQueries({ queryKey: ['accesos', 'presencia'] })
    revalidar()
  }
  const entrada = useMutation({
    mutationFn: (idPunto: number) => registrarEntrada(validacion!.idAutorizacion!, idPunto, null, clave),
    onSuccess: (r) => despues(r.alertas.length ? `Entrada registrada con alerta: ${r.alertas.join(' ')}` : `Entrada registrada a las ${hora(r.ocurridoEn)}.`),
    onError: () => setClave(nuevaClave()),
  })
  const salida = useMutation({
    mutationFn: (idPunto: number) => registrarSalida(validacion!.idPermanenciaAbierta!, idPunto, null, clave),
    onSuccess: (r) => despues(r.objetosDentro.length ? `Salida registrada. Siguen dentro: ${r.objetosDentro.join(' · ')}.` : `Salida registrada a las ${hora(r.ocurridoEn)}.`),
    onError: () => setClave(nuevaClave()),
  })

  function escanear(t: string) {
    setToken(t)
    setMensaje(null)
    entrada.reset()
    salida.reset()
    validar.mutate(t)
  }
  function nuevoEscaneo() {
    setToken(null)
    setValidacion(null)
    setMensaje(null)
    validar.reset()
    entrada.reset()
    salida.reset()
    setLector((n) => n + 1)
  }

  if (!acciones.consultar && !acciones.anadir && !acciones.editar) {
    return (
      <Marco titulo="Registro" migas="Gestión" icono="qr" pestanas={<PestanasRegistro actual="registro" />} descripcion="">
        <Estado tipo="permiso" texto="Tu perfil no tiene acciones en el módulo Registro." />
      </Marco>
    )
  }

  const error = (entrada.error ?? salida.error ?? (validacion ? null : validar.error)) as unknown
  return (
    <Marco titulo="Registro" migas="Gestión" icono="qr" pestanas={<PestanasRegistro actual="registro" />}
      descripcion="Escanea el QR del carnet para validar el acceso y registrar la entrada o la salida. Quién está dentro se consulta en Ingresos.">
      {acciones.anadir ? (
        <div className="rg">
          <section className="rg-panel rg-lector" aria-labelledby="rg-paso-1">
            <header className="rg-panel-cab">
              <span className="rg-paso" aria-hidden="true">1</span>
              <div>
                <h2 id="rg-paso-1">Escanear el código</h2>
                <p>Con la cámara o con un lector físico</p>
              </div>
            </header>
            <QrScanner key={lector} deshabilitado={validar.isPending} onToken={escanear} />
          </section>

          <section className="rg-panel rg-panel-resultado" aria-labelledby="rg-paso-2" aria-busy={validar.isPending}>
            <header className="rg-panel-cab">
              <span className="rg-paso" aria-hidden="true">2</span>
              <div>
                <h2 id="rg-paso-2">Validar y registrar</h2>
                <p>El servidor confirma vigencia, horario, sede y cupo en cada registro</p>
              </div>
            </header>
            {validar.isPending && !validacion && <div className="rg-vacio" aria-busy="true"><span className="rg-girando" aria-hidden="true" /> Validando…</div>}
            {!validar.isPending && !validacion && !validar.error && (
              <div className="rg-vacio">
                <span className="rg-vacio-icono" aria-hidden="true"><Icono nombre="qr" /></span>
                <strong>Esperando un código</strong>
                <small>Cuando escanees un carnet verás aquí si la persona puede ingresar</small>
              </div>
            )}
            {validar.error && !validacion && <p className="ad-mensaje" role="alert">{mensajeError(validar.error)}</p>}
            {validacion && (
              <ValidationResult
                key={token ?? undefined}
                validacion={validacion}
                puntos={opciones.data?.puntosAcceso ?? []}
                puedeEntrada={acciones.anadir}
                puedeSalida={acciones.editar}
                pendiente={entrada.isPending || salida.isPending || validar.isPending}
                mensaje={mensaje}
                error={error ? mensajeError(error) : null}
                onEntrada={(p) => entrada.mutate(p)}
                onSalida={(p) => salida.mutate(p)}
                onNuevo={nuevoEscaneo}
              />
            )}
          </section>
        </div>
      ) : (
        <Estado tipo="permiso" texto="Tu perfil no puede escanear códigos ni registrar entradas. Consulta quién está dentro en la sección Ingresos." />
      )}

    </Marco>
  )
}

const hora = (iso: string) => new Date(iso).toLocaleTimeString('es-CO', { hour: '2-digit', minute: '2-digit' })
