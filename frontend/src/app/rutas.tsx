import { Navigate, useLocation, type RouteObject } from 'react-router'
import type { ReactNode } from 'react'
import { DashboardPage } from '../features/dashboard/DashboardPage'
import { AdministracionInicio, AdministracionPage } from '../features/administracion/AdministracionPage'
import { SECCIONES } from '../features/administracion/secciones'
import { PersonasPage } from '../features/personas/PersonasPage'
import { ControlAccesosPage } from '../features/control-accesos/ControlAccesosPage'
import { RegistroPage } from '../features/registro/RegistroPage'
import { IngresosPage } from '../features/registro/IngresosPage'
import { ObjetosAccesoPage } from '../features/objetos-acceso/ObjetosAccesoPage'
import { AlertasPage } from '../features/alertas/AlertasPage'
import { ReporteVista, ReportesPage } from '../features/reportes/ReportesPage'
import { CarnetPublicoPage } from '../features/carnet/CarnetPublicoPage'
import { InvitacionPublicaPage } from '../features/invitacion/InvitacionPublicaPage'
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
  // Invitación de preautorización (RF-12): el visitante la consulta y responde sin sesión.
  { path: 'acceso/invitacion/:token', element: <InvitacionPublicaPage /> },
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
      // La validación del QR se movió al módulo Registro (Gestión).
      { path: 'control-accesos/validar', element: <Navigate to="/registro" replace /> },
      // Vehículos y Dispositivos: gestión de sus solicitudes de acceso con el mismo mecanismo que Control de accesos.
      { path: 'vehiculos', element: <RutaModulo codigo="vehiculos"><ObjetosAccesoPage key="vehiculos" modulo="vehiculos" /></RutaModulo> },
      { path: 'dispositivos', element: <RutaModulo codigo="dispositivos"><ObjetosAccesoPage key="dispositivos" modulo="dispositivos" /></RutaModulo> },
      // Módulo Registro (ADR-036): secciones Registro (escaneo) e Ingresos (quién está dentro y su salida).
      { path: 'registro', element: <RutaModulo codigo="registro"><RegistroPage /></RutaModulo> },
      { path: 'registro/ingresos', element: <RutaModulo codigo="registro"><IngresosPage /></RutaModulo> },
      // Personas volvió a ser un ítem propio del menú (ADR-036): la ruta usada por ADR-033 redirige.
      { path: 'registro/personas', element: <Navigate to="/personas" replace /> },
      // Bandeja de alertas (RF-21): sin RutaModulo porque los destinatarios sin el módulo ven las alertas que recibieron;
      // el servidor filtra por Alertas·Consultar + alcance o por destinatario.
      { path: 'alertas', element: <AlertasPage /> },
      // Gestión → Reportes (RF-24): el catálogo y cada reporte exigen el módulo; el servidor valida además la fuente de cada reporte.
      { path: 'reportes', element: <RutaModulo codigo="reportes"><ReportesPage /></RutaModulo> },
      { path: 'reportes/:codigo', element: <RutaModulo codigo="reportes"><ReporteVista /></RutaModulo> },
      { path: 'administracion', element: <AdministracionInicio /> },
      ...SECCIONES.map((s) => ({
        path: `administracion/${s.id}`,
        element: <RutaModulo codigo={s.codigo}><AdministracionPage seccion={s.id} /></RutaModulo>,
      })),
    ],
  },
  { path: '*', element: <Navigate to="/dashboard" replace /> },
]
