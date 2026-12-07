---
tipo: adr
estado: implementado
fuentes: [PRD v0.1, solicitud del usuario 2026-12-07]
relacionados: [RF-12, RF-15, CA-08, CA-11, ADR-009, ADR-010, ADR-012, ADR-029, ADR-031, D-77, D-78, D-79, D-80, D-81, D-82, D-83]
actualizado: 2026-12-07
tags: [conecsia, adr, control-accesos, invitaciones]
---

# ADR-037 Preautorizaciones e invitaciones

> [!note] Estado
> **Implementado 2026-12-07** (Propuesta del agente sobre la solicitud del usuario «Desarrollo RF-12»). Módulo: [[Preautorizaciones e invitaciones]]. Reglas abiertas: D-77..D-83 en [[Decisiones pendientes]].

## Contexto
RF-12 pide que, cuando el tipo de acceso sea **Visita**, el sistema invite al visitante, que este acepte, rechace o reporte datos incorrectos sin cuenta, y que el ingreso solo se permita con la invitación aceptada. El control de accesos ya tenía un único registro de acceso (`autorizacion`, [[ADR-029 Registro de acceso unificado]]), correo con outbox y QR firmado ([[ADR-031 Correo de acceso con QR firmado y outbox]]). La solicitud exige no crear un módulo aparte ni duplicar personas, correo o validación.

## Decisión
1. **La invitación es una capa del registro de acceso**, no un registro nuevo: tabla `invitacion_acceso` (una por `autorizacion`) con su propio ciclo de estados. La autorización conserva su decisión (Pendiente/Aprobada/…) y su vigencia derivada; la invitación agrega la confirmación del visitante (ciclos separados, [[ADR-009 Ciclos de estado separados y vigencia calculada]]).
2. **«Visita» = categoría con `exige_invitacion`.** Bandera configurable por categoría (`categoria_acceso` y `plantilla_categoria_acceso`); la migración la activa en las categorías de código `VISITANTE`. Sin texto quemado: otra organización puede activarla en «Invitado» o desactivarla. Las categorías sin la bandera funcionan exactamente igual que antes.
3. **Estados persistidos y centralizados** en `ReglasInvitacion` (tabla de transiciones): Pendiente de envío → Pendiente de confirmación → Aceptada | Rechazada | Con inconsistencias → En corrección → Pendiente de confirmación…; Aceptada → Ingreso registrado; cualquiera sin terminar → Cancelada o Vencida. Cada cambio deja fila en `invitacion_acceso_transicion` (actor Usuario, Visitante o Sistema) y auditoría.
4. **Vencida** se deriva en cada lectura (mismo cálculo de vigencia de la sede) y se **persiste** la próxima vez que algo toca la invitación (vista pública, detalle, reenvío, corrección, resumen o filtro). No hay proceso de fondo (D-78).
5. **Enlace con token opaco** de 256 bits (`TokensSeguros`), solo su hash SHA-256 en BD (índice único), con vencimiento al final del último día de la visita (hora de la sede). Se **rota** en cada envío con enlace y se **anula** al reenviar, corregir, cancelar o vencer: un enlace anterior deja de funcionar de inmediato. La URL no lleva identificadores internos (`/acceso/invitacion/{token}`, bajo `/acceso/` para heredar `no-referrer` y `no-store` en nginx).
6. **El QR sigue siendo el de ADR-031** y solo sale cuando la invitación está **Aceptada y el acceso aprobado**: la aceptación lo encola si el acceso ya está aprobado; si no, lo encola la aprobación. El carnet y la validación del QR devuelven **INACTIVO · InvitacionNoConfirmada** si la invitación deja de estar aceptada. La invitación no lleva QR propio (D-80).
7. **Entrada:** `POST /api/accesos/{id}/entrada` agrega a los bloqueos el motivo de la invitación (pendiente, rechazada, con inconsistencias, vencida o cancelada bloquean siempre; quedan como intento Denegado). La primera entrada confirmada pasa la invitación a Ingreso registrado en la misma transacción.
8. **Respuestas del visitante idempotentes y seguras:** cada respuesta bloquea la fila (`FOR UPDATE`) y exige *Pendiente de confirmación*; `version` es token de concurrencia. Una respuesta repetida o simultánea responde 409 sin cambios. Límite por IP (20/min) y respuesta genérica 404 para token inexistente, rotado o vencido.
9. **Correos por el mismo outbox** (`notificacion_acceso` + `outbox`, con nueva columna `rol_destinatario`): al visitante (invitación, reenvío, corregida, cancelada) y al responsable + quien registró (aceptada, rechazada, inconsistencia; cancelada solo al responsable). Plantilla única `Invitacion.html/txt.scriban` con la marca de la sede. El token del enlace se emite al enviar y solo queda guardado si el correo salió.
10. **Inconsistencias y correcciones nunca se borran:** `invitacion_inconsistencia` guarda campo, valor que vio el visitante y su dato sugerido; al corregir quedan *Resueltas* con la corrección que las atendió. `invitacion_correccion` guarda los valores anteriores (foto `datos_enviados` del último envío) y los nuevos. Nombre e identificación se corrigen en [[Personas]] (no se duplica su validación); la corrección los compara por huella.
11. **Persistencia con EF Core** como el resto del proyecto (no hay procedimientos almacenados en el repositorio): la regla de la solicitud de «mantener procedimientos si existen» no aplica.

## Consecuencias
- El registro de acceso y la invitación pueden divergir a propósito: un acceso aprobado con invitación pendiente **no** habilita el ingreso; una invitación aceptada con acceso pendiente tampoco.
- Rechazar, revocar o cancelar el registro cancela la invitación y avisa; aprobar un registro cuya invitación fue rechazada responde 409.
- Corregir fecha, horario, sede o destino de un acceso ya aprobado exige además Autorizaciones·Editar (igual que cambiar su horario).
- La tabla heredada `invitacion_envio` (scaffold sin uso) no se reutiliza ni se borra.

## Alternativas descartadas
- Tabla `preautorizacion` independiente: duplicaba vigencia, cupo, consumo atómico, permisos y auditoría del registro de acceso.
- Estado de invitación dentro de `autorizacion.estado`: mezclaba la decisión de la organización con la respuesta del visitante y rompía «Aprobada ≠ vigente».
- Reutilizar el token QR firmado como enlace: su carga expone `accessId` y `tenantId` (firmados, no cifrados).
- Proceso de fondo para vencer invitaciones: innecesario con vencimiento derivado y persistencia en lectura.
