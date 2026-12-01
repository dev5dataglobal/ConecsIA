---
tipo: adr
estado: implementado
fuentes: [solicitud del usuario 2026-11-25, PRD v0.1]
relacionados: [RF-15, RF-22, CA-08, CA-09, CA-17, ADR-010, ADR-012, ADR-029, D-12, D-13, D-58, D-59, D-60, D-61, D-62]
actualizado: 2026-11-25
tags: [conecsia, adr, qr, correo]
---

# ADR-031 Correo de acceso con QR firmado y outbox

> [!note] Estado
> **Implementado 2026-11-25 (Propuesta del agente, solicitud del usuario).** Concreta de forma práctica [[ADR-010 Token QR opaco]] y [[ADR-012 Outbox transaccional y procesos de fondo]], que siguen en Propuesta. Módulo: [[Correo de acceso con QR y carnet digital]].

## Decisión
1. **Token QR firmado.** `base64url(carga).base64url(HMAC-SHA256)`; la carga solo lleva `accessId`, `tenantId`, `jti` y emisión. La clave de cada organización se deriva con HKDF de `Qr:ClaveMaestra` (variable de entorno). **Implementado.**
2. **Revocable.** En `token_qr` solo se guarda el hash SHA-256; un token vale únicamente si su hash está `Activo` para esa organización y ese registro. Emitir uno nuevo revoca los anteriores en el mismo guardado. **Implementado.**
3. **Vigencia en cada lectura.** El carnet y la validación reutilizan `ReglasAcceso.Vigencia` en la hora local de la **sede**, el mismo cálculo que decide la entrada. No se cachea. **Implementado.**
4. **Correo con outbox.** El hecho (aprobar, reenviar, cambiar horario, revocar) escribe la notificación y el mensaje en `outbox` en su misma transacción; un `BackgroundService` lo envía con backoff exponencial (30 s · 2^(n−1), tope 1 h, 6 intentos) y `FOR UPDATE SKIP LOCKED`. El token en claro **nunca** se guarda: se emite al enviar y solo queda persistido si el envío tuvo éxito. **Implementado.**
5. **Sin MediatR/Hangfire.** El proyecto usa controladores y clases `Reglas*`; el «evento de dominio» es la fila del outbox.
6. **Reutiliza el esquema existente** (`token_qr`, `outbox`) y agrega `notificacion_acceso`, `validacion_acceso` y `marca_organizacion`, con nombres en español (ADR-020).

## Consecuencias
- Un fallo de SMTP nunca revierte ni retrasa la aprobación; queda visible (Pendiente → Enviado o Fallido) en el detalle del acceso.
- Revocar o cancelar deja el QR inactivo de inmediato (no depende de que se envíe un correo).
- El payload va firmado pero **no cifrado**: los identificadores son visibles, no enumerables sin la firma. Si se exige ocultarlos, cifrar con AES-GCM.
- Una sola instancia o varias pueden procesar el outbox sin duplicar envíos (arrendamiento de 5 min si un proceso cae a mitad).
- La entrega es *al menos una vez*: si el correo sale pero falla el guardado posterior, se reintenta.

## Alternativas descartadas
- Guardar el token en la carga del outbox (dejaría el token en claro en BD).
- JWT con clave por organización guardada en tabla (más piezas de custodia que derivar de una clave maestra).
- Hangfire/Quartz: no están en el proyecto y no aportan lo que falta.
