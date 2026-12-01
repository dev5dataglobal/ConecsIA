import { Navigate, useLocation, type RouteObject } from 'react-router'
import type { ReactNode } from 'react'
import { DashboardPage } from '../features/dashboard/DashboardPage'
import { AdministracionInicio, AdministracionPage } from '../features/administracion/AdministracionPage'
import { SECCIONES } from '../features/administracion/secciones'
import { PersonasPage } from '../features/personas/PersonasPage'
import { ControlAccesosPage } from '../features/control-accesos/ControlAccesosPage'
import { ValidarQrPage } from '../features/control-accesos/ValidarQrPage'
import { CarnetPublicoPage } from '../features/carnet/CarnetPublicoPage'
import { IngresarPage } from '../features/sesion/IngresarPage'
import { PresentacionPage } from '../features/presentacion/PresentacionPage'
import { haySesion } from '../features/sesion/sesion'
import { AppShell } from './shell/AppShell'
import { RutaModulo } from './shell/RutaModulo'

export function RutaProtegida({ children }: { children: ReactNode }) {
  const location = useLocation()
  if (!haySesion()) return <Navigate to="/ingresar" state={{ desde: location.pathname }} replace />
  return children
}

function Inicio() {
  return haySesion() ? <Navigate to="/dashboard" replace /> : <PresentacionPage />
}

export const rutas: RouteObject[] = [
  // Raíz: visitantes sin sesión ven la presentación pública; con sesión se abre el panel.
  { index: true, element: <Inicio /> },
  // Página pública: no pasa por RutaProtegida.
  { path: 'presentacion', element: <PresentacionPage /> },
  // Carnet digital: la ruta del QR, abierta desde el celular de la persona (sin sesión).
  { path: 'acceso/v/:token', element: <CarnetPublicoPage /> },
  { path: 'ingresar', element: <IngresarPage /> },
  { path: 'recuperar-contrasena', element: <IngresarPage modo="recuperar" /> },
  { path: 'restablecer-contrasena', element: <IngresarPage modo="restablecer" /> },
  {
    element: <RutaProtegida><AppShell /></RutaProtegida>,
    children: [
      { path: 'dashboard', element: <RutaModulo codigo="dashboard"><DashboardPage /></RutaModulo> },
      { path: 'personas', element: <RutaModulo codigo="personas"><PersonasPage /></RutaModulo> },
      // Visitas y Autorizaciones se unificaron en Control de accesos (ADR-029): las rutas anteriores redirigen.
      { path: 'visitas', element: <Navigate to="/control-accesos" replace /> },
      { path: 'autorizaciones', element: <Navigate to="/control-accesos" replace /> },
      { path: 'control-accesos', element: <RutaModulo codigo="control_accesos"><ControlAccesosPage /></RutaModulo> },
      { path: 'control-accesos/validar', element: <RutaModulo codigo="control_accesos"><ValidarQrPage /></RutaModulo> },
      { path: 'administracion', element: <AdministracionInicio /> },
      ...SECCIONES.map((s) => ({
        path: `administracion/${s.id}`,
        element: <RutaModulo codigo={s.codigo}><AdministracionPage seccion={s.id} /></RutaModulo>,
      })),
    ],
  },
  { path: '*', element: <Navigate to="/dashboard" replace /> },
]
