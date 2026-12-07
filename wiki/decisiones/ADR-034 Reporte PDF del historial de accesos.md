---
tipo: adr
estado: implementado
fuentes: [solicitud del usuario 2026-12-02]
relacionados: [ADR-016, ADR-008, ADR-032, RF-24, CA-19, D-15, D-55, D-71]
actualizado: 2026-12-02
tags: [conecsia, adr, reportes, pdf, historial]
---

# ADR-034 Reporte PDF del historial de accesos

> [!note] Estado
> **Implementado 2026-12-02 (solicitud del usuario; diseño del agente por revisar).** Reemplaza la exportación CSV del historial. Concreta parcialmente [[ADR-016 Reportes y exportaciones Excel y PDF]] (aún en Propuesta). Preguntas abiertas: [[Decisiones pendientes|D-71]].

> [!warning] Contradicción con ADR-016 (Propuesta, 2026-10-17)
> ADR-016 proponía generar los reportes en el **backend** y descartaba la generación en el navegador («expone datos completos al cliente y no escala»). Este ADR genera el **documento** en el navegador con datos que **filtra, limita y audita el servidor**. Justificación: el usuario ya está autorizado a ver esas filas en el listado; el servidor no entrega más de lo que muestra la pantalla (mismos filtros, alcance por sedes, máximo 5 000 filas); se evita sumar una librería PDF con licencia por revisar (QuestPDF exige licencia comercial por encima de cierto ingreso) o fuentes en el contenedor Linux. Si se requieren reportes grandes, firmados o archivados, aplica ADR-016 (generación en segundo plano). Registrado en `log.md` 2026-12-02.

## Decisión
1. **Filtros del historial** (servidor, `GET /api/accesos/historial`): combinables (Y). **Placa**: búsqueda parcial sobre `placa_normalizada` (sin espacios ni guiones, mayúsculas), `LIKE` con comodines neutralizados. **Fechas**: días calendario en la **zona horaria de la sede** de cada movimiento (`timezone(zona, ocurrido_en)` vía `TimeZoneInfo.ConvertTimeBySystemTimeZoneId`); «hasta» incluye el día completo (< día siguiente). Fecha inicial posterior a la final ⇒ **400**. Cada fila trae `zonaHoraria` y `vehiculos` (placas del registro). **Implementado.**
2. **Datos del reporte** `GET /api/accesos/historial/reporte` (Control de accesos·Consultar): los mismos filtros y la misma consulta del listado, sin paginar, máximo **5 000** movimientos (si se supera ⇒ 400 «acota el rango»); marca resuelta con [[ADR-032 Marca por sede con herencia campo a campo]] (la de la sede si se filtró por una sede del alcance; si no, la general) con el logo como data URI; nombre, identificación y contacto de la organización; filtros aplicados en texto legible (nombres, no ids); instante y usuario que genera. **Se audita** `ExportarHistorial` con `Formato = PDF`, filtros y número de filas. `GET /historial/exportar` (CSV) **se retiró**. **Implementado.**
3. **Documento** (frontend, `reporteHistorialPdf.ts`, jsPDF 4.2.1 + jspdf-autotable 5.0.9, MIT, cargados a demanda): A4 horizontal; encabezado en **cada página** con logo (proporción conservada; WebP se convierte a PNG), nombre de la organización y título «Historial de Control de Acceso»; en la primera página, filtros aplicados y resumen (entradas, salidas, denegados); tabla con encabezado repetido, filas sin partirse entre páginas, denegados resaltados; pie con texto institucional y «Página X de Y». Fechas en la hora local de la sede. **Implementado.**
4. **UI**: botón «Exportar PDF» (deshabilitado sin resultados o con rango inválido) que envía exactamente los filtros del listado visible; controles de placa y rango con atajos (Hoy, 7 días, 30 días, este mes) y «Limpiar filtros». **Implementado.**

## Consecuencias
- La fuente estándar del PDF (Helvetica, WinAnsi) cubre el español; caracteres fuera de Latin-1 se omiten.
- Reportes de más de 5 000 movimientos no se generan (D-71).
