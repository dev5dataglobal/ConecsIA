---
tipo: modulo
estado: implementado
fuentes: [PRD v0.1, solicitud del usuario 2026-12-07]
relacionados: [RF-12, RF-15, CA-08, CA-11, ADR-037, ADR-029, ADR-031, D-77, D-78, D-79, D-80, D-81, D-82, D-83, HU-029]
actualizado: 2026-12-07
tags: [conecsia, modulo, control-accesos, invitaciones]
---

# Preautorizaciones e invitaciones

Variante de [[Control de accesos]] para RF-12. Decisión: [[ADR-037 Preautorizaciones e invitaciones]]. Historia: HU-029 en [[EP-08 Visitas]]. **Implementado y verificado por pruebas 2026-12-07; sin recorrido manual en navegador.**

## Flujo
1. **Registro** (Control de accesos › Nuevo acceso). Si la categoría tiene *Exige invitación* (Visitante por defecto) el formulario pide motivo y hora de inicio y fin, avisa a qué correo irá la invitación y el botón dice «Registrar y enviar invitación». El servidor exige correo válido de la persona, motivo y horario (Única/Diaria), fecha no anterior a hoy y fin posterior al inicio. Nace la invitación *Pendiente de envío* y el correo queda en el outbox.
2. **Envío.** El proceso de fondo emite el token, guarda su hash, la fecha de envío y la foto de los datos enviados, y la invitación pasa a *Pendiente de confirmación*.
3. **Visitante** (`/acceso/invitacion/{token}`, sin cuenta, móvil primero): ve organización, su nombre, identificación enmascarada, fecha, horario, sede, unidad, responsable y motivo. Puede **Aceptar** (con confirmación), **Rechazar** (confirmación y motivo opcional) o **Reportar inconsistencia** (marca campos, escribe el dato correcto y un comentario; confirmación).
4. **Aceptada:** avisa a responsable y a quien registró; si el acceso está aprobado sale el correo con el QR (si no, saldrá al aprobarlo). La entrada queda habilitada si además el acceso está vigente. La primera entrada la pasa a *Ingreso registrado*.
5. **Rechazada:** avisa al equipo con el motivo, revoca cualquier QR, bloquea la entrada y la aprobación del registro.
6. **Con inconsistencias:** avisa al equipo con el detalle; bloquea la entrada. En el detalle del registro: «Revisar inconsistencias» (→ *En corrección*), «Corregir y reenviar» (sede, unidad, responsable, fechas, horas, motivo y observación; los campos reportados se resaltan; nombre/identificación abren el formulario de la persona). Al guardar: corrección con antes/después, inconsistencias resueltas, enlace anterior anulado, *Pendiente de confirmación* y correo «Corregimos los datos».
7. **Reenviar** (pendiente de envío o de confirmación): enlace nuevo, el anterior deja de servir.
8. **Cancelar / rechazar / revocar el registro:** invitación *Cancelada*, aviso al visitante y al responsable.
9. **Vencida:** cuando pasa la vigencia sin completar el proceso (se ve de inmediato y se persiste al consultarla).

## Interfaz
- Lista de registros: filtro **Invitación** (con y sin, solo con invitación, por estado), etiqueta de estado de invitación bajo el estado del acceso con «N por corregir», indicador **Invitaciones por corregir** (aplica el filtro). Enlace de los correos internos `/control-accesos?registro=ID` abre el detalle.
- Detalle del registro: etiqueta en la franja de estado y bloque **Invitación al visitante** (estado, envío, motivo de bloqueo, datos reportados, datos actuales, acciones, correcciones, inconsistencias atendidas, historial de estados y correos). Bitácora con los eventos de la invitación (actor Visitante en las respuestas).
- Archivos: `features/control-accesos/InvitacionAcceso.tsx`, `ControlAccesosPage.tsx`, `DetalleAcceso.tsx`, `NuevoAcceso.tsx`, `reglasAcceso.ts`, `apiControlAccesos.ts`, `controlAccesos.css`; `features/invitacion/` (página pública, API y CSS); ruta en `app/rutas.tsx`.

## API
| Método y ruta | Permiso | Qué hace |
|---|---|---|
| `GET /api/accesos?estadoInvitacion=` | Control·Consultar | `Todas` o un estado; 400 si no es válido |
| `GET /api/accesos/{id}` | Control·Consultar | Incluye `invitacion` (estado efectivo, envíos, respuesta, inconsistencias pendientes, motivo de bloqueo) |
| `GET /api/accesos/{id}/invitacion` | Control·Consultar | Detalle completo |
| `GET /api/accesos/invitaciones/resumen` | Control·Consultar | Conteo por estado en el alcance |
| `POST /api/accesos/{id}/invitacion/reenviar` | Control·Editar | Enlace nuevo |
| `POST /api/accesos/{id}/invitacion/revisar` | Control·Editar | Con inconsistencias → En corrección |
| `PUT /api/accesos/{id}/invitacion/correccion` | Control·Editar (+ Autorizaciones·Editar si cambia fecha/hora/lugar de un aprobado) | Corrige y reenvía |
| `GET /api/publico/invitaciones/{token}` | Anónimo (20/min/IP) | Vista del visitante |
| `GET /api/publico/invitaciones/{token}/logo` | Anónimo | Logo de la marca de la sede |
| `POST /api/publico/invitaciones/{token}/aceptar` · `/rechazar` · `/inconsistencias` | Anónimo | Respuestas (409 si ya respondió) |

## Base de datos (migración `20261207165030_PreautorizacionesInvitaciones`)
| Objeto | Cambio |
|---|---|
| `categoria_acceso.exige_invitacion`, `plantilla_categoria_acceso.exige_invitacion` | bool, por defecto false; `true` en código `VISITANTE` |
| `notificacion_acceso.rol_destinatario` | Visitante / Responsable / Solicitante (CHECK) |
| `invitacion_acceso` | Una por registro (único `id_organizacion, id_autorizacion`), estado (CHECK 9 estados), `token_hash` único, `token_expira_en`, correo/teléfono destino, `enviada_en`, `envios`, `datos_enviados` jsonb, respuesta (CHECK), `respondida_en`, `motivo_rechazo`, creador, `version` (concurrencia) |
| `invitacion_acceso_transicion` | Historial append-only (estado anterior/nuevo, actor Usuario/Visitante/Sistema, observación) |
| `invitacion_inconsistencia` | Campo (CHECK 8 campos), valor registrado, valor sugerido, comentario, estado Pendiente/Resuelta (CHECK coherente con `resuelta_en`), corrección que la resolvió |
| `invitacion_correccion` | Usuario, valores anteriores y nuevos (jsonb), observación |

Todas con FK compuesta `(id_organizacion, …)`. Sin procedimientos almacenados (el proyecto usa EF Core).

## Verificación
- Backend `InvitacionesTests` **15/15** (creación y envío; validaciones; categoría sin invitación igual que antes; vista pública sin ids internos ni documento completo y tokens inválidos 404; aceptar con avisos, QR y entrada → Ingreso registrado; QR tras aprobar en flujo Anfitrión; respuestas simultáneas; rechazo; inconsistencias → revisar → corregir (403 sin permiso y en registro aprobado) → enlace nuevo → aceptar; reenvío; cancelación; vencimiento; QR INACTIVO si la invitación deja de estar aceptada; aislamiento entre organizaciones; filtro).
- Frontend `InvitacionPublica.test.tsx` 3/3 y suites de Control de accesos sin regresiones; `tsc -b` y `oxlint` sin avisos nuevos.

## Limitaciones
- Solo canal correo; el teléfono se guarda pero no se usa (sin SMS/WhatsApp).
- La bandera *Exige invitación* se edita por API (`/api/accesos/configuracion/categorias`); no hay pantalla de categorías (D-83).
- Sin prueba manual en navegador ni render en clientes de correo reales.
