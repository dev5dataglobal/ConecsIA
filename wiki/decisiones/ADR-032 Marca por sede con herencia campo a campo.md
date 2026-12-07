---
tipo: adr
estado: implementado
fuentes: [solicitud del usuario 2026-12-02]
relacionados: [ADR-031, RF-22, HU-043, D-60, D-68]
actualizado: 2026-12-02
tags: [conecsia, adr, marca, correo, sede]
---

# ADR-032 Marca por sede con herencia campo a campo

> [!note] Estado
> **Implementado 2026-12-02 (Propuesta del agente, solicitud del usuario).** Amplía [[ADR-031 Correo de acceso con QR firmado y outbox]]. Módulo: [[Correo de acceso con QR y carnet digital]]. Preguntas abiertas en [[Decisiones pendientes|D-68]].

## Contexto
La marca del correo y del carnet era una sola por organización (`marca_organizacion` + parámetros). Cada sede puede necesitar instrucciones, remitente, textos o imagen distintos, sin copiar toda la configuración en cada una.

## Decisión
1. **Tres niveles de herencia, campo a campo:** marca de ConecsIA → **configuración general** de la organización (`marca_organizacion` y los parámetros `accesos.terminologia_destino` / `accesos.notificar_cambios`) → **personalización de la sede** (`marca_sede`). **Implementado.**
2. **`marca_sede` solo guarda lo que cambia:** una fila por sede (PK `id_sede`, FK compuesta `(id_organizacion, id_sede)` → `sede`); cada columna `NULL` hereda de la general. Campos: nombre comercial, colores (CHECK `#RRGGBB`), remitente (nombre y correo), bienvenida, instrucciones, pie, terminología del destino y **logo propio** (`id_archivo_logo` → `archivo`). Guardar una sede sin ningún campo ni logo elimina la fila. **Implementado.**
3. **Solo la general define** idioma y «avisos de cambios» (`accesos.notificar_cambios`): son políticas de la organización, no de imagen. **Implementado (Propuesta, D-68).**
4. **Resolución en un solo lugar:** `MarcaService.ResolverAsync(org, idSede)` y `MarcaService.Aplicar(general, sede)`; la usan el correo (`EnvioAccesoService`, sede del acceso), el carnet público y la validación operativa (`CarnetService`, sede del acceso) y el logo público. El frontend no calcula la herencia: muestra lo que devuelve la API (`personalizacion`, `general`, `efectiva`). **Implementado.**
5. **Alcance:** Organizaciones·Consultar/Editar y, además, la sede debe estar en el alcance de la membresía (`membresia_sede`). Las sedes inactivas solo se listan si conservan una personalización. **Implementado.**
6. **Auditoría:** `CrearMarcaSede`, `ModificarMarcaSede`, `RestablecerMarcaSede`, `CargarLogoSede`, `QuitarLogoSede` con valor anterior y nuevo; la general sigue con `ModificarMarca`. **Implementado.**

## Consecuencias
- Cambiar la general se refleja de inmediato en todas las sedes en los campos que no personalizaron; nunca pisa lo personalizado.
- Un campo de texto personalizado no puede quedar «vacío a propósito» (vacío = hereda). Si una sede necesita no mostrar un texto que la general sí tiene, hay que resolverlo como decisión (D-68).
- La vista previa de una sede se calcula en el servidor (personalización enviada sin guardar sobre la general guardada).

## Alternativas descartadas
- **Copiar toda la marca en cada sede:** duplica datos y obliga a propagar a mano cada cambio de la general.
- **Columna `id_sede` nullable en `marca_organizacion`:** obliga a volver nullable los colores de la general y cambia la clave existente; una tabla aparte no toca la estructura vigente.
- **Herencia en el frontend:** duplicaría la regla y el correo y el carnet (backend) podrían divergir de lo que muestra la pantalla.
