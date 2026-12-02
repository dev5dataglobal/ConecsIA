---
tipo: arquitectura
estado: implementado
fuentes: [Paleta de colores 2026-10-17, Mockup Figma ConecsIA]
relacionados: [ADR-015, HU-002, HU-013, D-01]
actualizado: 2026-12-01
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
