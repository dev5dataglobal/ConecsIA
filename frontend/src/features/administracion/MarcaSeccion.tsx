import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { AccessCard } from '../carnet/AccessCard'
import { consultarMarca, guardarMarca, vistaPreviaMarca, type MarcaOrganizacion, type VistaPreviaMarca } from '../carnet/apiCarnet'
import { useAcciones } from '../modulos/apiModulos'
import { Campo, Estado, EstadoConsulta, Marco } from './componentes'
import { mensajeError, useAviso } from './utilidades'
import type { SeccionProps } from './secciones'
import './administracion.css'
import '../carnet/carnet.css'

const HEX = /^#[0-9A-Fa-f]{6}$/

/**
 * Marca de la organización para el correo de acceso y el carnet digital: colores, nombre comercial, remitente y textos. Sin
 * configuración rige la marca de ConecsIA. El logo es el de la organización (Organizaciones). La vista previa usa datos de
 * muestra y no guarda nada.
 */
export function MarcaSeccion({ pestanas }: SeccionProps) {
  const acciones = useAcciones('organizaciones')
  const queryClient = useQueryClient()
  const { avisar, aviso } = useAviso()
  const marca = useQuery({ queryKey: ['marca'], queryFn: consultarMarca, enabled: acciones.consultar })
  // El formulario edita una copia; mientras no se toque, muestra lo guardado (sin copiar con un efecto).
  const [edicion, setEdicion] = useState<MarcaOrganizacion | null>(null)
  const form = edicion ?? marca.data ?? null
  const [previa, setPrevia] = useState<VistaPreviaMarca | null>(null)
  const [error, setError] = useState<string | null>(null)


  const guardar = useMutation({
    mutationFn: (m: MarcaOrganizacion) => guardarMarca(m),
    onSuccess: (m) => { queryClient.setQueryData(['marca'], m); avisar('Marca guardada. Rige desde el próximo correo y carnet.') },
  })
  const ver = useMutation({ mutationFn: (m: MarcaOrganizacion) => vistaPreviaMarca(m), onSuccess: setPrevia })

  if (!acciones.consultar) {
    return <Marco titulo="Marca y correo" descripcion="" pestanas={pestanas}><Estado tipo="permiso" texto="Tu perfil no tiene permiso para consultar la marca." /></Marco>
  }

  const cambiar = <K extends keyof MarcaOrganizacion>(k: K, v: MarcaOrganizacion[K]) => setEdicion((e) => { const base = e ?? marca.data; return base ? { ...base, [k]: v } : e })
  const texto = (k: 'nombreComercial' | 'remitenteNombre' | 'remitenteCorreo' | 'piePagina' | 'textoBienvenida' | 'textoInstrucciones') => form?.[k] ?? ''

  function validar(): string | null {
    if (!form) return 'Aún no se cargó la marca.'
    if (!HEX.test(form.colorPrimario) || !HEX.test(form.colorSecundario)) return 'Los colores deben tener el formato #RRGGBB.'
    if (form.remitenteCorreo && !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(form.remitenteCorreo)) return 'El correo del remitente no es válido.'
    if (!form.terminologiaDestino.trim()) return 'Indica cómo se llama el destino (Apartamento, Oficina…).'
    return null
  }

  function accionar(tipo: 'guardar' | 'previa') {
    const problema = validar()
    setError(problema)
    if (problema || !form) return
    if (tipo === 'guardar') guardar.mutate(form)
    else ver.mutate(form)
  }

  return (
    <Marco titulo="Marca y correo" migas="Administración" pestanas={pestanas}
      descripcion="Logo, colores, remitente y textos del correo de acceso y del carnet digital de tu organización.">
      {aviso}
      <EstadoConsulta loading={marca.isLoading} error={marca.error} empty={false} vacio="" />
      {form && (
        <div className="mr-rejilla">
          <form className="ad-formulario" onSubmit={(e) => { e.preventDefault(); accionar('guardar') }} noValidate>
            {!form.tieneLogo && <p className="ad-ayuda">La organización no tiene logo: cárgalo en Organizaciones para que aparezca en el correo y el carnet.</p>}
            <Campo etiqueta="Nombre comercial (opcional)"><input value={texto('nombreComercial')} maxLength={150} onChange={(e) => cambiar('nombreComercial', e.target.value)} disabled={!acciones.editar} /></Campo>
            <div className="mr-colores">
              <Campo etiqueta="Color primario"><input type="color" value={HEX.test(form.colorPrimario) ? form.colorPrimario : '#0b5fff'} onChange={(e) => cambiar('colorPrimario', e.target.value.toUpperCase())} disabled={!acciones.editar} /></Campo>
              <Campo etiqueta="Color secundario"><input type="color" value={HEX.test(form.colorSecundario) ? form.colorSecundario : '#0f172a'} onChange={(e) => cambiar('colorSecundario', e.target.value.toUpperCase())} disabled={!acciones.editar} /></Campo>
            </div>
            <Campo etiqueta="Nombre del remitente"><input value={texto('remitenteNombre')} maxLength={150} onChange={(e) => cambiar('remitenteNombre', e.target.value)} disabled={!acciones.editar} /></Campo>
            <Campo etiqueta="Correo del remitente (opcional)"><input type="email" value={texto('remitenteCorreo')} maxLength={254} onChange={(e) => cambiar('remitenteCorreo', e.target.value)} disabled={!acciones.editar} /></Campo>
            <Campo etiqueta="Cómo se llama el destino"><input value={form.terminologiaDestino} maxLength={40} onChange={(e) => cambiar('terminologiaDestino', e.target.value)} disabled={!acciones.editar} placeholder="Apartamento, Oficina, Bloque…" /></Campo>
            <Campo etiqueta="Texto de bienvenida"><textarea value={texto('textoBienvenida')} maxLength={1000} onChange={(e) => cambiar('textoBienvenida', e.target.value)} disabled={!acciones.editar} /></Campo>
            <Campo etiqueta="Instrucciones de uso"><textarea value={texto('textoInstrucciones')} maxLength={1000} onChange={(e) => cambiar('textoInstrucciones', e.target.value)} disabled={!acciones.editar} /></Campo>
            <Campo etiqueta="Pie del correo y del carnet"><textarea value={texto('piePagina')} maxLength={1000} onChange={(e) => cambiar('piePagina', e.target.value)} disabled={!acciones.editar} /></Campo>
            <Campo etiqueta="Si un acceso aprobado cambia o se revoca">
              <select value={form.notificarCambios} onChange={(e) => cambiar('notificarCambios', e.target.value as MarcaOrganizacion['notificarCambios'])} disabled={!acciones.editar}>
                <option value="Reenviar">Enviar QR nuevo (cambio) y avisar (revocación)</option>
                <option value="Ninguno">No notificar</option>
              </select>
            </Campo>
            {(error || guardar.error || ver.error) && <p className="ad-mensaje" role="alert">{error ?? mensajeError(guardar.error ?? ver.error)}</p>}
            <div className="pe-subacciones">
              <button type="button" className="ad-boton-sec" onClick={() => accionar('previa')} disabled={ver.isPending}>{ver.isPending ? 'Generando…' : 'Vista previa'}</button>
              {acciones.editar && <button type="submit" className="ad-boton" disabled={guardar.isPending}>{guardar.isPending ? 'Guardando…' : 'Guardar marca'}</button>}
            </div>
          </form>

          <div className="mr-previa" aria-label="Vista previa">
            {!previa && <p className="ad-ayuda">Pulsa «Vista previa» para ver el correo y el carnet con estos valores (datos de muestra).</p>}
            {previa && (
              <>
                <h3>Carnet digital</h3>
                <AccessCard carnet={previa.carnet} logoUrl={previa.logoDataUri} reloj={false} />
                <h3>Correo: {previa.asunto}</h3>
                {/* El HTML lo genera el servidor con los textos escapados; aun así se aísla en un iframe sin permisos. */}
                <iframe className="mr-correo" title="Vista previa del correo" sandbox="" srcDoc={previa.correoHtml} />
              </>
            )}
          </div>
        </div>
      )}
    </Marco>
  )
}
