---
tipo: arquitectura
estado: implementado
fuentes: [Paleta de colores 2026-10-17, Mockup Figma ConecsIA]
relacionados: [ADR-015, HU-002, HU-013, D-01]
actualizado: 2026-12-10
tags: [conecsia, frontend, diseno]
---

# Sistema visual

Fuentes entregadas por el usuario el 2026-10-17: la paleta oficial (imagen) y el mockup de Figma `ConecsIA` (frame de la pantalla "Personas", 1920 px, generado con Lovable). Aplicado al frontend el mismo día (**Implementado**).

## Paleta y tokens (Tailwind v4, `frontend/src/styles.css`)
| Token | Hex | Uso |
|---|---|---|
| `marca` | `#6953DA` | Botón primario, ítem activo del menú, avatar, página actual |
| `marca-suave` | `#9C8BE7` | Anillo de foco de los campos |
| `marca-tenue` | `#EFECFB` | Fondo de íconos en tarjetas y filas (derivado, no está en la paleta) |
| `marca-oscura` | `#5641C4` | Hover del primario (derivado) |
| `acento` | `#D5F379` | Estado "Activa" (con texto `tinta`) |
| `tinta` | `#131315` | Barra lateral y texto principal |
| `gris` | `#838383` | Bordes e íconos; **no** para texto pequeño (contraste 3,8:1) |
| `tinta-suave` | `#5C5C60` | Texto secundario (derivado para cumplir AA) |
| `superficie` | `#EEEEEC` | Fondo de la aplicación |
| `fondo` | `#FDFDFD` | Tarjetas, cabecera, tabla |
| `linea` | `#E4E4E1` | Divisores (derivado) |

Tipografía: Inter (Google Fonts), igual que el mockup.

## Patrones tomados del mockup
- Barra lateral oscura con marca "ConecsIA / Control de acceso", ítem activo en píldora `marca` y botón "Colapsar menú".
- Cabecera clara con estado de conexión, tarjeta de organización y avatar con iniciales del usuario.
- Página: migas, título y subtítulo, acción primaria a la derecha, tarjetas de resumen con ícono, tarjeta con filtros y tabla (encabezados en mayúsculas pequeñas, avatar por fila, estado en píldora, paginación con la página actual en `marca`).

## Desviaciones deliberadas (no inventar funcionalidad)
> [!note] Solo se muestra lo que existe
> - El menú lista únicamente módulos implementados (Inicio, Sedes); el mockup muestra Dashboard, Personas, Autorizaciones, Visitas, etc.
> - Sin buscador global, selector de sede ni notificaciones: no hay backend. El selector de organización es informativo (multi-membresía: D-03).
> - El estado "Activa" usa el lima de la paleta en vez del verde del mockup; "Restringida" (ámbar) no aplica a sedes.
> - Acciones por fila como botones de ícono (editar, inactivar) en lugar del menú "⋮".
> - Nombre: el mockup y la paleta usan **ConecsIA**; el proyecto figuraba como "ConesIA – DG". Se usa ConecsIA en la UI; confirmar en **D-01**.

## Rediseño global 2026-12-01 (Design System centralizado) — **Implementado**, verificado en navegador
> [!note] Referencia y alcance
> Guía: captura de «Control de accesos» entregada el 2026-12-01 y el prompt de rediseño global. Solo cambia la presentación: sin tocar lógica, permisos, rutas, identificadores ni contratos de la API.

**Fuente única de verdad:** `frontend/src/styles/tokens.css` (importado desde `styles.css`). Contiene la paleta institucional (`--marca-*`: morado `#6953DA`, lila `#9C8BE7`, lima `#D5F379`, negro `#131315`, gris `#838383`, gris claro `#EEEEEC`, blanco `#FDFDFD`), los derivados tonales, los tokens semánticos `--ui-*` (superficies, líneas, textos, estados éxito/aviso/peligro/info), radios, sombras, degradados (`--ui-degradado-banner`, `--ui-degradado-lateral`) y la escala de espaciado. El puente `@theme` de Tailwind lee esos mismos tokens. Cambiar el color institucional, bordes o sombras = editar solo ese archivo.

**Componentes compartidos:** la base `ad-*` de `administracion.css` es la biblioteca que consumen Control de accesos, Personas y Administración: banner de módulo (`Cabecera`/`Marco`, con icono, migas con chevron, descripción y acciones; pestañas bajo el banner con subrayado lima), botones primario/secundario/acento/fantasma/peligro/icono con estados hover, active, disabled y *loading* (`aria-busy`), tarjetas, buscador y selectores, tabla (encabezado tintado, hover, cabecera pegajosa), insignias de estado con punto y contraste AA, modales, formularios. Un módulo nuevo que use `Marco`/`Cabecera` y estas clases adopta la identidad sin CSS propio.

**Layout:** lateral con degradado morado profundo, ítem activo lila con punto lima, **grupos plegables** (botón con `aria-expanded`, chevron y transición; el colapso a iconos los muestra siempre), cabecera clara con menú de cuenta y chevron, drawer en <1024 px. El menú sigue saliendo de `construirNavegacion` (permisos del backend).

**Colores duros:** ~60 hex literales de los CSS de módulos se reemplazaron por tokens; quedan en el login/presentación (tema propio oscuro) y algunos tonos puntuales de ilustración.

**Verificación:** `tsc -b` limpio; vitest 79/80 (la falla fue un *timeout* de `AdministracionPage.test` bajo carga; aislada pasa 7/7); revisado en navegador con datos simulados (escritorio 1440 px y móvil 375 px sin desbordamiento, drawer y banner). Sin probar contra la API real.

> [!todo] Pendientes
> - **Notificaciones (campana):** no hay backend; no se agregó un control falso. Requiere decisión funcional.
> - **Logo/mascota del banner:** no existen activos gráficos en el repositorio; el banner usa formas abstractas. Entregar el logo y la mascota para incorporarlos.
> - **KPI de Control de accesos** (personas registradas hoy, vehículos, horario, % válidos): la API de registros no los expone; no se inventaron. Requiere endpoint.
> - Login y página de presentación conservan su tema propio; migrarlos a los tokens es una fase aparte.
> - Revisión visual con datos reales de Personas, Dashboard, Carnet y modales de formulario; el diagnóstico automático solo cubrió Control de accesos y Administración (Usuarios).
>
> *Actualización 2026-12-02:* campana, logo/mascota (provisionales) y KPI reales de Control de accesos quedaron resueltos en la fase 2 (abajo).

## Fase 2 del rediseño 2026-12-02 (cierre de brecha con la referencia) — **Implementado**, verificado en navegador con datos simulados
> [!note] Alcance
> Segunda iteración sobre la misma captura de «Control de accesos». Solo presentación: sin cambios en API, permisos, rutas, validaciones ni identificadores; los textos y nombres accesibles que usan las pruebas se conservan.

**Diagnóstico (2026-12-02).** La base de la fase 1 estaba completa (tokens, biblioteca `ad-*`, banner, drawer). Brechas frente a la referencia: sin logo ni mascota, sin campana, grupos del menú como rótulos en mayúsculas, celdas de Control de accesos sin avatar ni iconos, sin indicadores, paginación sin números, sin botón de refrescar, y colores ajenos a la paleta en Personas (azul de «Gestionar acceso»), Dashboard (tono «azul») y Carnet (grises pizarra).

**Nuevas piezas del Design System**
| Pieza | Archivo | Uso |
|---|---|---|
| `LogoConecsia`, `MascotaConecsia` | `frontend/src/shared/ui/Marca.tsx` | SVG originales y decorativos (`aria-hidden`); colores desde `var(--marca-*)` |
| `Indicador` (KPI) + prop `resumen` de `Marco` | `administracion/componentes.tsx` | Tarjeta con icono y tono (`morado`, `lima`, `lila`, `noche`); clicable con `aria-pressed` |
| `Paginacion` | `componentes.tsx` | «N registros · Página X de Y», Anterior / números / Siguiente |
| `CeldaPersona` | `componentes.tsx` | Avatar de iniciales + nombre + dato secundario |
| `Filtro` con `icono` | `componentes.tsx` | Selector con icono a la izquierda |
| `.ad-dato`, `.ad-herramientas-fin`, `.ad-accion[data-icono='flecha']` | `administracion.css` | Dato de celda con icono, acciones al final de la barra, «ver detalle» en píldora |
| Token `--marca-morado-claro` | `styles/tokens.css` | Reemplaza el `#7b66ea` repetido en degradados |

**Layout.** Lateral de 17.5rem con logo, grupos como ítems con icono y chevron (el que contiene la página activa se resalta), submódulos con sangría y guía vertical, «General» sin encabezado (Dashboard directo), lema «Innovación que conecta» al pie. Cabecera con **campana de notificaciones**: abre un panel con estado vacío honesto («Estás al día…»); sin contador ni avisos simulados porque no hay servicio.

**Banner (`Cabecera`).** Icono en mosaico con sello lima, onda lima decorativa y mascota a la derecha (≥1280 px; `mascota={false}` la quita). El Dashboard reutiliza la mascota en su banda.

**Control de accesos.** Indicadores **con datos reales de la API** (sin cifras inventadas): registros totales (`GET /api/accesos?tamano=1`), por aprobar (`estado=Pendiente`), personas dentro (`/presencia`) y, con permiso de vehículos o dispositivos, objetos dentro (`/objetos-dentro`). «Por aprobar» aplica el filtro de estado; «Personas dentro» abre esa pestaña. Comparten la clave `['accesos', …]`, así que se refrescan tras cada mutación. Tabla con avatar, categoría con icono, fechas, vehículos y sede con iconos, botón de refrescar (`refetch`) y paginación compartida (también en Historial).

> [!note] Desviaciones deliberadas respecto a la captura
> - Los KPI de la captura (personas registradas hoy, vehículos registrados, horario de operación, % de accesos válidos) **no existen en la API**; se usaron los cuatro indicadores reales anteriores. Las mini-gráficas no se dibujan: no hay serie temporal y una línea decorativa sugeriría datos que no existen.
> - No se agregó botón «Filtrar»: los filtros se aplican al instante; un botón sin efecto sería un control falso.
> - Logo y mascota son ilustraciones propias provisionales; reemplazar por los activos oficiales cuando se entreguen (**D-65**).

**Colores.** Personas (`Gestionar acceso` → lila; `Asociar` → lima; permisos con tokens de aviso), Dashboard (tono «azul» → lila; neutro → gris de marca) y Carnet (superficies, textos y estados con tokens). **No** se tocó el color por defecto de la marca por organización (`#0B5FFF` / `#0F172A`, backend), que es configuración de negocio (**D-66**).

**Verificación.** `tsc -b` limpio; `vite build` correcto; vitest **80/80** en secuencia (en paralelo, con Vite y Docker activos, fallan por *timeout* pruebas distintas en cada corrida); `oxlint` sin advertencias en los archivos tocados (las 5 existentes son de `IngresarPage`, `DispositivosPersona` y `PersonasPage`). Navegador con arnés en memoria (token y `fetch` simulados, sin cambios de código): 1600 px (Control de accesos, Usuarios, panel de notificaciones) y 390 px (drawer, banner, KPI 2×2, filtros a ancho completo, tabla con desplazamiento horizontal dentro de la tarjeta, sin desbordar la página). **No probado contra la API real**: no hubo sesión disponible.

> [!todo] Pendientes de esta fase
> - Activos oficiales de logo y mascota (D-65).
> - Color por defecto de la marca de organización (D-66).
> - Servicio de notificaciones (la campana ya tiene su panel).
> - Tablas en móvil como tarjetas (hoy: desplazamiento horizontal controlado); requiere etiquetar cada celda.
> - Login y presentación siguen con su tema propio oscuro.


## Marca y correo rediseñado (2026-12-02) — **Implementado**, verificado en navegador con datos simulados
- **Formulario por bloques** con icono: Identidad visual, Remitente, Textos del mensaje, Avisos de cambios. Contador de caracteres por campo (visible al enfocar o cerca del límite), ayudas y errores por campo.
- **Color:** muestra clicable (selector nativo) + código `#RRGGBB` editable con validación en vivo; **combinaciones sugeridas** (ConecsIA, Lila, Azul, Verde, Coral, Grafito) como atajos, sin restringir la elección.
- **Avisos de cambios** (`notificarCambios`): tarjetas de opción en lugar de un `select`; mismos valores `Reenviar`/`Ninguno`.
- **Vista previa en vivo** (Propuesta de UX): se pide `POST /api/administracion/marca/vista-previa` sola, 600 ms después de dejar de escribir y solo con valores válidos (no guarda nada); los colores se aplican al instante sobre el último carnet. Pestañas Carnet (marco de teléfono) / Correo (con De y Asunto). Se quitó el botón «Vista previa».
- **Barra de guardado fija** con «Cambios sin guardar» / «Todo guardado», «Descartar» y «Guardar marca» (deshabilitado si no hay cambios). Estado de marca personalizada y de logo con enlace a Organizaciones.
- Sin cambios en API, validaciones ni permisos (`organizaciones` consultar/editar). Verificado: `tsc -b`, vitest 80/80, navegador (paleta, escritura con 1 sola petición, color inválido sin petición). Sin prueba contra la API real.


## Tablas compactas y ritmo vertical (2026-12-10) — **Implementado**, verificado con pruebas (sin revisión en navegador)
- **Tablas (`administracion.css`, todos los módulos):** celdas con más aire (`td` 0.875rem × 1rem, alto mínimo 3.5rem; encabezado 2.75rem), tarjeta del panel con padding 1.5rem.
- **Ritmo vertical del panel:** `.ad > .ad-tarjeta > * + *` separa 1rem cada bloque hijo (notas, chips, filtros, rejillas). Corrige la nota de [[Administración|Marca y correo]] pegada a los chips de estado.
- **Control de accesos — lista:** columna *Condiciones* en dos líneas cortas (fechas «01 dic – 31 dic 2026» + chip «Lun – Vie, 07:00 – 17:00»; varios horarios ⇒ primero y «+N»); el texto completo queda en `title` y en el detalle. *Sede / destino* = sede + chip del área; el anfitrión pasa al `title`. Estado «Pendiente» (antes «Pendiente de aprobación»). Descripción del banner acortada.
- Patrón reutilizable: `.ca-celda`, `.ca-principal`, `.ca-chip` en `controlAccesos.css`; formato en `formato.ts` (`rangoFechas`, `resumenFranjas`, `condicionesCortas`, pruebas en `formato.test.ts`).

## Unificación por función y paleta oficial (2026-12-10) — **Implementado**, verificado con pruebas (sin revisión en navegador)
Solicitud del usuario: rediseño de módulos internos, tablas y modales con la paleta oficial. Todo sale de `styles/tokens.css` y de las clases compartidas `ad-*`, por lo que aplica a toda la plataforma interna (no a la landing ni a la página pública de invitación).

| Función | Clase | Estilo |
|---|---|---|
| Añadir / Crear / Guardar / confirmar | `.ad-boton` | Lima `#D5F379`, texto `#131315`, radio 8 px, semibold |
| Editar / Configurar | `.ad-boton-editar` (nueva) | Morado `#6953DA`, texto `#FDFDFD` |
| Revocar / Eliminar en confirmaciones | `.ad-boton-peligro` | Rojo sólido `#E53935`, texto blanco |
| Revocar / Rechazar en filas y barras | `.au-peligro` | Rojo suave `#FFEBEE` con borde y texto rojo |
| Cancelar / Cerrar / neutras | `.ad-boton-sec` | Blanco `#FDFDFD`, borde gris `#838383`, texto negro; hover `#EEEEEC` |
| Acción con ícono «editar» | `BotonIcono` (`data-tono='editar'`) | Morado sólido; «peligro» en rojo suave |

- **Tokens:** rojo semántico `--ui-rojo: #e53935` (`--ui-rojo-tenue: #ffebee`, `--ui-rojo-texto: #c62828` AA); `--ui-degradado-banner` = `#6953DA → #4B39B5`; tokens `--ui-boton-*` y `--ui-radio-boton: 8px`.
- **Banner de módulo:** radio 12 px y degradado oficial; sobre el banner `.ad-boton` lima y `.ad-boton-editar` morado translúcido.
- **Pestañas (`.ad-tabs`):** tipo píldora; activa morada con texto blanco; inactivas blancas con borde `#EEEEEC`; contador en badge gris.
- **Tablas:** encabezado blanco con texto gris oscuro semibold, divisores `#EEEEEC`, hover suave, títulos en negrita `#131315`.
- **Utilidades nuevas:** `.ad-info` (banner informativo con ícono `info`, agregado a `Icono`), `.ad-chip` (chip gris con ícono).
- **Alertas y notificaciones:** pestañas en píldora con contador, banner informativo, tabla con columna agrupada **Canales** (Activa · Aviso en la app · Correo), «Quién la recibe» en chip con ícono, **Configurar** morado con engranaje alineado a la derecha.
- **Detalle de acceso:** título de contexto «Detalle de acceso #N · Persona»; tarjeta de perfil (avatar morado, nombre, tipo de acceso, documento, badges de estado); cards «Acceso autorizado» y «Trazabilidad» (Anfitrión, Fecha de registro, **Estado de decisión**) con íconos; confirmar Rechazar/Revocar/Cancelar en rojo sólido; acciones destructivas del pie en rojo suave, Aprobar en lima.
- Ajustes asociados: «Editar datos» (Personas) y «Corregir datos» (invitación) pasan a `.ad-boton-editar`; botón de **salida** del registro conserva fondo noche con texto blanco.

> [!note] No se inventaron acciones
> La solicitud mostraba ejemplos («+ Añadir alerta», «Configuración global», menú «…», «+ Añadir registro / Guardar» en el detalle de acceso). Solo se estilizaron las acciones que existen; crear notificaciones sigue pendiente (D-94) y el detalle de acceso no tiene una acción de guardar.
