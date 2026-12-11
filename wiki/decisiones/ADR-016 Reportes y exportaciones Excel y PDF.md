---
tipo: adr
estado: propuesta
area: backend
origen: PRD §10.3
fuentes: [PRD v0.1]
relacionados: [RF-24, CA-19]
actualizado: 2026-10-17
tags: [conecsia, adr, backend]
---

# ADR-016 Reportes y exportaciones Excel y PDF

> [!warning] Estado: **Propuesta** — no aprobada. No implementar como decisión firme hasta su aprobación.
> Área: backend · Origen: PRD §10.3

> [!warning] Contradicción (2026-12-02)
> [[ADR-034 Reporte PDF del historial de accesos]] (Implementado, solicitud del usuario) compone el PDF del historial **en el navegador** con datos filtrados, limitados (5 000 filas) y auditados por el servidor; esta propuesta descartaba la generación en el navegador. Ambas versiones se conservan hasta decidir ADR-016.

> [!note] Concreción parcial (2026-12-11)
> [[ADR-039 Reportes de Gestión generados en el servidor]] implementa la generación **síncrona en el servidor** de los reportes de RF-24 con límites configurables (D-96), auditoría de cada exportación y librerías con licencia verificada (ClosedXML MIT, PDFsharp/MigraDoc 6.2.4 MIT). Siguen en Propuesta: trabajos en segundo plano, archivo privado guardado y descarga posterior.

## Contexto
Los reportes deben respetar filtros, zona horaria, permisos y aislamiento; los resultados extensos requieren procesamiento en segundo plano.

## Decisión propuesta
- Reportes pequeños: generación síncrona en streaming.
- Reportes grandes: trabajo en segundo plano ([[ADR-012 Outbox transaccional y procesos de fondo]]) que guarda el archivo en almacenamiento privado ([[ADR-013 Almacenamiento privado de archivos]]) con organización y solicitante; descarga verificada y de vida limitada.
- El archivo registra los filtros, el corte temporal y la zona horaria usados.
- Cada exportación se audita.
- Librerías de Excel y PDF a elegir en fase 0 verificando licencia.

## Alternativas consideradas
Generación en el navegador: expone datos completos al cliente y no escala.

## Consecuencias
Límites de filas y tiempos a definir.

## Pendientes
Volumen y límites (D-15).

