---
tipo: adr
estado: implementado
fuentes: [solicitud del usuario 2026-12-03]
relacionados: [ADR-033, ADR-023, ADR-024, D-70]
actualizado: 2026-12-03
tags: [conecsia, adr, navegacion, registro, personas, frontend]
---

# ADR-036 Registro con sección Ingresos y Personas como ítem propio

> [!note] Estado
> **Implementado 2026-12-03 (solicitud del usuario).** Reemplaza los puntos 1 y 2 de [[ADR-033 Navegación por secciones de Registro y Administración]] (Personas como sección de Registro). El resto de ADR-033 (Administración, «Gestionar acceso» en Personas) sigue vigente. No cambia permisos.

## Contexto
ADR-033 (2026-12-02) puso Personas como pestaña del módulo [[Registro]]. El 2026-12-03 el usuario pidió quitar Personas de Registro y crear en Registro una sección **Ingresos** con el bloque «Personas dentro», que estaba debajo del lector QR.

## Decisión
1. **Módulo Registro con dos secciones**, ambas del módulo `registro` (`features/registro/PestanasRegistro.tsx`):
   - **Registro** (`/registro`): escanear el QR y registrar la entrada o la salida de esa persona (Añadir / Editar).
   - **Ingresos** (`/registro/ingresos`, `IngresosPage.tsx`): personas dentro con búsqueda, filtro de sede y «Registrar salida» (Consultar / Editar). La pestaña solo aparece con Consultar.
2. **Personas vuelve a ser un ítem propio del menú**, en el grupo **Gestión** junto a Registro (no en Operación, para no volver a mezclarlo con Control de accesos). Ruta `/personas` (módulo `personas`); `/registro/personas` redirige a `/personas`. Las pestañas internas vuelven a ser «Personas» y «Tipos de persona». Se conserva «Gestionar acceso» dentro de la pantalla (`GestionarAccesoPersona`).
3. **Datos del catálogo** (migración `20261203140707_RegistroSeccionIngresosPersonasPropio`, solo datos): `personas.ruta = /personas`; descripciones de `personas` y `registro`. `modulos_permisos` no cambia.

> [!warning] Contradicción
> - **ADR-033 (2026-12-02):** «Personas deja de ser un ítem propio del menú; `/personas` redirige a `/registro/personas`».
> - **ADR-036 (2026-12-03, solicitud del usuario):** Personas es un ítem propio de Gestión en `/personas`; `/registro/personas` redirige a `/personas`.
> Prevalece ADR-036 por ser la solicitud más reciente del usuario. La ubicación en el grupo Gestión (y no Operación) es criterio del agente; por revisar.

## Consecuencias
- Un operador con solo Añadir en `registro` ve únicamente la pestaña Registro; quien tiene Consultar ve también Ingresos.
- Control de accesos conserva su propia pestaña «Personas dentro» (no se tocó).
- Los enlaces guardados a `/registro/personas` siguen funcionando por la redirección.
