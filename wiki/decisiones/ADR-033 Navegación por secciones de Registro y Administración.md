---
tipo: adr
estado: implementado
fuentes: [solicitud del usuario 2026-12-02]
relacionados: [ADR-023, ADR-024, ADR-029, D-43, D-70]
actualizado: 2026-12-02
tags: [conecsia, adr, navegacion, permisos, frontend]
---

# ADR-033 Navegación por secciones de Registro y Administración

> [!note] Estado
> **Implementado 2026-12-02 (solicitud del usuario; diseño del agente por revisar).** No cambia permisos: reorganiza dónde se muestran los módulos ya existentes ([[ADR-023 Acceso a módulos por rol en base de datos]], [[ADR-024 Acciones por módulo y contexto de organización]]). Pregunta abierta: [[Decisiones pendientes|D-70]].

> [!warning] Contradicción (2026-12-03)
> Los puntos 1 y 2 (Personas como sección de Registro, sin ítem propio) fueron reemplazados por [[ADR-036 Registro con sección Ingresos y Personas como ítem propio]] a pedido del usuario: Registro tiene ahora las secciones Registro e Ingresos, y Personas vuelve a ser un ítem propio en `/personas`. Los puntos 3, 4 y 5 (salvo la ruta de `personas`) siguen vigentes.

## Contexto
El menú lateral tenía un ítem «Personas» en el grupo Operación junto a Control de accesos, mientras la portería (validar QR, entradas y salidas) vivía en «Registro». Sedes y áreas, Puntos de acceso y Marca y correo solo eran pestañas dentro de otras páginas de Administración, y el módulo `sedes` aparecía en Gestión como «Pronto». Se pidió separar la operación de registro de la administración de personas y centralizar las configuraciones en Administración.

## Decisión
1. **Módulo Registro con dos secciones** (pestañas `Registro` y `Personas`): `/registro` (módulo `registro`) y `/registro/personas` (módulo `personas`). Cada sección exige su módulo con `RutaModulo`; la pestaña solo aparece si el servidor lo concede. Con solo `personas`, el ítem del menú y `/registro` llevan a `/registro/personas`. **Implementado.**
2. **Personas deja de ser un ítem propio** del menú (ya no aparece en Operación). `/personas` redirige a `/registro/personas`. El catálogo «Tipos de persona» queda como vista interna de la sección Personas. **Implementado.**
3. **«Gestionar acceso» dentro de Registro › Personas** sin navegar a Control de accesos: un único componente `GestionarAccesoPersona` (consulta `GET /api/accesos/persona/{id}`: abre el registro activo existente o la creación con la persona identificada). `/control-accesos?persona=ID` usa el mismo componente (compatibilidad de enlaces). **Implementado.**
4. **Administración se arma desde `SECCIONES`**: cada sección concedida es un ítem del menú — Usuarios, Perfiles, Organizaciones, Zonas empresariales, **Sedes y áreas**, **Puntos de acceso** y **Marca y correo** — con iconografía propia (`organizacion`, `sede`, `ubicacion`, `correo`). Se conservan los módulos que ya validan sus endpoints: `sedes` para Sedes y áreas y Puntos de acceso; `organizaciones` para Marca y correo. El módulo `sedes` ya no se lista como «Pronto». **Implementado.**
5. **Datos del catálogo** (migración `20261202…_ReorganizacionNavegacionRegistroAdministracion`, solo datos): `personas.ruta = /registro/personas`; `sedes` se renombra «Sedes y áreas» con ruta `/administracion/sedes`; descripciones actualizadas. `modulos_permisos` no cambia: ningún rol gana ni pierde acciones. **Implementado.**

## Alternativas consideradas
- **Módulos nuevos `puntos_acceso` y `marca`** para asignar cada opción por separado: requiere migrar permisos (copiar los de `sedes`/`organizaciones`) y cambiar los atributos de los endpoints. No se hizo para respetar el sistema de permisos existente; queda como D-70.
- **Mover Personas como sección y además dejar el ítem antiguo**: duplicaría la navegación (rechazado por el requisito «sin opciones duplicadas»).

## Consecuencias
- El acceso real sigue decidiéndolo el servidor por módulo y acción; ocultar opciones es solo presentación.
- Un rol con `sedes` ve dos ítems de Administración (Sedes y áreas, Puntos de acceso); con `organizaciones`, dos (Organizaciones, Marca y correo).
