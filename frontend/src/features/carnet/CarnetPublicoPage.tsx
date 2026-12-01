import { useQuery } from '@tanstack/react-query'
import { useParams } from 'react-router'
import { AccessCard } from './AccessCard'
import { consultarCarnetPublico, urlFotoCarnet, urlLogoCarnet } from './apiCarnet'
import './carnet.css'

/**
 * Ruta pública /acceso/v/:token (la del QR abierta desde el celular). No requiere sesión. Vuelve a consultar cada 30 s para que
 * una revocación se vea sin recargar, y muestra la hora de consulta en vivo (una captura de pantalla no sirve de comprobante).
 */
export function CarnetPublicoPage() {
  const { token = '' } = useParams()
  const carnet = useQuery({
    queryKey: ['carnet-publico', token],
    queryFn: () => consultarCarnetPublico(token),
    refetchInterval: 30_000,
    refetchOnWindowFocus: true,
    retry: 1,
    retryDelay: 400,
  })

  return (
    <main className="cn-pagina">
      {carnet.isLoading && <p className="cn-aviso" aria-busy="true">Verificando acceso…</p>}
      {carnet.error && <p className="cn-aviso" role="alert">{carnet.error instanceof Error ? carnet.error.message : 'No se pudo consultar el carnet.'}</p>}
      {carnet.data && <AccessCard carnet={carnet.data} logoUrl={urlLogoCarnet(token)} fotoUrl={urlFotoCarnet(token)} />}
    </main>
  )
}
