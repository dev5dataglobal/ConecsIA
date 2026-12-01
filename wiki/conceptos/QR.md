---
tipo: concepto
estado: base
fuentes: [PRD v0.1]
relacionados: [RF-15, CA-08, CA-09]
actualizado: 2026-10-17
tags: [conecsia]
---

# QR

**Base.** Identifica una [[Autorización]] **sin** contener datos personales sensibles (CA-08).

- No sustituye validar identidad ni condiciones en el servidor.
- Asociado a autorización vencida/cancelada/revocada ⇒ no habilita ingresos.
- Lectores QR (teclado / cámara web): pendiente D-13.

> [!note] Implementado 2026-11-25 (Propuesta)
> Token firmado por organización con hash revocable, correo con QR inline, carnet público y validación operativa con cámara o lector físico. Ver [[Correo de acceso con QR y carnet digital]] y [[ADR-031 Correo de acceso con QR firmado y outbox]].
