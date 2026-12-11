---
tipo: implementacion
estado: implementado
actualizado: 2026-12-11
tags: [conecsia]
---

## Dashboard completo (RF-23, HU-044) — 2026-12-11

> [!note] Implementado — [[Dashboard]]

- Rama `feature/alertas-notificaciones`, **sin commit**. Corrige «Autorizaciones activas» (filtraba el estado inexistente `Activa`) y agrega pendientes, rechazadas, por vencer (72 h), sin salida y entradas por franja horaria, con alcance por sede.
- Backend: `DashboardController` reescrito, `Services/ReglasDashboard.cs` (nuevo), `DashboardDto.cs`. Frontend: `features/dashboard/` (sección «Autorizaciones y seguimiento», franjas, listas). Sin migración.
- Verificado: `DashboardTests` 4/4 (PostgreSQL real); Vitest dashboard 5/5; `tsc -b`, `oxlint`. **Sin recorrido en navegador; contenedores `api`/`web` sin reconstruir.** Pendiente D-99.

## Gestión → Reportes (RF-24, HU-045) — 2026-12-11

> [!note] Implementado — [[ADR-039 Reportes de Gestión generados en el servidor]] · [[Reportes]]

- **Backend:** `Application/Reportes/CatalogoReportes.cs` (10 definiciones, módulo fuente y filtros), `Application/DTOs/ReportesDto.cs`, `Application/Interfaces/IReportesService.cs` (servicio, exportador y excepciones de límite/filtro); `ApiConecsia/Services/Reportes/ReportesService*.cs` (consultas EF Core sobre `visita`, `permanencia`, `movimiento_acceso`, `autorizacion`, `movimiento_objeto`, `vehiculo`, `auditoria`, sin SQL en controladores; orden por lista blanca; vencimiento con la regla de `ReglasAutorizacion` por zona horaria de sede); `Infrastructure/Reportes/ExportadorReportes*.cs` (ClosedXML 0.105, PDFsharp-MigraDoc **[6.2.4]**, SkiaSharp 4.159; fuente Inter embebida); `ReportesController` (`/api/reportes`, `/{codigo}`, `/{codigo}/filtros`, `/{codigo}/excel`, `/{codigo}/pdf`); `appsettings.json` → `Reportes:MaximoFilasExcel/Pdf`; código de módulo `CodigosModulo.Reportes`.
- **Migración:** `20261211133847_ModuloReportes` (sin cambios de esquema): alta de `app_modulos.reportes` y Reportes·Consultar para roles con Organizaciones·Editar o Auditoría·Consultar. Respaldo previo: `backups/conecsia-antes-modulo-reportes-20261211.dump`. **Aplicada a `conecsia` de Docker (5433) el 2026-12-11** (respaldo `backups/conecsia-antes-modulo-reportes-20261211b.dump`; imágenes `api` y `web` reconstruidas). Verificado: fila `app_modulos` reportes y Consultar para el rol 1 de la organización 1.
- **Frontend:** `features/reportes/` (`ReportesPage.tsx` catálogo + `ReporteVista`, `componentes.tsx` panel de filtros, tabla, gráfico y exportación, `formato.ts`, `apiReportes.ts`, `reportes.css`); rutas `/reportes` y `/reportes/:codigo` con `RutaModulo`; ítem en el grupo Gestión; `apiDescarga` en `shared/api/http.ts` (descarga con ProblemDetails).
- **Pruebas:** `ReportesTests` (8, PostgreSQL real: catálogo y permisos, cálculos de los reportes contra los registros creados por la API, paginación/orden, vencidas vs `ReglasAutorizacion.Vencio`, días locales de sede, alcance por sede, aislamiento entre organizaciones, vehículos vs `movimiento_objeto`, auditoría, Excel/PDF con logo WebP, encabezado, filtros, filas = consulta, auditoría de exportación, 1 200 filas y límite 422) — **8/8**. `ExportadorReportesTests` (4) — **4/4**. Vitest `ReportesPage.test.tsx` — **6/6**; `tsc -b` limpio; build de Vite correcto.
- **Hallazgos:** PDFsharp 6.5.0 cambió a AGPL-3.0 (fijado 6.2.4 MIT); ImageSharp 2.1.11 con CVE (descartado); Npgsql no traduce la conversión de zona horaria sobre parámetros (el «hoy local» de las vencidas se calcula por zona y se compara en SQL).
- **Limitaciones:** sin generación en segundo plano (D-96); auditoría sin dato de sede (D-95); equivalencias de columnas sin fuente (D-98).

## Alertas y notificaciones: categoría paginada y plantilla dentro de cada notificación — 2026-12-10
- Rama `feature/alertas-notificaciones`, **sin commit**. Detalle en [[Alertas y notificaciones]] («Experiencia de configuración»). Pendiente D-94.
- **Backend:** `ConfiguracionNotificacionesController.EventosPaginados` (`GET …/eventos/pagina`), `EventoCatalogoDto.AsuntoDefecto/CuerpoDefecto`, `PaginaEventosDto`, `VariablePlantilla.Etiqueta/Grupo` (+`GruposVariable`) expuestos en `/opciones`. Migración de datos `20261210194526_TextosEstandarNotificaciones` (textos estándar por evento; `Down` restaura el genérico).
- **Frontend:** `NotificacionesSeccion.tsx` reescrito (2 pestañas: Qué se notifica · Historial; tabla paginada de 7 por categoría; modal de 2 secciones). `apiNotificaciones.ts` (+`consultarEventosPagina`). Se eliminó `plantillasSugeridas.ts` (textos y etiquetas fijos en el frontend).
- **Verificado:** backend `NotificacionesTests` **14/14** (PostgreSQL real; 2 nuevas: paginación por categoría con conteos y aislamiento de permiso; textos estándar válidos y sin variables obligatorias que puedan faltar). Frontend Vitest **114/114** (4 pruebas de la sección: paginación de 7 y reinicio por categoría, interruptor, guardar notificación + plantilla en orden crear→revisar→activar→asociar, plantilla con errores bloquea y correo apagado no exige plantilla), `tsc -b`, `oxlint`. **Sin recorrido en navegador.**

## Alertas y notificaciones: configuración simplificada y plantillas claras — 2026-12-10
- Rama `feature/alertas-notificaciones`, **sin commit**. Solo frontend; sin cambios de API, base de datos ni reglas. Detalle en [[Alertas y notificaciones]] (sección «Experiencia de configuración»).
- Archivos: `administracion/NotificacionesSeccion.tsx` (reescrito), `notificaciones/plantillasSugeridas.ts` (nuevo), `notificaciones/notificaciones.css`, `administracion/NotificacionesSeccion.test.tsx` (+2 pruebas: interruptor en la tabla conserva la configuración; plantilla nueva con texto sugerido, dato sensible bloqueado en el asunto, vista previa en vivo y orden guardar → revisar → activar → asociar).
- Verificado: Vitest completo **113/113**, `tsc -b` sin errores, `oxlint` sin avisos en los archivos tocados. **No verificado** en navegador (sin servidor de desarrollo con estos cambios).

## Simplificación de tablas y espaciado — 2026-12-10
- Rama `feature/alertas-notificaciones`, **sin commit**. Solo frontend; no cambia reglas de negocio ni API. Detalle en [[Sistema visual]].
- Archivos: `control-accesos/ControlAccesosPage.tsx`, `formato.ts` (+`formato.test.ts`), `controlAccesos.css`, `administracion/administracion.css`, `MarcaSeccion.tsx`, `carnet/carnet.css`.
- Verificado: `tsc -b` sin errores; Vitest control-accesos, administración y objetos-acceso **40/40** (3 pruebas nuevas). **No verificado** en navegador.

## Alertas y notificaciones centralizadas (RF-21/RF-22) — 2026-12-07
- Rama `feature/alertas-notificaciones` (creada desde `feat/rediseno-unslop`), **sin commit**. Decisión: [[ADR-038 Motor centralizado de alertas y notificaciones]]; análisis: [[Arquitectura de alertas y notificaciones - propuesta]]; pendientes D-84..D-93. Página: [[Alertas y notificaciones]].
- **Backend.** Nuevos en `ApiConecsia/Services/Notificaciones/`: `PublicadorEventos`, `MotorNotificaciones`, `ContextoEventos`, `EnvioNotificacionesService`, `ProgramadorNotificaciones`, `ReglasNotificacion`. Controladores `NotificacionesController`, `AlertasController`, `ConfiguracionNotificacionesController`, `AccesosController.Notificaciones.cs` (publicación). Plantillas `Notificacion.html/txt.scriban`. DTO `NotificacionesDto.cs`. Entidades `EventoNotificacion.cs` (catálogo, configuración, evento, vínculo, envío, intento) y rediseño de `Alerta`, `AlertaTransicion`, `Notificacion`, `PlantillaNotificacion` (+versión). Modificados: `AccesosController` (crear, decidir, objetos), `.Movimientos` (denegación, entrada, salida), `.Qr` (escaneo), `ProcesadorOutbox` (despacho por tipo), `IEnviadorCorreo`/`SmtpEnviadorCorreo` (respuesta del proveedor), `CodigosModulo.ConfigNotificaciones`, DI y `Program.cs` (sección `Notificaciones`). Eliminados (scaffold sin uso): `NotificacionDestinatario` y sus DTO/repositorio, DTO/mapeos genéricos de alerta/notificación/plantilla.
- **Base de datos.** Migración `20261207204120_AlertasNotificacionesCentralizadas`: 7 tablas nuevas, rediseño de `alerta`, `alerta_transicion`, `notificacion`, `plantilla_notificacion`, eliminación de `notificacion_destinatario`, CHECKs, índices únicos, FKs compuestas, catálogo de 26 eventos, módulo `config_notificaciones` (concedido a roles con Organizaciones·Editar), ruta `/alertas` del módulo `alertas`, 4 triggers de inmutabilidad. Se detiene si las tablas esbozadas tuvieran datos. **No aplicada** en `conecsia` de Docker (pendiente de autorización del usuario, con respaldo previo).
- **Frontend.** `features/notificaciones/` (API, `CentroNotificaciones` en la campana, CSS), `features/alertas/AlertasPage.tsx` (ruta `/alertas`), `administracion/NotificacionesSeccion.tsx` (sección «Alertas y notificaciones»: eventos, plantillas con vista previa, envíos, historial). `navegacion.ts` marca `/alertas` como implementada.
- **Verificado 2026-12-07:** `NotificacionesTests` 12/12 (PostgreSQL real). Regresión backend completa 203 pruebas: 6 fallos corregidos o explicados (ver [[log]]) y reejecución de las clases afectadas 45/45. Frontend: Vitest 109/109 (`--maxWorkers=2`), `tsc -b` sin errores, `oxlint` sin avisos nuevos.
- **No verificado:** recorrido manual en navegador; render del correo en clientes reales; ejecución con varias instancias simultáneas (cubierta por diseño: `SKIP LOCKED`, toma condicional, candado consultivo y claves únicas).

## Preautorizaciones e invitaciones (RF-12) — 2026-12-07
- Rama `feat/rediseno-unslop`, **sin commit**. Solicitud del usuario «Desarrollo RF-12». Decisión: [[ADR-037 Preautorizaciones e invitaciones]]; pendientes D-77..D-83. Página: [[Preautorizaciones e invitaciones]].
- **Backend.** Nuevos: `Services/ReglasInvitacion.cs` (estados y transiciones), `Services/InvitacionesService.cs`, `Services/EnvioAccesoService.Invitaciones.cs`, `Controllers/AccesosController.Invitaciones.cs`, `Controllers/InvitacionPublicaController.cs`, `Validators/InvitacionesValidators.cs`, plantillas `Invitacion.html/txt.scriban`, DTO `Application/DTOs/InvitacionesDto.cs`, entidades `Domain/Entities/InvitacionAcceso.cs` y su configuración. Modificados: creación, decisiones y proyección (`AccesosController.cs`), entrada y bitácora (`.Movimientos.cs`), reenvío del QR y notificaciones (`.Qr.cs`), `CarnetService` (INACTIVO · InvitacionNoConfirmada), `NotificadorAcceso` (envío genérico, QR solo con invitación aceptada, aviso de revocación sin duplicar), `EnlacesPublicos`, `ReglasAcceso.SembrarCategoriasAsync`, configuración de categorías, límite por IP `invitacion`, DI.
- **Base de datos.** Migración `20261207165030_PreautorizacionesInvitaciones` (4 tablas nuevas, 3 columnas, CHECKs, índices, dato VISITANTE = exige invitación). Ver tabla en [[Preautorizaciones e invitaciones]].
- **Frontend.** `features/invitacion/` (página pública, API, CSS, prueba), `control-accesos/InvitacionAcceso.tsx`, cambios en `NuevoAcceso`, `DetalleAcceso`, `ControlAccesosPage`, `reglasAcceso`, `apiControlAccesos`, `controlAccesos.css`, `carnet/apiCarnet`, ruta `acceso/invitacion/:token`.
- **Verificado 2026-12-07:** `InvitacionesTests` 15/15; frontend `invitacion` + `control-accesos` 21/21; `tsc -b` y `oxlint` sin avisos nuevos. Regresión: `CorreoQrCarnetTests` + `InvitacionesTests` 49/49 y Accesos, Personas, Gestión de vehículos/dispositivos y Movimientos de objeto sin fallos (las intermitencias venían del aislamiento del outbox entre pruebas; corregido en `DisposeAsync`). Migración **aplicada en `conecsia` de Docker (5433)** con respaldo `backups/conecsia-antes-preautorizaciones-invitaciones-20261207.dump`. Los contenedores `api` y `web` aún no están reconstruidos.
- **No verificado:** recorrido manual en navegador y render del correo en clientes reales.

## Módulos Vehículos y Dispositivos (gestión de solicitudes) — 2026-12-02
- Rama `feat/correo-acceso-qr-carnet`, **sin commit**. Solicitud del usuario. Decisión: [[ADR-035 Gestión de solicitudes de vehículos y dispositivos desde sus módulos]]; pendientes D-73..D-76. Página: [[Vehículos y Dispositivos]].
- **Backend.** Núcleo único en `AccesosController.cs`: `SolicitarObjetoAsync` y `DecidirObjetoAsync` (los endpoints `/api/accesos/{id}/objetos/...` se reescribieron para usarlos). Nuevo `AccesosController.GestionObjetos.cs` con `/api/vehiculos` y `/api/dispositivos` (listar con texto/estado/inactivos y conteos por estado, historial de solicitudes con transiciones, registros disponibles, solicitar, aprobar, rechazar, revocar, reenviar). DTO nuevos en `Application/DTOs/GestionObjetosDto.cs`; `ObjetoAccesoDto.IdAutorizacionObjetoAnterior`.
- **Base de datos.** Migración `20261203001520_GestionVehiculosDispositivos`: columna `autorizacion_objeto.id_autorizacion_objeto_anterior` (FK compuesta a la misma tabla, índice único parcial), índice único parcial `ux_autorizacion_objeto_activa_por_registro` (falla con mensaje explícito si ya hubiera duplicados) y `app_modulos.ruta` = `/vehiculos`, `/dispositivos`. **Aplicada 2026-12-02 a `conecsia` de Docker (5433)** tras comprobar 0 duplicados; respaldo `backups/conecsia-antes-gestion-vehiculos-dispositivos-20261202.dump`; verificados historial de migraciones, índices y rutas. La base local 5432 no se tocó.
- **Frontend.** `features/objetos-acceso/` (`ObjetosAccesoPage`, `DialogosSolicitud`, `RegistrarObjeto`, `apiObjetosAcceso`, CSS); rutas `/vehiculos` y `/dispositivos`; menú con pantalla propia (antes «Pronto»). Registrar/editar reutiliza `VehiculosPersona` (ahora exportado) y `DispositivosPersona`. Las consultas cuelgan de `['accesos', 'gestion-objetos', …]` para refrescarse con Control de accesos; el detalle de Control de accesos muestra el reenvío.
- **Cambio de comportamiento:** agregar un objeto a un registro vencido desde Control de accesos ahora responde 409 (D-76).
- **Verificado 2026-12-02:** backend 176/176 (corrida completa 170/176 con 6 errores transitorios de conexión mientras Docker construía imágenes; los 6 repetidos aislados pasan), incluidas 11 pruebas nuevas `GestionVehiculosDispositivosTests`; frontend 102/102 en secuencia (6 nuevas en `ObjetosAccesoPage.test.tsx`; 2 pruebas de navegación actualizadas porque Vehículos ya no es «Pronto»); `tsc -b` y `oxlint` sin avisos nuevos.
- **No verificado:** recorrido en navegador con sesión contra la API real. La reconstrucción de los contenedores `api` y `web` (`docker compose up -d --build api web`) se detuvo por límite de tiempo (1 h) sin terminar: **siguen corriendo las imágenes anteriores**, así que `/vehiculos` y `/dispositivos` aún no están en Docker.

## Reorganización de Registro, Administración, historial PDF y correo de recuperación — 2026-12-02
- Rama `feat/correo-acceso-qr-carnet`, **sin commit**. Solicitud del usuario (6 puntos). Decisiones: [[ADR-033 Navegación por secciones de Registro y Administración]], [[ADR-034 Reporte PDF del historial de accesos]], D-70, D-71, D-72.
- **1 y 3. Personas → Registro › Personas.** Pestañas del módulo `PestanasRegistro` (Registro `/registro` · Personas `/registro/personas`), cada una protegida por su módulo; `/personas` redirige; sin ítem Personas en Operación. «Gestionar acceso» abre en la misma pantalla con el componente nuevo `control-accesos/GestionarAccesoPersona.tsx` (también usado por `/control-accesos?persona=ID`): registro activo ⇒ detalle; sin registro ⇒ creación (Añadir) o aviso.
- **2. Historial.** Backend `AccesosController.Movimientos.cs`: placa parcial normalizada (`LIKE` sobre `placa_normalizada`), fechas por día local de la sede (`TimeZoneInfo.ConvertTimeBySystemTimeZoneId` ⇒ `AT TIME ZONE`), 400 con rango invertido, `zonaHoraria` y `vehiculos` por fila; `GET /historial/reporte` (máx. 5 000, marca + logo data URI, filtros legibles, auditoría `ExportarHistorial` PDF); CSV retirado. Frontend: panel de placa y rango con atajos y validación, columna Vehículo, `reporteHistorialPdf.ts` (jsPDF 4.2.1 + jspdf-autotable 5.0.9, MIT, carga diferida).
- **4. Administración.** Menú armado desde `SECCIONES`: Sedes y áreas, Puntos de acceso y Marca y correo como ítems propios (módulos `sedes` / `organizaciones`, los que ya validan los endpoints); iconos nuevos `organizacion`, `ubicacion`, `correo`, `pdf`, `calendario`.
- **5. Correo de recuperación.** Plantilla HTML y texto nuevos con marca de la organización (logo `cid:logo`), botón VML para Outlook; fuera de Development se rechaza `Sesion:UrlFrontend` local. Token sin cambios.
- **Migración** `ReorganizacionNavegacionRegistroAdministracion` (solo datos de `app_modulos`: ruta de `personas`, nombre/ruta de `sedes`, descripciones; `modulos_permisos` intacto). Respaldo previo `~/conecsia-respaldos/conecsia-20261202-antes-reorganizacion-navegacion.dump`.
- **Pruebas nuevas:** backend `AccesosTests.Historial_combina_placa_parcial_y_dias_locales…` (placa parcial en minúsculas con espacios, 22:00 Bogotá = día local anterior, rango invertido 400, reporte con marca/filtros/usuario, auditoría PDF, aislamiento con otra organización), CSV ⇒ 404; `RecuperacionContrasenaTests` 20/20 (marca, sin logo, `https://localhost` y `https://127.0.0.1` rechazados). Frontend: `navegacion.test.ts` (3), Personas (3: redirección y pestañas, gestionar sin/con registro activo), historial (3: filtros combinados y hora local, rango invertido, PDF con los mismos filtros y sin CSV), `reporteHistorialPdf.test.ts` (3: paginación, encabezado repetido, «Página X de Y», sin resultados).
- **Verificado 2026-12-02:** backend 165/165; frontend 96/96 (`--no-file-parallelism`); `tsc -b`, `vite build` (jsPDF en chunks diferidos) y `oxlint` sin avisos nuevos. Migración aplicada a `conecsia` de Docker (5433) y verificada en `app_modulos`; `api` y `web` reconstruidos; correo de restablecimiento real recibido en Mailpit con la marca de la organización y renderizado a 700 y 390 px.
- **No verificado:** apariencia visual del PDF (no hay renderizador de PDF en el equipo; estructura verificada por pruebas); render del correo en Gmail/Outlook reales y con logo cargado; recorrido en navegador con sesión contra la API real (rutas nuevas responden: SPA 200, reporte 401 sin sesión).

## Control de accesos: «Gestionar acceso», tipos de dispositivo con autocompletado y marca por sede — 2026-12-02
- Rama `feat/correo-acceso-qr-carnet`, **sin commit**. Solicitud del usuario (tres ajustes). Decisiones: [[ADR-032 Marca por sede con herencia campo a campo]], D-67, D-68, D-69.
- **1. «Gestionar acceso» sin duplicados.** Nuevo `GET /api/accesos/persona/{idPersona}` (`AccesosController.Persona.cs`, Control de accesos·Consultar, alcance por sedes): devuelve el registro activo más relevante, la lista de activos y el total. En `/control-accesos?persona=ID` la página lo consulta: con registro abre **su detalle** (`DetalleAcceso`, acciones según permisos) y, si hay varios, avisa y ofrece filtrarlos; sin registro abre **la creación** (`NuevoAcceso`) solo con Control de accesos·Añadir, o informa que el perfil no puede crear. `NuevoAcceso` avisa si la persona elegida ya tiene un registro activo y ofrece abrirlo. El botón en Personas ahora aparece con Control de accesos·Consultar (antes ·Añadir). El servidor ya impedía (con bloqueo consultivo) un segundo registro que se cruce en la misma sede y destino; no se cambió esa regla (D-67).
- **2. Tipo de dispositivo con autocompletado.** Componente nuevo `shared/ui/Autocompletar.tsx` (combobox WAI-ARIA, búsqueda sin tildes ni mayúsculas, opción «Crear nuevo tipo de dispositivo: «X»» si no hay coincidencia). En `DispositivosPersona` reemplaza al selector y al bloque «Crear tipo»: el tipo creado queda seleccionado sin salir del formulario. Backend: `tipo_dispositivo.nombre_normalizado` (columna generada `upper(regexp_replace(btrim(nombre), '\s+', ' ', 'g'))`) con índice único `(id_organizacion, nombre_normalizado)` en lugar del único sensible a mayúsculas; `POST/PUT /api/dispositivos/tipos` normalizan el nombre, buscan coincidencias antes de insertar y responden **409 con `tipoExistente`**; el frontend selecciona el existente. `ProblemDetails` conserva ahora las extensiones (`extensiones`).
- **3. Marca y correo: general + por sede.** Tabla nueva `marca_sede` (solo lo que cambia; `NULL` = hereda) con logo propio opcional. `MarcaService.ResolverAsync(org, idSede)` aplica la herencia para el correo (sede del acceso), el carnet público, la validación operativa y el logo público. Endpoints `GET /api/administracion/marca/sedes`, `GET/PUT/DELETE .../sedes/{idSede}`, `POST/DELETE .../sedes/{idSede}/logo`, `POST .../sedes/{idSede}/vista-previa`. UI: selector «Configuración general / Personalizar una sede», campos con origen «Heredado / Propio de la sede», colores con «Color propio de la sede», logo propio, «Restablecer a la general» y aviso de cambios sin guardar al cambiar de ámbito.
- **3.3 Enlace «Ver mi carnet de acceso» en la vista previa.** Causa: la vista previa ponía `href="#"`; dentro del iframe `srcdoc` ese enlace se resuelve contra la URL de la app y el iframe intentaba cargar la propia app, que responde `X-Frame-Options: DENY` ⇒ «127.0.0.1 rechazó la conexión». Corrección: el servidor arma el enlace con la dirección base del entorno (`Sesion:UrlFrontend`, clase nueva `EnlacesPublicos`, la misma que usa el correo real) y un token reservado `vista-previa` (nunca válido); el panel intercepta el clic dentro del iframe (`sandbox="allow-same-origin"`, sin scripts) y muestra el carnet de muestra; otros enlaces se abren en otra pestaña. En Docker la dirección se parametriza con `URL_PUBLICA_FRONTEND` (por defecto `http://localhost:${WEB_HOST_PORT}`). El carnet real sigue saliendo solo con un token firmado y activo de esa organización y acceso (sin cambios de seguridad).
- **Migración** `20261202180856_MarcaPorSedeYTipoDispositivoNormalizado` y script idempotente `backend/scripts/20261202_marca_por_sede_y_tipo_dispositivo_normalizado.sql`. Datos existentes: recorta y compacta espacios en los nombres de tipos; si dos tipos de la misma organización ya coincidían, renombra los posteriores con « (id N)» (no los fusiona). **Aplicada 2026-12-02 a `conecsia` de Docker (puerto 5433)** con `docker compose build migraciones && docker compose run --rm migraciones`, junto con la pendiente `20261201222045_EstadoRecuperacionContrasena`; respaldo previo `pg_dump` en el scratchpad de la sesión. Verificado: historial de migraciones, columna generada, índice único y restricciones de `marca_sede`. No había tipos de dispositivo, así que no hubo duplicados que renombrar. La base local `conecsia` (5432) **no se tocó**: está en `20261030132009_SolicitudesContacto` desde la reversión del 2026-11-13. Los contenedores `api` y `web` aún corren imágenes anteriores.
- **Pruebas.** Backend: 7 nuevas (`AccesosTests` 2: registro activo, duplicado rechazado, vencidos/agotados/cerrados, alcance por sede y otra organización; `DispositivosAutorizacionesObjetoTests` 1: duplicados por mayúsculas/espacios, 409 con el existente, renombrar, 5 altas simultáneas ⇒ 1, otra organización; `CorreoQrCarnetTests` 3: herencia y prevalencia en correo y carnet por sede, otra sede sin afectar, cambio de la general, restablecer y auditoría, validación y aislamiento, enlace de la vista previa con la URL del entorno). Suite completa **160/160** (158 en la corrida completa + las 2 de «Gestionar acceso» corregidas y vueltas a correr); persisten los fallos conocidos de limpieza de clase al borrar bases temporales. Frontend: **83/83** (4 pruebas nuevas o reescritas: abrir registro existente, sin permiso de crear, crear tipo desde el autocompletado, 409 que selecciona el existente; búsqueda sin tildes que no ofrece duplicar). `tsc -b` correcto; `oxlint` sin avisos nuevos (quedan avisos previos en otros archivos). Interceptación del clic en el iframe comprobada en **Chrome headless** (el manejador se ejecuta, la navegación se cancela y el iframe sigue en `about:srcdoc`).
- **No verificado:** recorrido completo en el navegador contra la API real (la API y la web de Docker corren imágenes anteriores; requiere reconstruirlas); envío real a un SMTP con marca por sede (solo correo falso en pruebas).

## Rediseño UI/UX, fase 2 (cierre con la referencia) — 2026-12-02
- Rama `feat/correo-acceso-qr-carnet`, **sin commit**. Detalle y desviaciones en [[Sistema visual]] (sección «Fase 2»).
- **Nuevo:** `shared/ui/Marca.tsx` (logo y mascota SVG); en `componentes.tsx`: `Indicador`, `Paginacion`, `CeldaPersona`, `Filtro` con icono, `Marco` con `resumen`. Campana con panel vacío en `AppShell`; grupos del menú con icono.
- **Control de accesos:** indicadores con datos reales (`/api/accesos`, `/presencia`, `/objetos-dentro`), celdas con avatar e iconos, refrescar, paginación compartida. El filtro de estado subió a `ControlAccesosPage` para que «Por aprobar» lo aplique.
- **Colores ajenos migrados a tokens:** Personas, Dashboard, Carnet; nuevo token `--marca-morado-claro`. Se eliminó `.vi-paginacion` (sin uso).
- **Verificación:** `tsc -b`, `vite build`, vitest 80/80 en secuencia, navegador 1600/390 px con datos simulados. **Sin prueba contra la API real** (no hubo sesión). Pendientes: D-65, D-66.


## Retiro de controladores CRUD genéricos (scaffold) — 2026-11-10
- Rama `develop`, **sin commit**. Origen: [[Brechas de requisitos frente al PRD 2026-11-10]].
- **Retirados (35):** `Alerta`, `AlertaTransicion`, `Archivo`, `AreaResponsable`, `Auditoria`, `Autorizacion`, `AutorizacionHorario`, `AutorizacionTransicion`, `Ciudad`, `InvitacionEnvio`, `MembresiaOrganizacion`, `MembresiaPuntoAcceso`, `MembresiaRol`, `MembresiaSede`, `Modulo`, `MovimientoDispositivo`, `MovimientoVehiculo`, `Notificacion`, `NotificacionDestinatario`, `Organizacion`, `OrganizacionModulo`, `Outbox`, `ParametroOrganizacion`, `Permiso`, `Plan`, `PlanModulo`, `PlantillaNotificacion`, `PlantillaRol`, `PlantillaRolPermiso`, `RestriccionAcceso`, `Rol`, `RolPermiso`, `TipoOrganizacion`, `TokenQr`, `Vehiculo`. Aceptaban la entidad completa del cliente, devolvían entidades internas y permitían `DELETE` físico. En particular, `api/Autorizacion` se saltaba las reglas de [[ADR-029 Registro de acceso unificado]] y `api/Auditoria` exponía `DELETE`.
- **`UsuarioController`:** conserva solo `GET/PUT /api/Usuario/me` y `PUT /api/Usuario/me/contrasena`. Se retiró su CRUD genérico, que devolvía la entidad `Usuario` con `PasswordHash`.
- **Sin cambios** en el frontend ni en los scripts: ninguno usaba esas rutas. Se conservan las entidades, los repositorios y los DTO; las funcionalidades se implementarán como casos de uso (QR, alertas, outbox, responsables, alcance por sede).
- **Pruebas:** nueva `ControladoresGenericosRetiradosTests` (las 36 rutas responden 404/405 con todos los módulos asignados; `/me`, `/api/sedes/ciudades` y `/api/accesos` siguen respondiendo 200). Antes del cambio fallaba (200/403/500). `SedesAreasTests`: `/api/Ciudad` pasa de 403 a 404. `dotnet build` sin errores. **Suite completa 93/93 en verde** (4 m 58 s). Persiste el fallo de limpieza de clase ya conocido en `ContactoTests`, sin pruebas fallidas.

## Portería de vehículos y dispositivos (ADR-030) y responsables por destino (HU-014) — 2026-11-11
- Rama `develop`, **sin commit**. Decisión: [[ADR-030 Movimientos de vehículos y dispositivos]]; reglas en D-57; marca de autorizador en D-56.
- **Backend.** Nuevos `AccesosController.Objetos.cs` (`POST /api/accesos/{id}/objetos/{idObjeto}/entrada|salida`, `GET /api/accesos/objetos-dentro`) y `AreaResponsablesController` (`GET/POST /api/areas/{id}/responsables`, `PUT .../{idMembresia}`, `POST .../{idMembresia}/retirar`, `GET /api/areas/miembros`). Entidad `MovimientoObjeto` (reemplaza `MovimientoVehiculo`/`MovimientoDispositivo`, sus repositorios y DTO). `AreaResponsable` con FK compuestas y trazabilidad (`asignado_en`, `id_usuario_asigna`, `actualizado_en`, `id_usuario_actualiza`). Cambios en DTO: objetos con `dentro`/`entradaEn`, presencia y salida con `objetosDentro`, opciones de destino con `responsables`. `ConfirmarAsync` es genérico.
- **Migración** `20261111201544_MovimientosObjetoYResponsablesArea` (salvaguarda: se detiene si las tablas retiradas tienen filas; trigger de solo inserción en `movimiento_objeto`).
- **Frontend.** Detalle del registro: estado «Dentro» por objeto y registro de entrada/salida con punto e idempotencia. Personas dentro: «Con …» por persona, sección «Vehículos y dispositivos dentro» con salida, y aviso al registrar la salida de la persona. Nuevo acceso: anfitriones filtrados por los responsables del destino. Sedes y áreas: diálogo «Responsables y autorizadores» (`ResponsablesArea.tsx`). Corrección de estilo: la acción de las tarjetas de presencia ya no hereda el estilo de tarjeta.
- **Pruebas.** Backend **107/107** (nuevas `MovimientosObjetoTests` 9 y `AreaResponsablesTests` 5). Persisten los fallos de limpieza de clase al borrar bases temporales, sin pruebas fallidas. Frontend 47/49 en paralelo: las 2 que fallan son las pruebas de Administración y Puntos de acceso, sensibles a tiempos y previas, que pasan aisladas (10/10). 5 pruebas nuevas de UI. `tsc -b`, `oxlint --deny-warnings` en los archivos tocados y `vite build` correctos.
- **CA verificados por integración:** CA-23 (placa, responsable, registro y movimientos vinculados a visita, sede, punto y operador), CA-24 (varios objetos por registro; «dentro» derivado), CA-25 (punto, responsable, visita y operador; historial inmutable), CA-12 (réplica idempotente; 6 entradas simultáneas ⇒ 1), CA-13 (revocación posterior no impide la salida), CA-01 (otra organización 404 y no ve objetos dentro), CA-03/CA-15 para responsables (retirar conserva el registro y no cambia accesos existentes).
- **Verificado en navegador (2026-11-11)** sobre una copia desechable de `conecsia_verificacion` (eliminada al terminar), con admin.alfa: designar, retirar y reactivar un responsable y marcarlo autorizador; filtro de anfitrión; acceso con vehículo y dispositivo; aprobación por separado; entrada de la persona y luego del vehículo (sin ofrecer el punto «Salida norte»); salida de la persona con aviso «Siguen dentro»; vehículo marcado «el responsable ya salió»; salida del vehículo; diálogo en 375 px sin desplazamiento horizontal.
- **Pendiente:** D-10, D-54, D-56, D-57; historial y reporte por vehículo o dispositivo; valida la fecha del objeto, no su franja horaria.

> [!warning] Incidente 2026-11-11: migraciones aplicadas a `conecsia` sin autorización
> Al preparar la copia de verificación, `dotnet ef database update` se ejecutó con `CONECSIA_CONNECTION_STRING` apuntando a la copia. `DesignTimeDbContextFactory` prioriza `DefaultConnection` de `appsettings.Local.json` (base `conecsia`), así que se aplicaron a **`conecsia`** cuatro migraciones: `20261031145759_ZonasEmpresarialesPorSedeYRetiroZonasAcceso` (no reversible), `20261103163234_RegistroAccesoUnificado`, `20261104204214_RestriccionesRegistroAccesoUnificado` y `20261111201544_MovimientosObjetoYResponsablesArea`. No había respaldo previo.
> Verificación posterior según [[Guía de migración al control de accesos unificado]]: 0 visitas sin registro, 0 registros sin categoría, bitácoras ADR-028 (2 Migrado, 1 Retirado) y ADR-029 (1 Migrado) sin pendientes. Datos: 2 organizaciones, 1 persona, 2 registros y 1 visita.
> **Decisión pendiente del usuario:** conservar el estado (la API actual ya corresponde a este esquema) o intentar revertir con `Down`, que no aplica a ADR-028. Para evitar que se repita, usar siempre `--connection` explícito.
>
> **Resuelto 2026-11-13 (reversión pedida por el usuario).** `conecsia` volvió a `20261030132009_SolicitudesContacto`. Procedimiento:
> 1. Respaldo previo: copia `conecsia_respaldo_20261113_postincidente` y `pg_dump` en el scratchpad de la sesión.
> 2. En una copia de ensayo, `Down` por EF de ADR-030, de las restricciones y de ADR-029. El `Down` de ADR-028 lanza `NotSupportedException`.
> 3. Base nueva con el esquema exacto de `20261030132009`, construida por migraciones.
> 4. Carga de datos con las llaves foráneas activas.
> 5. Reconstrucción de lo que retiró ADR-028 a partir de su bitácora y de la auditoría #26 y #4: zona 1 «Parqueadero», `punto_acceso.id_zona = 1`, vínculo de la organización 2 con la zona empresarial 1 (administradora) y la sede 2 de nuevo sin zona. Se borraron los 5 tipos de organización que había creado ADR-029, porque su `Down` no los borra.
> 6. Intercambio: la base anterior quedó como `conecsia_reemplazada_20261113`.
>
> Verificación: 49 tablas idénticas fila por fila al estado posincidente. Las 9 distintas lo son solo por lo esperado (registro y transición creados por ADR-029, rutas de menú, sede 2, punto, tipos de organización y columnas de las migraciones). Las auditorías coinciden en las columnas comunes.
> Queda en la auditoría inmutable 1 evento `Migrar` de ADR-029, más un evento de sistema `RevertirMigraciones` que documenta la reversión.
> **Consecuencia:** el código de `develop` (ADR-029 y ADR-030) necesita esas migraciones; la API de trabajo contra `conecsia` falla en Control de accesos hasta volver a aplicarlas con respaldo y `--connection`.

## Control de accesos unificado (ADR-029) — 2026-11-03 a 2026-11-05
- Rama `feature/organizaciones`, **sin commit**. Decisión: [[ADR-029 Registro de acceso unificado]]; módulo [[Control de accesos]]; modelo [[Modelo unificado de control de accesos]].
- **Backend.** Nuevos `AccesosController` (+ `.Movimientos`), `AccesosConfiguracionController`, `Services/ReglasAcceso.cs`, `Validators/` (FluentValidation + `ValidacionFluentFilter`), entidades `CategoriaAcceso`, `PlantillaCategoriaAcceso`, `HorarioBase`; auditoría con `agente_usuario`; OpenAPI con comentarios XML. **Retirados** `VisitasController`, `AutorizacionesAccesoController`, `AutorizacionesObjetoController`.
- **Migraciones** `20261103163234_RegistroAccesoUnificado` y `20261104204214_RestriccionesRegistroAccesoUnificado`: aplicadas a `conecsia_verificacion`; **no aplicadas** a `conecsia` ni a la base Docker. *Actualización 2026-11-11: aplicadas a `conecsia` por error (ver el incidente del 2026-11-11); la base Docker sigue sin ellas.* Guía: [[Guía de migración al control de accesos unificado]].
- **Frontend.** `features/control-accesos` reescrito (registros, personas dentro, historial CSV, detalle con bitácora); retiradas `features/visitas` y `features/autorizaciones`; rutas antiguas redirigen; menú sin Visitas/Autorizaciones.
- **Pruebas.** Backend 91 en verde (`AccesosTests` 16, `MigracionAccesosTests` 1, `PuntosAccesoTests` portado). Frontend 42/44 (2 de Administración sensibles a tiempos, previas).
- **CA de la solicitud verificados:** un solo módulo y punto de creación (endpoints antiguos 404); temporal, recurrente y permanente con horario; persona aprobada con vehículo rechazado y motivo; intento fuera de horario/vigencia bloqueado y auditado; movimientos y auditoría inmutables; aislamiento entre organizaciones.
- **Pendiente:** pantalla de configuración; Excel nativo; movimientos de vehículos/dispositivos en portería; parqueaderos (D-54); D-50..D-55; el listado no se refrescó justo al crear en la verificación manual.

## Zona empresarial por sede y retiro de zonas de acceso (ADR-028) — 2026-10-31
- Rama `feature/organizaciones`, sin commit. Decisión: [[ADR-028 Zona empresarial por sede y retiro de zonas de acceso]]; módulo [[Puntos de acceso]].
- **Backend.** Retirados: entidades `Zona`, `AutorizacionZona`, `ZonaEmpresarialOrganizacion` (configuraciones, repositorios, interfaces, registro en `IUnitOfWork`/`UnitOfWork`, `DbSet`, mapeos), `AutorizacionZonaController`, `ZonasPuntosAccesoController` → `PuntosAccesoController` (solo `/api/puntos-acceso`), `PUT /api/autorizaciones-acceso/{id}/zonas`, parámetro `autorizaciones.exige_zonas`, `ReglasOrganizacion.AsignarZonaAsync/ZonaDeEmpresaAsync/EsSuperiorAsync`, `empresas-disponibles`.
  Cambiados: `PuntoAcceso` (sin `IdZona`, `+EsComunZonaEmpresarial`, FK a sede), `MovimientoAcceso` (sin `IdZona`, `+ZonaHistorica`), `RestriccionAcceso` (sin `IdZona`), `SedeController` (zona activa, bloqueo si hay elementos comunes, `GET /api/sedes/zonas-empresariales`), `AutorizacionController.ValidateScope` (sin organización administradora), `ZonaEmpresarialController` (catálogo de plataforma con sedes derivadas), `OrganizacionesAdministracionController` y DTO de organización (`ZonasEmpresariales` derivadas de sedes), `VisitasController`/`ReglasVisita.MotivosAutorizacion` (sin zonas). Nuevo `IPuntoAccesoRepository`.
- **Migración** `20261031145759_ZonasEmpresarialesPorSedeYRetiroZonasAcceso` con bitácora `public.migracion_zonas_adr028`; **no reversible**. **No aplicada** a `conecsia` ni a `conecsia_verificacion` (solo a bases temporales de prueba).
- **Frontend.** `PuntosAccesoSeccion` + `apiPuntosAcceso` (reemplazan `ZonasAccesoSeccion`/`apiZonasAcceso`), ruta `/administracion/puntos-acceso`; `ZonasSeccion` sin organización superior ni empresas; `OrganizacionesSeccion` sin selector de zona (columna «Zonas empresariales» según sedes); selector de zona empresarial en el formulario de sede; Control de accesos sin selector ni edición de zonas; Visitas sin zonas (muestra `zonaHistorica`).
- **Pruebas.** Backend 104/104 (`PuntosAccesoTests` 8 reemplaza `ZonasPuntosAccesoTests`; `MigracionZonasTests` 1 nueva con datos del esquema anterior; ajustadas `AdministracionTests`, `VisitasTests`, `AutorizacionesAccesoTests`). Queda el fallo de limpieza de clase ya conocido (`ContactoTests`, borrado de la base temporal), sin pruebas fallidas. Frontend 53/53 en serie; en paralelo hay fallos intermitentes por tiempo en módulos no tocados. `tsc -b` correcto. `oxlint --deny-warnings` reporta advertencias previas en archivos ajenos al cambio.
- **CA verificados por integración:** punto en sede de otra organización rechazado (API y FK); `/api/zonas` 404; autorización sin zonas válida en cualquier punto de su sede; movimiento con sede y punto; punto común solo con zona; sede con elementos comunes no cambia de zona; organización con sedes en dos zonas; otra organización no ve sedes ajenas de la zona; migración traslada lo inequívoco y deja pendientes.
- **Aplicada 2026-10-31 a `conecsia_verificacion`** (con `SolicitudesContacto`, que faltaba) tras respaldo `conecsia_verificacion_respaldo_20261031` (copia por TEMPLATE). Bitácora: 4 zonas retiradas, 3 puntos conservados en su sede, sin vínculos zona-organización ni pendientes. **No aplicada a `conecsia`.** *Actualización 2026-11-11: aplicada a `conecsia` por error (ver el incidente del 2026-11-11).*
- **Verificado en navegador 2026-10-31** (admin.alfa, API 5192 + frontend 5174): Puntos de acceso lista los 3 puntos migrados; formulario de sede asigna «Zona Franca Verificación» (zona de prueba creada por SQL) y la tarjeta la muestra; el interruptor «Punto común» aparece solo con sede en zona; se creó «Portería del parque» común con trazabilidad. Sin errores de consola salvo 502/401 mientras la API arrancaba. Observación: el menú lateral muestra el módulo `sedes` como «Sedes y zonas · Pronto» (etiqueta y ruta de `app_modulos`, no tocadas).

## Tipo de permiso de acceso derivado y visitas extemporáneas — 2026-10-29
- Rama `feature/organizaciones`, sin commit. Backend: `Services/ReglasPermisoAcceso.cs` (nuevo), `PersonasController` (filtro `tipoPermiso`, `CompletarPermisoAsync`), `VisitasController.Registrar` (409 + auditoría), DTO `AccesoRecurrenteDto`. Sin migración.
- Frontend: `PermisoAcceso` en `PersonasPage.tsx` (tabla, filtro, detalle, nota en formulario); `VisitasPage.tsx` (Ingreso extemporáneo, bloqueo por sede).
- Pruebas: backend `Persona_con_acceso_recurrente_no_se_registra_como_visita_extemporanea` (nueva) y 2 pruebas de Visitas ajustadas para vincular la autorización recurrente; frontend 1 prueba nueva en Visitas y aserción en Personas. Sin verificación en navegador (la API en ejecución bloquea el binario).
- Pendiente: D-46 (excepción, sede vs. destino).

## Zonas y puntos de acceso (RF-05, HU-015) — 2026-10-28

- **Implementado** en la rama `feature/organizaciones` (sin commit): [[Zonas y puntos de acceso]], [[ADR-027 Punto de acceso como entidad dentro de la zona]].
- Backend: `PuntoAcceso` (entidad, configuración, FK compuestas), `Zona` con trazabilidad y nombre normalizado único por sede, `ZonasPuntosAccesoController` (`/api/zonas`, `/api/puntos-acceso`), `PUT /api/autorizaciones-acceso/{id}/zonas`, parámetro `autorizaciones.exige_zonas`, movimientos de visitas con `id_punto_acceso` + `id_zona`. Se retiró `ZonaController` genérico.
- Migración `20261029001444_ZonasYPuntosAcceso` (con migración de datos). **Aplicada 2026-10-29** a `conecsia` y `conecsia_verificacion`.
- Frontend: pestaña Administración › Zonas y puntos de acceso; selector de zonas (obligatorio según política) y «Editar zonas» en solicitudes pendientes de Control de accesos; punto con su zona en Visitas.
- Pruebas: backend 100/100 (incluye `ZonasPuntosAccesoTests`, 6); frontend 41/41. Hubo fallos de limpieza de clase (`Test Class Cleanup Failure`, NpgsqlException al borrar la base de pruebas) en SedesAreasTests y SesionTests, sin pruebas fallidas.
- CA verificados por integración: zonas en sede y puntos en zona; punto a zona de otra sede/organización rechazado (API y FK); autorización limitada a zonas; movimiento registra punto y zona; punto fuera de zona permitida ⇒ 409; inactivar impide nuevas configuraciones y conserva historial.
- **Verificado en navegador 2026-10-29** (administración de zonas y puntos; ver [[Zonas y puntos de acceso]]). Configuración `api-verificacion` añadida a `.claude/launch.json` (Release, :5192, base `conecsia_verificacion`).

## Mensajes controlados de autenticación — 2026-10-21

- Un correo inexistente o inactivo responde `401` con: “El usuario ingresado no está registrado”.
- Una contraseña incorrecta responde `401` con: “La contraseña ingresada es incorrecta”.
- Un usuario bloqueado recibe un mensaje temporal en español.
- El frontend ya no muestra `Unauthorized`, el mensaje genérico de sesión ni referencias `traceId` para errores de credenciales; las referencias quedan reservadas para errores del servidor.

# Estado de implementación

## Control de accesos: solicitudes de autorización y retiro del tipo de acceso — 2026-10-28
- Rama `feature/organizaciones`, sin commit. Backend: `AutorizacionesAccesoController` (`/api/autorizaciones-acceso`), `Services/ReglasAutorizacion.cs`, `DTOs/AutorizacionesAccesoDto.cs`; alcance por sede movido a `AdministracionControllerBase`; `ReglasVisita.MotivosAutorizacion` valida franjas. Retirados `Persona.TipoAcceso` y la excepción de Visitas.
- Migración `20261028223749_AutorizacionesAccesoYRetiroTipoAcceso` (columnas de decisión y horas, CHECK de modalidad/estado/fechas/horas, FKs a usuario y de horario/transición, ruta `/control-accesos`, DROP `persona.tipo_acceso`). Aplicada a `conecsia` el 2026-10-28 y API :5191 reiniciada con el binario nuevo.
- Frontend: `features/control-accesos/` (página, API, CSS), botón «Gestionar acceso» en Personas, Visitas sin excepción; `.ad-tabla-wrap` con `position: relative` (corrige desborde móvil por el `sr-only` de la columna de acciones).
- **Verificado:** `dotnet test` 94/94; `vitest` 38/38; `tsc -b` limpio; navegador sobre base desechable. Detalle en [[Control de accesos]].
- `scripts/seed-verificacion-visitas.sql`: autorizaciones Temporal con horas (exigidas por el nuevo CHECK).

## Tipo de permiso de acceso y visitas extemporáneas — 2026-10-27 (retirado el 2026-10-28)

- Rama `feature/organizaciones`, sin commit. Backend: `Persona.TipoAcceso`, `Visita.ExcepcionTipoAcceso/MotivoExcepcion`, `ReglasPersona.TiposAcceso`, `PersonasController` (filtro, validación, auditoría `CambiarTipoAcceso`), `VisitasController.Registrar` (409 recurrente, excepción auditada). Migración `20261027235631_PersonaTipoAccesoYExcepcionVisita` aplicada a `conecsia` el 2026-10-27.
- Frontend: `PersonasPage.tsx` (selector, columna, filtro, detalle, `PermisoAcceso`), `VisitasPage.tsx` (paso Visitante con bloqueo y excepción), CSS en `personas.css` y `visitas.css`.
- Pruebas: backend 87/87 (nueva: conservación del tipo al editar, auditoría, 409/400, excepción auditada); frontend 35/35 (nueva: bloqueo y excepción en el paso Visitante); `tsc` limpio.
- Verificado en navegador el 2026-10-27 (base desechable). Decisiones: [[Decisiones pendientes|D-38, D-39]].

## Módulo de visitas — 2026-10-26

- **Implementado (backend):** `VisitasController` (`/api/visitas`: listado paginado con indicadores, detalle con evaluación de ingreso, opciones, autorizaciones vinculables, registrar, vincular autorización, cancelar, entrada, salida, presencia), reglas puras en `Services/ReglasVisita.cs`, contratos en `DTOs/VisitasDto.cs`; `Auditar` acepta resultado (`Denegado`). Detalle: [[Visitas]].
- **Retirado:** scaffolds `VisitaController`, `PermanenciaController`, `MovimientoAccesoController`, `SolicitudIdempotenteController`.
- **Migración:** `20261027015608_VisitasCicloOperativo` (columnas, CHECK, FK compuestas, índices únicos de permanencia, corrección del único `zona(org, sede)`, ruta `/visitas`). Aplicada a `conecsia` el 2026-10-26 (índices únicos, CHECK y ruta `/visitas` confirmados). La API en :5191 sigue con el binario anterior hasta reiniciarla.
- **Implementado (frontend):** `src/features/visitas/` (listado, nueva visita por pasos, detalle con entrada/salida/cancelar/vincular, personas dentro), ruta `/visitas`; `PersonaFormulario` exportado para reutilizarlo; `ProblemDetails.motivos`.
- **Verificado:** `dotnet test` 86/86 (13 nuevas en `VisitasTests`: estados, política, vigencia/día/horario/zona, ingreso único, idempotencia, 6 entradas simultáneas ⇒ 1 permanencia, salida sin entrada/duplicada, aislamiento entre organizaciones, alcance por sede, permisos separados, búsqueda/paginación); `vitest` 34/34 (3 nuevas); `tsc -b` y `oxlint` limpios. Navegador (API :5192 + frontend :5174 sobre `conecsia_verificacion`, eliminada al terminar): búsqueda por documento, registro autorizado y pendiente, motivos visibles, entrada, personas dentro, salida con duración, móvil 375 px sin desborde.
- **Pendiente:** EP-07 (decidir autorizaciones), HU-014/HU-015 (responsables y puntos de acceso sin pantalla), QR, SignalR, D-04..D-08, D-34..D-37.

## Foto de personas, dispositivos y autorizaciones de vehículos y dispositivos — 2026-10-26

- **Corregido (frontend):** foto invisible en detalle y edición. Causa: `useUrlObjeto` revocaba en `StrictMode` la URL creada en `useMemo`. Ahora la crea y revoca el mismo efecto; la descarga usa `apiBlob` con renovación de sesión; «Descartar selección» ya no elimina la foto guardada. Detalle en [[Personas#Corrección: foto no visible en detalle y edición (2026-10-26)]].
- **Implementado (backend):** `DispositivosController` (tipos y dispositivos por persona), `AutorizacionesObjetoController` (`/api/autorizaciones-objeto`: listar/filtrar, detalle con historial, solicitar, aprobar, rechazar, revocar), `Services/ReglasDispositivo.cs`, `DTOs/DispositivosAutorizacionesObjetoDto.cs`; entidades `AutorizacionObjeto`, `AutorizacionObjetoTransicion`; `Dispositivo.IdUsuarioCrea`; `PersonaDetalleDto.RegistradoPor`. Diseño: [[ADR-026 Autorización de ingreso de vehículos y dispositivos]].
- **Retirado:** scaffolds `DispositivoController`, `TipoDispositivoController`, `AutorizacionDispositivoController`, `AutorizacionVehiculoController` y DTOs `DispositivoDto`/`TipoDispositivoDto` antiguos.
- **Migración:** `20261026224617_DispositivosYAutorizacionesObjeto` (tablas nuevas, FKs compuestas, CHECKs, triggers append-only en `auditoria` y transiciones, FK `persona.id_usuario_crea`, ruta `/autorizaciones`). Aplicada a `conecsia` el 2026-10-26. Detalle en [[Autorizaciones de vehículos y dispositivos]] y `db.md`.
- **Implementado (frontend):** sección Dispositivos y «Registrado por» en el detalle de persona; `src/features/autorizaciones/` (ruta `/autorizaciones`).
- **Verificado:** ver la entrada de [[log]] del 2026-10-26 (pruebas backend y frontend). Verificado en navegador sobre base desechable.
- **Pendiente:** D-31, D-32, D-33, D-17; movimientos HU-048/HU-050; paginación.

## Módulo de Personas — 2026-10-26

- **Implementado (backend):** `PersonasController` (`/api/personas`: listado con búsqueda/filtros, búsqueda por documento, detalle, alta, edición, estado, foto, teléfonos, vehículos) y `CatalogosPersonaController` (tipos de persona por organización; tipos de documento globales con escritura solo de plataforma), sobre `AdministracionControllerBase`. Reglas en `Services/ReglasPersona.cs`; contratos en `DTOs/PersonasAdministracionDto.cs`. Al crear una organización se siembran sus tipos de persona.
- **Retirado:** controladores scaffold `PersonaController`, `PersonaTelefonoController`, `PersonaVehiculoController`, `TipoPersonaController` y `TipoDocumentoController` (aceptaban la entidad completa del cliente y permitían `DELETE` físico). Las pruebas que usaban `/api/Persona` como endpoint de muestra ahora usan `/api/personas`.
- **Migración:** `20261026180826_PersonasRelacionesYCatalogos` — 7 FKs nuevas, índice único erróneo `persona(org, tipo_persona)` corregido, `codigo_pais` y únicos parciales en teléfonos, `patron_validacion` y único `codigo` en tipos de documento, siembra (CC, TI, CE, PA, PPT, NIT; 6 tipos de persona por organización) y ruta `/personas`. Aplicada en `conecsia`. Detalle en [[Personas]] y `db.md`.
- **Implementado (frontend):** `src/features/personas/` (listado, formulario con foto y «buscar primero», detalle con teléfonos y vehículos, catálogo de tipos), ruta `/personas`; `useUrlObjeto` movido a `administracion/utilidades.tsx`; `Cabecera`/`Marco` aceptan `migas`.
- **Verificado:** `dotnet test` 56/56 (21 nuevas en `PersonasTests`); `vitest` 20/20 (4 nuevas); `tsc -b` limpio; navegador con API de verificación sobre base desechable (eliminada al terminar).
- **Pendiente:** ver [[Personas#Pendiente]] (D-09, D-13, D-14, D-17, motivo de inactivación, FK `id_usuario_crea`, `DOC-001`, `VehiculoController` scaffold, paginación).

## Recuperación de contraseña completada — 2026-12-01

- **Implementado:** [[Recuperación de contraseña]] (rama `feat/correo-acceso-qr-carnet`, sin commit). Cambios:
  - estado de la solicitud;
  - validación del enlace al cargar con mensajes por motivo;
  - correo con plantilla, enviado en segundo plano;
  - límite por cuenta y límites por IP configurables;
  - HTTPS obligatorio fuera de Development;
  - indicadores de política y pantalla de confirmación.
- **Migración:** `20261201222045_EstadoRecuperacionContrasena` (columnas `estado` y `anulada_en`, `CHECK`, índice `(id_usuario, creado_en)` y ajuste de datos). **No aplicada** a `conecsia` ni a Docker.
- **Verificado:**
  - `dotnet test` de `RecuperacionContrasenaTests` + `SesionTests`: 25/25 (las de recuperación salieron de `SesionTests`; 17 casos nuevos o ampliados);
  - `vitest` de `features/sesion`: 12/12 (7 nuevos);
  - `tsc -b` limpio;
  - oxlint sin advertencias nuevas (las 3 que hay ya existían).
  - Suite completa del backend: 153/154. La que falla es `CorreoQrCarnetTests.Revocar_deja_el_qr_inactivo_…` (esperaba ACTIVO y recibió INACTIVO). No toca la recuperación y se ejecutó a las 00:26 UTC, justo después del cambio de fecha en UTC (hipótesis: depende de la hora; falta confirmarlo).
- **Sin verificar:** SMTP real, clientes de correo y navegador.
- **Pendiente:** [[Decisiones pendientes|D-30]] y [[Decisiones pendientes|D-64]].

## Sesión renovable, recuperación de contraseña y ajustes de Perfiles — 2026-10-26

- **Implementado (backend):** [[ADR-025 Sesión renovable y recuperación de contraseña]].
  - `AuthController`: `login` (acepta `recordarme`), `renovar`, `cerrar-sesion`, `recuperar-contrasena`, `restablecer-contrasena`.
  - `UserService` emite el acceso con un método común (`EmitirAccesoAsync`) para login y renovación; los claims `permission` ya no incluyen perfiles inactivos.
  - Nuevos: `RecuperacionContrasenaService`, `IEnviadorCorreo` + `SmtpEnviadorCorreo` (`Correo`), `SesionOptions` (`Sesion`), `PoliticaContrasena` (también usada por `PUT /api/usuario/me/contrasena`), `TokensSeguros`, política de límite `recuperacion`.
  - Entidades `SesionRefresco` y `RecuperacionContrasena`; migración `20261026132034_SesionesRefrescoYRecuperacionContrasena` (solo crea 2 tablas).
- **Implementado (frontend):** `http.ts` renueva una vez ante `401` y reintenta; `main.tsx` restaura la sesión antes de montar las rutas; login con «Recordarme» activo y rutas `/recuperar-contrasena` y `/restablecer-contrasena` con el mismo diseño del pase; la caché de React Query se vacía al iniciar y cerrar sesión; `Selector` accesible; tarjetas y botones de Perfiles (ver [[Administración]]).
- **Causa del problema de permisos:** ver [[Administración]] § Diagnóstico 2026-10-26.
- **Verificado:**
  - `dotnet test`: 35/35 (11 nuevas en `SesionTests`: cookie de sesión vs persistente, rotación, cierre, cabecera obligatoria, pestañas simultáneas, módulos al iniciar sesión, cambio de perfil aplicado a la sesión activa y al renovar, 503 sin correo, misma respuesta exista o no la cuenta, un solo uso + revocación de sesiones, token desconocido).
  - `vitest`: 16/16 (nuevas: selector con teclado y mouse, «Recordarme» + renovación tras 401 sin tokens en almacenamiento, enlace de recuperación).
  - Navegador (API de verificación en 5192 contra `conecsia_verificacion`, migrada; frontend 5174): login con «Recordarme», cookie no visible para JS, recarga restaura la sesión, cerrar sesión revoca (renovar posterior → 401), selector con teclado/mouse, tarjetas en escritorio y 375px, recuperación → 503 con mensaje claro (correo sin configurar), enlace inválido → mensaje de error.
- **No verificado:** cerrar y reabrir el navegador real (la persistencia se comprobó por el atributo `Expires` de la cookie en pruebas de integración); envío SMTP real (no hay servidor configurado).
- **Pendiente:** configurar `Correo` y `Sesion:UrlFrontend` ([[Decisiones pendientes|D-30]]); cierre por inactividad ([[Decisiones pendientes|D-29]]).

## Administración completa, acciones por módulo y zonas empresariales — 2026-10-24

- **Implementado (backend):**
  - Acciones `puede_consultar`, `puede_anadir` y `puede_editar` en `modulos_permisos`; `[RequiereModulo]` deduce la acción del verbo HTTP o la recibe explícita.
  - Módulos `usuarios`, `perfiles`, `organizaciones` y `zonas_empresariales`; `administracion` quedó inactivo.
  - `ContextoOrganizacionMiddleware` (`X-Organizacion-Id`, solo plataforma). La sesión se valida por membresía y organización activas.
  - Login rechaza usuarios sin membresía activa (`UserInactive`).
  - Controladores nuevos `UsuariosAdministracionController`, `PerfilesAdministracionController`, `OrganizacionesAdministracionController` (con logo) y `ZonaEmpresarialController` reescrito. Se retiró `AdministracionController`.
  - `AlmacenamientoArchivos` (local y privado); `ReglasOrganizacion`.
  - El `DbContext` tiene `PermitirEscrituraEn`; `UnauthorizedAccessException` responde 403.
  - Detalle en [[ADR-024 Acciones por módulo y contexto de organización]] y [[Administración]].
- **Migración `20261024213105_AccionesModuloYZonasEmpresariales`:**
  - Agrega las tres columnas (las filas existentes quedan en `true`).
  - Siembra los 4 módulos y los copia a los perfiles que tenían `administracion`, que se inactiva.
  - Crea los índices únicos parciales de zona: administradora única por zona y zona única por empresa.
  - No borra datos. Se aplica con `dotnet ef database update --project backend/Infrastructure --startup-project backend/ApiConecsia` (la fábrica de diseño lee `appsettings*.json` del proyecto de inicio o `CONECSIA_CONNECTION_STRING`; ver entrada 2026-10-26 en [[log]]). Revertir: `dotnet ef database update 20261022235936_AddAppModulosYModulosPermisos`.
- **Aplicado 2026-10-24 en la base local `conecsia`.** El rol 1 conserva solo `dashboard` (no tenía `administracion`); el usuario 1 accede a todo como administrador de plataforma.
- **Implementado (frontend):**
  - Rutas `/administracion/{usuarios|perfiles|organizaciones|zonas-empresariales}` con `RutaModulo` por código; `/administracion` redirige a la primera permitida.
  - Secciones con búsqueda, filtros, formularios validados, confirmación de inactivación y avisos.
  - Matriz de permisos ampliada y responsiva. Selector de organización en la barra solo para plataforma (`sessionStorage` por usuario, caché reiniciada al cambiar).
  - `esAdministradorGeneral` usa el claim `platform_admin`.
- **Verificado:**
  - Backend xUnit **24/24**: 14 nuevas en `AdministracionTests` (crear y editar usuario con perfil, duplicados, inactivar usuario, organización y perfil, acciones separadas, matriz y anti-escalamiento, organizaciones, logo, zonas con empresas y exclusividad, visibilidad entre empresas, selector solo para plataforma y aislamiento por ruta y cuerpo) y 10 existentes ajustadas.
  - Frontend Vitest **12/12**; `tsc -b` sin errores; `oxlint` sin avisos nuevos (persisten avisos previos en `PerfilModal`, `IngresarPage` y `rutas.tsx`).
  - Navegador (API de verificación en el puerto 5192 contra la base desechable `conecsia_verificacion`, sembrada con `backend/scripts/seed-verificacion-administracion.sql`; frontend `frontend-verificacion` en el 5174):
    - Un administrador de empresa ve solo sus usuarios, crea un usuario con perfil, edita la matriz y ve solo su organización.
    - La plataforma crea una zona con 2 empresas y, al seleccionar otra organización, ve solo sus usuarios.
    - La matriz se revisó en 375×812 sin recortes. Sin errores de consola.
- `vite build` de producción sin errores.
- **No verificado en la interfaz:** la carga de logo (sí por prueba de API).
- **Pendiente:** [[Decisiones pendientes|D-24]]..[[Decisiones pendientes|D-28]]; la multi-membresía con selector para usuarios normales sigue en [[Decisiones pendientes|D-03]].

## Acceso a módulos por rol (app_modulos / modulos_permisos) — 2026-10-22

- **Implementado (backend):** entidades `AppModulo` y `ModuloPermiso` con configuraciones EF separadas; migración `20261022235936_AddAppModulosYModulosPermisos` (catálogo de 12 módulos + traslado desde `rol_permiso`); repositorios en `UnitOfWork`; `ModuloAccesoService` con caché invalidable; `ModuloPermisoService` (validaciones, anti-escalamiento, auditoría); endpoints `GET /api/app-modulos/mios`, `GET|POST /api/app-modulos`, `PUT /api/app-modulos/{id}`, `PATCH /api/app-modulos/{id}/estado`, `GET|PUT /api/roles/{idRol}/modulos`, `POST|DELETE /api/roles/{idRol}/modulos/{idModulo}`; política `[RequiereModulo]` en 55 controladores. Ver [[ADR-023 Acceso a módulos por rol en base de datos]].
- **Implementado (frontend):** menú construido desde `/api/app-modulos/mios`; `RutaModulo` muestra «Acceso denegado» si el servidor no concede el módulo; Administración → Perfiles → «Módulos» reemplaza las asignaciones del rol.
- **Corregido (errores previos):** `ConecsiaDbContext` capturaba la organización al construirse (durante `OnTokenValidated`, sin usuario) y el filtro quedaba en `-1` toda la petición; ahora se evalúa por consulta. Migración manual de zonas empresariales con argumentos posicionales erróneos (no aplicable en ninguna base).
- **Verificado:** proyecto nuevo `backend/ConecsIA.Tests` (xUnit + WebApplicationFactory + PostgreSQL temporal creado con las migraciones y eliminado al final): **10/10**. Cubre catálogo inicial, unicidad/FK en BD, denegación por defecto vía API directa, asignar/retirar con efecto inmediato y auditoría, reemplazo atómico, aislamiento entre organizaciones, anti-escalamiento, catálogo solo para el administrador general. Frontend Vitest **9/9**, `tsc`, `vite build`, `oxlint` sin errores.
- **Aplicado 2026-10-22 en la base local `conecsia`:** `20261022120000_AddBusinessZonesAndAuthorizationScopes` y `20261022235936_AddAppModulosYModulosPermisos` (respaldo previo con `pg_dump`). Resultado: 12 módulos, rol «Administrador plataforma» con `dashboard`; usuarios, roles y organizaciones intactos (1/1/1). El usuario 1 accede como administrador general; los demás necesitan módulos asignados.
- **Hallazgo:** en la base local `permiso` y `rol_permiso` están vacías; por eso el usuario 1 recibía 403 en Administración (sus endpoints exigen permisos que no existen). Con este cambio el módulo `administracion` queda cubierto por el administrador general, pero las pestañas siguen dependiendo de permisos `usuarios.*`/`roles.*` que no están sembrados.

## Módulo de Administración rediseñado — 2026-10-22

- **Implementado:** `features/administracion/AdministracionPage.tsx` y `administracion.css` con el lenguaje del dashboard (banda oscura con pestañas y conteos, tarjeta clara, tablas con avatar, etiquetas de perfil, estados de color, tarjetas de perfil, modal con `Escape`, «Cancelar» y doble envío bloqueado).
- Pestañas y botones de creación se muestran según los permisos que exige el backend (`AdministracionAuthorization`): `usuarios.consultar`/`usuarios.crear`, `saas.organizaciones.consultar` o `configuracion.consultar`/`saas.organizaciones.administrar`, `roles.consultar`/`roles.administrar` (también con prefijo `saas.`). Solo presentación: el servidor sigue autorizando.
- Estados: un 403 muestra «Tu perfil no tiene permiso…» distinto del error genérico; vacíos según búsqueda.
- **Verificado:** Vitest 6/6 (incluye `AdministracionPage.test.tsx`), `tsc`, `vite build`; revisión visual 1440×900 y 375×812 con datos de demostración en el navegador.
- **Observación:** el error que se ve con el usuario real en Usuarios es un 403 del backend (`Forbid()` en `GET /api/administracion/usuarios`); falta revisar los permisos/organización de ese usuario. Lógica de creación sin cambios (usuario se crea en la primera organización listada y sin perfiles).

## Shell autenticado y dashboard rediseñados — 2026-10-22

- **Implementado:** `frontend/src/app/shell/` (`AppShell.tsx`, `navegacion.ts`, `contextoShell.ts`, `appShell.css`) como ruta de layout protegida para `/dashboard` y `/administracion` (antes Administración no tenía menú). Iconos SVG compartidos en `shared/ui/Icono.tsx`; tokens `--ui-*` en `styles.css`.
- Menú: lateral oscuro con el lenguaje del login, grupos General/Operación/Gestión, ítem activo con `NavLink` (`aria-current`), colapsable en escritorio (preferencia en `localStorage`), panel deslizable con velo y `Escape` en <1024px. Se filtra por permiso del token (`tienePermiso`/`esAdministradorGeneral`); los módulos sin pantalla se muestran deshabilitados con «Pronto» (no navegan).
- Dashboard: banda oscura con saludo, organización, sede, hora de consulta, filtros (sede, Hoy/7 días) y accesos rápidos reales (Actualizar, Administración si hay permiso, Mi perfil). Indicadores, visitas por día, ingresos por tipo, personas dentro y actividad provienen solo de `GET /api/dashboard` (alcance filtrado en el backend por organización).
- Retirado: buscador, selectores de organización/sede de la barra, campana de notificaciones y tendencia «—» de las métricas (no tenían funcionalidad), y el contador de alertas del menú.
- **Verificado:** `tsc -b`, `vite build`, Vitest 4/4 (incluye `DashboardPage.test.tsx`: filtrado del menú por permiso, sección activa, indicadores y estados vacíos). Revisión visual a 1440×900, 820×1180 y 375×812 con datos de demostración inyectados solo en la pestaña del navegador (sin cuenta de prueba en el backend local).
- **No verificado:** con datos reales de la API y con un usuario sin `usuarios.consultar` contra el backend.

## Rediseño visual del login «Pase de acceso» — 2026-10-22

- **Implementado:** `frontend/src/features/sesion/IngresarPage.tsx` + `ingresar.css` (clases `lg-*`). Fondo oscuro con aurora y malla de puntos; el formulario es una credencial física (ranura, QR decorativo, perforado, pila de tarjetas detrás) con inclinación 3D sutil al mover el mouse; campos con etiqueta flotante; estado del pase (listo / validando / rechazado) con escaneo del QR y sacudida ante error.
- Movimiento según la skill de Emil Kowalski: solo `transform`/`opacity`, `cubic-bezier(0.23, 1, 0.32, 1)`, presión `scale(0.97)`, hover tras `(hover: hover) and (pointer: fine)`, `prefers-reduced-motion` quita desplazamientos y conserva fundidos.
- El feed de actividad del héroe usa `EJEMPLOS` ficticios y se rotula «Vista ilustrativa»; no consume la API. Se retiró el bloque muerto del selector de usuarios sintéticos.
- **Verificado:** `tsc -b` sin errores y `IngresarPage.test.tsx` 2/2. **Verificado en navegador (2026-10-22):** escritorio 1440×900, tablet vertical 768×1024 y horizontal 1024×768; estado de error (QR rojo, alerta, contraseña limpiada). La entrada se hace solo con CSS (`animation … both`) para que no quede invisible si `requestAnimationFrame` se demora. Las reglas viejas `.login-*` de `styles.css` quedan sin uso.

## Integración frontend del login — 2026-10-21

- El frontend usa `POST /api/auth/login` con `{ correo, password }` y mantiene el JWT solo en memoria.
- `apiFetch` centraliza `Authorization: Bearer`, limpieza de sesión ante `401` y conservación de sesión ante `403`.
- `RutaProtegida` redirige al ingreso cuando no existe un token en memoria.
- Se retiró del flujo real el contrato antiguo `/api/v1/auth`, CSRF, cookies y usuarios sintéticos.
- Variables: `VITE_API_BASE_URL` para despliegues separados y `API_PROXY_TARGET` para el proxy de Vite.
- En desarrollo local, `API_PROXY_TARGET` debe apuntar a `http://localhost:5191`, que es el perfil HTTP de `ApiConecsia`.
- Verificado: `npm run build` correcto. Vitest quedó pendiente porque el proceso trabajador no finaliza en este entorno.

## Administrador inicial — 2026-10-21

- **Creado en la base configurada:** organización `dataglobal`, usuario `desarrollador5@dataglobal.com`, membresía activa y rol `Administrador de organización`.
- El rol recibió los permisos activos ya existentes en el catálogo; no se inventaron códigos nuevos.
- La operación fue idempotente: una segunda ejecución encontró organización y usuario existentes y no duplicó registros.
- La contraseña no se guardó en el repositorio ni en la documentación; se almacenó únicamente como hash compatible con `PasswordHasher<Usuario>`.

> [!note] Arranque local 2026-10-21: copiar `backend/ApiConecsia/appsettings.Local.example.json` como `appsettings.Local.json` y completar los valores privados antes de ejecutar `dotnet run`.

> [!note] Al 2026-10-17 existen las **fundaciones técnicas (F0, EP-01)** y la **primera vertical funcional: gestión de sedes** (HU-013 con la base de HU-005, HU-007 y HU-008). La autenticación es provisional ([[ADR-022 Autenticación de desarrollo provisional]]). La carpeta aún no es un repositorio git ni está en GitHub.

## Módulos
| Módulo | Estado | Archivos | Pruebas | CA verificados |
|---|---|---|---|---|
| [[Plataforma base]] (HU-001 a HU-004) | **Implementado y verificado localmente** (falta CI en GitHub) | `backend/`, `frontend/`, `database/`, `docker-compose.yml`, `.github/workflows/ci.yml` | Ver abajo | Ninguno del PRD; F0 no tiene CA de negocio |
| [[Sedes]] (HU-013; base de HU-005, 007, 008) | **Implementado y verificado localmente** (falta CI, revisión de código y del PO) | Estructura, Identidad, Organizaciones, Auditoria; `ConecsIA.Api/Seguridad`; migración `PrimeraVerticalSedes`; `frontend/src/features/{sedes,sesion}` | Ver abajo | CA-01, CA-02 verificados; CA-03 parcial |
| Personas, Autorizaciones, Accesos | Solo frontera de módulo (`IModulo`) | `backend/src/Modules/*` | Arquitectura | — |

## Verificación del 2026-10-17

| Verificación | Resultado |
|---|---|
| `dotnet build` (.NET 10.0.402, advertencias como errores) | **Correcto** |
| `dotnet format --verify-no-changes` | **Correcto** |
| Pruebas de arquitectura | **51/51 correctas**. Prueba de mutación: tres violaciones introducidas a propósito (referencia entre módulos, dominio con EF Core, `DateTime.UtcNow` en un módulo) fueron detectadas y luego revertidas |
| Pruebas unitarias backend | **25/25 correctas** |
| Pruebas de integración (Testcontainers + PostgreSQL 18) | **13/13 correctas**: salud, errores 400/404/422/500 con traceId, migraciones aplicadas, script idempotente aplicado dos veces, rol app sin DDL y con DML |
| `docker compose up --build` | **Correcto**: postgres (puerto de host 5434 en esta máquina), mailpit, api y web en ejecución. API y SPA (vía proxy) responden `ready` = Healthy, rutas SPA 200, Mailpit 200. Migración aplicada por `conecsia_migrator`; tabla de historial propiedad de ese rol |
| Migración `Inicial` | Generada (vacía) y aplicada en el contenedor y en las pruebas |
| Arranque manual de la API sin base de datos | `health` = Healthy; `ready` = Unhealthy (esperado sin PostgreSQL); `sistema/version` lista 7 módulos; cabecera `X-Trace-Id` presente; logs JSON redactados |
| Frontend: lint, formato, tipos | **Correcto** |
| Frontend: pruebas (Vitest) | **14/14 correctas** |
| Frontend: build de producción | **Correcto** |
| Tipos generados desde OpenAPI | Generados (`src/shared/api/schema.d.ts`) |

## Verificación de la primera vertical (2026-10-17)

TDD: las pruebas se escribieron primero y fallaron (backend sin compilar por tipos inexistentes; frontend con el módulo `sesionDesarrollo` inexistente) antes de implementar.

| Verificación | Resultado |
|---|---|
| `dotnet build -c Release` (advertencias como errores) | **Correcto**, 0 advertencias |
| `dotnet format --verify-no-changes` | **Correcto** |
| Pruebas de arquitectura | **51/51** |
| Pruebas unitarias backend | **52/52** (dominio `Sede`, `ResolvedorContexto`, guarda de entorno de ADR-022, previas) |
| Pruebas de integración (PostgreSQL 18 real, Testcontainers) | **48/48**: 401/403/404/409/422/400, CA-01 (listar, leer, modificar, inactivar entre organizaciones), CA-02 (alcance por sede), rol llamado "Administrador" sin claves ⇒ 403, organización ajena ⇒ 403 auditado, organización del cuerpo ignorada, altas concurrentes ⇒ una sola sede, versión obsoleta ⇒ 409, auditoría con anterior/nuevo, `UPDATE`/`DELETE`/`TRUNCATE` de auditoría denegados al rol app, FK y unicidad en PostgreSQL, filtro global, escritura cruzada rechazada, convención de filtro por entidad, cuerpo malformado ⇒ 400 |
| Pruebas de mutación | Quitar el filtro global ⇒ 8 pruebas fallan; quitar la verificación de alcance ⇒ falla la prueba de CA-02. Ambas revertidas |
| Frontend: lint, formato, tipos, build | **Correcto** |
| Frontend: Vitest | **22/22** (8 nuevas: listado, identidad enviada, acciones ocultas sin permiso, alta con errores de campo del servidor, edición con versión y 409, inactivación con confirmación, 403 con traceId, sesión de desarrollo y 401) |
| `docker compose up --build` + flujo por nginx | **19/19 pasos correctos**: 401 sin identidad, 400 malformado, 201 alta, 409 duplicado normalizado, 400 zona no IANA, 404 desde otra organización (leer e inactivar), 403 organización ajena, operador solo ve su sede y recibe 403 fuera de alcance y al crear, 200/409 edición con versión, 200/422 inactivación, sede inactiva consultable, 3 eventos de auditoría con actor y organización, `DELETE` de auditoría denegado al rol app, rutas SPA 200 |
| UI en navegador (Docker) | Selector de usuario, alta, 409 visible con referencia, inactivación con confirmación, operador sin acciones y solo con su sede; móvil 375 px sin scroll horizontal de página |
| OpenAPI | Exportado (6 rutas) y tipos del frontend regenerados |

**Defectos encontrados y corregidos durante la verificación:**
- La build Release de Docker fallaba con CA1861 en la migración generada: el `.editorconfig` raíz no entra en el contexto `backend/`. Se añadió `.editorconfig` en `Migraciones/`.
- Un cuerpo JSON inválido llegaba como `null` al caso de uso ⇒ **500**. Ahora `FiltroValidacion` devuelve 400 con mensaje genérico (sin nombres de tipos internos). Prueba añadida.
- nginx reenviaba con HTTP/1.0 y Kestrel rechazaba `POST /inactivar` sin cuerpo (400 vacío). Ahora `proxy_http_version 1.1`.
- La política de autorización de respaldo convertía rutas inexistentes en 401; se reemplazó por un `AuthorizeFilter` global en MVC (las rutas desconocidas siguen en 404).
- Docker Desktop volvió a caer al reiniciarse (sockets obsoletos en `%LOCALAPPDATA%\Docker\run\`); lo reparó el usuario.

## HU-006 Autenticación con cookie — Fase 2 del goal (2026-10-19)
Implementado y verificado contra PostgreSQL real. Suite: 177/177 (56 unitarias, 59 de arquitectura, 62 de integración).

| Pieza | Archivo |
|---|---|
| Credencial, sello de seguridad, bloqueo 5 / 15 min | `Modules.Identidad/Domain/Usuario.cs`, migración `CredencialUsuario` |
| Caso de uso de inicio y cierre de sesión, auditoría `sesion.iniciar` / `sesion.bloquear` / `sesion.cerrar` | `Modules.Identidad/Application/ServicioIngreso.cs` |
| `POST /api/v1/auth/login` y `/logout` | `Modules.Identidad/Api/AutenticacionController.cs` |
| Hash con `PasswordHasher` de Identity | `Modules.Identidad/Api/HasherContrasenas.cs` |
| Política aprobada (valores), `ISesionUsuario`, errores 401/423 | `SharedKernel/Seguridad/Sesion.cs`, `Api/Errores/ManejadorExcepciones.cs` |
| Cookie `conecsia.sesion` (HttpOnly, Secure, SameSite=Strict; 30 min deslizante; 8 h absolutas; validación del sello en cada petición) | `Api/Seguridad/AutenticacionCookie.cs` |
| Esquema compuesto: cabecera de desarrollo solo si está habilitada; si no, la cookie | `Api/Composicion/ExtensionesServicios.cs` |
| Anti-CSRF (`X-CSRF-TOKEN`, `GET /api/v1/auth/csrf`) para escrituras con cookie de sesión | `Api/Seguridad/ProteccionCsrf.cs` |
| Pruebas | `UnitTests/Identidad/UsuarioCredencialTests.cs`, `IntegrationTests/SesionTests.cs` |

> [!warning] Limitaciones conocidas
> - ~~Cierre de sesión sin estado en el servidor~~ — **resuelto 2026-10-19 (Fase 3):** tabla `sesion_usuario`; cerrar o revocar una sesión invalida cualquier copia de la cookie. Endpoints `GET /api/v1/auth/sesiones` y `DELETE /api/v1/auth/sesiones/{id}` (solo sesiones propias; una ajena da 404). Las filas se conservan según D-14.
> - La expiración deslizante de ASP.NET renueva la cookie al pasar la mitad del plazo: el cierre efectivo por inactividad ocurre entre 15 y 30 min.
> - Los límites de 8 h y 30 min no tienen prueba automatizada (requieren reloj controlable en la cookie).
> - Un bloqueo revela que la cuenta existe (423 solo para cuentas reales). Lo mitigará el límite por IP, **detenido por D-21**.
> - Restablecimiento de contraseña detenido por D-12 (canal de correo) y MFA por la decisión de no implementarlo ahora.
> - El inicio de sesión no exige token CSRF (no hay cookie de sesión que abusar). Riesgo residual: forzar el ingreso con la cuenta de otro.
> - No existe todavía un flujo para definir la contraseña inicial (HU-016, invitación) ni semillas con contraseña: la SPA sigue con el modo de desarrollo hasta la Fase 4.
> - `openapi/ConecsIA.Api.json` y `frontend/src/shared/api/schema.d.ts` no se regeneraron.

## HU-006 Frontend — Fase 4 del goal (2026-10-20)
- **Implementado y verificado (pruebas de componente):** `IngresarPage` con formulario real; `apiSesion.ts` (ingreso y cierre); `http.ts` envía `X-CSRF-TOKEN` en las escrituras con cookie, reintenta una vez ante `CSRF_INVALIDO` y emite un evento global ante 401; `RequiereSesion` vuelve a `/ingresar` cuando lo recibe. El selector de usuarios sintéticos solo aparece si la API lo ofrece (ADR-022).
- La SPA guarda solo una marca «sesión iniciada» en `sessionStorage`; la cookie es HttpOnly y la valida el servidor.
- Pruebas: `frontend/src/features/sesion/SesionReal.test.tsx` (6). Suite: 28/28; typecheck, lint, prettier y build en verde.
- **Pendiente:** pantallas de restablecimiento (D-12), E2E con navegador real (no hay usuarios sembrados con contraseña ni Playwright) y regenerar `schema.d.ts`.

## HU-006 Frontend — pantalla alineada a la referencia (2026-10-20)
- **Implementado:** `/ingresar` se sirve fuera del shell autenticado y conserva el contrato real de cookie/CSRF de `apiSesion.ts`.
- **Implementado:** composición responsive de dos paneles, validación HTML, estado de carga, prevención de doble envío, mostrar/ocultar contraseña y mensajes del servidor.
- **Retirado:** selector de usuarios sintéticos, credenciales de demostración y textos de prototipo de la pantalla de login.
- **Pendiente por alcance:** recuperación de contraseña, Microsoft y persistencia configurable de “Recordarme” siguen sin backend aprobado; los controles se presentan deshabilitados para no simular funcionalidad.
- **Verificado:** `npm.cmd run build`, `npm.cmd run lint` y `npm.cmd test -- --run` (26/26).

## HU-006 E2E con el stack real (2026-10-20)
- **Verificado** a mano en el navegador contra Docker Compose: error genérico, ingreso, escritura con token anti-CSRF (201), cookie inaccesible desde JS, cierre de sesión que revoca (`/me` → 401).
- **Defecto encontrado y corregido:** con `SecurePolicy=Always`, `GET /api/v1/auth/csrf` daba 500 sobre el HTTP local detrás de nginx. Ahora la política es `SameAsRequest` solo en Development y `Always` en los demás entornos (`AutenticacionCookie.PoliticaSecure`, con prueba unitaria).
- **Semillas:** `SemillasContrasenas` asigna a los usuarios sintéticos la contraseña de `SEMILLAS_CONTRASENA_USUARIOS` (.env, no versionado; mínimo 12 caracteres).

> [!warning] Hallazgos para producción (EP-19)
> - Fuera de Development el TLS termina en el proxy: la API necesita `X-Forwarded-Proto` de proxies de confianza (ligado a D-21) o la cookie Secure y el antiforgery fallarán.
> - Las claves de Data Protection no se persisten en el contenedor (aviso «No XML encryptor configured»): al reiniciar la API se invalidan todas las cookies de sesión y CSRF. Falta definir el almacenamiento de claves (ADR-013 / D-13).

## Punto de sustitución de la autenticación (inventario 2026-10-17, goal HU-006)
Inventario para reemplazar [[ADR-022 Autenticación de desarrollo provisional]] por la opción que fije D-03, sin tocar contexto, permisos ni auditoría.

| Pieza | Archivo | Al llegar HU-006 |
|---|---|---|
| Esquema `Desarrollo` (cabecera `X-Usuario-Desarrollo` → claim `NameIdentifier`) | `backend/src/ConecsIA.Api/Seguridad/AutenticacionDesarrollo.cs` | Se conserva solo para Development/Testing o se retira |
| Registro del esquema (`AddAuthentication`) y validación de entorno | `backend/src/ConecsIA.Api/Composicion/ExtensionesServicios.cs` (`AgregarSeguridad`) | **Único punto de cambio en el backend**: registrar el esquema real |
| `AuthorizeFilter` global, `UseAuthentication`/`UseAuthorization` | `ExtensionesServicios.AgregarApi`, `Program.cs` | Sin cambios |
| Contexto de organización (usuario activo → 401; sin membresía → 403) | `Seguridad/MiddlewareContextoOrganizacion.cs`, `Modules.Identidad/Application/ResolvedorContexto.cs` | Sin cambios: solo necesita el claim `NameIdentifier` con el id del usuario |
| `GET /api/v1/me` y `GET /api/v1/desarrollo/usuarios` | `Modules.Identidad/Api/IdentidadControllers.cs` | `/me` sin cambios; el listado de desarrollo queda solo con el esquema habilitado |
| SPA: usuario en `sessionStorage`, cabecera, 401 → cierre | `frontend/src/features/sesion/*`, `frontend/src/shared/api/http.ts`, `app/layout/AppShell.tsx` | Se reemplaza por inicio de sesión real (cookie o token, según D-03) |
| Cliente de pruebas `Como(usuario)` | `backend/tests/ConecsIA.IntegrationTests/Infraestructura/Escenario.cs` | Puede mantenerse con el esquema de pruebas |

**Verificado:** `ArchitectureTests/AutenticacionTests.cs` (solo la composición conoce el esquema; los módulos no dependen de `Microsoft.AspNetCore.Authentication` ni de la API) e `IntegrationTests/ContratoAutenticacionTests.cs` (sin membresía → 403; membresía o usuario inactivados → la siguiente petición se rechaza). Suite completa: 162/162 en verde.

## Deuda y limitaciones conocidas
- **Primera vertical:** autenticación provisional (ADR-022, D-03); permisos y alcance guardados en `membresia` hasta HU-017/HU-018; organizaciones y usuarios solo por semillas (HU-009, HU-016); 403 por permiso no auditados; sin E2E automatizado (Playwright); el frontend usa tipos escritos a mano para sedes en vez de `schema.d.ts`; FKs entre módulos creadas a mano en la migración (EF no las conoce); D-06 y la regla de inactivar con personas dentro siguen pendientes; el `.editorconfig` raíz no aplica a la build Docker (solo se replicó la regla de migraciones).
- **CI sin ejecutar:** repositorio git inicializado el 2026-10-17 (sin commit inicial), aún no está en GitHub. El workflow existe pero no se ha corrido.
- Defecto corregido en integración: el filtro de validación perdía `errors` en el 400; ahora usa la `ProblemDetailsFactory` de MVC.
- En esta máquina el puerto 5432 está ocupado; el compose admite `POSTGRES_HOST_PORT` en `.env`.
- [[ADR-021 DbContext compartido y ensamblado de migraciones]] está implementado y **aprobado 2026-10-19**; la condición 1 se verifica con `PersistenciaPorModuloTests` desde HU-005 (2026-10-19, `loop/core`).
- El enmascarado de logs también oculta las IPv4: es preferible a filtrar documentos con puntos.
- Falta E2E (Playwright), almacenamiento de objetos emulado (ADR-013 en Propuesta) y semillas con datos (depende de HU-009).
- El contrato OpenAPI se exporta a mano desde la API en ejecución; falta automatizarlo en CI.
- `openapi-typescript` declara compatibilidad con TypeScript 5; se ejecuta con `npx` fuera de las dependencias del proyecto, que usa TypeScript 6.

## HU-005 cerrada en `loop/core` (2026-10-19)
- **Implementado:** auditoría `Denegado` de las escrituras entre organizaciones (`AuditoriaEscrituraEntreOrganizaciones`, invocada por `ManejadorExcepciones`; responde 404 sin datos ajenos). `EscrituraEntreOrganizacionesException.Entidad` expone solo el tipo.
- **Pruebas:** `PersistenciaPorModuloTests` (regla de ADR-021 condición 1, con prueba de control), `SuiteAislamientoTests` (suite parametrizada Org A/B reutilizable; registrar cada recurso nuevo), convenciones de índices únicos y FK con organización, y escritura cruzada auditada. `dotnet test`: 196/196.
- **Limitaciones:** aún no hay FK compuestas porque no existen entidades hijas (la convención fallará cuando aparezcan). El spike RLS es documental (ADR-004) y la adopción queda en D-22. Sin migración y sin cambios de frontend.
## Seguridad JWT y aislamiento — 2026-10-21

- **Implementado:** login JWT en `AuthController`/`UserService`, hashing existente de ASP.NET Core Identity, bloqueo tras cinco intentos fallidos durante 15 minutos y DTO sin `PasswordHash`.
- **Implementado:** validación obligatoria de issuer, audience, firma, expiración, claims de usuario, estado activo y `security_stamp`.
- **Implementado:** política global autenticada, endpoint anónimo explícito para login y políticas reutilizables de autenticación/permisos.
- **Implementado:** filtros globales de `ConecsiaDbContext` y validación de escrituras para entidades multi-organización.
- **Pendiente:** matriz definitiva de permisos por endpoint (D-04) y refresh token persistente revocable; no se añadió migración.
- **Configuración:** secretos y conexión fueron retirados de `appsettings.Development.json`; usar variables `JWT__Key`, `JWT__Issuer`, `JWT__Audience`, `JWT__DurationInMinutes` y `CONECSIA_CONNECTION_STRING`.


## Restauración tras commit 6b3127b + Sedes y áreas — 2026-10-26

> [!warning] Incidente
> El commit `6b3127b` (2026-10-26) borró 106 archivos y devolvió ~70 a versiones antiguas: autenticación (`AuthController`, `SesionRefresco`, `RecuperacionContrasena`), módulos/permisos, administración, dashboard, tests y migraciones. El login respondía con error porque `/api/auth/login` no existía.

- **Implementado (sin commit):** `git revert --no-commit 6b3127b` restaura el estado de `cf458da`; encima se reaplicaron los cambios de sedes/áreas con merge de 3 vías.
- `SedeController` (`api/sedes`) y `AreaController` (`api/areas`): versión nueva del usuario + `[RequiereModulo(CodigosModulo.Sedes)]`.
- `IOrganizationContext.UserId` (claim `sub`/`NameIdentifier`) para auditar al actor.
- Migración única `SedesAreasYCatalogoCiudad`: `ciudad.zona_horaria` (default `America/Bogota`), `organizacion.tiene_sedes`, índices únicos `sede(id_organizacion, nombre)` y `area(id_organizacion, id_sede, nombre)`. Reemplaza las dos migraciones locales, que volvían a crear `app_modulos`/`modulos_permisos`.
- Frontend: sección `SedesAreasSeccion` en [[Administración]] (código de módulo `sedes`), estilos acotados en `sedesAreas.css`.
- **Verificado:** `dotnet build` ok; `dotnet test` 35/35; `tsc -b` ok; `vitest` 16/16.
- **Implementado 2026-10-26:** migración `20261026171951_SedesAreasYCatalogoCiudad` aplicada a la base local.
- **Pendiente:** probar el login y las sedes en la app real. Para que se vea la sección, el rol necesita una fila en `modulos_permisos` para el módulo `sedes`.

### 2026-10-29 — Modales de detalle, historial de cancelación y decisión por objeto
- **Implementado:** `GET /api/visitas/{id}` devuelve `historial` (eventos `Registrar`, `VincularAutorizacion`, `Cancelar`, `ActualizarEstado` leídos de `auditoria`; sin cambio de esquema). La cancelación incluye usuario, instante y motivo; se muestra en «Movimientos e historial» de [[Visitas]] junto a los movimientos físicos. Un reintento de cancelación responde 409 y no duplica el evento (bloqueo `FOR UPDATE` + estado).
- **Implementado:** en [[Control de accesos]] el detalle lista vehículos y dispositivos activos de la persona; cada uno se aprueba o rechaza sobre su propia autorización de objeto ([[Autorizaciones de vehículos y dispositivos]]), con estados explícitos (Pendiente/Aprobado/Rechazado/Sin solicitud) y «Ver decisiones» con las transiciones. «Solicitar» crea la autorización de objeto asociada (`idAutorizacion`) con sede, área, fechas y horario del ingreso; si el ingreso no tiene fecha de fin no se solicita aquí.
- **Implementado:** modal de [[Personas]] por secciones (franja de identidad, datos personales, acceso y registro, información asociada) con botón «Dispositivos» en `--color-acento` (#D5F379). Franja de cabecera de los detalles en gris (`--color-superficie`); el verde queda como acento.
- **Verificado:** `tsc -b` ok; `vitest` 42/42; `dotnet test` Visitas + objetos 27/27. **No verificado** en navegador; la API en ejecución debe reiniciarse para servir `historial`.

## Docker Compose sobre el layout actual (2026-10-31, verificado 2026-11-03)

- **Implementado** (sin commit): `docker-compose.yml` con `postgres`, `migraciones`, `mailpit`, `api` y `web`; instrucciones en `DOCKER.md`. Las migraciones se aplican con un bundle EF Core en un servicio de un solo uso (la API no migra al iniciar); la cadena llega por `CONECSIA_CONNECTION_STRING`, porque `DesignTimeDbContextFactory` la exige antes de `--connection`.
- **Verificado 2026-11-03** (`docker compose build` + `up -d`): 3 imágenes construidas; 16 migraciones aplicadas; swagger 200; SPA `/` y `/login` 200; `/api/auth/login` por nginx 401 con cuenta inexistente; endpoint protegido sin token 401; Mailpit 200; una tabla marcador sobrevivió a `down`/`up` (luego borrada); segunda ejecución de migraciones: "No migrations were applied".
- Volumen nuevo `postgres-datos`: el antiguo `conecsia_postgres-data` (2026-10-17, esquema y roles de la integración anterior) se dejó intacto.
- **No verificado:** inicio de sesión real con usuario (no hay semillas automáticas), subida de archivos ni envío de correo.

> [!note] Docker Desktop en esta máquina
> El backend fallaba con `remove ...\Docker\run\dockerInference: El sistema no tiene acceso al archivo` (sockets obsoletos, ya visto antes). No se podían borrar; se renombró `%LOCALAPPDATA%\Docker\run` a `run.obsoleto-20261103` y Docker arrancó.
- **Datos 2026-11-03:** la base de Docker se pobló copiando la base local (2 usuarios, 2 organizaciones); procedimiento en `DOCKER.md`.

## Correo de acceso con QR y carnet digital — 2026-11-25
- Rama `feat/correo-acceso-qr-carnet` (desde `feat/DAT-105-…`), **sin commit**. Decisión: [[ADR-031 Correo de acceso con QR firmado y outbox]]; módulo: [[Correo de acceso con QR y carnet digital]]; decisiones D-58..D-62.
- **Backend.** Migración `20261126020304_CorreoQrCarnet` (aditiva: `token_qr.jti` y `motivo_revocacion`; `outbox.ultimo_error` y `creado_en`, `carga` a 20 000; tablas `notificacion_acceso`, `validacion_acceso`, `marca_organizacion`; índices por organización y estado). **No se aplicó a `conecsia`** (solo a las bases temporales de las pruebas; requiere respaldo y autorización del usuario). Servicios `TokenQrFirmado`, `CarnetService`, `MarcaService`, `CredencialesQrService`, `NotificadorAcceso`, `EnvioAccesoService`, `ProcesadorOutbox` (hosted service), `PlantillasCorreo` (Scriban, plantillas embebidas); `IEnviadorCorreo` ahora admite imágenes inline y la implementación pasó a MailKit. Controladores: `CarnetPublicoController`, `AccesosController.Qr.cs`, `MarcaOrganizacionController`; ganchos en `AccesosController` (crear automático, aprobar, revocar, cancelar, cambiar horario). Paquetes nuevos: MailKit 4.14.1, QRCoder 1.9.0, Scriban 7.6.1.
- **Frontend.** `features/carnet` (`AccessCard`, `QrScanner`, `ValidationResult`, `CarnetPublicoPage`), `ValidarQrPage` (`/control-accesos/validar`), `MarcaSeccion` (Administración → Marca y correo), `CorreoAcceso` en el detalle del acceso, ruta pública `/acceso/v/:token`, `nginx.conf` para `/acceso/`. Paquete nuevo: `html5-qrcode` 2.3.8.
- **Docker/doc.** `docker-compose.yml`, `.env.example` y `DOCKER.md` con las variables de correo y `QR_CLAVE_MAESTRA` (Mailpit ya existía).
- **Pruebas.** Backend **136/136** (29 nuevas). Frontend **67/67** con `--maxWorkers=4` (18 nuevas); en paralelo total fallan por tiempo pruebas previas de Administración y Puntos de acceso. `tsc -b`, `oxlint` en archivos nuevos y `vite build` correctos. Verificado en navegador a 375 px (carnet ACTIVO e INACTIVO, sin desborde) con la API simulada.
- **CA cubiertos por integración:** CA-08 (QR sin datos personales), CA-09 (revocado/vencido/cancelado no habilita), CA-17 (correo sin bloquear la operación, reintentos y registro), CA-01 (token de otra organización inválido y sin fuga).
- **No verificado / pendiente:** envío con SMTP real y render en Gmail/Outlook, cámara en un móvil real, logo y foto con imagen, aplicar la migración a una base con datos. **Sin implementar:** logo centrado dentro del QR; editar fechas o destino de un acceso aprobado no existe aún (hoy solo cambia el horario).

## Ajustes tras la primera prueba del usuario — 2026-12-01
- Rama `feat/correo-acceso-qr-carnet`, **sin commit**. Origen: tres observaciones del usuario al probar en Docker.
- **Correo no recibido:** la base de Docker no tenía `notificacion_acceso` ni `outbox.ultimo_error` y la API corría la imagen anterior; se hizo respaldo (`pg_dump`) y `docker compose up -d --build` para aplicar `CorreoQrCarnet`. Ver la sección de diagnóstico en [[Correo de acceso con QR y carnet digital]].
- **Tipos de dispositivo:** la creación ya existía, pero al final del formulario y poco visible; ahora aparece **justo debajo del selector** (con «Aún no hay tipos: crea el primero», Enter crea el tipo y lo deja elegido). Sin Dispositivos·Añadir no se llega a un selector vacío. Base de Docker: `tipo_dispositivo` estaba vacía.
- **Aprobación general (D-63):** `DecisionAccesoEntrada.AprobarObjetos`; el diálogo de aprobar pregunta si se aprueban también los vehículos y dispositivos pendientes. Backend: todo o nada por permisos; objetos inválidos quedan pendientes; transición y auditoría por objeto. Rechazar sigue por objeto.
- **Pruebas:** backend +4 (`AccesosTests`: aprobación general, sin ella, objetos inválidos, anfitrión sin permiso); frontend +5 (3 de aprobación general, 2 de tipos de dispositivo).

## Módulo Registro (portería) — 2026-12-02

- **Implementado:** módulo `registro` en Gestión (`/registro`), ver [[Registro]]. Lector QR rediseñado (cámara con encuadre y estado en reposo, campo del lector con foco), resultado en dos columnas (carnet + gestión) con una sola acción principal y puntos como chips, y lista de personas dentro con salida.
- Backend: `RequiereModuloAttribute(accion, modulo, alternativos...)` (OR entre módulos); `CodigosModulo.Registro`; migración `ModuloRegistroPorteria` (datos).
- Frontend: `features/registro/RegistroPage.tsx`, `registro.css`, `control-accesos/SalidaPersona.tsx` (extraído), `useAhora` movido a `formato.ts`; se eliminó `ValidarQrPage.tsx` y el botón «Validar QR» de Control de accesos.
- Verificado: ver pruebas en [[Registro]].

## Registro: sección Ingresos y Personas como ítem propio — 2026-12-03
- **Implementado** ([[ADR-036 Registro con sección Ingresos y Personas como ítem propio]]): Registro con pestañas Registro (`/registro`) e Ingresos (`/registro/ingresos`, personas dentro y salida); Personas en Gestión (`/personas`), `/registro/personas` redirige.
- Archivos: `features/registro/IngresosPage.tsx` (nuevo), `RegistroPage.tsx`, `PestanasRegistro.tsx`, `features/personas/PersonasPage.tsx`, `personas.css`, `app/rutas.tsx`, `app/shell/navegacion.ts`; migración de datos `20261203140707_RegistroSeccionIngresosPersonasPropio`.
- Verificado: frontend 104/104 en secuencia; tsc y oxlint sin hallazgos nuevos; migración aplicada a `conecsia` de Docker (5433) con respaldo previo.
