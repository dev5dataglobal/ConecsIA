---
tipo: adr
estado: implementado
area: backend / frontend
fuentes: [solicitud del usuario 2026-12-11, PRD v0.1]
relacionados: [RF-24, CA-19, CA-20, ADR-016, ADR-034, ADR-032, ADR-008, ADR-024, D-15, D-95, D-96, D-97, D-98]
actualizado: 2026-12-11
tags: [conecsia, adr, reportes, excel, pdf]
---

# ADR-039 Reportes de Gestión generados en el servidor

> [!note] Estado
> **Implementado 2026-12-11 (solicitud del usuario; diseño del agente por revisar).** Concreta para los diez reportes de RF-24 la parte síncrona de [[ADR-016 Reportes y exportaciones Excel y PDF]] (que sigue en Propuesta para trabajos en segundo plano y archivos guardados). Página del módulo: [[Reportes]]. Preguntas abiertas: [[Decisiones pendientes|D-95 a D-98]].

> [!warning] Contradicción con ADR-034 (Implementado, 2026-12-02)
> [[ADR-034 Reporte PDF del historial de accesos]] compone el PDF del historial **en el navegador** (jsPDF). Este ADR genera Excel y PDF **en el servidor** porque la solicitud del 2026-12-11 lo exige («generación real de documentos en backend»). Ambos conviven: el botón del historial de Control de accesos sigue con ADR-034; Gestión → Reportes usa este ADR. Unificarlos queda como opción (D-98). Registrado en `log.md` 2026-12-11.

## Contexto
RF-24 pide reportes Excel/PDF con filtros, ámbito y corte temporal (CA-19), auditables (CA-20). La solicitud del 2026-12-11 detalla diez reportes, filtros dinámicos desde el servidor, encabezado corporativo con logo de la organización, paginación, ordenamiento, límites de exportación y el mismo control de permisos y sedes para la tabla y los archivos.

## Decisión
1. **Módulo `reportes`** en `app_modulos` (ruta `/reportes`, grupo Gestión). Exige `Reportes·Consultar` **y**, por reporte, `Consultar` en el módulo de su fuente: Control de accesos o Registro (visitas, movimientos, presencia, permanencia, agregados), Control de accesos o Autorizaciones (autorizaciones y vencidas), Vehículos (movimientos vehiculares), Auditoría (auditoría). El catálogo (`GET /api/reportes`) solo lista los permitidos. **Implementado.**
2. **Ámbito del servidor**: organización del contexto autenticado (filtro global de EF; `auditoria` se filtra explícitamente) y sedes de la membresía (`SedesAlcanceAsync`, D-34). Una sede o destino fuera del alcance ⇒ **403**. La auditoría no tiene sede: un usuario limitado a sedes **no** la consulta (D-95). **Implementado.**
3. **Una sola consulta por reporte** (`ReportesService`, `ApiConecsia/Services/Reportes`) alimenta tabla (paginada, `tamano` ≤ 200), Excel y PDF (todas las filas de los filtros, nunca solo la página). Orden por **clave de columna** de una lista blanca (la expresión la define el código). Fechas en la **zona horaria de la sede** de cada fila (`AT TIME ZONE`); «hasta» incluye el día completo; auditoría en la zona de la organización. Reutiliza las reglas vigentes: `ReglasAutorizacion.Vigencia/Vencio`, `ReglasVisita.CupoEfectivo/HoraLocal`. **Implementado.**
4. **Límites**: `Reportes:MaximoFilasExcel` = 50 000 y `Reportes:MaximoFilasPdf` = 5 000 (appsettings). Por encima ⇒ **422** «acota el rango de fechas o los filtros»; nunca se trunca en silencio (D-96). **Implementado.**
5. **Archivos** (`ExportadorReportes`, `Infrastructure/Reportes`): Excel con **ClosedXML 0.105 (MIT)**; PDF con **PDFsharp/MigraDoc 6.2.4 (MIT)**, fijado `[6.2.4]` porque **desde 6.5.0 la licencia es AGPL-3.0**; fuente **Inter** (SIL OFL) embebida para que el PDF sea igual en Linux; logos WebP convertidos a PNG con **SkiaSharp (MIT)**. Se descartaron QuestPDF (licencia comercial sobre cierto ingreso) e ImageSharp 2.1 (CVE abiertas; la 3.x tiene licencia dividida). **Implementado.**
6. **Encabezado corporativo**: marca de [[ADR-032 Marca por sede con herencia campo a campo]] (la de la sede si se filtró una sede del alcance; si no, la general) con su logo (`organizacion.id_archivo_logo` / `marca_sede`), nombre, NIT/ID y contacto; título y descripción del reporte; fecha y hora de generación (zona de la organización); usuario; filtros aplicados en texto legible y periodo. PDF A4 (horizontal con más de 6 columnas), encabezado y pie en todas las páginas, «Página X de Y», encabezado de tabla repetido, anchos proporcionales y palabras largas partidas para no cortar texto; indicadores y gráfico de columnas en los reportes agregados. Excel con logo, encabezado, filtros, encabezados destacados, formatos de fecha/hora/duración/número, anchos ajustados, filtro automático, encabezado inmovilizado, texto literal (no ejecuta fórmulas) y hoja «Indicadores». **Implementado.**
7. **Auditoría**: cada exportación registra `ExportarReporte` (entidad `Reporte`, registro = código) con formato, filtros en texto y número de filas. **Implementado.**
8. **Frontend** (`features/reportes`): catálogo por categorías y una **vista genérica** configurada por la respuesta (columnas, tipos, indicadores, gráfico): no hay un componente por reporte. Filtros en borrador que se aplican con «Consultar»; los aplicados, la página y el orden viven en la URL y son los que reciben Excel y PDF. **Implementado.**

## Alternativas consideradas
- **Documento en el navegador (ADR-034):** descartada para este módulo por requisito explícito de generación en servidor.
- **Trabajo en segundo plano con archivo guardado (ADR-016):** no necesario con los límites actuales; sigue siendo la vía para volúmenes mayores (D-15).
- **Un endpoint por reporte con DTO propio:** más código duplicado; se eligió un contrato tabular común (columnas + filas + indicadores + gráfico).

## Consecuencias
- La lógica de consulta vive en `ApiConecsia/Services` junto a las `Reglas*` que reutiliza (como `MarcaService`); Application solo tiene contratos y catálogo. Mover las reglas a Application permitiría pasar el servicio a Infrastructure.
- El catálogo de reportes está en código (`CatalogoReportes`): un reporte nuevo es una definición + su consulta.
- PDFsharp no debe actualizarse a 6.5+ sin revisar la licencia.
