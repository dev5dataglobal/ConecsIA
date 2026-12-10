---
tipo: adr
estado: implementado
fuentes: [PRD v0.1, solicitud del usuario 2026-12-07]
relacionados: [RF-21, RF-22, CA-09, CA-16, CA-17, ADR-011, ADR-012, ADR-014, ADR-023, ADR-024, ADR-031, ADR-037, D-12, D-84, D-85, D-86, D-87, D-88, D-89, D-90, D-91, D-92, D-93]
actualizado: 2026-12-07
tags: [conecsia, adr, alertas, notificaciones, correo]
---

# ADR-038 Motor centralizado de alertas y notificaciones

> [!note] Estado
> **Implementado 2026-12-07** en la rama `feature/alertas-notificaciones` (Propuesta del agente sobre la solicitud del usuario «Módulo centralizado de Alertas y Notificaciones – RF-21 y RF-22»). Módulo: [[Alertas y notificaciones]]. Análisis previo: [[Arquitectura de alertas y notificaciones - propuesta]]. Reglas abiertas: D-84..D-93 en [[Decisiones pendientes]].

## Contexto
RF-21 (alertas) y RF-22 (correo) no tenían implementación: existían tablas esbozadas sin escritores (`alerta`, `alerta_transicion`, `notificacion`, `notificacion_destinatario`, `plantilla_notificacion`) y la campana del shell era un estado vacío. El correo transaccional ya funcionaba con outbox durable ([[ADR-031 Correo de acceso con QR firmado y outbox]]) y RF-12 ([[ADR-037 Preautorizaciones e invitaciones]]) enviaba sus propios avisos. La solicitud exige un **único motor** que reciba eventos de todos los módulos, decida canales y destinatarios por configuración de cada organización y conserve la trazabilidad completa, sin que los módulos implementen notificaciones propias.

## Decisión
1. **Publicación única.** Los módulos solo llaman `PublicadorEventos.PublicarAsync(EventoNegocio)` con el código del evento, una **clave de deduplicación** y referencias al registro original (sede, autorización, persona, visita, movimiento, entidad e id). Una sola sentencia SQL inserta `evento_notificacion` y su mensaje `notificaciones.evento` en el `outbox` existente con `ON CONFLICT DO NOTHING` sobre `(organización, código, clave)`: dentro de la transacción del módulo ambos son atómicos con el hecho y una repetición no aborta la operación ni duplica el evento.
2. **Procesamiento desacoplado** en el mismo `ProcesadorOutbox` (despacho por tipo, `FOR UPDATE SKIP LOCKED`, backoff). `MotorNotificaciones.ProcesarEventoAsync`, en una transacción y con la fila del evento bloqueada: lee catálogo + configuración de la organización → si el evento o los canales están desactivados lo deja *Omitido* → carga el contexto real desde las tablas originales → resuelve destinatarios → crea la **alerta** (una por evento, clave única) con su transición inicial → crea **notificaciones** por usuario (con agrupación) → crea **envíos de correo** por usuario, cada uno con su mensaje `notificaciones.correo` → deja el evento *Procesado* y audita. Un evento ya procesado se salta.
3. **Catálogo global extensible** (`evento_catalogo`, 26 eventos iniciales en 4 categorías: Autorizaciones, Visitas, Objetos, Seguridad): código estable, prioridad, si es **obligatorio** (la alerta interna no se puede apagar), canales por defecto, reglas de destinatarios por defecto (JSON), variables disponibles, asunto y cuerpo predeterminados, si requiere umbral y si admite recordatorios. Agregar un evento = una fila + su `PublicarAsync`; el motor no cambia (CA-13).
4. **Configuración por organización** (`evento_configuracion`, PK organización+evento, versión optimista): activo, alerta interna, correo, prioridad, reglas, umbral/anticipación, frecuencia y máximo de recordatorios, ventana de agrupación y plantilla. Sin fila rige el catálogo. **El correo nace desactivado** en todos los eventos (D-84).
5. **Destinatarios dinámicos sin perfiles quemados** (`ReglasDestinatarios`): unión de (a) usuarios cuyos roles activos conceden **todas** las acciones de módulo pedidas (AND) y cuya membresía tiene la sede del evento en su alcance (sin sedes asignadas = todas), (b) responsable/anfitrión del registro, (c) quien creó la solicitud, (d) responsables designados del destino, (e) responsable de la sede y (f) usuarios adicionales (validados como miembros activos). Siempre se excluye al actor y a usuarios inactivos o de otra organización (D-90).
6. **Alerta ≠ lectura.** `alerta` lleva el estado compartido **Nueva → Revisada → Cerrada** (también Nueva → Cerrada; Cerrada es terminal) con `alerta_transicion` inmutable; `notificacion` lleva la lectura propia de cada usuario. Que uno lea no cambia la visibilidad ni la lectura de los demás, ni el estado de la alerta; cerrar la alerta no gestiona el registro operativo (D-89).
7. **Agrupación sin perder trazabilidad.** Con ventana configurada, un evento del mismo tipo y sede para el mismo usuario se suma a su notificación no leída reciente (`conteo`) y a su correo aún no enviado (bloqueado con `FOR UPDATE`; el correo sale al terminar la ventana). Cada evento queda en `notificacion_evento` (único por evento·canal·usuario·secuencia): **no hay comunicaciones duplicadas por evento y canal** (CA-11) y cada evento se puede abrir individualmente.
8. **Recordatorios** (solo eventos «por gestionar»): `ProgramadorNotificaciones` crea el recordatorio n (secuencia n) mientras el registro siga sin gestionar y no se supere el máximo; si ya se gestionó, se detienen. Al enviar un correo, los eventos ya gestionados se excluyen y, si no queda ninguno, el envío queda *Omitido*.
9. **Eventos por tiempo** en el mismo programador (candado consultivo + claves de deduplicación): autorización próxima a vencer (anticipación), vencida (hasta 2 días después), permanencia prolongada (umbral) y visitante sin salida (margen tras el horario, D-87). **Sin umbral configurado no se generan** (D-12).
10. **Plantillas por organización y evento** con versiones inmutables (`plantilla_notificacion_version`). El contenido usa variables `{{nombre}}` de una **lista cerrada** (nunca código de plantilla): se valida que existan, que estén disponibles para el evento y que las sensibles (identificación) no vayan en el asunto. Crear o editar el contenido deja la plantilla **inactiva** hasta revisar la vista previa de esa versión; el envío guarda plantilla y versión aplicadas (0 = predeterminada). Una variable obligatoria sin valor al enviar ⇒ *Omitido* por información incompleta (D-92). El correo usa la marca de la sede (ADR-032) y un enlace autenticado `…/alertas?alerta={id}` sin datos personales.
11. **Estados del correo**: Pendiente → En proceso (toma condicional) → Enviado | Reintentando → … → Error (agotó intentos) | Omitido. Cada intento queda en `envio_correo_intento` con la **respuesta del proveedor** (SMTP devuelve la línea 250). Reintento controlado manual solo desde Error, sobre el **mismo** envío (no crea otro).
12. **Inmutabilidad en base de datos**: triggers con la función existente `impedir_modificacion_historial()` sobre `alerta_transicion`, `plantilla_notificacion_version`, `envio_correo_intento` y `notificacion_evento` (además de `auditoria`, ya protegida). Cada cambio de configuración, plantilla, estado de alerta, lectura y reintento se audita con valores anterior/nuevo.
13. **Persistencia**: EF Core + SQL parametrizado, igual que el resto del repositorio; **no se crearon procedimientos almacenados** porque el proyecto no los usa (la solicitud pedía seguir el estándar existente). La lógica de BD propia del motor son las restricciones CHECK, índices únicos, FKs compuestas con la organización y los triggers (D-85).

## Integración con los módulos
| Origen | Evento(s) | Clave |
|---|---|---|
| Crear registro (Control de accesos) | `autorizacion.solicitada` / `visita.pendiente_autorizacion` (o `*.aprobada` si la categoría aprueba sola); `invitacion.creada`; `vehiculo/dispositivo.solicitado` de los objetos pendientes | id del registro u objeto |
| Aprobar / rechazar / revocar registro | `autorizacion.*` o `visita.*` (D-88); `autorizacion.revocada` | id del registro |
| Solicitar / decidir vehículo o dispositivo | `vehiculo.*`, `dispositivo.*`, `objeto.revocado` | id de la solicitud |
| Entrada denegada | `seguridad.acceso_revocado`, `seguridad.qr_reutilizado`, `ingreso.sin_autorizacion`, `ingreso.fuera_horario` | registro + ventana de 10 min |
| Entrada fuera de horario en modo «Alertar» | `ingreso.fuera_horario` | registro + ventana |
| Escaneo de QR | activo de una visita → `visita.llegada` (1 por día); inactivo → evento de seguridad según el motivo | registro + día / ventana |
| Entrada / salida de una visita | `visita.ingreso` / `visita.finalizada` | id de la visita |
| Programador | `autorizacion.proxima_vencer`, `autorizacion.vencida`, `permanencia.prolongada`, `visita.sin_salida` | registro+fecha fin / permanencia |

## Consecuencias
- Las operaciones principales nunca esperan al correo: una falla del proveedor deja el envío en Reintentando/Error sin revertir nada (CA-12, CA-17).
- Los correos RF-12 al visitante (invitación, QR) y sus avisos al equipo siguen en `notificacion_acceso` (canal de entrega de credenciales). Activar el correo del motor en `visita.rechazada` o `autorizacion.revocada` puede duplicar el aviso al responsable cuando hay invitación (D-86).
- Sin tiempo real: la campana consulta cada 30 s ([[ADR-011 Tiempo real con SignalR]] sigue en Propuesta, D-93).
- Las tablas esbozadas cambiaron de significado; la migración se detiene si alguna tuviera filas (no se borran datos en silencio). `notificacion_destinatario` se eliminó (sin uso).

## Alternativas descartadas
- Lógica de notificación en cada controlador: duplicaba reglas y no permitía configurarlas por organización.
- Generar alertas de forma síncrona en la transacción del módulo: acoplaba la operación a la resolución de destinatarios y a la configuración.
- Plantillas Scriban editables por la organización: permitirían ejecutar lógica de plantilla con datos de otros eventos; se usa sustitución de variables de lista cerrada.
- Destinatarios por nombre de perfil («Autorizador»): prohibido por las reglas del proyecto; se usan permisos efectivos + alcance.
