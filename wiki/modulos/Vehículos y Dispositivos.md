---
tipo: modulo
estado: implementado
fuentes: [PRD v0.1]
relacionados: [HU-047, HU-049, RF-16, RF-17, ADR-026, ADR-029, ADR-035, D-31, D-32, D-33, D-73, D-74, D-75, D-76]
actualizado: 2026-12-02
tags: [conecsia, modulo, vehiculos, equipos, autorizaciones]
---

# Vehículos y Dispositivos

Pantallas `/vehiculos` y `/dispositivos` (grupo **Operación**, módulos `vehiculos` y `dispositivos`) para consultar los objetos de las [[Persona|personas]] y gestionar sus solicitudes de acceso. Diseño: [[ADR-035 Gestión de solicitudes de vehículos y dispositivos desde sus módulos]]. Ciclo y reglas del objeto: [[ADR-026 Autorización de ingreso de vehículos y dispositivos]]. Mismo mecanismo que [[Control de accesos]] (sin flujo propio).

> [!note] Estado 2026-12-02: **Implementado y verificado por pruebas** (backend de integración y frontend). Sin recorrido en navegador contra la API real (ver [[Estado de implementación]]).

## Filtros (Implementado)
| Filtro | Vehículos | Dispositivos |
|---|---|---|
| Texto (parcial, `ILIKE`) | placa (sin espacios ni guiones), marca, modelo, nombre o documento de la persona | marca, modelo, serial (normalizado), identificador, tipo, nombre o documento |
| Estado de acceso | Pendiente · Aprobada · Rechazada · Revocada · **Sin solicitud** | igual |
| Registro | Solo activos (por defecto) · Incluir inactivos (vehículo inactivo o desasociado; dispositivo inactivo) | igual |

Los filtros se combinan en el servidor; paginación de 20 en servidor. Indicadores (registrados, pendientes, aprobados, revocados) con conteos reales por estado que respetan el texto buscado; al pulsarlos aplican el filtro.

## Tabla (Implementado)
- **Vehículos:** Placa (y tipo) · Modelo · Marca · Color · Persona · Identificación · Estado · Acciones. Un vehículo compartido aparece una vez por persona asociada (relación N:M).
- **Dispositivos:** Tipo de dispositivo (e identificador) · Marca · Serial · Persona · Identificación · Estado · Acciones.
- Estado con badge (mismos colores que Control de accesos) más «Vencido» y «Dentro» cuando aplica, y sede/destino de la solicitud.

## Acciones por estado y permiso (Implementado; el servidor decide)
| Estado | Acción | Permiso visible |
|---|---|---|
| Sin solicitud / Rechazada | Solicitar acceso | módulo·Añadir (objeto y persona activos) |
| Pendiente | Aprobar · Rechazar (motivo obligatorio) | Autorizaciones·Editar |
| Aprobada | Revocar (justificación obligatoria) | Autorizaciones·Editar |
| Revocada | Reenviar solicitud | módulo·Añadir |
| Cualquiera | Ver historial · Editar (formularios de Personas) | Consultar · Personas·Editar + módulo·Editar |

Todas las acciones sensibles abren un diálogo de confirmación; aprobar admite observación opcional. «Registrar vehículo/dispositivo» busca a la persona y reutiliza los formularios de [[Personas]].

## Solicitar y reenviar
- La solicitud se agrega a un **registro de acceso activo de la persona** (sede, destino, periodo, encargado). El diálogo lista los disponibles (`registros-disponibles`); si no hay, ofrece «Crear un registro de acceso en Control de accesos».
- Reenviar preselecciona el registro de la revocada si sigue activo; crea una solicitud **Pendiente** nueva vinculada a la anterior.

## Historial y trazabilidad (Implementado)
Por objeto y persona, cada solicitud muestra: sede/destino, registro y su estado, categoría y periodo, **solicitada por** y cuándo, **encargado**, **decidida/revocada por** y cuándo, motivo de la solicitud, motivo de la decisión, enlaces de reenvío («Reenvío de #N» / «Se reenvió como #M») y todas las transiciones (`autorizacion_objeto_transicion`, inmutable). Auditoría `Solicitar`/`Reenviar`/`Aprobar`/`Rechazar`/`Revocar` en `auditoria` (append-only).

## Verificación (2026-12-02)
- Backend `GestionVehiculosDispositivosTests` (11 pruebas de integración, PostgreSQL real): registrar y ver en el módulo; solicitar y aprobar desde Vehículos ⇒ visible en Control de accesos; aprobar desde Control de accesos ⇒ visible en el módulo; rechazo con motivo y actor; revocar + reenviar con historial y sin doble reenvío; 4 solicitudes simultáneas desde ambos módulos ⇒ 1; 3 decisiones simultáneas ⇒ 1 transición; solo registros activos de la misma persona y categoría compatible; filtros combinados (texto, estado, placa con guion y minúsculas, sin solicitud); ciclo completo de dispositivos sincronizado; usuarios sin permiso ⇒ 403; otra organización ⇒ 404 / 0 filas.
- Frontend `ObjetosAccesoPage.test.tsx` (6): columnas y filtros combinados; rechazo exige motivo; reenvío con registro preseleccionado; sin registro activo ofrece crearlo; historial con reenvíos, actores y motivos; columnas de dispositivos y acciones ocultas sin permiso.

## Pendiente
> [!todo] Pendientes
> - [[Decisiones pendientes|D-73]] matriz de permisos con acciones propias (aprobar/rechazar/revocar/reenviar) en lugar de Autorizaciones·Editar.
> - [[Decisiones pendientes|D-74]] notificar al encargado al crear o reenviar una solicitud (hoy solo queda visible en las pantallas).
> - [[Decisiones pendientes|D-75]] ¿se reenvían también las rechazadas?
> - [[Decisiones pendientes|D-76]] registro vencido y estado mostrado cuando el objeto tiene solicitudes en varios registros.
> - Exportación del listado; tiempo real (hoy refresco al actuar, al enfocar y cada 30 s).
