---
tipo: consulta
estado: implementado
fuentes: [PRD v0.1, solicitud del usuario 2026-12-07, repositorio]
relacionados: [RF-21, RF-22, ADR-038, ADR-031, ADR-037, ADR-023, D-12]
actualizado: 2026-12-07
tags: [conecsia, consulta, alertas, notificaciones]
---

# Arquitectura de alertas y notificaciones - propuesta

Análisis previo (paso 13 de la solicitud) presentado al usuario el 2026-12-07 antes de implementar; resultado en [[ADR-038 Motor centralizado de alertas y notificaciones]] y [[Alertas y notificaciones]].

## Lo que había (revisión del repositorio)
| Pregunta de la solicitud | Hallazgo |
|---|---|
| 1. Módulo de alertas RF-21 | No implementado. Tablas esbozadas `alerta`, `alerta_transicion` sin escritores; el dashboard solo contaba `alerta`. Módulo de permisos `alertas` existente (sin pantalla, «Pronto»). Campana del shell con estado vacío. |
| 2. Envío de correos | `IEnviadorCorreo` (MailKit/SMTP, sección `Correo`), outbox durable (`outbox` + `ProcesadorOutbox`, `SKIP LOCKED`, backoff, arriendo), plantillas Scriban embebidas, `notificacion_acceso` para QR, invitaciones y avisos RF-12, cola en memoria para recuperación de contraseña. |
| 3. Configuración de correo por organización | Marca general y por sede ([[ADR-032 Marca por sede con herencia campo a campo]]): nombre de remitente, correo remitente, colores, logo, pie; parámetro «avisos de cambios». Credenciales SMTP solo en configuración del entorno. |
| 4. Permisos | Módulo + acción (Consultar/Añadir/Editar) por rol en `modulos_permisos`, unión de roles activos; alcance por sedes de la membresía; responsables por área (`area_responsable`) y responsable de sede (`sede.id_membresia_responsable`). |
| 5. Eventos de los módulos | Crear/decidir registro, solicitar/decidir objetos, entrada (confirmada, denegada, fuera de horario en modo «Alertar»), salida, escaneo de QR, invitaciones RF-12. Los eventos por tiempo no existían. |
| 6. Auditoría | Tabla `auditoria` inmutable (trigger `impedir_modificacion_historial`), transiciones inmutables por entidad. |
| Procedimientos almacenados | No se usan en el proyecto (EF Core + SQL parametrizado); solo la función del trigger de historial. |

## Propuesta presentada
- Publicador único → `evento_notificacion` + outbox en la misma transacción, idempotente.
- Motor en segundo plano: catálogo + configuración → destinatarios por reglas → alerta + bandeja + correos.
- Programador para eventos por tiempo y recordatorios.
- Tablas: catálogo, configuración, evento, alerta (+transición), notificación por usuario, vínculo entrega↔evento, envío (+intentos), plantilla (+versiones).
- Decisiones propias del agente registradas como D-84..D-93.
