---
tipo: modulo
estado: implementado
fuentes: [PRD v0.1, solicitud del usuario 2026-12-11]
relacionados: [RF-24, CA-19, CA-20, ADR-039, ADR-016, ADR-034, HU-045, D-95, D-96, D-97, D-98]
actualizado: 2026-12-11
tags: [conecsia, modulo, reportes]
---

# Reportes (Gestión)

> [!note] Estado
> **Implementado 2026-12-11** (rama `feature/alertas-notificaciones`). Decisión técnica: [[ADR-039 Reportes de Gestión generados en el servidor]]. Requisito: RF-24 / CA-19 / CA-20 · Historia [[EP-14 Dashboard y reportes|HU-045]].

## Acceso
- Menú **Gestión → Reportes** (`/reportes`, `/reportes/{codigo}`), módulo `reportes` (solo la acción Consultar tiene sentido).
- Cada reporte exige además Consultar en su módulo fuente (tabla abajo). Sin él, no aparece en el catálogo y la API responde 403 (consulta y exportación).
- **Concesión inicial (migración `ModuloReportes`, Propuesta, D-97):** roles con Organizaciones·Editar o Auditoría·Consultar reciben Reportes·Consultar. El resto se asigna en Administración › Perfiles.

## Reportes

| Código | Reporte | Fuente (tablas) | Módulo fuente | Filtros | Cálculo |
|---|---|---|---|---|---|
| `historial-visitas` | Historial de visitas | `visita` + `permanencia` + `persona`/`sede`/`area` | Control de accesos o Registro | fechas, sede, destino, persona, tipo de persona, estado | Fecha = `fecha_esperada` o día local de creación; entrada/salida de la permanencia; en curso sin salida |
| `entradas-salidas` | Entradas y salidas | `movimiento_acceso` | Control de accesos o Registro | fechas, sede, destino, persona, movimiento, estado (Confirmado/Denegado) | Incluye intentos denegados con motivo; destino del episodio o del registro |
| `autorizaciones` | Autorizaciones | `autorizacion` | Control de accesos o Autorizaciones | fechas (creación), sede, destino, persona, modalidad, estado | Autorizado por = decisor (o «Automática (política)»); vigencia con `ReglasAutorizacion.Vigencia` |
| `autorizaciones-vencidas` | Autorizaciones vencidas | `autorizacion` | Control de accesos o Autorizaciones | fechas (vencimiento), sede, destino, persona, modalidad | Aprobada (o «Vencida» histórica) con fecha y hora final pasadas en la hora local de la sede (misma regla que `Vencio`); días desde el vencimiento; las agotadas por cupo no se incluyen |
| `personas-dentro` | Personas actualmente dentro | `permanencia` abierta | Control de accesos o Registro | sede, destino, persona, tipo de persona | Corte = instante de la consulta; solo permanencias abiertas (la salida las cierra) |
| `permanencia` | Permanencia | `permanencia` | Control de accesos o Registro | fechas (entrada), sede, destino, persona, estado | Duración = `duracion_segundos`; las abiertas sin salida ni duración; promedio, máxima y mínima solo con finalizadas |
| `visitas-ubicacion` | Visitas por ubicación | `visita`, `movimiento_acceso`, `permanencia` | Control de accesos o Registro | fechas, sede, persona, tipo de persona | Por sede: visitas, visitantes distintos, entradas y salidas confirmadas de esas visitas, pendientes de salida; gráfico |
| `visitas-unidad` | Visitas por unidad | `visita` | Control de accesos o Registro | fechas, sede, destino, persona, tipo de persona | Por destino: visitas, visitantes, primera/última visita, activas (Ingreso), finalizadas; gráfico |
| `movimientos-vehiculares` | Movimientos vehiculares | `movimiento_objeto` (Vehiculo) + `vehiculo` | Vehículos | fechas, sede, conductor/documento/placa, movimiento, estado | Conductor = persona responsable; estado Dentro / Con salida / Salida registrada |
| `auditoria` | Auditoría | `auditoria` (filtro explícito por organización) | Auditoría (sin límite de sedes) | fechas, correo del usuario, entidad, resultado | Hora de la organización; acción y entidad legibles («Exportar reporte»); descripción en texto (exportaciones en lenguaje natural, modificaciones con «campo: antes → después», hasta 300 caracteres; `DescripcionAuditoria`); IP sin prefijo `::ffff:` |

## API
| Método | Ruta | Descripción |
|---|---|---|
| GET | `/api/reportes` | Catálogo permitido |
| GET | `/api/reportes/{codigo}/filtros` | Sedes y destinos del alcance, tipos y estados presentes en los datos, etiquetas y máximos |
| GET | `/api/reportes/{codigo}?desde&hasta&idSede&idArea&persona&tipo&estado&orden&direccion&pagina&tamano` | Consulta paginada (≤ 200) y ordenada en servidor |
| GET | `/api/reportes/{codigo}/excel?…` | `.xlsx` con todas las filas (máx. 50 000) |
| GET | `/api/reportes/{codigo}/pdf?…` | PDF con todas las filas (máx. 5 000) |

Errores: 400 filtros inválidos (fechas invertidas, orden no permitido) · 403 sin módulo fuente o sede/destino fuera del alcance · 404 reporte inexistente · 422 límite de exportación.

## Interfaz
Catálogo con búsqueda (Ctrl/⌘ K, ignora tildes) y pestañas por categoría en píldoras; tarjetas con icono de color por reporte, categoría, filtros, «En tiempo real» (reportes sin filtro de fechas) y «Gráfico» (rediseño 2026-12-11 según maqueta del usuario); vista genérica con banner (volver, Exportar Excel, Exportar PDF), panel de filtros (rango con atajos Hoy/7 días/30 días/Este mes, sede → destino dependiente, persona, tipo, estado, Consultar/Limpiar, aviso de cambios sin consultar), indicadores con icono y color según su significado (entradas verde, salidas azul, denegados rojo, pendientes ámbar), gráfico de barras agrupadas (reportes agregados), tabla con ordenamiento por columna (flecha visible en la columna activa), persona con iniciales y documento (sin columna «Documento» repetida en pantalla), texto en varias líneas para evitar el desplazamiento horizontal, movimiento Entrada/Salida con icono, nota de cálculo, tamaño de página y paginación. Estados de carga, vacío, error y sin permiso.

## Verificación (2026-12-11)
- `ReportesTests` (8, PostgreSQL real) y `ExportadorReportesTests` (4): ver [[Estado de implementación]].
- Vitest `ReportesPage.test.tsx` (6).

## Pendientes
D-95 (auditoría con alcance por sede), D-96 (límites), D-97 (concesión inicial), D-98 (columnas sin dato en el modelo y convivencia con ADR-034). Ver [[Decisiones pendientes]].
