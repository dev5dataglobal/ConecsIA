---
tipo: modulo
estado: implementado
fuentes: [solicitud del usuario 2026-11-25, PRD v0.1]
relacionados: [RF-15, RF-22, CA-08, CA-09, CA-17, HU-030, HU-031, HU-042, HU-043, ADR-031, D-58, D-59, D-60, D-61, D-62]
actualizado: 2026-11-25
tags: [conecsia, modulo, qr, correo]
---

# Correo de acceso con QR y carnet digital

> [!note] Estado
> **Implementado (Propuesta del agente)** en la rama `feat/correo-acceso-qr-carnet`, **sin commit** y **sin aplicar la migración a `conecsia`**. Decisión: [[ADR-031 Correo de acceso con QR firmado y outbox]]. Conceptos: [[QR]], [[Autorización]], [[Control de accesos]].

## Flujo
1. Un acceso pasa a **Aprobado** (decisión humana, o automática por política de la categoría).
2. En la misma transacción se crea la `notificacion_acceso` (Pendiente) y el mensaje en `outbox`. La aprobación responde sin esperar al correo.
3. El proceso de fondo (`ProcesadorOutbox`, cada 2 s) reclama el mensaje, **emite un token QR nuevo**, arma el correo (plantilla Scriban, marca de la organización, QR como imagen inline `cid:qr`, enlace «Ver mi carnet de acceso») y lo envía por `IEnviadorCorreo` (SMTP con MailKit).
4. Éxito → notificación Enviado y token persistido. Fallo → reintento con backoff; tras 6 intentos queda Fallido con el último error.
5. La persona abre el QR → `/acceso/v/{token}` → carnet público con **ACTIVO / INACTIVO**.
6. En portería, **Control de accesos → Validar QR** escanea (cámara o lector físico), muestra el estado y permite **Registrar entrada / salida** con los endpoints existentes (idempotentes).
7. Revocar, cancelar, cambiar el horario o reenviar el correo revoca los QR anteriores: el carnet viejo muestra INACTIVO · Revocado de inmediato.

## Endpoints
| Método y ruta | Quién | Para qué |
|---|---|---|
| `GET /api/publico/carnet/{token}` | Anónimo, 30/min por IP, `no-store` | Carnet: estado, motivo, datos mínimos y hora de consulta |
| `GET /api/publico/carnet/{token}/logo` · `/foto` | Anónimo | Imágenes del carnet (la foto solo con token activo y acceso aprobado) |
| `POST /api/accesos/validar-qr` | Control de accesos·Añadir | Validación operativa: estado, motivo, datos, permanencia abierta y 5 últimos movimientos; audita el escaneo |
| `POST /api/accesos/{id}/reenviar-correo` | Control de accesos·Editar | Revoca el QR anterior y encola uno nuevo; auditado (`ReenviarCorreoAcceso`) |
| `GET /api/accesos/{id}/notificaciones` | Control de accesos·Consultar | Historial de envíos (estado, intentos, error) |
| `GET/PUT /api/administracion/marca` | Organizaciones·Consultar/Editar | Marca de la organización activa |
| `POST /api/administracion/marca/vista-previa` | Organizaciones·Editar | Correo y carnet con datos de muestra, sin guardar |

Los endpoints de movimientos son los de siempre: `POST /api/accesos/{id}/entrada` y `POST /api/accesos/permanencias/{id}/salida`, con `Idempotency-Key`.

## Motivos de INACTIVO
`Vencido`, `AunNoInicia`, `FueraDeHorario`, `Revocado` (acceso revocado/cancelado, token reemplazado o persona inactiva), `Agotado` (única ya usada o cupo agotado; **no estaba en el pedido, ver D-61**) y `TokenInvalido` (firma, otra organización, desconocido). Los datos personales solo salen con el token activo y el acceso aprobado; con `Revocado` y `TokenInvalido` solo se ve la marca y el motivo.

## Seguridad
- El QR no contiene datos personales; el servidor valida firma, hash activo, organización, estado y vigencia en cada lectura.
- Aislamiento: el token se verifica con la clave de **su** organización y todas las consultas se acotan a ella. Un QR de otra organización en la validación operativa responde como inválido y el intento queda en la organización de quien escanea (`validacion_acceso`, auditoría `ValidarQr`).
- Carnet sin documento completo (`****5678`), teléfono ni correo. Sin enumeración de identificadores (todo defecto responde igual).
- Plantillas: los textos de la organización se escapan (`html.escape`) y entran como datos, no como código de plantilla. Colores solo `#RRGGBB`.
- Nginx sirve `/acceso/` con `Referrer-Policy: no-referrer`, `Cache-Control: no-store` y `X-Frame-Options: DENY`.

## Variables de entorno
`QR_CLAVE_MAESTRA` (≥ 32 caracteres, obligatoria fuera de Development), `CORREO_HOST`, `CORREO_PUERTO`, `CORREO_USAR_SSL`, `CORREO_USUARIO`, `CORREO_CONTRASENA`, `CORREO_REMITENTE`, `CORREO_NOMBRE_REMITENTE`, `OUTBOX_MAXIMO_INTENTOS`, `OUTBOX_BASE_SEGUNDOS`. Además `Sesion__UrlFrontend` (ya existente) arma el enlace del QR. Detalle en `DOCKER.md`. Mailpit ya está en `docker-compose.yml` (http://localhost:8025).

## Cómo configurar la marca de una organización
1. Cargar el **logo** en Administración → Organizaciones (PNG/JPEG/WebP, ≤ 2 MB).
2. Administración → **Marca y correo**: nombre comercial, colores primario y secundario, nombre y correo del remitente, textos de bienvenida e instrucciones, pie, y cómo se llama el destino («Apartamento», «Oficina»…).
3. **Vista previa** muestra el carnet y el correo con datos de muestra; **Guardar** aplica desde el siguiente envío.
4. Opción «si un acceso aprobado cambia o se revoca»: *Enviar QR nuevo y avisar* (por defecto) o *No notificar*.
Sin configuración rige la marca de ConecsIA (`#0B5FFF` / `#0F172A`).

## Verificación
- **Backend:** 29 pruebas nuevas en `CorreoQrCarnetTests`; suite completa **136/136** (aprobación → outbox → correo con QR inline y enlace; reintento con backoff sin bloquear la aprobación; persona sin correo; carnet y los 5 motivos de INACTIVO; revocar y reenviar invalidan el QR anterior; aislamiento entre organizaciones; auditoría de escaneos; marca y vista previa; firma, plantilla con escape de HTML y backoff).
- **Frontend:** 18 pruebas nuevas (`Carnet.test.tsx`: carnet en sus estados, reloj en vivo, ruta pública sin credenciales, lector físico y cámara simulada, flujo de validación y registro de entrada). Suite **67/67** con `--maxWorkers=4`; con todos los procesos en paralelo fallan por tiempo pruebas de Administración y Puntos de acceso, sensibles a la carga y previas (pasan aisladas). `tsc -b`, `oxlint` sin avisos en los archivos nuevos y `vite build` correctos.
- **No verificado:** envío por un SMTP real y render en Gmail/Outlook (solo Mailpit/falso en pruebas; plantilla con tablas e estilos en línea, sin probar en clientes); lectura real con la cámara de un móvil; logo y foto en el carnet (probados solo sin imagen); la migración no se aplicó a `conecsia` (solo a bases temporales de prueba).

## Límites y pendientes
- **Logo centrado dentro del QR: no implementado** (QRCoder sin dependencias gráficas no lo permite; requeriría otra librería). El logo va en el encabezado del correo y del carnet.
- «Modificar el ingreso (fechas, destino)»: hoy el único cambio posible de un acceso aprobado es el **horario**; ese cambio dispara el QR nuevo. Si luego se permite editar fechas o destino, deben llamar a `NotificadorAcceso.ProcesarCambioAsync`.
- La zona horaria del carnet y del correo es la de la **sede** (la misma de la validación de entrada), no la de la organización.
- Proveedores alternativos (SendGrid, Amazon SES): se agregan como otra implementación de `IEnviadorCorreo`; no existen aún. Un remitente con dirección propia por organización solo funciona si el servidor SMTP la acepta.
- Decisiones: [[Decisiones pendientes]] D-58..D-62.
- Tablero: HU-030 y HU-031 (parcial: lectura y validación; rotación manual no expuesta), HU-042 y HU-043 (outbox y plantilla por organización; plantillas editables por evento no).

## Si el correo no llega (diagnóstico 2026-12-01)
- **Causa más común en desarrollo:** la API de Docker corre una **imagen anterior** a la función (la tabla `notificacion_acceso` no existe). Aprobar funciona, pero no se encola nada. Solución: `docker compose up -d --build` (el servicio `migraciones` aplica `CorreoQrCarnet`) y, para accesos aprobados antes, **Reenviar correo de acceso** en su detalle.
- Si la API corre con `dotnet run` (sin Docker), `appsettings.Development.json` trae `Correo.Host` vacío: el envío se considera no configurado, falla y se reintenta hasta quedar Fallido. Defina `Correo__Host`, `Correo__Puerto` (p. ej. Mailpit en 1025, `UsarSsl=false`) y `Correo__Remitente`.
- Revise siempre el detalle del acceso → «Correo de acceso» (estado, intentos y último error) y que la persona tenga un correo válido.
