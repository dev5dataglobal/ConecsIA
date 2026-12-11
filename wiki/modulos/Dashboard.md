---
tipo: modulo
estado: implementado
fuentes: [PRD v0.1]
relacionados: [RF-23, CA-18, HU-044, D-99, D-87, D-91, ADR-008, ADR-029]
actualizado: 2026-12-11
tags: [conecsia, dashboard]
---

# Dashboard

Pantalla de inicio operativa (`/dashboard`, módulo `dashboard`). `GET /api/dashboard?periodo=hoy|7d&sedeId=` en `DashboardController`. Cierra HU-044 / RF-23 y el defecto del indicador «Autorizaciones activas».

> [!note] Estado
> **Implementado** y verificado con pruebas automáticas (2026-12-11). Reglas **Propuesta** (D-99). Sin recorrido manual en navegador.

## Indicadores

| Indicador | Regla | Periodo |
|---|---|---|
| Personas dentro | Permanencias abiertas | Ahora |
| Visitas registradas | Visitas creadas | Periodo |
| Autorizaciones activas | Estado `Aprobada` y vigencia «Vigente» (`ReglasAutorizacion.Vigencia`, hora local de la sede) | Ahora |
| Autorizaciones pendientes | Estado `Pendiente` | Ahora |
| Autorizaciones rechazadas | Estado `Rechazada` con `decidido_en` en el periodo | Periodo |
| Por vencer | Vigentes que terminan en las próximas 72 h (`ReglasDashboard`) | Ahora |
| Sin salida registrada | Permanencia abierta pasado el fin del horario autorizado del día de ingreso (hora fin o 23:59:59) | Ahora |
| Alertas pendientes | Alertas ni Resuelta ni Cerrada | Ahora |
| Entradas por franja horaria | Entradas confirmadas por hora **local de cada sede** (24 posiciones) | Periodo |

Más listas: personas dentro, **por vencer** y **sin salida** (hasta 8 filas), distribución por tipo y actividad reciente.

## Defecto corregido
El controlador filtraba `Estado == "Activa"`, que no existe desde [[ADR-029 Registro de acceso unificado]]; el indicador mostraba 0. Ahora la vigencia se calcula con las mismas reglas que valida la entrada. Una autorización `Unica` se considera activa hasta consumirse.

## Seguridad
- Organización por filtro global; **alcance por sede de la membresía** (D-34) en todos los indicadores y en el selector; pedir una sede fuera del alcance responde 400.
- Alertas sin sede solo las ve quien tiene alcance total y no filtra por sede.

## Archivos
Backend: `ApiConecsia/Controllers/DashboardController.cs`, `Services/ReglasDashboard.cs`, `Application/DTOs/DashboardDto.cs`. Frontend: `features/dashboard/` (`DashboardPage.tsx`, `apiDashboard.ts`, `dashboard.css`).

## Pruebas
`DashboardTests` (4, PostgreSQL real): activas vs. pendientes/rechazadas/revocadas, por vencer con ventana, sin salida (permanencia de 2 días atrás), franja horaria, alcance por sede, aislamiento entre organizaciones y reglas puras. Vitest `DashboardPage.test.tsx` 5/5; `tsc -b` y `oxlint` sin avisos.

## Pendiente
D-99: ventana y margen configurables, «sin salida» solo para visitas, indicador de visitas autorizadas. HU-037 (tiempo real) no incluida: el dashboard se actualiza al refrescar.
