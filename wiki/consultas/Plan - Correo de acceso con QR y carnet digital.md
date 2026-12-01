---
tipo: consulta
estado: propuesta
fuentes: [PRD v0.1, solicitud del usuario 2026-11-25, código en feat/DAT-105-cia-implementacion-presentacion-plataforma]
relacionados: [RF-15, RF-22, CA-08, CA-09, CA-17, D-12, D-13, D-51, D-55, ADR-010, ADR-012, ADR-020, ADR-029]
actualizado: 2026-11-25
tags: [conecsia, plan, qr, correo]
---

# Plan: correo de acceso aprobado con QR y carnet digital

> [!note] Estado
> **Ejecutado 2026-11-25:** el plan se aprobó e implementó; el resultado y sus límites están en [[Correo de acceso con QR y carnet digital]] y [[ADR-031 Correo de acceso con QR firmado y outbox]]. Cambios respecto al plan: D-60 quedó con dos valores (Reenviar/Ninguno); el logo centrado dentro del QR no se implementó. Texto original del plan: «Solo revisión y plan; no se escribió código ni migraciones.» Cubre [[EP-09 QR]] (HU-030, HU-031) y [[EP-13 Correo]] (HU-042, HU-043). Contexto: [[Control de accesos]], [[ADR-029 Registro de acceso unificado]].

## Qué ya existe (verificado en el código)

| Pieza | Estado real |
|---|---|
| `token_qr` (`TokenQr`) | Tabla, entidad y repositorio con índice único por hash. **Ningún controlador la usa.** Le faltan emisor, `jti` y motivo de revocación. |
| `outbox` (`Outbox`) | Tabla y entidad con `Estado`, `Intentos`, `DisponibleEn`. **Sin productor ni proceso de fondo.** |
| `invitacion_envio`, `plantilla_notificacion`, `notificacion` | Entidades sin uso. |
| `IEnviadorCorreo` / `SmtpEnviadorCorreo` | `System.Net.Mail`; sin imágenes inline (CID) y sin MailKit. Sección `Correo` ya configurada. |
| Mailpit | **Ya está en `docker-compose.yml`** (SMTP 1025, UI 8025). |
| Vigencia | `ReglasAcceso.Evaluar` / `Vigencia` ya calculan Vigente, Programada, FueraDeHorario, Vencida, Consumida en hora local de la sede. Se reutilizan. |
| Marca | Solo `organizacion.id_archivo_logo` con carga y descarga. No hay colores, remitente ni textos. |
| Zona horaria | `Organizacion.ZonaHoraria` y `Sede.ZonaHoraria` existen. |
| Aprobación | Dos puntos: `Crear` con flujo Automático y `DecidirAsync`. Revocar, Cancelar y `CambiarHorario` están en el mismo controlador. |
| Aislamiento | El `DbContext` filtra por organización con `IOrganizationContext`; el endpoint público no tiene contexto, así que usará `IgnoreQueryFilters` solo tras verificar la firma. |
| Arquitectura | Controladores + clases `Reglas*`, sin MediatR, sin Hangfire ni Quartz. Se usa `BackgroundService`. |

## Plan por pasos

1. **Dominio y migración EF Core** (una sola, aditiva): extender `token_qr` (`jti`, `motivo_revocacion`), extender `outbox` (`ultimo_error`, índice por estado y disponibilidad), crear `notificacion_acceso`, `validacion_acceso` y `marca_organizacion`; índices por `id_organizacion` y hash.
2. **Token QR**: firma HMAC-SHA256 con clave por organización derivada (HKDF) de una clave maestra por variable de entorno; payload `accessId`, `tenantId`, `jti`, `iat`; se guarda solo el hash; emitir uno nuevo revoca los anteriores en la misma transacción. Imagen QR con QRCoder, corrección nivel M o superior, logo central opcional.
3. **Outbox y envío**: `AccesoAprobadoEvento` se escribe en `outbox` dentro de la transacción de aprobar, reenviar, modificar o revocar. Un `BackgroundService` con `FOR UPDATE SKIP LOCKED` y backoff exponencial lo procesa; estados Pendiente, Enviado y Fallido con fecha e intentos.
4. **Correo**: plantilla HTML responsiva con Scriban (es-CO por defecto, textos por organización), QR como CID, documento enmascarado, vigencia en zona horaria de la organización. `IEnviadorCorreo` pasa a MailKit y admite adjuntos inline; otras implementaciones (SendGrid, SES) quedan detrás de la misma interfaz.
5. **Endpoints**: `POST /api/accesos/{id}/reenviar-correo` (auditado); `GET /api/publico/carnet/{token}` (anónimo, con límite de peticiones); `POST /api/accesos/validar-qr` (autenticado, permiso del módulo, sede propia); `GET` y `PUT /api/organizaciones/{id}/marca` más vista previa.
6. **Frontend**: `AccessCard`, `QrScanner`, `ValidationResult`; ruta pública `/acceso/v/:token`; pantalla de validación en Control de accesos con Registrar entrada y salida usando los endpoints existentes con `Idempotency-Key`; pantalla de marca en Administración con vista previa; botón «Reenviar correo de acceso» en `DetalleAcceso`.
7. **Docker y documentación**: variables `Correo__*`, `Qr__ClaveMaestra`, `Marca__*` en `docker-compose.yml`, `.env.example` y `DOCKER.md`; documento breve de flujo y endpoints.
8. **Pruebas**: unitarias de vigencia, token y plantilla; integración con `ApiFactory` y un `IEnviadorCorreo` falso (aprobación → outbox → envío; token de otro tenant → rechazo; revocar → INACTIVO inmediato); vitest de carnet y escáner con mocks.

## Archivos (resumen)

**Crear (backend):** `Domain/Entities/{NotificacionAcceso,ValidacionAcceso,MarcaOrganizacion}.cs`, sus `Configuration`, DTOs y repositorios; `Services/{EmisorTokenQr,GeneradorQr,CarnetService,PlantillasCorreo,ProcesadorOutbox}.cs`; `Controllers/{CarnetPublicoController,AccesosController.Qr,MarcaOrganizacionController}.cs`; `Validators`; plantillas `.scriban`; migración `CorreoQrCarnet`.
**Modificar (backend):** `AccesosController.cs` (aprobar, revocar, cambiar horario, crear automático), `SmtpEnviadorCorreo.cs`, `IEnviadorCorreo.cs`, `ConecsiaDbContext.cs`, `ApplicationServiceExtensions.cs`, `RateLimitingExtensions.cs`, `Program.cs`, `ApiConecsia.csproj` y `Infrastructure.csproj` (MailKit, QRCoder, Scriban).
**Crear (frontend):** `features/carnet/*`, `features/control-accesos/ValidarQr.tsx`, `features/administracion/MarcaSeccion.tsx`; **modificar:** `rutas.tsx`, `DetalleAcceso.tsx`, `secciones.ts`, `package.json` (`html5-qrcode` o `@zxing/browser`).
**Infra y docs:** `docker-compose.yml`, `.env.example`, `DOCKER.md`, `frontend/nginx.conf` (ruta `/acceso/`), wiki.

## Decisiones y supuestos por confirmar

| ID | Pendiente |
|---|---|
| D-58 | **Nombres en español o inglés.** El pedido usa `access_credentials`, `access_notifications`, `access_validations`, `tenant_branding` y `/api/access/validate`; el proyecto es español (ADR-020: `token_qr`, `outbox`, `/api/accesos`). Propuesta: español y reutilizar `token_qr` y `outbox`. |
| D-59 | **Persona sin correo** (`persona.correo` es opcional): el envío queda Fallido con motivo «sin correo» y se puede reenviar tras corregirlo. Propuesta. |
| D-60 | **Notificar cambios o revocación:** parámetro por organización (`accesos.notificar_cambios`: Ninguno, Reenviar, Aviso); valor por defecto Reenviar en cambios y Aviso en revocación. Propuesta. |
| D-61 | **Motivo INACTIVO adicional «Agotado»** (única ya usada o cupo agotado), no listado en el pedido. Y «Fuera de horario» con D-51 en modo Alertar: el carnet lo muestra INACTIVO igual. |
| D-62 | **Datos del carnet público** (nombre, foto, destino) frente a Ley 1581 ([[Decisiones pendientes|D-55]]): se muestran solo con token válido; sin documento, teléfono ni correo. Requiere aviso de privacidad. |
| Supuesto | El payload del token va firmado pero no cifrado (los ids son visibles, no enumerables sin firma). Si se exige ocultarlos, se cifra con AES-GCM. |
| Supuesto | Los destinatarios son la persona del acceso; no hay copia al anfitrión. |

> [!todo] Siguiente paso
> Aprobación del plan por el usuario y resolución (o aceptación de la propuesta) de D-58..D-62 antes de crear la migración.
