---
tipo: modulo
estado: implementado
fuentes: [PRD v0.1, solicitud del usuario 2026-12-07]
relacionados: [RF-21, RF-22, CA-09, CA-16, CA-17, ADR-038, HU-040, HU-041, HU-042, HU-043, D-12, D-84, D-85, D-86, D-87, D-88, D-89, D-90, D-91, D-92, D-93]
actualizado: 2026-12-11
tags: [conecsia, modulo, alertas, notificaciones, correo]
---

# Alertas y notificaciones

Motor centralizado de eventos, alertas internas y correos (RF-21/RF-22). Decisión: [[ADR-038 Motor centralizado de alertas y notificaciones]]. Historias: HU-040..041 en [[EP-12 Alertas]] y HU-042..043 en [[EP-13 Correo]]. **Implementado y verificado por pruebas de integración el 2026-12-07; sin recorrido manual en navegador.**

## Piezas
| Pieza | Dónde | Qué hace |
|---|---|---|
| Publicador | `Services/Notificaciones/PublicadorEventos.cs` | Único punto de entrada de los módulos: evento + outbox en una sentencia, idempotente |
| Motor | `MotorNotificaciones.cs` | Configuración efectiva, destinatarios, alerta, notificaciones, correos, recordatorios |
| Contexto | `ContextoEventos.cs` | Lee los datos reales del registro (persona, sede, destino, responsable, objeto, punto) y describe el evento |
| Envío | `EnvioNotificacionesService.cs` | Toma condicional del envío, plantilla + versión, agrupado, intentos, respuesta del proveedor |
| Programador | `ProgramadorNotificaciones.cs` | Vencimientos, permanencia prolongada, sin salida y recordatorios (sección `Notificaciones` de configuración) |
| Reglas | `ReglasNotificacion.cs` | Códigos de evento, estados, reglas de destinatarios, variables y validación de plantillas |
| API | `NotificacionesController` (`/api/notificaciones`), `AlertasController` (`/api/alertas`), `ConfiguracionNotificacionesController` (`/api/notificaciones/configuracion`) | Bandeja propia, alertas, configuración, plantillas, envíos e historial |
| Frontend | campana `CentroNotificaciones`, página `/alertas`, Administración › «Alertas y notificaciones» | Centro de notificaciones, bandeja con detalle y ciclo, configuración simplificada (2026-12-10): ver «Experiencia de configuración» |

## Experiencia de configuración (vigente desde 2026-12-10, segunda iteración)
Solicitud del usuario «Ajustes funcionales – Módulo de Alertas y Notificaciones». **Implementado y verificado por pruebas; sin recorrido en navegador.**

**Lista por categoría y paginada.** «Qué se notifica» consulta `GET /api/notificaciones/configuracion/eventos/pagina?categoria=&pagina=&tamano=7`: el servidor filtra por categoría y devuelve solo la página pedida (7), el total y el conteo `porCategoria` (contadores de los filtros). «Todas» también pagina de a 7, con encabezados de categoría dentro de la página. Cambiar de categoría vuelve a la página 1; «Anterior/Siguiente» se deshabilitan en los extremos. `GET …/eventos` (lista completa) se conserva para el historial y compatibilidad.

**Tabla.** Situación · Quién la recibe · **Activa** · **Aviso en la app** · **Correo** (tres interruptores independientes; los obligatorios no se pueden apagar) · Configurar. Cada interruptor guarda la configuración vigente con solo ese cambio.

**Modal «Configurar» en dos secciones** (pestañas internas):
1. *Configuración de la notificación*: ficha de solo lectura (situación, categoría, descripción), notificación activa, aviso en la app, correo, prioridad, tiempo (cuando aplica, en minutos/horas/días), destinatarios, personas específicas y «Reglas adicionales» (permisos, recordatorios, agrupación).
2. *Plantilla del correo electrónico*: **solo disponible con el correo activo**. Asunto, mensaje, datos insertables del evento, vista previa en vivo y «Volver al texto estándar».

Un único **Guardar**: si el texto de la plantilla cambió, crea o versiona la plantilla de la notificación → la revisa en el servidor (vista previa de la versión guardada) → la activa → guarda la configuración con `idPlantilla` asociado. Sin cambios en la plantilla, solo se guarda la configuración. Con el correo apagado no se exige ni se toca plantilla. Si la vista previa tiene errores, no se puede guardar.

**Sin textos fijos en el frontend.** El texto de partida es el **texto estándar del catálogo** (`asuntoDefecto`/`cuerpoDefecto`, ahora expuestos en `EventoCatalogoDto`). Los nombres legibles y grupos de las variables vienen del catálogo de variables del backend (`VariablePlantilla.Etiqueta/Grupo`). Las variables ofrecidas son solo las del evento; el backend sigue validándolas.

**Textos estándar por evento** (migración `20261210194526_TextosEstandarNotificaciones`, solo datos del catálogo global): reemplazan el texto genérico idéntico de los 26 eventos. Usan únicamente variables que **siempre tienen valor** (`organizacion`, `evento`, `descripcion`, `fecha_evento`, `hora_evento`…) u **opcionales** (muestran «No aplica»), para que ningún correo quede *Omitido* por falta de datos (D-92). Lo garantiza una prueba de backend.

> [!note] Regla de ADR-038 preservada
> Una plantilla solo se activa después de revisar la versión guardada (`POST …/plantillas/{id}/vista-previa`); el backend sigue rechazando activar sin revisión (409).

> [!warning] Plantillas no asociadas
> La pestaña independiente «Plantillas de correo» se retiró. Las plantillas creadas antes desde esa pestaña que **no** estén asociadas a ninguna notificación siguen en la base pero ya no se administran desde la interfaz. Las asociadas se editan desde su notificación.

> [!todo] Pendiente D-94
> La solicitud menciona «registrar una nueva notificación» y configurar nombre, descripción y categoría. Hoy el catálogo es global y cada situación la emite el código; ver [[Decisiones pendientes]] D-94. Se muestran como datos de solo lectura.

## Detalle de alerta (modal, rediseño 2026-12-11)
Según maqueta del usuario: icono de cabecera con el color de la prioridad (Alta ámbar, Crítica rojo, Baja gris), «Alerta #n · categoría» en píldora, título grande; descripción con la frase final «Etiqueta: valor» (p. ej. «Motivo del cierre: …») como etiqueta destacada; ficha en cuadrícula con iconos (estado, prioridad, generada, sede y área en dos líneas, registro relacionado, originado por); botón «Abrir el registro para gestionarlo»; seguimiento como línea de tiempo con el actor en etiqueta; pie con «Cerrar ventana» a la izquierda y las acciones con icono a la derecha. Solo cambia la presentación: las transiciones y permisos siguen en el servidor. `Dialogo` admite ahora `className`, `tono` y un `eyebrow` con contenido.

## Modelo de datos (migración `AlertasNotificacionesCentralizadas`)
| Tabla | Rol |
|---|---|
| `evento_catalogo` | Catálogo global (26 eventos) con valores por defecto |
| `evento_configuracion` | Configuración por organización y evento |
| `evento_notificacion` | Cada hecho publicado (único por organización+código+clave) con estado de procesamiento y resultado |
| `alerta` / `alerta_transicion` | Alerta por evento y su seguimiento inmutable |
| `notificacion` | Bandeja por usuario (lectura propia, conteo si agrupa) |
| `notificacion_evento` | Vínculo entrega↔evento (único por evento·canal·usuario·secuencia; inmutable) |
| `envio_correo` / `envio_correo_intento` | Correo por destinatario y sus intentos (inmutables) |
| `plantilla_notificacion` / `plantilla_notificacion_version` | Plantilla por organización/evento y sus versiones (inmutables) |
| `outbox` (existente) | Cola durable: `notificaciones.evento` y `notificaciones.correo` |

## Permisos (Propuesta)
- **Centro de notificaciones**: cualquier usuario autenticado, solo sus notificaciones en la organización activa.
- **Bandeja de alertas** (`/alertas`): con *Alertas·Consultar*, las de las sedes de su alcance; sin él, solo las que recibió. **Revisar/cerrar** = *Alertas·Editar* + alcance (D-89).
- **Configuración** (Administración › Alertas y notificaciones): módulo nuevo `config_notificaciones` (Consultar/Editar). La migración lo concedió con todas las acciones a los roles con *Organizaciones·Editar*.

## Destinatarios por defecto (catálogo; cada organización los cambia)
| Evento | Por defecto |
|---|---|
| Solicitud de autorización / visita pendiente | Autorizaciones·Editar (con alcance) + responsable |
| Aprobada / rechazada / revocada / próxima a vencer | Responsable + solicitante |
| Vencida, invitación creada, llegada, ingreso, finalizada | Responsable |
| Solicitud de vehículo / dispositivo | Autorizaciones·Editar **y** Vehículos·Consultar (o Dispositivos·Consultar) + responsable |
| Objeto aprobado / rechazado / revocado | Responsable + solicitante |
| Seguridad (sin autorización, QR reutilizado) | Alertas·Editar |
| Seguridad (fuera de horario, acceso revocado, permanencia prolongada), sin salida | Alertas·Editar + responsable |

Eventos **obligatorios** (alerta interna siempre activa): intento sin autorización, fuera de horario, acceso revocado, reutilización de QR y permanencia prolongada. **El correo está desactivado por defecto en todos** (D-84).

## Pruebas (`ConecsIA.Tests/NotificacionesTests.cs`, PostgreSQL real, 12/12 verdes 2026-12-07)
- Solicitud pendiente → evento, alerta y notificación solo al autorizador con la sede en su alcance y al responsable; no al de otra sede ni al actor; sin correo por defecto.
- Publicar y procesar dos veces el mismo evento → una alerta y una notificación por usuario.
- Correo con plantilla propia activa → asunto y cuerpo con datos reales, solo a los destinatarios pertinentes, `Enviado` con plantilla, versión y respuesta del proveedor; intento registrado.
- Falla del correo → la operación (rechazo) se confirma; el envío queda en Error tras los intentos; reintento manual lo envía una sola vez; un enviado no se reintenta (409).
- Agrupación → 1 notificación con conteo 3 y 3 vínculos, 3 alertas; un solo correo al cerrar la ventana que excluye la solicitud ya gestionada.
- Alerta Nueva → Revisada → Cerrada: 403 sin Alertas·Editar, 409 por versión vieja y desde Cerrada, 400 al cerrar sin observación; lectura por destinatario; registro relacionado intacto; auditoría; `UPDATE` sobre el seguimiento rechazado por trigger.
- Aislamiento: otra organización no ve ni gestiona la alerta (404), su configuración es independiente, no puede agregarse un destinatario de otra organización.
- Eventos obligatorios: no se apaga la alerta interna (400); restablecer vuelve a los valores del catálogo; auditoría.
- Plantillas: variable inexistente, no disponible o sensible en el asunto ⇒ 400; activar sin vista previa ⇒ 409; editar crea versión 2 inactiva; versiones inmutables (trigger).
- Ingreso denegado repetido ⇒ un solo `ingreso.sin_autorizacion` por ventana, notificado a quien tiene Alertas·Editar.
- Recordatorios: sale mientras la solicitud sigue pendiente; tras aprobarla no salen más.
- Permanencia prolongada: no se genera sin umbral; con umbral, una sola vez por permanencia.

## Limitaciones
- Sin tiempo real (consulta cada 30 s, D-93). Sin SMS/WhatsApp/push (fuera del MVP, PRD §11.2).
- Los avisos RF-12 al visitante y al equipo siguen en su canal propio (D-86).
- La vista previa de plantillas no incluye el logo (sí el correo real).
- Sin recorrido manual en navegador de las pantallas nuevas.
