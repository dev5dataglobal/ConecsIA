import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router'
import { Estado, Marco } from '../administracion/componentes'
import { mensajeError, useAviso } from '../administracion/utilidades'
import { QrScanner } from '../carnet/QrScanner'
import { validarQr, type ValidacionQr } from '../carnet/apiCarnet'
import { ValidationResult } from '../carnet/ValidationResult'
import { useAcciones } from '../modulos/apiModulos'
import { leerOrganizacionActiva } from '../sesion/sesion'
import '../administracion/administracion.css'
import { consultarOpcionesAcceso, nuevaClave, registrarEntrada, registrarSalida } from './apiControlAccesos'

/**
 * Validación operativa de un QR (portería o recepción). Escanear solo consulta y deja el escaneo en auditoría: no consume el
 * acceso. Registrar entrada o salida usa los mismos endpoints (con Idempotency-Key) del módulo de movimientos y después vuelve
 * a validar para mostrar el estado real.
 */
export function ValidarQrPage() {
  const acciones = useAcciones('control_accesos')
  const queryClient = useQueryClient()
  const { avisar, aviso } = useAviso()
  const opciones = useQuery({ queryKey: ['accesos', 'opciones', leerOrganizacionActiva()], queryFn: consultarOpcionesAcceso, enabled: acciones.consultar, staleTime: 60_000 })
  const [token, setToken] = useState<string | null>(null)
  const [validacion, setValidacion] = useState<ValidacionQr | null>(null)
  const [clave, setClave] = useState(nuevaClave)

  const validar = useMutation({
    mutationFn: (t: string) => validarQr(t, null),
    onSuccess: (v) => setValidacion(v),
  })
  const revalidar = (v?: string) => validar.mutate(v ?? token!)
  const entrada = useMutation({
    mutationFn: (idPunto: number) => registrarEntrada(validacion!.idAutorizacion!, idPunto, null, clave),
    onSuccess: (r) => { setClave(nuevaClave()); avisar(r.alertas.length ? `Entrada registrada con alerta: ${r.alertas.join(' ')}` : 'Entrada registrada.'); revalidar() },
    onError: () => setClave(nuevaClave()),
  })
  const salida = useMutation({
    mutationFn: (idPunto: number) => registrarSalida(validacion!.idPermanenciaAbierta!, idPunto, null, clave),
    onSuccess: () => { setClave(nuevaClave()); avisar('Salida registrada.'); revalidar() },
    onError: () => setClave(nuevaClave()),
  })

  if (!acciones.anadir) {
    return (
      <Marco titulo="Validar QR" migas="Operación" pestanas={null} descripcion="">
        <Estado tipo="permiso" texto="Tu perfil no puede validar códigos QR ni registrar entradas." />
      </Marco>
    )
  }

  const error = (entrada.error ?? salida.error ?? validar.error) as unknown
  void queryClient
  return (
    <Marco titulo="Validar QR" migas="Operación" pestanas={null}
      descripcion="Escanea el QR del carnet para ver si el acceso está activo. La validación queda registrada; la entrada se confirma aparte."
      accion={<Link className="ad-boton-sec" to="/control-accesos">Volver a registros</Link>}>
      {aviso}
      <div className="vq">
        <QrScanner deshabilitado={validar.isPending} onToken={(t) => { setToken(t); entrada.reset(); salida.reset(); validar.mutate(t) }} />
        {validar.isPending && <p aria-busy="true">Validando…</p>}
        {validar.error && !validacion && <p className="ad-mensaje" role="alert">{mensajeError(validar.error)}</p>}
        {validacion && (
          <ValidationResult
            validacion={validacion}
            puntos={opciones.data?.puntosAcceso ?? []}
            puedeEntrada={acciones.anadir}
            puedeSalida={acciones.editar}
            pendiente={entrada.isPending || salida.isPending}
            error={error && !validar.isPending ? mensajeError(error) : null}
            onEntrada={(p) => entrada.mutate(p)}
            onSalida={(p) => salida.mutate(p)}
          />
        )}
      </div>
    </Marco>
  )
}
