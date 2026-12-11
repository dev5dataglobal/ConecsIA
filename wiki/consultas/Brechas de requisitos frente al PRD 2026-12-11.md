---
tipo: consulta
estado: propuesta
fuentes: [PRD v0.1, PLAN-DE-TRABAJO, tablero-scrum, Estado de implementación, código en feature/alertas-notificaciones]
relacionados: [RF-01..RF-26, CA-01..CA-26, D-02, D-04, D-05, D-06, D-08, D-12, D-19, ADR-011, ADR-038, ADR-039]
actualizado: 2026-12-11
tags: [conecsia, backlog, brechas]
---

# Brechas de requisitos frente al PRD (2026-12-11)

Actualiza [[Brechas de requisitos frente al PRD 2026-11-10]] con lo construido desde entonces (ADR-030..039). Base: [[tablero-scrum]], [[Estado de implementación]], [[log]] y comprobaciones puntuales en el código (controladores, rutas, búsqueda de SignalR y CI).

> [!warning] Documentación de planificación desactualizada
> [[PLAN-DE-TRABAJO]] y [[tablero-scrum]] no reflejaban ADR-028..039. El tablero tenía además la cabecera corrupta (reparada el 2026-12-11). **Ninguna historia está *Terminada***: el repositorio no tiene `.github/workflows` (el CI nunca corrió en GitHub) y falta la revisión del PO.

Leyenda: ✅ implementado y verificado localmente · 🟡 parcial · ❌ no implementado.

## Estado por requisito

| RF | Tema | Estado | Evidencia / lo que falta |
|---|---|---|---|
| RF-01 | Organizaciones | 🟡 | Falta el efecto operativo de inactivar (D-16) y la pantalla de planes/módulos (HU-011) |
| RF-02 | Tipo de organización | 🟡 | Plantillas de categorías sí; sin pantalla de tipos (HU-010) |
| RF-03/04/05 | Sedes, áreas y responsables, puntos de acceso | ✅ | [[Sedes]], [[Puntos de acceso]]. Falta inactivar sede con personas dentro; efecto de «autorizador» (D-56) |
| RF-06 | Usuarios, roles y permisos | 🟡 | Alta, edición y estado de usuarios; matriz por módulo. **Falta:** alcance por sede/punto en la UI (HU-018), invitación por correo (HU-016), roles configurables con catálogo de permisos (HU-017), acceso de soporte auditado (sin HU) |
| RF-07/08 | Personas y tipos | ✅ | [[Personas]]; clave provisional D-09 |
| RF-09/10/20 | Autorizaciones, modalidades, trazabilidad | 🟡 | ADR-029. Abiertas D-04, D-05, D-06, D-18/D-42 |
| RF-11 | Visita ocasional | 🟡 | La decisión por responsable depende de D-04/D-56 |
| RF-12 | Preautorización e invitación | ✅ | [[Preautorizaciones e invitaciones]] (2026-12-07); falta recorrido manual |
| RF-13/14 | Entrada y salida | ✅ | CA-09..CA-13. Regularización (HU-035) bloqueada por D-08 |
| RF-15 | QR | 🟡 | Antes ❌. QR firmado en correo ([[ADR-031 Correo de acceso con QR firmado y outbox]]), `validar-qr`, carnet público y lector en Registro. Falta rotación/invalidación explícita (HU-030) y evaluar lectores (D-13) |
| RF-16/17 | Vehículos y dispositivos | ✅ núcleo | ADR-026/030/035. Pendientes D-10, D-54 y reporte por objeto |
| RF-18 | Historial | 🟡 | Historial general con PDF. **Falta historial por persona** (HU-038) y bandeja del autorizador (HU-039) |
| RF-19 | Presencia | 🟡 | Sondeo 30–60 s; **sin SignalR** (ADR-011, HU-037); sin indicador de conexión |
| RF-21 | Alertas | ✅ | Antes ❌. [[ADR-038 Motor centralizado de alertas y notificaciones]]. Umbrales sin valor por defecto (D-19, D-91): no disparan hasta definirlos |
| RF-22 | Correo | ✅ | Antes ❌. Outbox, reintentos y plantillas por organización. Correo apagado por defecto (D-84); proveedor de producción D-30 |
| RF-23 | Dashboard | ✅ *(2026-12-11, [[Dashboard]])* · antes 🟡 | 4 indicadores. **Defecto vigente:** `DashboardController` filtra `Estado == "Activa"`, estado que no existe en ADR-029 ⇒ «Autorizaciones activas» probablemente en 0. Faltan pendientes/rechazadas, por vencer, sin salida y franjas (HU-044) |
| RF-24 | Reportes Excel/PDF | ✅ | Antes ❌. [[Reportes]], [[ADR-039 Reportes de Gestión generados en el servidor]]. Pendiente D-95..D-98 |
| RF-25 | Auditoría | 🟡 | Append-only y reporte «Auditoría»; **sin pantalla de consulta para el auditor** (HU-046) y sin auditar los 403 (HU-008) |
| RF-26 | Configuración sectorial | 🟡 | Categorías y plantillas. Faltan vocabulario (HU-012), plantillas completas (HU-051), contratistas (D-11) y pantalla de configuración de accesos |

## Avance por fase

| Fase | Estado |
|---|---|
| F0 | Construida; HU-001..004/006 en revisión. Faltan CI en GitHub, E2E (Playwright), RLS (D-22), MFA y D-21 |
| F1 | Casi completa. Faltan HU-009..012, HU-016, HU-017, HU-018 |
| F2 | RF-09/10/12/15 en gran parte. Pendientes D-04/D-05/D-06 y rotación de QR |
| F3 | Entrada/salida hechas. Faltan HU-035, HU-036 (sede operativa visible), HU-037, HU-038, HU-039 |
| F4 | RF-21, 22 y 24 hechos. Faltan HU-044 y HU-046. **MVP F0–F4 ≈ 85 % construido** |
| F5 | Adelantada; núcleo hecho |
| F6 | No iniciada (HU-051, HU-052 bloqueada por D-11) |
| F7 | No iniciada (HU-053..056) |

## CA del MVP sin evidencia suficiente
CA-14 (reconexión), CA-18 (dashboard completo), CA-21 (E2E móvil/tablet), CA-22 (restauración), CA-19 (falta recorrido manual del aislamiento de exportaciones). CA-08, CA-16 y CA-17 quedaron cubiertos por pruebas automáticas, pendientes de recorrido manual.

## Orden sugerido (Propuesta)
1. **Higiene:** crear el workflow de CI y correrlo; commitear el trabajo acumulado; corregir el filtro `"Activa"` del dashboard; mantener tablero y plan al día.
2. **Cerrar MVP:** HU-044, HU-046 (+ auditar 403), HU-018 y HU-016, HU-038 y HU-039, pantalla de configuración de accesos.
3. **Tiempo real:** HU-037 con SignalR, o ADR que fije el sondeo y ajuste CA-14.
4. **Decisiones del PO:** D-02, D-04, D-05, D-06, D-19/D-91, D-12/D-30, D-08, D-10.
5. **Después:** HU-017, HU-009..012, rotación de QR, F6 y F7 (respaldo, carga p95, endurecimiento, Ley 1581/D-55, piloto).

## Historias por redactar
Acceso de soporte auditado del superadmin (§5.2.6); métricas de §4.2; sede operativa visible (§9.2); indicador de conexión (§7.2); aviso de privacidad (D-55); configuración de accesos.

> [!note] Alcance de la verificación
> Revisión documental y comprobaciones puntuales de código. No se ejecutaron pruebas ni se abrió la aplicación.
