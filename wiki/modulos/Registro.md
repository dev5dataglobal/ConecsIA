---
tipo: modulo
estado: implementado
fuentes: [PRD v0.1]
relacionados: [RF-10, ADR-029, D-10, Control de accesos, Correo de acceso con QR y carnet digital]
actualizado: 2026-12-10
tags: [conecsia, modulo, registro, porteria, qr]
---

# Registro

Pantalla de portería en el grupo **Gestión** del menú. Ruta `/registro`, módulo `registro` (`app_modulos`, orden 25, icono `qr`). Reemplaza el botón «Validar QR» que estaba en [[Control de accesos]] (la ruta antigua `/control-accesos/validar` redirige aquí). **Implementado 2026-12-02.**

## Flujo

1. **Escanear el código**: cámara (html5-qrcode) o **carga de la imagen del QR** (captura o foto; clic o arrastrar y soltar), decodificada en el navegador con `Html5Qrcode.scanFile`. Si la imagen no trae un QR legible se avisa y no se llama al servidor. **Implementado 2026-12-10.**

> [!warning] Cambio 2026-12-10
> La carga de imagen **reemplazó** el campo de texto «Escanea aquí o pega el código» (a pedido del usuario). Con ello la pantalla deja de aceptar **lectores físicos tipo teclado** y el pegado del enlace. Si una sede usa lector físico, hay que reintroducir el campo junto a la carga de imagen.
2. **Validar y registrar**: veredicto operativo (Puede ingresar / Está dentro / No puede ingresar / Código no reconocido), carnet, punto de acceso como chips (solo los de la sede del acceso que sirven para la acción) y **una sola acción principal**: Registrar entrada si está fuera y ACTIVO, Registrar salida si está dentro. Últimos 5 movimientos.
3. **Personas dentro**: lista con búsqueda y filtro de sede (si hay más de una); cada fila permite **Registrar salida** (componente compartido `SalidaPersona`). Se vuelve a consultar cada 30 s.

Escanear no consume el acceso (solo audita el escaneo). Entrada y salida usan los endpoints de movimientos con `Idempotency-Key`; el servidor revalida vigencia, horario, sede, punto y cupo.

## Permisos (módulo `registro`)

| Acción | Habilita | Endpoint |
|---|---|---|
| Añadir | Escanear QR y registrar entradas | `POST /api/accesos/validar-qr` (solo Registro), `POST /api/accesos/{id}/entrada` |
| Editar | Registrar salidas | `POST /api/accesos/permanencias/{id}/salida` |
| Consultar | Ver personas dentro y puntos de acceso | `GET /api/accesos/presencia`, `GET /api/accesos/opciones` |

Entrada, salida, presencia y opciones aceptan **Control de accesos o Registro** con la misma acción (`[RequiereModulo(accion, modulo, alternativos...)]`, política `modulo:control_accesos|registro:Accion`, OR). `validar-qr` ya **no** acepta Control de accesos. Registro no da acceso al listado ni al detalle de registros (`GET /api/accesos` → 403).

Migración `20261202200156_ModuloRegistroPorteria` (solo datos): crea el módulo y lo asigna a todo rol que tenía `control_accesos`, con las mismas acciones (nadie pierde acceso).

> [!note] Limitación
> Un perfil con Registro·Añadir pero sin Registro·Consultar puede escanear pero no carga los puntos de acceso (opciones exige Consultar), así que no puede registrar la entrada. Asignar Consultar + Añadir (+ Editar para salidas).

## Verificación

- Backend: `CorreoQrCarnetTests` — `El_modulo_registro_valida_registra_entrada_y_salida_sin_gestionar_accesos`, `Validar_qr_ya_no_pertenece_a_control_de_accesos`.
- Frontend: `Carnet.test.tsx` (validación operativa en `/registro`, salida desde Personas dentro, INACTIVO, sin permiso de añadir).

## Secciones Registro e Ingresos (2026-12-03, Implementado — [[ADR-036 Registro con sección Ingresos y Personas como ítem propio]])
- **Registro** (`/registro`): lector QR y registro de entrada o salida de la persona escaneada. Ya no muestra la lista de personas dentro.
- **Ingresos** (`/registro/ingresos`, `IngresosPage.tsx`): «Personas dentro» con búsqueda, filtro de sede, refresco cada 30 s y «Registrar salida». Requiere `registro`·Consultar (la pestaña se oculta sin ella); la salida requiere Editar.
- Personas salió de este módulo: vuelve a ser ítem propio en Gestión (`/personas`); `/registro/personas` redirige.
- Pruebas: `Carnet.test.tsx` (Registro sin lista y con pestañas Registro/Ingresos, salida desde Ingresos, Ingresos sin Consultar).

## Secciones Registro y Personas (2026-12-02, Obsoleto — reemplazado por ADR-036)
- El módulo tiene dos pestañas: **Registro** (`/registro`, módulo `registro`: escanear QR, entradas, salidas, quién está dentro) y **Personas** (`/registro/personas`, módulo `personas`: listado, búsqueda y filtros, alta con búsqueda por documento, edición, detalle, teléfonos, vehículos, dispositivos y tipos de persona). Componente `features/registro/PestanasRegistro.tsx`.
- Cada pestaña solo aparece si el servidor concede su módulo; las rutas están protegidas por el mismo código. Con solo `personas`, `/registro` redirige a `/registro/personas`.
- **«Gestionar acceso»** se abre en la misma sección (`GestionarAccesoPersona`): consulta `GET /api/accesos/persona/{id}`; si la persona ya tiene un registro activo se carga su detalle (sin duplicar); si no, la creación con la persona identificada (Control de accesos·Añadir). Requiere Control de accesos·Consultar.
- `/personas` redirige a `/registro/personas`. Personas ya no tiene ítem propio en el menú.
