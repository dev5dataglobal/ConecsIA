---
tipo: adr
estado: implementado
area: dominio
origen: solicitud del usuario 2026-12-02 (módulos Vehículos y Dispositivos)
fuentes: [PRD v0.1]
relacionados: [RF-16, RF-17, HU-047, HU-049, ADR-026, ADR-029, ADR-030, ADR-014, D-31, D-32, D-33, D-63, D-73, D-74, D-75, D-76]
actualizado: 2026-12-02
tags: [conecsia, adr, vehiculos, equipos, autorizaciones]
---

# ADR-035 Gestión de solicitudes de vehículos y dispositivos desde sus módulos

> [!info] Estado: **Implementado 2026-12-02** a pedido del usuario. Los detalles de diseño (permisos, reenvío, «estado actual») son **Propuesta del agente**, por revisar (D-73..D-76).

## Contexto
- **Base:** [[ADR-026 Autorización de ingreso de vehículos y dispositivos]] (ciclo propio Pendiente → Aprobada | Rechazada; Aprobada → Revocada; historial inmutable) y [[ADR-029 Registro de acceso unificado]] (los objetos se solicitan dentro del registro de acceso de la persona, `/api/accesos/{id}/objetos/...`).
- **Solicitud 2026-12-02:** módulos **Vehículos** y **Dispositivos** con filtros, tabla, solicitar / aprobar / rechazar / revocar / reenviar, historial completo, y sincronización bidireccional con [[Control de accesos]] **sin flujos independientes ni duplicados**.

## Decisión (implementada)

| Aspecto | Implementado |
|---|---|
| Fuente única | No hay tabla ni flujo nuevos: una solicitud es una fila de `autorizacion_objeto` dentro de un registro de acceso (`autorizacion`). Dos métodos privados de `AccesosController` — `SolicitarObjetoAsync` y `DecidirObjetoAsync` — son el **único** camino para crear o decidir; los usan los endpoints de Control de accesos y los de los módulos |
| Endpoints de módulo | `AccesosController.GestionObjetos.cs`: `GET /api/vehiculos`, `GET /api/vehiculos/{id}/personas/{idPersona}/solicitudes`, `…/registros-disponibles`, `POST …/solicitudes`, `POST /api/vehiculos/solicitudes/{id}/aprobar\|rechazar\|revocar\|reenviar`; equivalentes en `/api/dispositivos` (sin persona en la ruta: el dispositivo tiene un responsable) |
| Estado de la tabla | El de la **solicitud más reciente** del objeto con esa persona en el alcance del usuario, o `SinSolicitud`. `Vencida` (aprobada con periodo terminado en la fecha local de la sede) se calcula, no se persiste ([[ADR-009 Ciclos de estado separados y vigencia calculada]]) |
| Reenvío | Solo de una solicitud **Revocada**: crea una nueva **Pendiente** (no habilita el acceso) con `id_autorizacion_objeto_anterior` → la revocada, que no se modifica. Transición inicial con nota «Reenvío de la solicitud revocada #N»; auditoría `Reenviar` con valor anterior y nuevo |
| Duplicados | Bloqueo consultivo por persona (misma clave que crear un registro) + índice único parcial `ux_autorizacion_objeto_activa_por_registro (id_organizacion, id_autorizacion, tipo_objeto, COALESCE(id_vehiculo, id_dispositivo)) WHERE estado IN ('Pendiente','Aprobada')` + índice único parcial sobre `id_autorizacion_objeto_anterior` (una revocada se reenvía una sola vez). Cuatro solicitudes simultáneas desde ambos módulos ⇒ una 201 y tres 409 (verificado) |
| Decisiones concurrentes | `xmin` como token (sin cambios): tres decisiones simultáneas desde ambos módulos ⇒ una 200 y una sola transición (verificado) |
| Registro de destino | La solicitud exige un registro **Pendiente o Aprobado, no vencido, con cupo, de la misma persona**, en el alcance y cuya categoría admita el tipo de objeto. Sin registro activo la UI ofrece crearlo en Control de accesos (`/control-accesos?persona=ID`) |
| Encargado | El anfitrión (`id_membresia_responsable`) del registro: se muestra en la solicitud y en el aviso de envío. **No se envía notificación** (D-74) |
| Sincronización en la UI | Las consultas del módulo cuelgan de la clave `['accesos', 'gestion-objetos', …]`: toda acción en Control de accesos o en el módulo invalida `['accesos']` y refresca ambas vistas; la tabla además se refresca cada 30 s (otros usuarios). El detalle de Control de accesos muestra «Reenvío de la solicitud revocada #N» |
| Registrar / editar objetos | Se reutilizan los formularios y endpoints de [[Personas]] (`VehiculosPersona`, `DispositivosPersona`): Personas·Editar + Vehículos/Dispositivos·Añadir o ·Editar. Sin endpoints nuevos de escritura de objetos |

## Permisos (Propuesta, D-73)

| Operación | Exige (módulos parametrizados en `modulos_permisos`; ningún perfil quemado) |
|---|---|
| Consultar tabla e historial | Vehículos/Dispositivos · Consultar |
| Ver registros disponibles, solicitar, reenviar | Vehículos/Dispositivos · Añadir |
| Aprobar, rechazar, revocar | Autorizaciones · Editar **y** cualquier acción del módulo del objeto (igual que en Control de accesos) |
| Registrar / editar el objeto | Personas · Editar **y** Vehículos/Dispositivos · Añadir / Editar (sin cambios) |

> [!warning] Cambio de comportamiento en Control de accesos
> Al unificar el núcleo, `POST /api/accesos/{id}/objetos` ahora también rechaza (409) agregar un objeto a un registro **vencido** y está serializado por persona con el índice único. Antes solo comprobaba el estado. Registrado como Propuesta en D-76.

## Consecuencias
- Cualquier regla nueva sobre objetos (p. ej. D-33, D-63) se implementa una vez en el núcleo y aplica a las tres pantallas.
- La migración `20261203001520_GestionVehiculosDispositivos` se **detiene con un mensaje explícito** si ya existen dos solicitudes activas del mismo objeto en el mismo registro (no se corrige historial en silencio).
- `app_modulos.ruta` de `vehiculos` y `dispositivos` pasa a `/vehiculos` y `/dispositivos` (antes «Pronto»).

## Pendientes
[[Decisiones pendientes|D-73]] (matriz de permisos con acciones propias), [[Decisiones pendientes|D-74]] (notificar al encargado), [[Decisiones pendientes|D-75]] (reenvío de rechazadas), [[Decisiones pendientes|D-76]] (registro vencido y «estado actual» con varios registros), además de D-31, D-32, D-33.
