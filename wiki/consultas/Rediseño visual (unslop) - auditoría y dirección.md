---
tipo: consulta
estado: implementado
fuentes: [skill unslop (heydamir, CC BY 4.0), frontend/src]
relacionados: [Estado de implementación]
actualizado: 2026-12-03
tags: [conecsia, frontend, diseno]
---

# Rediseño visual (unslop) – auditoría y dirección

> [!note] Origen
> 2026-12-03: el usuario pidió instalar el plugin `unslop@heydamir` y rediseñar la interfaz para «humanizarla». Se instaló en alcance de usuario (`claude plugin install unslop --marketplace heydamir/unslop`). Metodología: auditoría → dirección (5 líneas) → confirmación del usuario → 9 pasadas (espaciado, color, íconos, texto, tipografía, layout, detalles, visuales, movimiento). unslop es de Damir Sokolovsky (@heydamir), licencia CC BY 4.0.

**Estado: Implementado (2026-12-03)** en la rama `feat/rediseno-unslop`, sin commit. Dirección aprobada por el usuario; tipografía elegida: **Inter + JetBrains Mono**; landing en **oscuro neutro**.

## Auditoría (2026-12-03)

Revisión visual de `/` y `/ingresar` en Docker (8080) y del CSS de `frontend/src` (~6 300 líneas). Veredicto: **slop alto** → proceso completo.

| Señal | Dónde |
|---|---|
| Texto con degradado (morado→lima) en titulares | Landing h1, login h1 |
| Degradados de tono a tono en superficies y botones | `tokens.css` (`--ui-degradado-*`), sidebar, ítem activo, avatar, botones primarios, banner del dashboard; 160+ usos (104 en `presentacion.css`) |
| Lavados radiales y blobs difuminados detrás del contenido | Shell (`appShell.css:29-31`), dashboard (`dashboard.css:16-18,94`), login (orbes que flotan) |
| Resplandores de color | Botón «Iniciar sesión», punto lima con `box-shadow: 0 0 10px` (`appShell.css:104,152`), ícono activo |
| Partículas/puntos flotantes y rejilla de puntos | Landing, login |
| Etiquetas en mayúsculas con tracking | «EL RETO», «CÓMO FUNCIONA», «PASE DE INGRESO», títulos de grupo del menú; 22 archivos |
| Titulares 700–800 con tracking negativo | 41 reglas ≥700 en 10 archivos |
| Pastilla sobre el titular | «● Plataforma de gestión y control de accesos», «● Control de accesos en tiempo real» |
| Saludo como título | «Bienvenido de nuevo» en login |
| Puntos finales en titulares | «Cada acceso bajo control.», «…eficiente.» |
| Copy genérico | «de forma segura y eficiente», «plataforma centralizada» |
| Movimiento en bucle sin propósito | `lp-flotar`, `lp-titilar`, `lp-pulso`, `lg-flotar`, `lg-deriva`, `lg-pulso`, `lg-scan`, brillos `*-brillo` |
| Barras con degradado y animación de crecimiento | Gráfica del dashboard |
| Layout tipo plantilla (bento, tarjetas flotantes) | `ServiciosBento`, hero con 3 tarjetas superpuestas |
| Inter sin elección explícita | `styles.css` |

## Dirección propuesta

- **Producto.** ConecsIA registra quién está autorizado, quién entra y sale y quién sigue dentro en cada sede, para administradores, operadores de portería y auditores.
- **Carácter.** firme, legible, de turno.
- **Mundo.** La portería: el libro de minuta, el pase de visitante plastificado, el sello de hora, la garita de noche.
- **Momentos.** Landing: el pase/carnet con QR como objeto real y la línea de tiempo de una autorización. App: el bloque «Dentro ahora» y una gráfica principal de entradas por hora en el dashboard.
- **Firma.** El sello de hora en mono (`08:42 · Portería norte`) en cada movimiento.

## Decisiones visuales propuestas

- **Color.** Morado institucional `#6953da` como único acento (primario, selección, cifra clave); variante más oscura cuando es texto. Lima solo como punto de estado «dentro/vigente», sin brillo. Superficies en rampa neutra casi gris (sin lavanda en fondos). Se eliminan los tres `--ui-degradado-*`.
- **Tipografía.** Candidata: IBM Plex Sans + IBM Plex Mono (técnica, institucional, buena lectura en portería); alternativa: mantener Inter + añadir mono para horas y códigos. Pesos 400/500, 600 excepcional.
- **Forma.** Controles 8–10 px, tarjetas 12–16, paneles 16–20; radios anidados.
- **Movimiento.** Una curva (`cubic-bezier(0.22,1,0.36,1)`), sin bucles salvo spinners de carga reales.

## Resultado (2026-12-03)

- **Base:** `src/styles/tokens.css` reescrito (rampa grafito, morado como único acento, `--ui-degradado-*` ahora planos, radios 6/8/12/16, sombras neutras, duraciones y curva única, `--ui-fuente-mono`, clase `.ui-sello`, `prefers-reduced-motion` global). `index.html` carga Inter 400–600 + JetBrains Mono. Shell (`appShell.css`) con lateral grafito, filas de 36 px, activo por escalón de superficie; se quitaron el lavado de fondo y el lema «Innovación que conecta». Logo `LogoConecsia` sin degradado.
- **Landing** (`presentacion/`): hero en split con un pase plastificado con QR y sello `08:42 · Portería norte` junto a la línea de tiempo; CSS de ~3 900 a ~1 850 líneas; sin partículas, bucles, bento ni texto con degradado.
- **Login, registro, carnet:** pase de ingreso limpio como momento; titular «Quién entra, quién sale y quién sigue dentro, en todas tus sedes»; «Bienvenido de nuevo» → «Ingresar»; «Actividad» → «Minuta de portería».
- **Dashboard y administración:** «Hola, {nombre} 👋» → «Inicio»; sin mascota robot; una gráfica principal (solo la barra de hoy en morado); donut → lista con barras finas; «Dentro ahora» con punto lima y horas en mono. `administracion.css` (base `ad-*` compartida) sin degradados ni shimmer.
- **Módulos operativos y usuario:** badges sobrios, `.ui-sello` en horas/códigos, CSS de usuario reescrito legible con tokens, campos alineados a 40 px.

**Verificación:** `tsc -b` limpio; vitest 104/104 (18 archivos); oxlint sin errores (6 avisos que ya existían); landing y login revisados en el navegador (Docker 8080, imagen `web` reconstruida).

> [!todo] Pendiente
> - Recorrido visual con sesión de las pantallas autenticadas (dashboard, administración, control de accesos, personas, vehículos/dispositivos), que no se pudo hacer sin credenciales.
> - Confirmar los cambios de texto: titular de landing «Cada visita, registrada» (antes «mejor gestionada»), titular del login, «Ingresar».
> - Las horas de ejemplo en la landing y el login (07:41, 08:42…) son datos ilustrativos nuevos y están rotulados como ejemplo.
> - El logo de la landing (tile morado con escudo) y el del login/shell (`LogoConecsia`) no coinciden. Ya era así antes; hay que unificarlo.
> - El estado del carnet «ACTIVO/INACTIVO» ahora se ve en sentence case solo por CSS.
> - `MascotaConecsia` queda sin uso en `shared/ui/Marca.tsx`.

## Corrección 2026-12-04: vuelve la paleta de marca

> [!warning] Contradicción
> La dirección del 2026-12-03 (superficies grafito neutras, morado solo como acento puntual) fue **rechazada por el usuario** el 2026-12-04: «el diseño está muy plano, se debe mejorar siguiendo la paleta de colores establecida; el login anterior estaba más bonito, vuélvelo a integrar». Prevalece esta corrección.

- **Login:** `features/sesion/IngresarPage.tsx` e `ingresar.css` restaurados a HEAD (pase de ingreso, aurora violeta/lima, orbes, «Bienvenido de nuevo»). Queda fuera del rediseño.
- **Tokens:** se vuelve a la paleta institucional: fondos lavanda, noche violeta `#261b6b`, degradados de marca (`--ui-degradado-*`), sombras con tinte violeta. Se añaden `--ui-halo-marca` y `--ui-sombra-boton`, y los radios pasan a 6/10/16/20. Se conservan del 2026-12-03: la rejilla de 4 px, pesos 400–600, sentence case, mono `.ui-sello` y el movimiento sin bucles decorativos.
- **Shell:** lateral con `--ui-degradado-lateral` y halo; ítem activo con tinte lila, ícono lima e indicador lima; avatar con degradado. El logo `LogoConecsia` recupera el degradado lila→morado y usa un id único (`useId`).
- **Landing:** fondo tinta como el login, aurora estática, «Cada visita, registrada» en lima sólido, botones violeta con degradado, pase con franja de marca y QR con celdas violeta. El logo del nav y del pie ahora es `LogoConecsia`.
- **Dashboard y administración:** banner noche violeta con halo, mascota estática (oculta en móvil), tiles de íconos, métrica «dentro» destacada en lima, barras lila→morado. `ad-boton` con degradado de marca y `ad-boton-acento` en lima.
- **Módulos:** resúmenes en violeta tenue, iniciales con degradado, «Dentro» en lima tenue, escáner con marco lima y carnet con cabecera de marca y halo.
- **Verificación:** tsc limpio; vitest 104/104 con `--maxWorkers=2`; en paralelo completo hay tiempos de espera por carga del equipo, y cada archivo pasa por separado. Landing y login revisados en Docker 8080.

> [!todo] Pendiente
> Revisión visual con sesión de dashboard, administración y módulos. La landing aún conserva los textos del 2026-12-03 («Cada visita, registrada»); el usuario puede pedir volver a los anteriores.

## Ajuste 2026-12-10: historiales del detalle de acceso

El usuario pidió organizar los historiales del detalle de acceso según una captura de referencia. **Implementado:** dos columnas (estados con línea de tiempo, chip de usuario y notas con rótulo; movimientos en tarjetas con resultado; bitácora como tarjeta desplegable). Ver `log.md` 2026-12-10.
