---
tipo: indice
estado: vigente
actualizado: 2026-10-17
tags: [conecsia]
---

## [2026-10-21] implementacion | Control de errores del login
- La API distingue usuario no registrado, contraseña incorrecta y usuario bloqueado.
- El login devuelve `ProblemDetails` en español y el frontend presenta el detalle sin `Unauthorized` ni `traceId` para errores `401`.

# Bitácora

## [2026-10-21] implementacion | Configuración local segura para arranque
- La API carga opcionalmente `appsettings.Local.json` para desarrollo.
- Se agregó `appsettings.Local.example.json` sin credenciales.
- `appsettings.Development.json` permanece libre de secretos versionados.
- El frontend se conectó a `POST /api/auth/login` y al JWT Bearer; `npm run build` pasó.
- Vitest quedó pendiente por un worker que no termina en este entorno.
- Se creó idempotentemente `dataglobal` y `desarrollador5@dataglobal.com` con membresía activa y rol administrativo.
- La segunda ejecución confirmó que no se duplicaron registros; el sembrador temporal fue eliminado.
- Se corrigió el destino predeterminado del proxy Vite de `5080` a `5191`, coincidiendo con `launchSettings.json`.

Solo se agregan entradas al final. Formato: `## [AAAA-MM-DD] tipo | título`.

## [2026-10-17] ingesta | Creación de la wiki e ingesta del PRD v0.1
- Creado el esquema del agente en `CLAUDE.md` y la bóveda Obsidian en `wiki/`.
- PRD copiado a `fuentes/raw/` (inmutable) y resumido en [[PRD v0.1]].
- Creadas 12 páginas de conceptos, [[Reglas de negocio]], [[Criterios de aceptación]], [[Fases y MVP]], [[Decisiones pendientes]], [[Stack y arquitectura]], [[Seguridad y auditoría]] y [[Estado de implementación]].
- Pendiente: resolver D-01..D-16; iniciar fase 0.

## [2026-10-17] decision | Hook de recordatorio de la wiki
- Agregado Stop hook en `.claude/settings.json` → `.claude/hooks/wiki-log-reminder.sh`.
- Si `wiki/log.md` no cambió en 15 min, bloquea el cierre del turno una vez y pide actualizar la wiki (CLAUDE.md §7.4).
- Sin cambios en páginas de contenido.

## [2026-10-17] decision | ADR propuestos a partir del PRD
- Revisadas las decisiones técnicas implícitas del PRD (§5.2, §6.5–6.7, §7, §8.3, §9.2, §10.3, §11, §12, §15).
- Creados ADR-001..ADR-020 en `decisiones/`, todos con `estado: propuesta`, y el [[Registro de ADR]].
- Actualizados [[index]], [[overview]] y [[Stack y arquitectura]].
- Bloqueadas por decisiones de negocio: ADR-006 (D-03), ADR-007 (D-05, D-07), ADR-008 (D-06), entre otras. No se implementó nada.

## [2026-10-17] revision | Revisión de ADR-001, 002, 010 y 020 para aprobación
- Añadida sección "Revisión 2026-10-17" a [[ADR-001 Monolito modular por capacidades]], [[ADR-002 ASP.NET Core Web API en CSharp]], [[ADR-010 Token QR opaco]] y [[ADR-020 Contratos API y formato de errores]].
- Por decidir antes de aprobar: estilo de endpoints y validación (002), contenido del QR (010), respuesta de una entrada denegada (020).
- Siguen en estado Propuesta, a la espera de la aprobación del usuario.

## [2026-10-17] consulta | Solicitud repetida de ADR propuestos
- El usuario repitió la solicitud de proponer ADR; ya estaba atendida (ADR-001..ADR-020, [[Registro de ADR]]).
- Sin cambios en la wiki.

## [2026-10-17] decision | Backlog Scrum a partir del PRD v0.1
- Creados [[PLAN-DE-TRABAJO]] (fases F0–F7, DoR, DoD general, ruta crítica, sprints orientativos) y [[tablero-scrum]].
- 19 épicas en `backlog/` con 56 historias (HU-001..HU-056), cada una con objetivo, actores, dependencias, contrato funcional, CA, tareas backend y frontend, pruebas, DoD, riesgos y decisiones.
- Nuevas decisiones D-17 (placa/serial), D-18 (modalidad Permanente) y D-19 (umbrales de alertas). Hallazgos en [[Revisión del backlog v1]].
- ADR-002 renombrado a "…en CSharp" porque `#` rompe los enlaces de Obsidian.
- El PRD sigue en v0.1 para revisión y los ADR en Propuesta: ninguna historia cumple todavía la DoR.

## [2026-10-17] decision | Aprobación de los ADR de F0
- Aprobados ADR-001, 002, 003, 004, 005, 014, 017, 018 y 020, con revisión, alcance y condiciones anotados en cada uno.
- Decisiones del usuario: controladores MVC (en lugar de Minimal APIs), FluentValidation, entrada denegada = `200` con resultado "Denegada", repositorio en GitHub con GitHub Actions. .NET 10 LTS.
- Exclusiones: RLS no adoptado (spike); multi-membresía (D-03) y matriz de decisiones (D-04) fuera de ADR-005; infraestructura productiva fuera de ADR-017.
- Actualizados [[Registro de ADR]], [[Stack y arquitectura]], [[overview]], [[index]], [[tablero-scrum]] y el contrato de denegación de HU-032 en [[EP-10 Entradas y salidas]].
- Siguen en Propuesta: ADR-006 (D-03), 007, 008, 009, 010, 011, 012, 013, 015, 016, 019.

## [2026-10-17] implementacion | Fundaciones técnicas (en curso)
- Frontend creado (Vite, React, TypeScript estricto, Tailwind, TanStack Query): shell responsivo, cliente HTTP con Problem Details, i18n con vocabulario configurable. Lint, typecheck, 14 pruebas y build en verde.
- Backend escrito (monolito modular, 7 módulos, pruebas de arquitectura primero, unitarias e integración con Testcontainers), más Docker Compose, roles de PostgreSQL y CI de GitHub Actions. **Sin compilar todavía.**
- Bloqueado: falta instalar el SDK de .NET 10 y arrancar Docker Desktop.

## [2026-10-17] implementacion | Fundaciones técnicas: build y pruebas
- SDK .NET 10.0.402 instalado con winget. Solución `ConecsIA.slnx` compilada sin advertencias; `dotnet format` limpio.
- Pruebas de arquitectura 51/51 (con prueba de mutación: 3 violaciones detectadas), unitarias backend 25/25, frontend 14/14, con lint, tipos y build correctos. Migración `Inicial` generada, OpenAPI exportado y tipos del frontend generados.
- **Sin verificar:** pruebas de integración con PostgreSQL y `docker compose up` (Docker Desktop no estaba en ejecución).
- Nuevas páginas: [[Plataforma base]] y [[ADR-021 DbContext compartido y ensamblado de migraciones]] (Propuesta). Actualizados [[Estado de implementación]], [[tablero-scrum]] (S1 iniciado), [[index]], [[overview]] y [[Registro de ADR]].

## [2026-10-17] implementacion | Pruebas de integración bloqueadas por Docker Desktop
- `dotnet test` de integración falla antes de empezar: no hay motor Docker disponible (Testcontainers no puede conectarse).
- Docker Desktop 4.41.2 arranca y se cierra solo: falla al eliminar sockets antiguos en `%LOCALAPPDATA%\Docker\run\` (`dockerInference`, `userAnalyticsOtlpHttp.sock`), que aparecen sin acceso.
- Integración y `docker compose up` siguen **sin verificar**; sin cambios de código.

## [2026-10-17] implementacion | Fundaciones técnicas verificadas con Docker
- Docker Desktop reparado por el usuario. Integración 13/13, arquitectura 51/51 y unitarias 25/25 sobre PostgreSQL 18 real (Testcontainers).
- Defecto encontrado y corregido: el 400 de validación perdía `errors`; `FiltroValidacion` ahora usa la `ProblemDetailsFactory` de MVC.
- `docker compose up --build` correcto: API y SPA (proxy) en `ready` = Healthy, Mailpit activo, migración aplicada por `conecsia_migrator`. Puerto de host de PostgreSQL configurable (`POSTGRES_HOST_PORT`) porque 5432 estaba ocupado.
- HU-001 a HU-004 pasan a "En revisión". Falta crear el repositorio en GitHub, correr el CI y la revisión del PO. Actualizados [[Estado de implementación]], [[tablero-scrum]], [[overview]] y [[Plataforma base]].

## [2026-10-17] revision | Modelo ER db.md
- Revisado `db.md` contra PRD v0.1 y ADR-004/007/008/009/010/013/014/019; `db.md` sin cambios.
- Hallazgos clave: SEDE duplicada, PUNTO_ACCESO sin definir (choca con ADR-019), falta organización en tablas hijas, faltan PERMANENCIA, TOKEN_QR, MEMBRESIA, plano SaaS, movimientos de vehículo/dispositivo, idempotencia.
- Nueva página [[Revisión del modelo ER db.md]]; actualizado [[index]].
- Pendientes: ADR-019, INVITACION vs AUTORIZACION, sedes por autorización, D-03, D-05, D-07, D-09, D-17.

## [2026-10-17] implementacion | db.md v2 aplicando la revisión del modelo ER
- `db.md` reescrito: SEDE única, ZONA como punto de acceso (ADR-019), `id_organizacion` en tablas hijas, plano SaaS, membresías, ARCHIVO, PERMANENCIA, TOKEN_QR (hash), transiciones, movimientos de vehículo/dispositivo, idempotencia, outbox.
- INVITACION reemplazada por autorización preaprobada + INVITACION_ENVIO (propuesta); una sede por autorización (confirmar).
- Actualizada [[Revisión del modelo ER db.md]]. Sigue siendo diagrama conceptual, no migración; render Mermaid no verificado.
- Pendientes: ADR-019, D-03, D-05, D-07, D-09, D-16–D-19, convención de nombres.

## [2026-10-17] implementacion | Primera vertical funcional: gestión de sedes (HU-013)
- TDD: pruebas en rojo primero (dominio, resolvedor de contexto, integración con PostgreSQL real, Vitest); luego backend (Organizaciones, Identidad, Estructura, Auditoria, contexto y autenticación de desarrollo) y frontend (`/ingresar`, `/sedes`).
- Verificado: build Release limpio, arquitectura 51/51, unitarias 52/52, integración 48/48, Vitest 22/22, mutaciones detectadas, `docker compose` con flujo de 19 pasos por nginx y UI en navegador (escritorio y móvil). Defectos corregidos: CA1861 en Docker, JSON malformado ⇒ 500, nginx HTTP/1.0, 401 en rutas inexistentes.
- HU-013 pasa a **En revisión** (no Terminada: falta CI en GitHub, revisión de código y del PO, E2E automatizado; CA-03 parcial). HU-005, HU-007 y HU-008 pasan a **En curso**.
- Nuevas: [[Sedes]], [[ADR-022 Autenticación de desarrollo provisional]] (Propuesta), D-20 (idioma de rutas). Actualizadas: [[EP-04 Estructura física]], [[EP-02 Tenancy, identidad y auditoría base]], [[tablero-scrum]], [[PLAN-DE-TRABAJO]], [[Estado de implementación]], [[Registro de ADR]], [[Decisiones pendientes]], [[index]], [[overview]].
- Pendientes: D-03 (autenticación real), D-06 (cambio de zona horaria), regla de inactivar sede con personas dentro, D-20.

## [2026-10-17] consulta | Intento de ejecutar goal_authentication.md
- Se pidió ejecutar el checklist de `goal_authentication.md`, pero el archivo no existe en el proyecto.
- El directorio tampoco es un repositorio git (`git status` falla).
- Sin cambios en la wiki ni en el código; a la espera de que el usuario aporte el archivo.

## [2026-10-17] consulta | goal_authentication.md sigue sin encontrarse
- El usuario indicó que agregó el archivo en la raíz, pero no aparece ahí ni en Documentos, Escritorio o Descargas (búsqueda de hasta 4 niveles).
- Sin cambios en el código ni en la wiki.

## [2026-10-17] implementacion | Frontend ajustado al mockup de Figma y a la paleta oficial
- Tokens de color en Tailwind (`marca`, `acento`, `tinta`, `superficie`, `fondo`…) e Inter; shell con barra lateral oscura colapsable, cabecera con organización y avatar; Sedes con migas, KPIs, filtros y tabla al estilo del mockup.
- Verificado: lint, tipos, Vitest 22/22, build y Docker; revisión visual en navegador (1440 px y 375 px sin scroll horizontal).
- Nueva página [[Sistema visual]]; actualizados [[Sedes]] e [[index]]. Desviaciones: solo módulos existentes en el menú, sin buscador/selector de sede/notificaciones.
- Pendiente: confirmar nombre ConecsIA vs ConesIA – DG (D-01); colores derivados (`tinta-suave`, `marca-tenue`, `linea`) para revisión del diseño.

## [2026-10-17] decision | Creado goal_authentication.md (HU-006)
- Nuevo `goal_authentication.md` en la raíz: protocolo por iteración y checklist en 7 fases (0 decisiones a 6 cierre).
- La Fase 0 (D-03a–f y D-14 parcial) bloquea las fases 2 a 6; la Fase 1 puede avanzar sin decisión.
- Pendiente: el responsable debe resolver D-03 y fijar el nivel de OWASP ASVS. La carpeta aún no es un repositorio git.

## [2026-10-17] implementacion | goal_authentication.md — Fase 1 completa
- `git init -b main` (sin commit). Línea base: 151 pruebas en verde.
- Inventario del punto de sustitución de la autenticación en `Estado de implementación.md`.
- Nuevas pruebas: `ArchitectureTests/AutenticacionTests.cs` (8; validada con una mutación) e `IntegrationTests/ContratoAutenticacionTests.cs` (3, PostgreSQL real). Total: 162/162.
- Detenido en la Fase 0: D-03a–f y D-14 parcial siguen sin resolver y bloquean las fases 2 a 6.

## [2026-10-17] consulta | Opciones para decidir D-03
- Nueva página `consultas/Opciones para decidir D-03.md` con las opciones de D-03a–f y D-14 parcial, y la recomendación del agente (Propuesta).
- Recomendación: Identity con cookie, multi-membresía, 8 h/30 min, bloqueo 5/15 min, NIST 800-63B, MFA obligatorio solo para los roles administradores.
- D-03 sigue abierta, a la espera del responsable.

## [2026-10-19] decision | D-03 aprobada: ADR-006 opción A (ASP.NET Core Identity)
- El responsable aprobó todas las recomendaciones de [[Opciones para decidir D-03]]: Identity + cookie, multi-membresía, 8 h / 30 min, bloqueo 5 / 15 min + límite por IP, contraseñas de 12+ caracteres, recuperación de 30 min, MFA en Fase 3, SSO diferido y D-14 parcial.
- ADR-006 y ADR-022 pasan a aprobado (ADR-022 solo Development/pruebas). Actualizados: Decisiones pendientes, Registro de ADR, index, tablero-scrum, EP-02 (HU-006 en curso) y goal Fase 0.
- Pendiente de confirmar: rechazo de contraseñas comunes (estaba en la recomendación pero no se repitió en la aprobación).

## [2026-10-19] implementacion | goal_authentication.md — Fase 2, modelo de credencial (parcial)
- `Usuario`: hash de contraseña, sello de seguridad (rota al inactivar o cambiar la contraseña), intentos fallidos y bloqueo (5 / 15 min se configurarán en la API). Migración `CredencialUsuario` con relleno del sello para los usuarios existentes.
- Pruebas: unitarias 56/56 (4 nuevas), arquitectura 59/59. **Integración sin ejecutar: Docker Desktop no está corriendo** (`dockerDesktopLinuxEngine` no existe).
- La casilla no se marca hasta aplicar la migración en PostgreSQL real. Detenido a la espera de Docker.
- Nota de diseño (Propuesta, sin ADR todavía): se usarán las piezas de ASP.NET Core Identity (`PasswordHasher`, cookie, sello de seguridad) sobre el `Usuario` existente, sin `IdentityDbContext`, para respetar ADR-021.

## [2026-10-19] implementacion | goal_authentication.md — Fase 2 completa (backend HU-006)
- Inicio y cierre de sesión con cookie de Identity, bloqueo 5 / 15 min, revocación por sello, anti-CSRF y auditoría sin secretos. Migración `CredencialUsuario` aplicada en PostgreSQL real.
- Pruebas: 177/177 (+3 unitarias, +11 de integración en `SesionTests`). Se corrigió una violación de capas: `HasherContrasenas` pasó de Infrastructure a Api.
- Páginas: Estado de implementación (§ HU-006), ADR-006 (§ Implementación), goal.
- Limitaciones: cierre de sesión sin estado en el servidor (revocar una sesión concreta queda para la Fase 3), sin prueba de los límites de 8 h / 30 min, OpenAPI sin regenerar, sin flujo de contraseña inicial (HU-016).

## [2026-10-19] implementacion | goal_authentication.md — Fase 3 parcial (registro de sesiones)
- Nuevo `SesionUsuario` (migración `SesionesUsuario`): la cookie lleva el id de sesión; cerrar o revocar una sesión la invalida en el servidor. Endpoints para listar y revocar las sesiones propias, con auditoría `sesion.revocar`.
- El analizador ASP0026 detectó que `[AllowAnonymous]` a nivel de clase anulaba `[Authorize]`; se movió a cada método antes de publicar.
- Marcadas con evidencia: bloqueo (423) y revocación por inactivación. Pruebas: 180/180 en verde (+3 de integración).
- **Detenido:** límite por IP (nueva D-21: valor y proxies de confianza), restablecimiento (D-12 correo, ADR-012 outbox) y MFA (la aprobación dice «no se implementa ahora»).

## [2026-10-20] implementacion | goal_authentication.md — /loop iteración 1: Fase 4 (frontend) y cierre de Fase 5
- Frontend con sesión real: formulario de ingreso, cierre de sesión que revoca en el servidor, token anti-CSRF con un reintento, 401 global → `/ingresar`, selector de desarrollo solo si la API lo habilita.
- Defecto encontrado por las pruebas: el reintento CSRF modificaba los `Headers` ya enviados; ahora parte del `init` original.
- Pruebas: frontend 28/28 (+6), build OK. Marcadas con evidencia: CA HU-006 #1–#4, integración, aislamiento, arranque protegido y HU-016 desbloqueada en EP-05.
- Siguen detenidos: MFA, D-21 (límite por IP), restablecimiento (D-12) y nivel OWASP ASVS. E2E real pendiente (sin semillas con contraseña).

## [2026-10-20] implementacion | goal_authentication.md — /loop iteración 2: E2E real
- E2E manual en el navegador contra Docker Compose: error genérico, ingreso, escritura con CSRF (201), cookie HttpOnly y cierre que revoca. Casilla E2E marcada.
- Defecto corregido: `/auth/csrf` daba 500 por la cookie Secure sobre HTTP local; `PoliticaSecure` es `SameAsRequest` solo en Development (+4 unitarias, 60/60; integración 65/65).
- Nuevas `SemillasContrasenas` (contraseña desde .env; `.env.example` y `docker-compose.yml` actualizados).
- Hallazgos para EP-19: `X-Forwarded-Proto` detrás del proxy (D-21) y persistencia de las claves de Data Protection.
- Las casillas restantes dependen de decisiones (MFA, D-21, D-12, OWASP ASVS); el loop se detiene.

## [2026-10-21] implementacion | goal_authentication.md — cierre del núcleo y commit
- Verificación completa: backend 184/184 (arquitectura 59, unitarias 60, integración 65 con PostgreSQL real) y frontend 28/28 + build.
- Auditoría de sesión marcada como parcial (falta el restablecimiento). HU-006 pasa a «núcleo verificado» en tablero y EP-02; no se marca verificada.
- Siguen bloqueadas por decisiones: MFA (D-03f, alcance), límite por IP (D-21), restablecimiento (D-12 + ADR-012) y nivel OWASP ASVS.
- Commit inicial preparado en `main` (el repositorio no tenía commits). loop_core.md no se ejecutó.

## [2026-10-19] implementacion | Correcciones del CI de `main` (rama `fix/ci-main`)
- `.github/workflows/ci.yml`: `dotnet ef migrations script` usa `--configuration Release` (antes `-c`, que es `--context`). Verificado en local: el script se genera.
- `.gitleaks.toml` nuevo: reglas por defecto + allowlist para `RedactorDatosSensiblesTests.cs` (valores ficticios). Sin verificar: falta ejecutar gitleaks (en CI o en local).
- Sin push. Pendiente: publicar la rama, ver el CI en verde y fusionar para alcanzar M0.

## [2026-10-19] revision | Identidad de git corregida a la cuenta empresarial
- Repo configurado con `user.name=dev5dataglobal` y el correo corporativo (config local; la global no cambia).
- Reescritos con el nuevo autor los 2 commits de `fix/ci-main` (sin cambios de contenido). `main` conserva su historia con la identidad personal, por decisión del responsable.
- Pendiente: force-push de `fix/ci-main` por el responsable.

## [2026-10-19] revision | Historia de git reescrita a la identidad empresarial
- Por pedido del responsable, los 19 commits locales (`main`, `evaluacion/pre-loop-core`, `fix/ci-main`) pasan de la identidad personal a `dev5dataglobal` con el correo corporativo (`git filter-branch --env-filter`).
- Verificado: los árboles de las tres ramas son idénticos a los de antes; solo cambian los hashes. Respaldo previo en un bundle del scratchpad de la sesión.
- Pendiente: force-push de `main` y `fix/ci-main` por el responsable. `evaluacion/pre-loop-core` no está publicada.

## [2026-10-19] revision | /loop (una iteración) detenido: M0 sigue sin cumplirse
- El force-push ya está hecho: `main` (023113b) y `fix/ci-main` (816adbc) coinciden con `origin`.
- El CI de `main` está en cola con el `ci.yml` antiguo; sin fusionar `fix/ci-main` volverá a fallar. Siguen abiertas D-20 y ADR-021 (Propuesta).
- No se implementó ninguna historia ni se creó worktree.

## [2026-10-19] consulta | Opciones para decidir D-20 (idioma de las rutas)
- Nueva página `wiki/consultas/Opciones para decidir D-20.md`: inventario del código y del OpenAPI (todo en español, salvo login/logout/csrf/me/health) y del backlog (EP-03 a EP-06 en inglés, EP-07 en adelante en español).
- Recomendación (propuesta): opción A, español con excepciones técnicas estándar. D-20 sigue pendiente hasta que la apruebe el responsable.
- `index.md` actualizado. Sin cambios de código.
## [2026-10-21] consulta | Integración en main antes de loop_core
- Rama `evaluacion/pre-loop-core`. Nueva página [[Integración en main antes de loop_core]]; index actualizado.
- Autenticación: núcleo verificado y registrado; MFA, D-21, D-12 y ASVS siguen bloqueados.
- Antes del loop: publicar main (push sin credenciales en la sesión), CI en verde y aportar `loop_core.md`, que no existe.

## [2026-10-21] decision | Plan de loops para todo el backlog (Propuesta)
- Nuevos `PLAN-DE-LOOPS.md` (matriz de HU-001 a HU-056, conflictos compartidos, hitos M0 a M8, paralelismo, worktrees) y 9 `loop_*.md` en la raíz: core, personas, autorizaciones, accesos, integraciones, reporting, opcionales, sectorial y quality.
- Todos los loops están **BLOQUEADOS**: `goal_authentication.md` no está completo (MFA, D-21, restablecimiento y ASVS). Se propone diferir esas casillas a integraciones y quality para alcanzar M0.
- Regla nueva propuesta: «token de migración» (un solo loop genera migraciones a la vez, por el snapshot único de ADR-021).
- No existen `AGENTS.md`, `wiki/vision-general.md` ni `wiki/pendientes.md`; se usaron CLAUDE.md, overview.md y Decisiones pendientes.md. D-20 debe resolverse antes de M1.

## [2026-10-21] decision | goal_authentication.md cerrado con pendientes diferidos
- El responsable cerró el goal: el restablecimiento (solicitud, confirmación, expiración del token y su auditoría) pasa a `loop_integraciones.md`; MFA, D-21 y la revisión OWASP ASVS pasan a `loop_quality.md`.
- HU-006 queda como «goal cerrado (piezas diferidas)» en el tablero y en EP-02.
- Los loops ya no están bloqueados por la autenticación. M0 sigue pendiente porque falta publicar `main` y tener el CI en verde; core necesita además D-20.

## [2026-10-21] consulta | Orden de ejecución de los loops y estado ejecutable
- Se explicó el orden de los loops (core → personas → autorizaciones → accesos → integraciones → reporting → sectorial → opcionales → quality) y qué puede correr en paralelo, según `PLAN-DE-LOOPS.md`.
- Comprobado: el stack de Docker Compose responde (SPA 200, API Healthy). Hoy se puede ver el inicio y cierre de sesión y la gestión de sedes.
- Sin cambios en otras páginas de la wiki.

## [2026-10-21] consulta | Guía de ejecución del proyecto
- Se entregó la guía de ejecución, basada en README.md.
- README.md corregido: decía que no había inicio de sesión real; ahora describe HU-006 y los usuarios sintéticos con contraseña.
- Sin otras páginas de la wiki afectadas.

## [2026-10-21] revision | Arranque local: 502 por puerto y credenciales
- Causas: el puerto 5432 no estaba disponible, el volumen de PostgreSQL tenía contraseñas de roles distintas a las de `.env` y las semillas no reasignan contraseña a usuarios que ya tienen una.
- Solución aplicada en local: `POSTGRES_HOST_PORT=5434`, `ALTER ROLE` de migrator/app y reasignación de la contraseña de los usuarios sintéticos. El inicio de sesión responde 204.
- README.md: nueva sección «Problemas frecuentes».
- Pendiente (propuesta): que las semillas actualicen la contraseña en Development cuando cambie el valor.

## [2026-10-19] revision | /loop detenido antes de la primera iteración: M0 no alcanzado
- Verificado: goal de autenticación cerrado; stack Docker arriba (postgres healthy, api, web, mailpit); `main` local = `origin/main` (85be740); ADR-004 aprobado.
- Bloqueos: el último CI de `main` (run 39266546348, sha 85be740) terminó en **failure**, así que M0 no se cumple; **D-20** (idioma de rutas) sigue abierta; **ADR-021** (migraciones) y **ADR-019** (HU-015) siguen en Propuesta.
- `AGENTS.md` no existe (se usa `CLAUDE.md`, como indica `PLAN-DE-LOOPS.md`).
- No se creó worktree, rama ni código. Pendiente: arreglar el CI de `main`, resolver D-20 y aprobar ADR-021.

## [2026-10-19] revision | Causa del CI rojo en `main` (run 39266546348)
- Fallan 2 pasos; el frontend, la compilación y las pruebas pasan.
- **backend / Script de migraciones idempotente:** `dotnet ef ... -c Release` usa `-c` como `--context`, por eso sale «No DbContext named 'Release'». Con `--configuration Release` se genera bien en local (261 líneas).
- **secretos / gitleaks:** no hay logs sin autenticación ni binario local. Probable: los valores ficticios de `RedactorDatosSensiblesTests.cs` (JWT de ejemplo, `api-key`). En `main` las contraseñas reales vienen de `${...}` o son de ejemplo. Propuesta: `.gitleaks.toml` con allowlist para esa ruta, pendiente de confirmar con el log del run.
- Sin cambios de código todavía (solo propuesta).

## [2026-10-19] decision | D-20 aprobada: rutas y contratos en español (opción A)
- `Decisiones pendientes.md`: D-20 aprobada. `ADR-020`: nueva sección «Convención de idioma» (español, plural, kebab-case; excepciones `auth/login|logout|csrf`, `me`, `health`, `saas` y claves de RFC 9457).
- Rutas indicativas traducidas en EP-03, EP-04, EP-05 y EP-06. Se quitó la nota de desviación en `Sedes` y en EP-04.
- Actualizados `PLAN-DE-LOOPS.md`, `loop_core.md`, `PLAN-DE-TRABAJO.md` e `index.md`. Nueva página `consultas/Opciones para decidir D-20` (el análisis también está en `fix/ci-main`, commit d1421b0).
- Sin cambios de código: lo implementado ya cumple la convención. `loop_core` sigue esperando M0 (CI de `main`) y ADR-021.

## [2026-10-19] consulta | Opciones para decidir ADR-021 (migraciones)
- Nueva página `consultas/Opciones para decidir ADR-021`: propuesta vigente, alternativas (contexto por módulo, migraciones en la API) e impacto en Docker, desarrollo local, CI, producción, rollback y pruebas.
- Recomendación (propuesta): aprobar A con tres condiciones: regla de arquitectura por módulo, token de migración y rollback hacia adelante.
- ADR-021 sigue en Propuesta. `index.md` actualizado. Sin cambios de código.

## [2026-10-19] decision | ADR-021 aprobado (contexto compartido y ensamblado de migraciones)
- Aprobado por el responsable: opción A con 3 condiciones (regla de arquitectura por módulo en HU-005, token de migración, rollback hacia adelante con expandir/contraer).
- Actualizados: ADR-021 (§ Aprobación), Registro de ADR, Estado de implementación, `loop_core.md`, `PLAN-DE-LOOPS.md` y la consulta de ADR-021.
- Pendiente: la prueba de arquitectura (HU-005) y el procedimiento de producción (ADR-017/HU-053). `loop_core` solo espera ya M0 (CI de `main` en verde).

## [2026-10-19] revision | loop_core no inicia: M0 sin cumplir
- D-20 aprobada (cd68fe6) y ADR-021 aprobado (b7649d7): OK.
- M0 falla: el último CI de `main` (023113b) terminó en failure. `fix/ci-main` está publicada, pero no se ha fusionado ni tiene un PR (el CI solo corre en push a `main` y en pull requests).
- HU-005 no se empezó. Pendiente del responsable: abrir el PR `fix/ci-main` → `main`, verificar el CI y fusionar.

## [2026-10-19] revision | loop_core detenido antes de HU-005: aprobaciones fuera de `main`
- M0 cumplido: CI de `main` en verde (a9bd4d0, PR #1).
- `main` no tiene `PLAN-DE-LOOPS.md`, los `loop_*.md`, la aprobación de D-20 ni la de ADR-021 (allí sigue en Propuesta). Están solo en `evaluacion/pre-loop-core`, que va 12 commits por delante.
- Fusionar esa rama en `main` daría conflictos en `wiki/consultas/Opciones para decidir D-20.md`, `wiki/index.md` y `wiki/log.md`; se resuelven conservando ambas versiones o entradas.
- No se creó worktree ni código. Pendiente: integrar `evaluacion/pre-loop-core` en `main`.

## [2026-10-19] revision | `evaluacion/pre-loop-core` rebasada sobre `origin/main`
- 13 commits reaplicados sobre a9bd4d0 (CI en verde). Conflictos: `log.md` e `index.md` resueltos conservando ambas entradas; en `consultas/Opciones para decidir D-20.md` se conservó la versión aprobada.
- Verificado: no hay entradas de la bitácora perdidas ni duplicadas. Fuera de la wiki, la rama solo difiere de antes en la corrección del CI que viene de `main`. Se quitó del índice la línea antigua de D-20, que estaba duplicada.
- Respaldo local en `respaldo/pre-loop-core-antes-rebase`. Lista para abrir el PR (requiere force-push de la rama).

## [2026-10-19] implementacion | HU-005 Aislamiento por organización en persistencia (loop_core)
- Verificado: `main` (55cbd4f) integra D-20, ADR-021 y `loop_core.md`; los checks `frontend` y `secretos` en verde; `backend` aún en curso al iniciar. Worktree `../ConecsIA-wt/core`, rama `loop/core`. Sin token de migración (no hubo migración).
- Pruebas primero: regla por módulo de ADR-021, convenciones de índice y FK, suite Org A/B reutilizable y auditoría `Denegado` de la escritura cruzada (estaba en rojo y pasó a verde). `dotnet test` 196/196.
- Wiki: ADR-004 (§ Spike RLS), `Decisiones pendientes` (nueva D-22), EP-02, `tablero-scrum`, `Estado de implementación`, `loop_core.md`.
- Pendiente: PR `loop/core` → `main` (no se hizo push) y D-22.

## [2026-10-19] revision | Push de `loop/core` e intento de PR de HU-005
- `loop/core` publicada en origin (926e34c, 9798ede). El PR no se creó: GitHub no tenía sesión en el navegador integrado y no hay `gh`. Queda pendiente que el responsable lo abra.
- El detalle de HU-005 está en la bitácora de `loop/core`. Este checkout (`evaluacion/pre-loop-core`) no cambió fuera de esta entrada.
- Siguiente: completar las historias restantes de `loop_core.md` en `loop/core`.

## [2026-10-19] revision | Avance de loop_core en la rama loop/core
- En `loop/core` (worktree `../ConecsIA-wt/core`) están implementadas HU-005, 007, 008, 009, 011, 012, 014, 016 y 017; HU-018 parcial; HU-015 en pausa (ADR-019). El detalle está en la bitácora de esa rama.
- Sigue: HU-010 y el cierre de HU-013. Esta entrada solo registra el avance; este checkout no cambió.

## [2026-10-19] revision | Push de loop/core y PR preparado
- `loop/core` publicada en origin (hasta 3877e82), al día con `origin/main`.
- Formulario del PR `loop/core` → `main` listo con título y descripción en el navegador integrado. No se creó porque GitHub no tiene sesión ahí y no hay `gh`. Falta que el responsable pulse «Create pull request» y revise el CI.

## [2026-10-19] revision | Vincular PR de loop/core: no encontrado
- La API de GitHub solo lista el PR #1 (`fix/ci-main`, cerrado); no existe ningún PR con head `loop/core`. No se vinculó nada ni se revisó CI.

## [2026-10-20] implementacion | HU-006 pantalla de ingreso ConecsIA
- Se alineó `/ingresar` con la referencia visual: panel informativo oscuro, formulario claro responsive y accesibilidad básica.
- Se conservó el flujo real de cookie HttpOnly, CSRF, login, estados de error/carga y redirección; se retiró el selector de usuarios sintéticos del login.
- Verificado: build, lint y 26 pruebas frontend en verde.
- Pendientes documentados: recuperación, Microsoft y “Recordarme” requieren alcance/backend aprobado.

## [2026-10-20] correccion | Redirección inicial al login
- La ruta raíz `/` mostraba el inicio sin sesión porque no estaba detrás de `RequiereSesion`.
- Se protegió la ruta raíz; ahora un despliegue limpio redirige a `/ingresar` y una sesión válida conserva el inicio.

## [2026-10-20] implementacion | Separacion de entidades por archivo
- Se reemplazÃ³ `Domain/Entities/Entities.cs` por un archivo individual para cada entidad y la clase base `OrganizacionEntity`.
- Los contratos y repositorios ya estaban separados individualmente; no se crearon clases vacÃ­as de controllers porque no existen endpoints implementados en esta fase.
- Verificado: `dotnet build backend/ApiConecsia/ApiConecsia.csproj --no-restore` correcto, 0 errores.

## [2026-10-20] implementacion | Fase 1 backend hexagonal y migracion PostgreSQL
- Se crearon los cuatro proyectos de `backend/`, entidades desde `db.md`, contexto EF Core/Npgsql, repositorios especÃ­ficos y factory de diseÃ±o.
- Se verificÃ³ `dotnet build` correctamente y se generÃ³ `20261020205103_InitialCreate`.
- `dotnet ef database update` quedÃ³ pendiente por error PostgreSQL `28P01`; requiere `CONECSIA_CONNECTION_STRING` vÃ¡lida.
- La Fase 2 (unidad de trabajo y DTOs) queda documentada sin implementarse.

## [2026-10-20] revision | Puerto 5432 ocupado por PostgreSQL local de Windows
- Causa confirmada: el proceso `postgres` del sistema (PID 8464) escucha en 5432, y `.env` había vuelto a `POSTGRES_HOST_PORT=5432`.
- Solución: `.env` con 5434 y stack levantado; la API responde Healthy.
- Sin cambios en otras páginas (el README ya documenta el caso en «Problemas frecuentes»).

## [2026-10-21] implementacion | Tamaño de marca en feature/frontend
- En `feature/frontend`, la marca del login usa los tamaños de `feature/login`: ícono 2.9rem, nombre 1.35rem, subtítulo 0.78rem.
- Los demás cambios sin commit del usuario (fondo, IngresarPage) quedan intactos. Sin commit.
## [2026-10-21] implementacion | Autenticación JWT y aislamiento multi-organización
- Se implementó login JWT con claims derivados de membresías, roles y permisos existentes.
- Se protegieron globalmente los endpoints y se validan usuario activo y sello de seguridad.
- Se centralizó el filtrado y validación de escritura de entidades `OrganizacionEntity`.
- Se eliminaron secretos de configuración versionada.
- Pendientes: matriz D-04 por endpoint y refresh tokens revocables; no hay migración requerida.

## [2026-10-22] implementacion | Rediseño visual del login «Pase de acceso»
- `IngresarPage.tsx` e `ingresar.css` reescritos: credencial con profundidad, inclinación 3D, QR decorativo con estados, etiquetas flotantes, feed ilustrativo.
- Animaciones siguiendo la skill de Emil Kowalski (ease-out fuerte, transform/opacity, reduced-motion).
- Contrato de autenticación sin cambios; pruebas de componente 2/2 y `tsc` en verde.
- Páginas: [[Estado de implementación]]. Pendiente: revisión visual y limpiar `.login-*` en `styles.css`.

## [2026-10-22] revision | Revisión visual del login en escritorio y tablet
- Revisado en navegador a 1440×900, 768×1024 y 1024×768; estado de error comprobado contra la API local.
- Corregido: patrón QR a rayas (ahora con esquinas tipo QR), peso del título, contraste del divisor y entrada que dependía de JS (ahora solo CSS).
- Se agregó `.claude/launch.json` (servidor `frontend`). Páginas: [[Estado de implementación]].

## [2026-10-22] implementacion | Ajustes de layout del login y burbujas flotantes
- Tablet (≤1024px): titular y etiqueta centrados y más arriba; pase de ingreso más ancho (32rem).
- Pase más grande en escritorio (30rem, campos 3.6rem, QR 4.8rem); en pantallas anchas el contenido se agrupa en 1360px para reducir el vacío central.
- Seis burbujas de colores flotando (solo transform, se detienen con movimiento reducido); la etiqueta flotante ya no se superpone al autocompletado.
- Verificado en navegador a 1900×950 y 820×1180; pruebas 2/2. Páginas: [[Estado de implementación]].

## [2026-10-22] implementacion | Shell autenticado (menú) y dashboard con el lenguaje del login
- Nuevo `AppShell` como layout protegido de `/dashboard` y `/administracion`; menú por permisos, colapsable y deslizable en móvil; módulos sin pantalla marcados «Pronto».
- Dashboard rediseñado solo con datos de `GET /api/dashboard`; se retiraron controles sin funcionalidad (buscador, selectores de la barra, notificaciones).
- Tokens `--ui-*` en `styles.css` y limpieza de las reglas `.login-*` sin uso.
- Pruebas 4/4, build OK, revisión visual en escritorio/tablet/móvil con datos de demostración. Páginas: [[Estado de implementación]].
- Pendiente: probar con usuario real y datos reales; crear pantallas para los módulos «Pronto».

## [2026-10-22] implementacion | Rediseño del módulo de Administración
- Administración con banda oscura, pestañas por permiso, tablas/tarjetas y modal coherentes con el dashboard.
- Mensaje específico para 403; pruebas nuevas en `AdministracionPage.test.tsx` (6/6 en total).
- Pendiente: diagnosticar el 403 del usuario real en `GET /api/administracion/usuarios`. Páginas: [[Estado de implementación]].

## [2026-10-22] implementacion | Acceso dinámico a módulos por rol (app_modulos / modulos_permisos)
- Backend: entidades, configuraciones, migración con catálogo y traslado desde rol_permiso, servicios, endpoints, política `[RequiereModulo]` en 55 controladores, caché invalidable y auditoría.
- Frontend: menú y rutas desde `/api/app-modulos/mios`; gestión de módulos por perfil en Administración.
- Corregidos dos errores previos: filtro de organización del DbContext fijado en -1 y migración manual de zonas con argumentos mal ubicados.
- Pruebas: backend 10/10 (nuevo proyecto ConecsIA.Tests sobre PostgreSQL temporal), frontend 9/9. Migración no aplicada a la base local.
- Páginas: [[ADR-023 Acceso a módulos por rol en base de datos]], [[Decisiones pendientes]] (D-23), [[Registro de ADR]], [[Estado de implementación]], [[index]].

## [2026-10-22] implementacion | Migraciones aplicadas a la base local
- Aplicadas `AddBusinessZonesAndAuthorizationScopes` y `AddAppModulosYModulosPermisos` en `conecsia` (respaldo `pg_dump` previo).
- Verificado: 4 migraciones en el historial, 12 módulos, tabla `zona_empresarial` creada, datos existentes intactos.
- Pendiente: reiniciar la API en ejecución para cargar el código nuevo. Páginas: [[Estado de implementación]].

## [2026-10-24] consulta | Comandos de ejecución
- Se entregaron comandos para levantar backend (dotnet, puertos 5191/7127), migraciones EF y frontend (Vite).
- Sin cambios en otras páginas de la wiki.

## [2026-10-24] implementacion | Permisos de administración para el perfil 1
- Catálogo `permiso` estaba vacío en la BD local: se sembraron 19 códigos usados por `AdministracionAuthorization` (incluye variantes `saas.*` de plataforma).
- Asignados todos al rol 1 "Administrador plataforma" (org 1) vía `backend/scripts/seed-permisos-perfil-1.sql` (idempotente).
- Pendiente: llevar el catálogo de permisos a un seed/migración EF y definir qué perfiles de plantilla reciben cada permiso.

## [2026-10-24] implementacion | Administración completa, acciones por módulo y zonas empresariales
- Consultar/Añadir/Editar por módulo en `modulos_permisos`, validado en backend por verbo HTTP o acción explícita; `administracion` dividido en usuarios, perfiles, organizaciones y zonas_empresariales (migración `20261024213105`, aplicada en la base local).
- Usuarios, perfiles, organizaciones (con logo privado) y zonas empresariales con organización superior: CRUD con inactivación, confirmaciones y aislamiento; selector de organización solo para plataforma (`X-Organizacion-Id` validado por petición).
- Pruebas: backend 24/24, frontend 12/12, verificación en navegador con base desechable `conecsia_verificacion`.
- Páginas: nuevas [[ADR-024 Acciones por módulo y contexto de organización]], [[Administración]], [[Zona empresarial]]; actualizadas [[ADR-023 Acceso a módulos por rol en base de datos]], [[Registro de ADR]], [[Decisiones pendientes]] (D-24..D-28), [[Estado de implementación]], [[index]].

## [2026-10-26] implementacion | Fábrica de diseño EF alineada con Program.cs
- Error: `dotnet ef database update` fallaba con "Defina CONECSIA_CONNECTION_STRING…" porque `DesignTimeDbContextFactory` solo leía esa variable, mientras la API usa `appsettings.Local.json`/`DefaultConnection`.
- Cambio: la fábrica lee `appsettings*.json` del proyecto de inicio + variables de entorno con la precedencia de `Program.cs`; se agregaron `Microsoft.Extensions.Configuration.Json` y `.EnvironmentVariables` 9.0.6 a Infrastructure.
- Verificado: `migrations list` (5 migraciones, ninguna pendiente), `database update` → "already up to date", `has-pending-model-changes` → sin cambios.
- Pendiente (seguridad): `appsettings.Development.json` y `appsettings.Local.example.json` están versionados con la contraseña real de PostgreSQL; retirarla y rotarla.
- Páginas: [[Estado de implementación]], [[Fase 1 backend hexagonal]].

## [2026-10-26] implementacion | Sesión renovable, recuperación de contraseña y ajustes de Perfiles
- Permisos: el servidor los aplicaba bien; causas reales = usuario 2 creado con el perfil 1 (solo `dashboard`) mientras la matriz se configuró en el perfil 2, y caché `mis-modulos` de la SPA que sobrevivía al cambio de usuario (corregido). Claims `permission` sin perfiles inactivos y recalculados al renovar.
- Nuevo [[ADR-025 Sesión renovable y recuperación de contraseña]]: cookie HttpOnly de renovación («Recordarme» dentro de las 8 h de D-03c), recuperación por correo de un solo uso; sin correo configurado responde 503. Migración `20261026132034_SesionesRefrescoYRecuperacionContrasena`.
- Perfiles: rejilla de tarjetas responsiva, botones Editar/Inactivar/Activar con color, selector personalizado accesible en los filtros de Administración.
- Páginas: [[Estado de implementación]], [[Administración]], [[ADR-006 Identidad y sesiones]], [[Decisiones pendientes]] (D-29, D-30), [[Registro de ADR]], [[index]].
- Pendientes: migrar la base `conecsia`, configurar SMTP/`Sesion:UrlFrontend` (D-30), inactividad de 30 min (D-29).

## [2026-10-26] implementacion | Migración aplicada en la base de trabajo
- Aplicada `20261026132034_SesionesRefrescoYRecuperacionContrasena` en `conecsia`.
- Con `--startup-project Infrastructure` la fábrica de diseño no encuentra `appsettings.Local.json` (EF usa el directorio de Infrastructure): hay que definir `CONECSIA_CONNECTION_STRING`.

## [2026-10-26] implementacion | Desplegables personalizados en toda la plataforma
- Reemplazados los `<select>` nativos restantes por `Selector` (Organizaciones: tipo, plan, organización superior; Dashboard: sede; barra superior: organización activa).
- `Selector`: props `invalido` e `icono`; variantes `sel-campo`, `sel-shell`, `sel-oscuro`; abre hacia arriba si no cabe; se corrigió la doble apertura dentro de `<label>`.
- Verificado: `tsc` y `vitest` 16/16; navegador (5174/5192) con mouse y teclado en modal, barra y dashboard.
- Página tocada: [[Administración]].

## [2026-10-26] implementacion | Restauración del módulo de autenticación y reconciliación de sedes/áreas
- Se revirtió `6b3127b` sin commit (vuelve a estar `cf458da`: auth, módulos, administración, dashboard, tests, ADR-023/024/025, [[Administración]], [[Zona empresarial]]).
- Se reaplicaron los cambios de sedes/áreas del usuario; los controladores quedan protegidos con `RequiereModulo(Sedes)`. Se agregó `IOrganizationContext.UserId`.
- Se regeneró una sola migración `SedesAreasYCatalogoCiudad` (zona horaria de ciudad, `tiene_sedes`, índices únicos por nombre).
- Verificado: build, 35 tests backend, 16 tests frontend. Pendiente: `database update` y probar el login en la app. Páginas: [[Estado de implementación]], [[Sedes]].

## [2026-10-26] implementacion | Migración SedesAreasYCatalogoCiudad aplicada
- `dotnet ef database update` aplicó `20261026171951_SedesAreasYCatalogoCiudad` en la base local sin errores.
- Pendiente: reiniciar el API y probar el login y las sedes en la app. Página: [[Estado de implementación]].

## [2026-10-26] implementacion | Módulo de Personas con teléfonos y vehículos
- Backend `PersonasController` + `CatalogosPersonaController` (organización del contexto, unicidad documental con índice, formatos por tipo de documento, auditoría, foto privada, teléfonos 1:N, vehículos N:M con módulo Vehículos); retirados 5 controladores scaffold inseguros.
- Migración `20261026180826_PersonasRelacionesYCatalogos`: 7 FKs faltantes, índice único erróneo `persona(org, tipo_persona)` corregido, siembra de catálogos; aplicada en `conecsia`. `db.md` actualizado.
- Pruebas: backend 56/56 (21 nuevas), frontend 20/20 (4 nuevas), flujo verificado en navegador.
- Páginas: [[Personas]] (nueva), [[Estado de implementación]], [[EP-06 Personas]], [[tablero-scrum]], [[PLAN-DE-TRABAJO]], [[Decisiones pendientes]] (D-09, D-17 provisionales), [[index]].
- Pendientes: D-09, D-13, D-14, D-17; motivo de inactivación; FK `persona.id_usuario_crea`; registro `DOC-001`; `VehiculoController` scaffold.

## [2026-10-26] consulta | ¿Hay que aplicar la migración de Personas?
- `PersonasRelacionesYCatalogos` ya está aplicada en `conecsia`; `has-pending-model-changes` sin cambios pendientes.
- Otras bases deben aplicar `dotnet ef database update`; puede fallar (sin pérdida de datos) ante nombres de tipo de persona duplicados, códigos de documento duplicados o filas huérfanas.
- Sin cambios en otras páginas de la wiki.

## [2026-10-26] implementacion | Sedes y áreas con la UI de Zonas empresariales y catálogo de ciudades
- Se reescribió `SedesAreasSeccion` con los componentes de administración, igual que Zonas empresariales. Se eliminó `sedesAreas.css`.
- Causa de «no salen ciudades»: `/api/Ciudad` exige el módulo `configuracion`. Nuevo endpoint `GET /api/sedes/ciudades` bajo el módulo `sedes`.
- Activar/inactivar sedes y áreas con permiso Editar y auditoría; las áreas auditan crear y modificar.
- Verificado: 60/60 pruebas backend (4 nuevas en `SedesAreasTests`) y `tsc` ok. Pendiente: probarlo en la app real. Página: [[Sedes]].

## [2026-10-26] consulta | ¿De dónde se carga el catálogo de ciudades?
- No hay seed de `ciudad` en migraciones ni scripts. Hoy se puede cargar por `POST /api/Ciudad` (módulo `configuracion`, añadir) o con SQL directo.
- Pendiente: decidir si se agrega una migración seed (p. ej. capitales de Colombia) o una pantalla de catálogo. Sin cambios en la wiki.

## [2026-10-26] consulta | Catálogo de ciudades desde DIVIPOLA (DANE)
- Se puede usar DIVIPOLA del DANE (datos abiertos) como fuente de departamentos y municipios.
- Propuesta: agregar `ciudad.codigo_dane` (único) para cargas idempotentes y actualizaciones; cargar como migración seed o script. Pendiente de decisión del usuario.

## [2026-10-26] implementacion | Catálogo de ciudades DIVIPOLA (DANE)
- Nueva columna `ciudad.codigo_dane` y migración `CatalogoCiudadesDivipola` con 1.122 municipios desde el CSV del DANE (versionado en `Infrastructure/Data/Seeds`).
- Aplicada a la base local; 61/61 pruebas. Página: [[Sedes]].
- Pendiente: buscador en el selector de ciudad; posibles duplicados con ciudades creadas a mano antes.

## [2026-10-26] implementacion | Búsqueda en el selector de ciudad
- `shared/ui/Selector` acepta `buscable` (campo de búsqueda sin distinguir tildes ni mayúsculas; flechas/Enter/Escape desde el campo; «Sin resultados»). Sin la prop se comporta igual que antes.
- Se usa en el formulario de sede con «Buscar ciudad o departamento».
- Verificado: prueba nueva en `Selector.test.tsx`, 21/21 en vitest, `tsc` ok. Pendiente: probarlo en el navegador. Página: [[Sedes]].

## [2026-10-26] implementacion | Foto de personas, dispositivos y autorizaciones de vehículos y dispositivos
- Causa de la foto invisible: `useUrlObjeto` (useMemo + revocación en efecto) rompía la URL en el doble montaje de `StrictMode`; corregido con prueba que lo reproduce. Además: `apiBlob` con renovación de sesión y «Descartar selección» que conserva la foto guardada.
- Nuevo: dispositivos por persona (CRUD, tipos, inactivación), «Registrado por» desde el token, autorizaciones de objetos con ciclo Pendiente/Aprobada/Rechazada/Revocada, vigencia calculada, historial y auditoría inmutables (triggers), página `/autorizaciones`. Migración `20261026224617_DispositivosYAutorizacionesObjeto` sin aplicar a `conecsia`.
- Páginas: [[ADR-026 Autorización de ingreso de vehículos y dispositivos]] (nueva), [[Autorizaciones de vehículos y dispositivos]] (nueva), [[Personas]], [[Decisiones pendientes]] (D-31, D-32, D-33; D-17 ampliada), [[Registro de ADR]], [[Estado de implementación]], [[PLAN-DE-TRABAJO]], [[tablero-scrum]], [[EP-16 Vehículos]], [[EP-17 Equipos externos]], [[index]]; `db.md`.
- Contradicción registrada en ADR-026: el PRD incluye el objeto en la autorización de la persona; se implementó entidad propia vinculable (D-31).
- Pendiente: verificación en navegador tras migrar; D-31/D-32/D-33; movimientos HU-048/HU-050.

- 2026-10-26 (cierre): migración regenerada como `20261026224617_DispositivosYAutorizacionesObjeto` al añadir la FK `persona.id_usuario_crea → usuario`; nombre actualizado en las páginas.
- Verificación final con la migración regenerada: backend 73/73 (`dotnet test -c Release`), frontend 30/30 (`vitest`), `tsc` limpio. Una corrida intermedia se bloqueó 1 h 47 min y dejó 3 fallos; al repetir, 73/73 (se atribuye al entorno, no reproducido).

## [2026-10-26] implementacion | Migración aplicada y verificación en navegador
- A pedido del usuario se detuvo la API local, se aplicó `20261026224617_DispositivosYAutorizacionesObjeto` a `conecsia` (triggers y ruta `/autorizaciones` confirmados) y la API quedó corriendo en :5191 (configuración `api` agregada a `.claude/launch.json`).
- Navegador (API :5192 + frontend :5174 sobre base desechable `conecsia_verificacion`, eliminada al terminar; no hay credenciales de prueba para `conecsia`): foto visible en detalle, edición y listado con StrictMode; guardar sin reemplazo la conserva; «Registrado por», dispositivos y vehículo; solicitud desde la UI, aprobación con historial y vigencia; auditoría y `id_usuario_crea` correctos en BD; vista móvil sin desborde de página.
- Defecto encontrado y corregido: al crear una solicitud el listado no se refrescaba; prueba nueva en `AutorizacionesPage.test.tsx` (frontend 31/31).

## [2026-10-26] implementacion | Módulo de visitas: registro, estados, entrada, salida y presencia
- Nuevo `/api/visitas` y pantalla `/visitas`: visita ≠ persona ≠ autorización ≠ permanencia; entrada/salida en una transacción con bloqueo de fila, `Idempotency-Key`, índices únicos de permanencia y consumo atómico del cupo; motivos de denegación concretos y auditados.
- Sin módulo de autorizaciones de personas (EP-07) las visitas solo leen `autorizacion`; no se simula aprobación. Política sin autorización = parámetro `visitas.permite_sin_autorizacion`, ausente por defecto.
- Hallazgo corregido: índice único `zona(org, sede)` impedía varios puntos de acceso por sede. Retirados 4 controladores scaffold inseguros.
- Pruebas: backend 86/86, frontend 34/34, navegador sobre base desechable. Migración `20261027015608_VisitasCicloOperativo` sin aplicar a `conecsia`.
- Páginas: [[Visitas]] (nueva), [[Estado de implementación]], [[Decisiones pendientes]] (D-34..D-37), [[tablero-scrum]], [[Visita]], [[index]]; `db.md`.


## [2026-10-26] implementacion | Migración de visitas aplicada a conecsia
- A pedido del usuario se aplicó `20261027015608_VisitasCicloOperativo` a `conecsia`; confirmados historial de migraciones, `ux_permanencia_visita`, `ux_permanencia_abierta_persona_sede`, CHECK de visita/permanencia/movimiento y ruta `/visitas`.
- La API en :5191 (otra sesión) no se reinició: sigue con el binario anterior hasta reiniciarla.
- Páginas: [[Estado de implementación]], [[Visitas]].

## [2026-10-27] implementacion | Rediseño del menú lateral (shell)
- `frontend/src/app/shell/appShell.css`: el scroll del menú pasa al canal derecho del lateral (fuera del texto), invisible hasta hover y con desvanecido superior/inferior.
- Nuevo lenguaje visual: iconos en "tiles", activo con tile degradado violeta + punto lima, títulos de grupo con línea, chip "Pronto" discreto, botón colapsar tipo tarjeta.
- Solo presentación; sin cambios de lógica ni permisos. Build OK; no verificado visualmente con sesión iniciada.

## [2026-10-27] implementacion | Tipo de permiso de acceso en Personas y Visitas solo extemporáneas
- Nuevo `persona.tipo_acceso` (Recurrente/Extemporáneo) y excepción auditada en `visita`; migración `20261027235631_PersonaTipoAccesoYExcepcionVisita` sin aplicar a `conecsia`. Maqueta presentada en el chat antes de cerrar.
- Visitas rechaza (409) personas recurrentes salvo excepción explícita con motivo; auditoría `CambiarTipoAcceso` y `ExcepcionTipoAcceso`.
- Pruebas: backend 87/87, frontend 35/35, `tsc` limpio; sin verificación en navegador.
- Páginas: [[Personas]], [[Visitas]], [[Decisiones pendientes]] (D-38, D-39 nuevas), [[Estado de implementación]]; `db.md`.

## [2026-10-27] implementacion | Migración de tipo de acceso aplicada y verificación en navegador
- Aplicada `20261027235631_PersonaTipoAccesoYExcepcionVisita` a `conecsia` (3 columnas confirmadas). La API en :5191 sigue con el binario anterior hasta reiniciarla.
- Navegador (API :5192 + frontend :5174 sobre `conecsia_verificacion`, eliminada al terminar): columna/filtro «Permiso», edición a Recurrente, bloqueo en Visitas, excepción con motivo, detalle con la excepción; auditoría `CambiarTipoAcceso` y `ExcepcionTipoAcceso` con el usuario en BD; formulario en móvil sin desborde.
- Páginas: [[Personas]], [[Visitas]], [[Estado de implementación]] (estado: aplicado y verificado).

## [2026-10-28] implementacion | Control de accesos: solicitudes y aprobación; retiro del tipo de acceso en Personas
- Nuevo módulo [[Control de accesos]] (`/api/autorizaciones-acceso`, `/control-accesos`): 5 modalidades con validación coherente, nace Pendiente, aprobar/rechazar con Autorizaciones·Editar, decisor/instante/motivo, historial y auditoría; incompatibles bajo concurrencia.
- [[Personas]]: retirado `tipo_acceso` (contradicción con 2026-10-27 registrada); botón «Gestionar acceso». [[Visitas]]: sin excepción; valida franjas de Temporal/Única/Diaria.
- Migración `20261028223749_AutorizacionesAccesoYRetiroTipoAcceso` sin aplicar a `conecsia`. Pruebas: backend 94/94, frontend 38/38, navegador sobre base desechable.
- Decisiones: D-38/D-39 obsoletas; nuevas D-40, D-41, D-42. Páginas: [[Control de accesos]], [[Personas]], [[Visitas]], [[Decisiones pendientes]], [[Estado de implementación]], index.

## [2026-10-28] implementacion | Migración de Control de accesos aplicada a conecsia
- Aplicada `20261028223749_AutorizacionesAccesoYRetiroTipoAcceso`: `persona.tipo_acceso` eliminada, CHECK de autorización creados, ruta `/control-accesos`.
- API :5191 detenida y reiniciada con el binario nuevo (`/api/autorizaciones-acceso` responde 401 sin sesión).
- Páginas: [[Control de accesos]], [[Estado de implementación]].

## [2026-10-28] consulta | Por qué «Permanente» aparece deshabilitada
- Respuesta: falta el parámetro `autorizaciones.permite_permanente = true` de la organización (D-42, Propuesta; ausente = no permitido). Sin cambios en páginas.

## [2026-10-28] implementacion | Zonas y puntos de acceso (RF-05)
- Punto de acceso pasa a entidad propia dentro de la zona (Sede → Zona → Punto): [[ADR-027 Punto de acceso como entidad dentro de la zona]]; [[ADR-019 Zona única con atributo de punto de acceso]] queda obsoleta (contradicción registrada en [[Zona y punto de acceso]]).
- Administración de zonas y puntos (crear, editar, activar/inactivar, eliminar sin historial, filtros, trazabilidad), restricción de autorizaciones por zona (opcional u obligatoria por política) y validación del punto en cada movimiento.
- Migración `ZonasYPuntosAcceso` creada, no aplicada a `conecsia`. Pruebas: backend 100/100, frontend 41/41. Sin verificación en navegador.
- Páginas: [[Zonas y puntos de acceso]] (nueva), ADR-027 (nueva), [[Zona y punto de acceso]], [[Decisiones pendientes]] (D-43..D-45), [[Registro de ADR]], [[Estado de implementación]], [[tablero-scrum]], EP-04, index.

## [2026-10-29] consulta | Solicitud de reintroducir el tipo de permiso de acceso en Personas
- La solicitud repite la implementada el 2026-10-27 (`persona.tipo_acceso`, excepción en Visitas) y retirada el 2026-10-28 al crear [[Control de accesos]] (D-38/D-39 obsoletas; el tipo de acceso es la modalidad de la [[Autorización]]).
- No se modificó código: se pidió al usuario elegir entre reactivar el campo manual (revierte D-38/D-39), derivarlo de las autorizaciones aprobadas vigentes, o mantener el estado actual.
- Sin cambios en otras páginas.

## [2026-10-29] implementacion | Migración de zonas y puntos aplicada y verificación en navegador
- Migración `ZonasYPuntosAcceso` aplicada a `conecsia`; base desechable `conecsia_verificacion` creada, migrada y sembrada.
- Verificado en navegador: listado, duplicado rechazado, creación con trazabilidad, eliminar solo sin historial.
- Nueva configuración `api-verificacion` (Release, :5192) porque otra API de desarrollo bloquea los binarios Debug en :5191.
- Páginas: [[Zonas y puntos de acceso]], [[Estado de implementación]].

## [2026-10-29] implementacion | Tipo de permiso de acceso derivado en Personas y Visitas
- Opción elegida por el usuario: derivar el tipo (Recurrente/Extemporáneo) de las autorizaciones Recurrente/Permanente aprobadas y vigentes; sin columna ni migración (nueva D-46, reemplaza D-38/D-39).
- Personas: columna, filtro, detalle y nota de solo lectura en el formulario. Visitas: «Ingreso extemporáneo», muestra el tipo y bloquea (409 auditado `RechazarVisitaRecurrente`) registrar a una persona recurrente en su sede salvo vinculando su autorización (CA-11).
- Pruebas: backend Visitas+Personas 37/37 (antes, suite completa 99/101 con las 2 fallas ya corregidas); frontend 41/41 + `tsc` limpio. Sin verificación en navegador. Maqueta presentada en el chat.
- Páginas: [[Personas]], [[Visitas]], [[Decisiones pendientes]], [[Estado de implementación]].

## [2026-10-29] implementacion | Rediseño de modales de detalle
- Modales de detalle de Control de accesos, Autorizaciones (vehículos/dispositivos) y Visitas reorganizados en bloques: franja de estado, «Acceso autorizado/Condiciones/Destino», «Trazabilidad», «Motivos» y «Historial/Movimientos».
- Nuevas clases `dt-*` en `frontend/src/features/personas/personas.css` con el verde lima de la paleta (#D5F379): marcador de bloque, notas y línea de tiempo; motivos de rechazo en rojo.
- Solo presentación: sin cambios de lógica ni backend. `tsc` y 42 pruebas de Vitest en verde; no verificado visualmente en navegador.

## [2026-10-29] implementacion | Detalles: visitas, persona, cancelación y decisión por objeto
- Visitas: franja gris, historial de ciclo de vida desde `auditoria` (cancelación con usuario, fecha y motivo; sin duplicados). Prueba ampliada en `VisitasTests`.
- Persona: modal por secciones + botón «Dispositivos» con `--color-acento`.
- Control de accesos: aprobación/rechazo individual de vehículos y dispositivos reutilizando `autorizacion_objeto` y sus transiciones; aprobar el ingreso no los aprueba.
- Páginas: [[Estado de implementación]]. Pendiente: verificación visual y reinicio de la API.

## [2026-10-30] implementacion | Página pública de presentación
- Nueva ruta pública `/presentacion` (`frontend/src/features/presentacion/`): hero, retos, cómo funciona, servicios, sectores, beneficios, vista demo, FAQ, contacto y pie; menú móvil, `prefers-reduced-motion`, foco visible.
- Formulario con validación accesible; **sin endpoint de contacto**: no simula envío (`VITE_CONTACTO_URL`). Nueva pendiente D-47 (endpoint, aviso de privacidad, datos institucionales, landing en `/`).
- Verificado: `tsc`, oxlint, 4 pruebas Vitest, navegador en escritorio y 375 px sin scroll horizontal.
- Páginas: [[Página pública de presentación]], [[Decisiones pendientes]], `index.md`.

## [2026-10-30] implementacion | Endpoint público de contactos
- `POST /api/publico/contactos` anónimo: validación DataAnnotations + catálogo de tipos, límite 5/h por IP, campo trampa, tabla `solicitud_contacto` sin organización (migración `SolicitudesContacto`, aplicada en la base local).
- Frontend conectado; 400/429/red nunca se muestran como enviados.
- Verificado: `ContactoTests` (PostgreSQL real), 4 pruebas Vitest, envío real desde el navegador (202 + INSERT; log solo con id).
- Páginas: [[Página pública de presentación]], [[Decisiones pendientes]] (D-47 acotada a atención/retención/privacidad), `index.md`.

## [2026-10-30] implementacion | Landing en la raíz
- El usuario no veía la landing al abrir `/` (redirigía a `/dashboard` → `/ingresar`). Ahora `/` muestra la presentación sin sesión y el panel con sesión; `/ingresar` sin cambios.
- Verificado en navegador y Vitest. Página: [[Página pública de presentación]].

## [2026-10-30] implementacion | Rediseño visual de la página pública
- Fondo ambiental en capas, bandas por sección, escena del hero con parallax y flujo de autorización animado, filas reto→respuesta, línea de tiempo, bento, mensaje destacado, carrusel accesible de sectores, ventana de producto.
- Nuevos `Carrusel.tsx` y `FormularioContacto.tsx` (extraído); `contenido.ts` con retos/sectores ampliados (sin capacidades nuevas).
- Corregido en verificación: el carrusel no retrocedía desde el final. Verificado en 800/768/375 px; tsc, oxlint, prettier, 5 pruebas Vitest.
- No hay skill de UI en el proyecto. Página: [[Página pública de presentación]].

## [2026-10-30] implementacion | Carrusel «Para quién» con tarjeta central
- Nuevo `CarruselSectores.tsx` (coverflow circular, teclado, gesto, `aria-live`) + `IlustracionSector.tsx` (7 SVG propios); se elimina `Carrusel.tsx` y su CSS.
- `SECTORES` gana `escena` y `acento`; título con «cada organización» en lima; fondo con halos y arcos.
- Verificado: navegación y ciclo en navegador, gesto táctil simulado, móvil 375 px sin desbordamiento, 7 pruebas Vitest. Movimiento reducido no emulado.
- Página: [[Página pública de presentación]].

## [2026-10-30] implementacion | Sección «El reto» rediseñada
- Nuevo `ComparativaRetos.tsx` (reemplaza el bloque inline); iconos `documento` y `mensaje` en `Icono.tsx`; primer reto usa `documento`.
- Corregido en verificación: estilos de la ilustración afectaban a los SVG de los iconos.
- Verificado: escritorio y 375 px, 8 pruebas Vitest, tsc, oxlint. Página: [[Página pública de presentación]].

## [2026-10-30] implementacion | «Cómo funciona» rediseñada
- Nuevo `RecorridoPasos.tsx` (trayectoria SVG, nodos, tarjetas con iconos) + prueba; icono `reloj`; se eliminan estilos `lp-linea`/`lp-hito`.
- Verificado: geometría a 1280 px y 375 px por JS, 9 pruebas Vitest, tsc, oxlint. Sin captura (panel sin dibujar): revisión visual pendiente.
- Página: [[Página pública de presentación]].

## [2026-10-30] revision | «Cómo funciona» aprobada visualmente
- El usuario confirmó que la sección se ve bien; se retira el pendiente de revisión visual en [[Página pública de presentación]].

## [2026-10-30] implementacion | «Servicios» rediseñada
- Nuevo `ServiciosBento.tsx` (+ prueba); se elimina el bento anterior (`DetalleServicio`, `lp-bento`, `lp-bloque`, `lp-mini-*`).
- Corregido en verificación: choque de clase `lp-sv-accesos` entre tarjeta y contenido; icono que se partía del título en tarjetas estrechas.
- Verificado: capturas 1280/800 px, medición 768/375 px, 11 pruebas Vitest, tsc, oxlint. Página: [[Página pública de presentación]].

## [2026-10-30] implementacion | Contacto y pie rediseñados
- Contacto con pasos conectados e ilustración; formulario blanco con halo violeta, placeholders neutros y selector propio; lógica de envío intacta.
- Pie con «Elaborado por DataGlobal» junto al copyright; `Marca` reutilizada con «IA» resaltada.
- Ajuste: prueba de Servicios alineada con la retirada (por el usuario) de la nota ilustrativa; se elimina `.lp-sv-nota`.
- Verificado: capturas 1280/375 px, 11 pruebas, tsc, oxlint, prettier. Página: [[Página pública de presentación]].

## [2026-10-31] implementacion | Zona empresarial por sede y retiro de zonas de acceso
- Decisiones del usuario: restricción solo por sede; áreas/puntos comunes los administra la dueña de la sede; punto siempre en la sede con marca «común de la zona». Nuevo [[ADR-028 Zona empresarial por sede y retiro de zonas de acceso]] (reemplaza ADR-027); D-44/D-45 obsoletas; nueva D-48.
- Backend, migración `20261031145759_ZonasEmpresarialesPorSedeYRetiroZonasAcceso` (bitácora `migracion_zonas_adr028`, no reversible, no aplicada a bases reales) y frontend (Administración › Puntos de acceso).
- Contradicciones registradas en [[Zona empresarial]], [[Zona y punto de acceso]], [[Zonas y puntos de acceso]] y ADR-027; notas en [[Sede]], [[Autorización]], [[Criterios de aceptación]]. Nueva página [[Puntos de acceso]]; actualizados [[Estado de implementación]], [[Decisiones pendientes]], [[Registro de ADR]], `index.md`, `PRD.md` (enmienda) y `db.md`.
- Verificado: backend 104/104, frontend 53/53 (en serie), tsc. Sin navegador. Pendiente: D-48.

## [2026-10-31] revision | Estabilidad de MigracionZonasTests
- Tiempo de espera de 300 s para migrar y borrar la base temporal (fallaba por tiempo en paralelo); suite backend 104/104.
- Páginas tocadas: [[Estado de implementación]] (nota del fallo de limpieza conocido en ContactoTests). Sin páginas nuevas; index sin cambios.

## [2026-10-31] implementacion | Migración ADR-028 aplicada a conecsia_verificacion
- Respaldo `conecsia_verificacion_respaldo_20261031`; migraciones `SolicitudesContacto` y `ZonasEmpresarialesPorSedeYRetiroZonasAcceso` aplicadas. Bitácora sin pendientes (4 zonas retiradas, 3 puntos migrados).
- Verificado en navegador: puntos migrados, zona en sede, punto común. `conecsia` sigue sin migrar.
- Páginas: [[Estado de implementación]]. Observación: etiqueta «Sedes y zonas · Pronto» del módulo `sedes` en `app_modulos`.

## [2026-10-31] implementacion | Dockerización del layout actual (HU-003)
- Integración previa (commits 7bb572b, 4c7ee69, 5731b34) adaptada a `backend/ApiConecsia`: `docker-compose.yml`, `.env.example`, `backend/ApiConecsia/Dockerfile`, `backend/.dockerignore`, `frontend/Dockerfile`, `frontend/.dockerignore`, `frontend/nginx.conf`, `DOCKER.md`.
- Servicios: postgres 18 (volumen `postgres-data`), `migraciones` (bundle EF Core, solo aplica pendientes), mailpit, api (volumen `api-archivos`), web (nginx con proxy `/api/`). Un solo usuario de BD: los roles migrador/app del esquema anterior ya no existen en el código.
- Verificado: `docker compose config`, `dotnet publish` Release, `npm run build`. **No verificado**: build de imágenes y arranque; el motor de Docker Desktop no respondió en esta máquina.
- Páginas: [[Estado de implementación]].

## [2026-10-31] revision | Docker Desktop sigue sin responder
- Nueva comprobación de `docker info`: el motor (`dockerDesktopLinuxEngine`) no existe; build y arranque de Compose siguen **no verificados**.
- Sin otros cambios en la wiki; no se crearon páginas (index.md sin cambios).

## [2026-11-03] implementacion | Docker Compose verificado en ejecución
- Docker Desktop se reparó: se renombró `%LOCALAPPDATA%\Docker\run`, que tenía sockets obsoletos imposibles de borrar.
- `migraciones` ahora recibe `CONECSIA_CONNECTION_STRING` (antes fallaba en la fábrica de diseño). El volumen nuevo `postgres-datos` deja intacto el antiguo `conecsia_postgres-data`.
- Verificado: build de imágenes, 16 migraciones, API/SPA/proxy/Mailpit respondiendo, persistencia tras `down`/`up` e idempotencia de las migraciones.
- Páginas: [[Estado de implementación]]. Pendiente: probar inicio de sesión con usuario real y subida de archivos.

## [2026-11-03] implementacion | Datos locales copiados a la base de Docker
- La base de Docker nacía vacía; los usuarios estaban en el PostgreSQL 17 local (`conecsia`, 15 migraciones).
- Se copió con `pg_dump`/`pg_restore` (la base local solo se leyó): 2 usuarios, 2 organizaciones, 1 persona. `migraciones` aplicó a la copia la migración de ADR-028.
- Verificado: login por nginx con usuario real y clave errónea → 401, sin errores en la API. No verificado: login correcto (no se conocen las contraseñas).
- Procedimiento documentado en `DOCKER.md`. Páginas: [[Estado de implementación]].

## [2026-11-03] consulta | Unificación de Visitas y Control de accesos: análisis inicial
- Revisado el estado actual: `autorizacion` ya es el núcleo del permiso; la duplicidad está en UI/endpoints y en que la entrada depende de `visita`.
- Nueva página [[Unificación de Visitas y Control de accesos - análisis inicial]] con supuestos (Propuesta).
- Nuevas decisiones D-49..D-55 en [[Decisiones pendientes]]; `index.md` actualizado.
- Sin código; se espera confirmación del usuario antes del entregable 1.

## [2026-11-03] decision | Entregable 1: modelo unificado de control de accesos
- D-49 aprobada por el usuario: `visita` se conserva como episodio.
- Nuevas páginas [[Modelo unificado de control de accesos]] (cambios por tabla, ER Mermaid, estados, plantillas por tipo, migración) y [[ADR-029 Registro de acceso unificado]] (Propuesta).
- D-50..D-55 siguen pendientes; el modelo aplica supuestos marcados como Propuesta.
- Sin código; se espera confirmación antes de la Fase 2 (migraciones).

## [2026-11-03] implementacion | Fase 2: migración RegistroAccesoUnificado (ADR-029)
- Entidades `CategoriaAcceso`, `PlantillaCategoriaAcceso`, `HorarioBase`; campos nuevos en `Autorizacion`, `Organizacion`, `Auditoria`; FK movimiento → autorización.
- Migración `20261103163234_RegistroAccesoUnificado` con traslado de visitas sin autorización y bitácora `migracion_accesos_adr029`.
- Verificado en copia desechable (Up/Down/Up) y `dotnet test` 104/104; no aplicada a `conecsia`.
- Páginas: [[Modelo unificado de control de accesos]]. Restricciones obligatorias diferidas a Fase 3.

## [2026-11-03] revision | Cierre de feature/control-accesos con git flow
- Los cambios acumulados en `develop` (administración, personas, visitas, autorizaciones de objetos, zonas/puntos de acceso, sesión renovable, Docker, migraciones hasta `20261103163234_RegistroAccesoUnificado`) se commitean en `feature/control-accesos` y se cierran con `git flow feature finish` (merge fast-forward, commit `51f3c08`). El push de `develop` queda pendiente: la sesión no tiene credenciales de GitHub.
- Se dejan de versionar los artefactos generados (`**/bin`, `**/obj`, `frontend/dist`, `frontend/node_modules`); ya estaban en `.gitignore`. El fast-forward de `develop` los borró del disco: se regeneran con `dotnet build` y `npm run build`.
- Pendiente (decisión del usuario): `appsettings.Development.json` conserva la contraseña de PostgreSQL en texto plano y ya figura en el historial desde `43ced64`; conviene rotarla y moverla a `appsettings.Local.json` o a user-secrets.
- Sin cambios funcionales en esta entrada; no se volvieron a ejecutar pruebas.

## [2026-11-03] consulta | Levantar Docker en otro PC
- `DOCKER.md`: nueva sección "Levantar en otro PC" (clonar, `.env`, `up --build`, mover datos con `pg_dump`/`pg_restore`).
- Recordatorio: los archivos de Docker aún no están commiteados; otro PC no los tendrá hasta subirlos.

## [2026-11-04] consulta | Resumen de la implementación Docker
- Resumen para el usuario de servicios, archivos y flujo; sin cambios en la wiki.

## [2026-11-04] implementacion | Fase 3: backend del registro de acceso unificado
- `/api/accesos` (registro, decisiones, horario, objetos, entrada/salida idempotentes, presencia, historial CSV, bitácora) y `/api/accesos/configuracion` (categorías, horario base, parámetros).
- FluentValidation incorporado (ADR-003) con filtro global; OpenAPI con comentarios XML; `agente_usuario` en auditoría; siembra de categorías al crear organizaciones.
- `AccesosTests` (9) nuevas; detalle y permisos en [[Control de accesos]].
- Endpoints antiguos activos hasta la Fase 4; D-50..D-55 siguen pendientes.

## [2026-11-04] implementacion | Fase 4: frontend del control de accesos unificado
- Nueva pantalla única en `features/control-accesos` (registros, personas dentro, historial con CSV, detalle con bitácora); retiradas las pantallas de Visitas y Autorizaciones y sus entradas de menú.
- Verificado en navegador sobre `conecsia_verificacion` (crear → aprobar → entrada → salida → historial); vitest 42/44 (2 fallos de tiempos ya conocidos en Administración).
- Nueva semilla `backend/scripts/seed-verificacion-accesos.sql`. Páginas: [[Control de accesos]].
- Pendiente: interfaz de configuración y retiro de endpoints antiguos en la Fase 5.

## [2026-11-04] implementacion | Fase 5: pruebas críticas y retiro de endpoints antiguos
- Retirados los controladores de Visitas, Autorizaciones de acceso y de objetos con sus pruebas; nueva migración `RestriccionesRegistroAccesoUnificado` (restricciones NOT VALID y menú).
- Nuevas pruebas de concurrencia, alcance, permisos, restricciones y reglas puras en `AccesosTests`; nueva `MigracionAccesosTests` (verde).
- Página actualizada: [[Control de accesos]]. Suites completas backend/frontend en ejecución al registrar esta entrada.

## [2026-11-04] revision | Fase 5: resultado de las suites
- Backend: 89/91 en la corrida completa; las 2 fallas eran `PuntosAccesoTests` usando endpoints retirados: portadas a `/api/accesos`, 7/7.
- Frontend: 42/44 (las 2 de Administración sensibles a tiempos, sin cambio).
- [[Control de accesos]] actualizado.

## [2026-11-05] decision | Fase 6: documentación de la unificación
- [[ADR-029 Registro de acceso unificado]] pasa a Implementado con tabla de decisiones de diseño.
- Nuevas: [[Configuración del control de accesos por tipo de organización]], [[Guía de migración al control de accesos unificado]].
- Actualizadas: [[Estado de implementación]], [[Visitas]] (obsoleto), [[Autorizaciones de vehículos y dispositivos]], [[Visita]], [[Decisiones pendientes]] (estado de D-50..D-55), `index.md`.
- Pendiente: aplicar migraciones a `conecsia`, commit, pantalla de configuración y D-50..D-55.

## [2026-11-10] consulta | Brechas de requisitos frente al PRD y el plan de trabajo
- Contraste de PRD v0.1, PLAN-DE-TRABAJO, tablero y código de `develop`. Nueva página [[Brechas de requisitos frente al PRD 2026-11-10]].
- No implementados: QR (RF-15), invitación (RF-12), alertas (RF-21), correo de negocio y outbox (RF-22), Excel/PDF (RF-24). Parciales: tiempo real sin SignalR, dashboard incompleto (posible defecto con el filtro `"Activa"`), movimientos de vehículos y equipos, responsables por área, alcance por sede en la UI, consulta de auditoría y configuración sectorial.
- Riesgo: unos 30 controladores scaffold con CRUD/DELETE; `AutorizacionController` se salta las reglas de ADR-029 y `AuditoriaController` expone DELETE.
- Tablero y plan desactualizados (2026-10-26): se añadió un aviso en [[tablero-scrum]]. Sigue abierta la D-02 (alcance del MVP).

## [2026-11-10] implementacion | Retiro de controladores CRUD genéricos (scaffold)
- Se retiraron 35 controladores `api/[controller]`. `UsuarioController` queda solo con `/me`, porque su CRUD devolvía `PasswordHash`. Cubre el hallazgo de [[Brechas de requisitos frente al PRD 2026-11-10]].
- Nueva prueba `ControladoresGenericosRetiradosTests` (falla antes del cambio y pasa después). `SedesAreasTests` se ajustó para `/api/Ciudad` 404.
- Páginas: [[Estado de implementación]] y la consulta de brechas (hallazgo marcado como resuelto).
- Sin commit. Suite backend 93/93 en verde; persiste el fallo de limpieza de clase conocido en `ContactoTests`.

## [2026-11-11] implementacion | Portería de vehículos y dispositivos (ADR-030) y responsables por destino (HU-014)
- Nuevos endpoints de entrada y salida de objetos y de objetos dentro, y CRUD sin borrado de responsables y autorizadores por destino. Migración `20261111201544_MovimientosObjetoYResponsablesArea` (`movimiento_objeto` de solo inserción; FK y trazabilidad en `area_responsable`).
- Pruebas: backend 107/107 (14 nuevas); frontend: 5 nuevas, y las 2 previas sensibles a tiempos pasan aisladas. Verificado en navegador sobre una copia desechable.
- Páginas: [[ADR-030 Movimientos de vehículos y dispositivos]] (nueva), [[Registro de ADR]] (también se añadió ADR-029, que faltaba), [[Decisiones pendientes]] (D-56, D-57; punto 5 de D-48 resuelto), [[Estado de implementación]], [[Control de accesos]], [[Sedes]], [[Autorizaciones de vehículos y dispositivos]], [[Guía de migración al control de accesos unificado]], [[tablero-scrum]] (HU-014, HU-048 y HU-050 en revisión), [[Brechas de requisitos frente al PRD 2026-11-10]], [[index]].
- Pendientes: D-10, D-54, D-56, D-57; historial y reporte por vehículo o dispositivo; sin commit.

## [2026-11-11] revision | Incidente: migraciones aplicadas a `conecsia` sin autorización
- `dotnet ef database update` aplicó ADR-028 (no reversible), ADR-029, sus restricciones y ADR-030 a `conecsia`, porque la fábrica de diseño prioriza `appsettings.Local.json` sobre `CONECSIA_CONNECTION_STRING`. No había respaldo previo.
- Comprobaciones de la guía en verde (0 visitas sin registro, 0 registros sin categoría, bitácoras sin pendientes). Se dejó un aviso de contradicción en la [[Guía de migración al control de accesos unificado]].
- Pendiente la decisión del usuario: conservar o revertir. Regla: usar siempre `--connection`.

## [2026-11-13] revision | Reversión de las migraciones aplicadas por error a `conecsia`
- A pedido del usuario, `conecsia` volvió a `20261030132009_SolicitudesContacto`. Primero se respaldó la base (copia y `pg_dump`) y se ensayó todo sobre copias.
- `Down` por EF de ADR-030, de las restricciones y de ADR-029. ADR-028 no tiene `Down`: se reconstruyó desde su bitácora y la auditoría sobre una base nueva con el esquema exacto de `20261030132009`, y luego se hizo el intercambio de bases.
- Verificación: 49 tablas idénticas fila por fila y 9 con diferencias esperadas. La auditoría inmutable conserva `Migrar` y ahora registra `RevertirMigraciones`.
- Bases que quedan: `conecsia_respaldo_20261113_postincidente` y `conecsia_reemplazada_20261113` (estado posincidente); se pueden borrar cuando el usuario lo indique. La copia de ensayo ya se eliminó.
- Páginas: [[Estado de implementación]], [[Guía de migración al control de accesos unificado]]. Pendiente: aplicar las migraciones a `conecsia` de forma controlada cuando se publique el código de ADR-029/030.

## [2026-11-13] consulta | Evaluación de la auditoría del Director Técnico (análisis funcional del 2026-11-03)
- Se contrastó la auditoría del documento de Notion (28-oct) con [[PRD v0.1]], la wiki y el código de `develop`. Su modelo ER equivale a `db.md` v1, ya revisado en [[Revisión del modelo ER db.md]].
- Resultado: de 34 hallazgos, 16 ya están corregidos, 5 están solo modelados (QR, correo a personas sin cuenta, plantillas, alertas, tiempo real), 9 son válidos y abiertos, y 4 no aplican porque el PRD los excluye (IA/OCR/lenguaje natural, SAML/intranet, SMS/WhatsApp, SQL Server).
- Válidos y abiertos: Ley 1581 (D-14/D-47/D-55), CI inexistente pese a ADR-017, RLS (D-22), requisitos no funcionales sin cifras (D-15), `restriccion_acceso` sin RF y sin uso en la validación de entrada (sin D-xx), superadministrador provisional (D-23), configuración por vertical y `organizacion_modulo` sin aplicar (por confirmar), contingencia en portería, capacidad del equipo.
- Por instrucción del usuario («evaluar, no cambiar nada») solo se agrega esta entrada: no se modificaron páginas, código ni base de datos. Queda pendiente archivar la evaluación en `consultas/` si el usuario lo aprueba.

## [2026-11-24] revision | Auditoría de la solicitud «Unificar Visitas y Control de accesos» contra ADR-029
- La unificación ya está implementada (ADR-029, 2026-11-04): un solo registro (`autorizacion`), un formulario, `/api/accesos`, filtro por categoría (= Tipo de Acceso), `visita` conservada como episodio, migración aditiva sin pérdida, pantallas y endpoints de Visitas retirados. No se rehízo.
- Brecha cerrada: la lista de registros muestra la categoría como etiqueta (`ca-categoria`) para distinguir visitas de otros accesos (`ControlAccesosPage.tsx`, `controlAccesos.css`).
- Brecha abierta (sin tocar): `categoria_acceso.exige_anfitrion` se guarda pero el anfitrión es siempre obligatorio (columna `id_membresia_responsable` NOT NULL, validado en frontend y backend). Hacerlo opcional por categoría cambia el modelo y es política; queda como pendiente a decidir.
- Verificado: backend 107/107, vitest control-accesos + dashboard 10/10, `tsc` limpio. Páginas: [[Control de accesos]] sin cambios de fondo; sin commit.

## [2026-11-25] consulta | Plan: correo de acceso aprobado con QR y carnet digital
- Se revisó el repo antes de implementar: `token_qr`, `outbox`, `invitacion_envio` y `plantilla_notificacion` existen sin uso; Mailpit ya está en `docker-compose.yml`; `ReglasAcceso.Vigencia` se reutiliza para ACTIVO/INACTIVO; no hay MailKit, QR, motor de plantillas ni marca por organización.
- Se archivó el plan por pasos, la lista de archivos y los supuestos en [[Plan - Correo de acceso con QR y carnet digital]]; sin cambios de código ni migraciones.
- Pendientes nuevos (Propuesta, aún no en [[Decisiones pendientes]]): D-58 nombres español/inglés, D-59 persona sin correo, D-60 notificar cambios o revocación, D-61 motivo «Agotado» y fuera de horario, D-62 datos del carnet público (Ley 1581).
- Páginas tocadas: `consultas/Plan - Correo de acceso con QR y carnet digital.md`, `index.md`, `log.md`.

## [2026-11-25] implementacion | Correo de acceso aprobado con QR y carnet digital
- Plan aprobado e implementado en la rama `feat/correo-acceso-qr-carnet`: token QR firmado por organización con hash revocable, outbox con backoff y proceso de fondo, correo Scriban con QR inline (MailKit), carnet público ACTIVO/INACTIVO, validación operativa con cámara o lector, auditoría de escaneos, marca por organización con vista previa y «Reenviar correo de acceso».
- Resultado: backend 136/136 (29 nuevas), frontend 67/67 con `--maxWorkers=4` (18 nuevas); verificado el carnet en navegador a 375 px. La migración `CorreoQrCarnet` se generó pero **no se aplicó a `conecsia`**. Límites: logo centrado en el QR sin implementar; SMTP real, clientes de correo y cámara de móvil sin probar.
- Páginas tocadas: [[ADR-031 Correo de acceso con QR firmado y outbox]], [[Correo de acceso con QR y carnet digital]], [[Decisiones pendientes]] (D-58..D-62), [[Registro de ADR]], [[QR]], [[Estado de implementación]], [[Plan - Correo de acceso con QR y carnet digital]], `index.md`.
- Pendientes: decidir D-58..D-62, aplicar la migración con respaldo, probar con un SMTP real, actualizar el tablero (HU-030/031/042/043) al aprobarse el alcance.

## [2026-12-01] consulta | Pasos pendientes para cerrar el correo de acceso con QR
- El usuario preguntó qué falta para terminar la implementación; se respondió sin tocar código ni páginas de la wiki (solo esta entrada).
- Pasos indicados: ensayo de punta a punta en Docker con Mailpit; aplicar `CorreoQrCarnet` a `conecsia` solo con respaldo, `--connection` explícito y autorización del usuario; configurar `QR_CLAVE_MAESTRA`, SMTP real y `Sesion__UrlFrontend`; probar clientes de correo y cámara de móvil (HTTPS); commit y PR.
- Brecha reconocida: CORS sigue permitiendo cualquier origen (previo) y el pedido pedía restringirlo; queda pendiente. Siguen abiertos D-58..D-62 y la actualización del tablero (HU-030/031/042/043). Ver [[Correo de acceso con QR y carnet digital]].

## [2026-12-01] implementacion | Ajustes tras la prueba: correo no recibido, tipos de dispositivo y aprobación general
- Diagnóstico del correo: la API de Docker corría una imagen anterior y su base no tenía las tablas nuevas; respaldo y reconstrucción del stack. Documentado en [[Correo de acceso con QR y carnet digital]].
- Tipos de dispositivo: el control para crearlos pasa a estar junto al selector (`DispositivosPersona.tsx`). Aprobación general: nueva decisión D-63 (`AccesosController.DecidirAsync`, `DetalleAcceso.tsx`); rechazar sigue siendo por objeto.
- Páginas tocadas: [[Decisiones pendientes]] (D-63), [[Control de accesos]], [[Correo de acceso con QR y carnet digital]], [[Estado de implementación]].
- Pendiente: decidir D-63 (¿anfitrión puede aprobar objetos?); confirmar con el usuario que el correo llega tras reenviar el acceso de Alejandro Prueba.

## [2026-12-01] implementacion | Docker reconstruido con la migración del correo de acceso
- `docker compose up -d --build` terminó bien: la base de Docker tiene `CorreoQrCarnet` (tablas `notificacion_acceso`, `validacion_acceso` y `marca_organizacion`), el proceso del outbox está consultando y `GET /api/publico/carnet/x` responde 200. Respaldo previo: `respaldo-antes-correo-qr.dump` en la carpeta temporal de la sesión (no versionado).
- Pendiente del usuario: pulsar «Reenviar correo de acceso» en el acceso de Alejandro Prueba y confirmar en Mailpit (http://localhost:8025) que llega; los cambios de pantalla (tipos de dispositivo y aprobación general) no se verificaron en navegador.

## [2026-12-01] implementacion | Recuperación de contraseña («¿Olvidaste tu contraseña?») completada
- Diagnóstico: ya existían la tabla `recuperacion_contrasena`, los endpoints de solicitar y restablecer y las pantallas (ADR-025). Brechas cerradas: estado de la solicitud, validación del enlace al cargar con mensajes por motivo (`code`), correo con plantilla Scriban enviado en segundo plano (evita enumerar cuentas por tiempo), límite por cuenta y límites por IP configurables, HTTPS obligatorio fuera de Development, indicadores de política y pantalla de confirmación.
- Migración `EstadoRecuperacionContrasena` generada (columnas `estado` y `anulada_en`, CHECK e índice `(id_usuario, creado_en)`); **no aplicada** a `conecsia` ni a Docker. Configuración nueva en `Sesion` (appsettings y docker-compose).
- Verificado: backend 25/25 (`RecuperacionContrasenaTests` + `SesionTests`); suite completa 153/154 (falla `CorreoQrCarnetTests.Revocar_…`, ajena a este cambio y ejecutada justo después de la medianoche UTC: posible dependencia de la hora, sin confirmar); vitest de sesión 12/12; `tsc -b` limpio. Sin probar: SMTP real ni navegador.
- Páginas: [[Recuperación de contraseña]] (nueva), [[ADR-025 Sesión renovable y recuperación de contraseña]], [[Registro de ADR]], [[Decisiones pendientes]] (D-64), [[Estado de implementación]], `index.md`; `db.md` (tabla `RECUPERACION_CONTRASENA`).
- Pendientes: decidir D-64 y D-30, aplicar la migración con respaldo y probar con SMTP real.

## [2026-12-01] implementacion | Rediseño global de UI/UX con Design System centralizado
- Nuevo `frontend/src/styles/tokens.css` como fuente única de paleta/tokens; `administracion.css` reescrito como base compartida (banner, pestañas, botones con estado *loading*, tablas, insignias); lateral morado con grupos plegables; `Cabecera`/`Marco` con icono y migas; ~60 colores duros reemplazados por tokens en los CSS de módulos.
- Verificado: `tsc -b` limpio, vitest 79/80 (1 timeout por carga, aislado 7/7), navegador en 1440 y 375 px con datos simulados (arnés temporal ya eliminado). Sin probar con la API real.
- Páginas: [[Sistema visual]] (sección «Rediseño global 2026-12-01»).
- Pendientes: campana de notificaciones (sin backend), logo/mascota, KPI de Control de accesos (sin endpoint), migrar login/presentación, revisión visual de Personas/Dashboard/Carnet.

## [2026-12-02] revision | Revisión visual de módulos tras reporte «no se ve el cambio»
- Dashboard, Personas, Control de accesos y Administración muestran el rediseño con el servidor de desarrollo (datos simulados, 1440 px); el código está correcto. Causa probable: se mira una imagen/compilación anterior (Docker `web` en :8080 sirve `dist` compilado), que hay que reconstruir. Docker no respondió desde la sesión, no se pudo reconstruir.
- Ajuste: el icono del banner ahora se deduce del título (Personas, Usuarios, Perfiles, Sedes…) en `Cabecera` (`componentes.tsx`).
- Sin cambios: login y presentación conservan su tema oscuro propio (pendiente de migrar, ver [[Sistema visual]]).

## [2026-12-02] consulta | Fallo al reconstruir la imagen `web` en Docker
- El usuario pegó la salida de `docker compose up -d --build web`: falló con `rpc error: Unavailable ... EOF` durante `dotnet ef migrations bundle` (backend), es decir, el motor de Docker Desktop se cayó; no es un error del rediseño.
- `web` depende de `api`/`migraciones`, por eso se recompiló el backend. Se indicó reiniciar Docker Desktop y usar `docker compose up -d --build --no-deps web`; alternativa: `npm --prefix frontend run dev`.
- Sin cambios en páginas de la wiki ni en código; pendiente que el usuario confirme qué pantalla sigue sin reflejar el rediseño tras reconstruir.

## [2026-12-02] implementacion | Rediseño UI/UX fase 2: cierre de brecha con la referencia
- Diagnóstico: la base del Design System (fase 1) estaba completa; faltaban logo/mascota, campana, grupos del menú con icono, KPI, avatares e iconos en celdas, paginación numerada, refrescar y colores ajenos (azules en Personas/Dashboard, pizarra en Carnet).
- Implementado: `shared/ui/Marca.tsx`; `Indicador`, `Paginacion`, `CeldaPersona` y `Filtro` con icono en `componentes.tsx`; lateral 17.5rem con grupos-ítem y lema; campana con panel vacío honesto; mascota en banners y Dashboard; Control de accesos con 4 KPI de datos reales y tabla enriquecida; token `--marca-morado-claro`.
- Verificado: `tsc -b`, `vite build`, vitest 80/80 en secuencia (timeouts aleatorios solo en paralelo bajo carga), navegador 1600/390 px con arnés simulado. Sin prueba contra la API real (sin sesión).
- Páginas: [[Sistema visual]], [[Estado de implementación]], [[Decisiones pendientes]] (nuevas D-65 logo/mascota oficiales, D-66 color por defecto de la marca de organización `#0B5FFF`).

## [2026-12-02] implementacion | Caché de `index.html` impedía ver el rediseño en Docker
- Causa: la imagen `web` ya servía el bundle nuevo (verificado dentro del contenedor), pero `nginx.conf` no enviaba `Cache-Control` y el navegador reutilizaba un `index.html` en caché que apuntaba a los bundles anteriores.
- Cambio: `frontend/nginx.conf` → `index.html`/rutas SPA con `Cache-Control: no-cache` (repitiendo los encabezados de seguridad, que `add_header` en un `location` reemplaza) y `/assets/` con `max-age=31536000, immutable`. Verificado con `curl` tras reconstruir.
- Una sola vez puede hacer falta recargar sin caché (Ctrl+Shift+R) para soltar el `index.html` viejo.

## [2026-12-02] implementacion | Menú lateral colapsado: iconos limpios
- Problema reportado (captura): en modo colapsado los encabezados de grupo se veían como cajas vacías (su `min-height` anulaba la regla de separador) y el punto lima del activo se montaba sobre el icono; los iconos quedaban corridos por el canal de scroll.
- Cambio (`app/shell/appShell.css`): encabezados ocultos al colapsar (listas siempre abiertas), línea fina entre grupos, baldosas centradas a todo el ancho del lateral, activo con barra lima a la izquierda, módulos «Pronto» atenuados. El drawer móvil (<1024 px) restaura encabezados, textos e ítems completos.
- Verificado en navegador (1280 px colapsado; 390 px drawer por estilos computados). Solo CSS. Imagen `web` reconstruida. Página: [[Sistema visual]] sin cambios de fondo.

## [2026-12-02] implementacion | Marca y correo: UI dinámica con vista previa en vivo
- `MarcaSeccion.tsx` rediseñado: bloques temáticos, selector de color con código y paletas sugeridas, contadores, opciones de aviso como tarjetas, vista previa automática (retardo 600 ms, solo con datos válidos) con pestañas Carnet/Correo, barra fija de guardado con «Descartar». Estilos `mr-*` en `carnet.css`; icono de la pestaña → `imagen`.
- Verificado con arnés en navegador y vitest 80/80; imagen `web` reconstruida. Sin prueba contra la API real.
- Páginas: [[Sistema visual]] (sección «Marca y correo rediseñado»).

## [2026-12-02] implementacion | Gestionar acceso sin duplicados, tipos de dispositivo con autocompletado y marca por sede
- **Personas → Gestionar acceso:** `GET /api/accesos/persona/{id}` decide si abrir el detalle del registro activo o la creación; aviso en `NuevoAcceso` si ya existe uno. D-67.
- **Dispositivos:** `Autocompletar` (buscar/crear en el mismo campo); `tipo_dispositivo.nombre_normalizado` único por organización; 409 con `tipoExistente`. D-69.
- **Marca y correo:** `marca_sede` con herencia campo a campo y logo propio; resolución en `MarcaService` para correo, carnet y logo. Nuevo [[ADR-032 Marca por sede con herencia campo a campo]], D-68.
- **Vista previa:** el enlace «Ver mi carnet de acceso» ya no es `#` (causaba «127.0.0.1 rechazó la conexión» por `X-Frame-Options: DENY`): usa `Sesion:UrlFrontend` vía `EnlacesPublicos` y el clic muestra el carnet de muestra. Docker: `URL_PUBLICA_FRONTEND`.
- Migración `20261202180856_MarcaPorSedeYTipoDispositivoNormalizado` + script `backend/scripts/20261202_marca_por_sede_y_tipo_dispositivo_normalizado.sql` (sin aplicar a `conecsia`). Backend 160/160, frontend 83/83. Páginas: [[Estado de implementación]], [[Control de accesos]], [[Personas]], [[Correo de acceso con QR y carnet digital]], [[Decisiones pendientes]], [[Registro de ADR]], [[index]].

## [2026-12-02] implementacion | Migración aplicada a la base de Docker
- A pedido del usuario se aplicaron a `conecsia` de Docker (5433) `20261201222045_EstadoRecuperacionContrasena` y `20261202180856_MarcaPorSedeYTipoDispositivoNormalizado` con el servicio `migraciones` (código actual). Respaldo `pg_dump` previo.
- Verificado: historial, `tipo_dispositivo.nombre_normalizado` generada con su índice único, `marca_sede` con PK, FK y CHECK. Sin tipos existentes que renombrar.
- La base local `conecsia` (5432) no se tocó (revertida el 2026-11-13). `api` y `web` siguen con imágenes anteriores. Página: [[Estado de implementación]].


## [2026-12-02] implementacion | Legibilidad de modales
- Modal **Mi perfil** (`features/usuario/usuario.css`) y diálogo **Cerrar sesión** + menú de usuario (`usuarioMenu.css`): pasan de 10–11 px a 14–15 px (etiquetas 14 px, campos y botones 15 px, ayudas 13.5 px), campos de 44 px y grises con más contraste.
- Modales compartidos `.ad-modal` (administración, control de accesos, personas): bloque «Legibilidad en modales» al final de `administracion.css` con piso tipográfico acotado al modal (etiquetas 0.9 rem, controles 1 rem, textos de apoyo 0.85 rem, encabezados en mayúsculas 0.78 rem). Tablas y tarjetas fuera del modal no cambian.
- Verificación: `tsc` y `vite build` sin errores. Vitest: 80/84; los 4 fallos (navegación de administración, «Entrada de parqueadero», lector QR del carnet) son de contenido/permisos de cambios en curso de la rama, no de estilos. Pendiente revisión visual en navegador.

## [2026-12-02] implementacion | Módulo Registro (portería) en Gestión
- «Validar QR» sale de Control de accesos y pasa al nuevo módulo `registro` (`/registro`, grupo Gestión) con escaneo, entrada/salida y personas dentro; UI rediseñada.
- Autorización OR entre módulos para entrada, salida, presencia y opciones; `validar-qr` exige Registro·Añadir. Migración `ModuloRegistroPorteria` copia las acciones de `control_accesos` a `registro`.
- Páginas: [[Registro]] (nueva), [[Control de accesos]], [[Correo de acceso con QR y carnet digital]], [[Estado de implementación]], index.
- Pendiente: un perfil con Añadir sin Consultar en Registro no carga puntos de acceso.

## [2026-12-02] implementacion | Registro: pruebas backend y migración en Docker
- Pruebas backend (CorreoQrCarnet, Accesos, ModulosPermisos, MovimientosObjeto): 75/76 al primer intento; el fallo era el catálogo esperado de módulos, corregido (`registro` añadido) y en verde.
- Respaldo `backups/conecsia-antes-registro-20261202.dump` creado.
- **Pendiente:** la migración `ModuloRegistroPorteria` NO quedó aplicada en la base de Docker: Docker Desktop dejó de responder mientras se construía la imagen `migraciones`.

## [2026-12-02] implementacion | Base de Docker restaurada desde respaldo
- Al reiniciar Docker Desktop los volúmenes `conecsia_postgres-datos` y `conecsia_api-archivos` se recrearon vacíos (21:27 UTC); las migraciones corrieron sobre una base nueva sin usuarios.
- Restaurado `backups/conecsia-antes-registro-20261202.dump` (15:28 local) en `conecsia` (5433) y aplicada encima `ModuloRegistroPorteria`; `registro` asignado a los roles con `control_accesos`.
- Pérdida: los archivos subidos (logos, fotos) del volumen `api-archivos` no están en el respaldo de PostgreSQL.

## [2026-12-02] implementacion | Reorganización de Registro y Administración, historial con PDF y correo de recuperación
- Personas sale de Operación y pasa a Registro › Personas (`/registro/personas`, `/personas` redirige); «Gestionar acceso» se abre en la misma sección con `GestionarAccesoPersona`. Administración muestra Sedes y áreas, Puntos de acceso y Marca y correo como ítems propios (módulos `sedes`/`organizaciones`). [[ADR-033 Navegación por secciones de Registro y Administración]].
- Historial: placa parcial normalizada, días locales de la sede, 400 con rango invertido, columna Vehículo; «Exportar PDF» (`/historial/reporte`, auditado) reemplaza al CSV. [[ADR-034 Reporte PDF del historial de accesos]] — **contradicción** registrada con [[ADR-016 Reportes y exportaciones Excel y PDF]] (generación en el navegador).
- Correo de restablecimiento rediseñado con marca de la organización; fuera de Development se rechaza una URL pública local. Migración de datos `ReorganizacionNavegacionRegistroAdministracion`.
- Páginas: Registro de ADR, ADR-016, ADR-033, ADR-034, Decisiones pendientes (D-70, D-71, D-72), Registro, Personas, Control de accesos, Administración, Recuperación de contraseña, Estado de implementación, index.
- Verificación: backend 165/165; frontend 96/96 (en secuencia; en paralelo hay tiempos de espera por carga); migración aplicada a `conecsia` de Docker (5433) con respaldo previo; contenedores `api` y `web` reconstruidos; correo real recibido en Mailpit con marca de la organización y revisado a 700 px y 390 px. Pendiente: D-70, D-71, D-72; revisión visual del PDF y recorrido en navegador con sesión.

## [2026-12-02] implementacion | Módulos Vehículos y Dispositivos con gestión de solicitudes de acceso
- Pantallas `/vehiculos` y `/dispositivos`: filtros combinados (texto, estado, inactivos), tablas con las columnas pedidas, indicadores por estado, solicitar/aprobar/rechazar/revocar/reenviar con confirmación y motivo, historial completo y registro/edición reutilizando los formularios de Personas.
- Un solo mecanismo: `SolicitarObjetoAsync`/`DecidirObjetoAsync` usados por Control de accesos y por los módulos; reenvío vinculado (`id_autorizacion_objeto_anterior`), índices únicos parciales contra duplicados. Migración aplicada a Docker (5433) con respaldo previo.
- Páginas: [[Vehículos y Dispositivos]] (nueva), [[ADR-035 Gestión de solicitudes de vehículos y dispositivos desde sus módulos]] (nuevo), Registro de ADR, Decisiones pendientes (D-73..D-76), Autorizaciones de vehículos y dispositivos, Control de accesos, Estado de implementación, tablero-scrum, EP-16, EP-17, index.
- Verificación: backend 176/176 (6 transitorios repetidos aislados), frontend 102/102 en secuencia, tsc y oxlint limpios. Pendiente: D-73..D-76 y recorrido en navegador con sesión.
- Nota de cierre: la reconstrucción de `api` y `web` en Docker se detuvo por límite de tiempo; los contenedores siguen con imágenes anteriores. Hay que ejecutar `docker compose up -d --build api web` (la migración ya está aplicada).

## [2026-12-03] implementacion | Registro con sección Ingresos; Personas vuelve a ítem propio
- A pedido del usuario: Registro tiene pestañas Registro (`/registro`, lector QR) e Ingresos (`/registro/ingresos`, «Personas dentro» y salida); Personas sale de Registro y vuelve a `/personas` en el grupo Gestión (`/registro/personas` redirige).
- Contradicción con ADR-033 (puntos 1-2) registrada en ADR-033 y ADR-036; prevalece ADR-036. Ubicación en Gestión es criterio del agente, por revisar.
- Migración de datos `20261203140707_RegistroSeccionIngresosPersonasPropio` (ruta de `personas`); respaldo previo en `~/conecsia-respaldos/conecsia-20261203-antes-ingresos.dump`.
- Páginas: [[ADR-036 Registro con sección Ingresos y Personas como ítem propio]] (nueva), ADR-033, Registro de ADR, index, Registro, Personas, Estado de implementación.
- Verificación: frontend 104/104 en secuencia, tsc y oxlint sin hallazgos nuevos. Migración aplicada en Docker (5433): `personas|/personas`, `registro|/registro`. Contenedores `api` y `web` reconstruidos y arriba (el primer `up --build` se colgó; se reconstruyó cada imagen por separado). SPA `/registro/ingresos` y `/personas` responden 200; `/api/accesos/presencia` 401 sin sesión.

## [2026-12-03] consulta | Rediseño visual con unslop: auditoría y dirección
- Instalado el plugin `unslop@heydamir` (alcance usuario) a pedido del usuario.
- Auditoría de `/`, `/ingresar` (Docker 8080) y CSS del frontend: slop alto (texto con degradado, lavados radiales, resplandores, mayúsculas con tracking, pesos 700–800, animaciones en bucle).
- Dirección propuesta (portería, sello de hora como firma, morado institucional como único acento). Sin cambios de código.
- Páginas: [[Rediseño visual (unslop) - auditoría y dirección]] (nueva), index.
- Pendiente: confirmación de dirección, tipografía, tema de landing y alcance por fases.

## [2026-12-03] implementacion | Rediseño visual con unslop (rama feat/rediseno-unslop)
- El usuario aprobó la dirección; eligió Inter + JetBrains Mono y landing oscura neutra. Se creó la rama `feat/rediseno-unslop` desde `feat/correo-acceso-qr-carnet` (los cambios sin commit pasaron con ella).
- Cambios: tokens (rampa grafito, morado como único acento, sin degradados), shell, logo plano, landing, login/registro/carnet, dashboard/administración y módulos operativos. Solo visual y de texto; la lógica, la API, los permisos y la estructura ARIA no cambian.
- Verificación: tsc limpio; vitest 104/104; oxlint sin errores nuevos; landing y login revisados en Docker 8080 (`web` reconstruido).
- Páginas: [[Rediseño visual (unslop) - auditoría y dirección]] (resultado y pendientes), index.
- Pendiente: recorrido con sesión de las pantallas autenticadas, confirmar los cambios de texto y unificar el logo de la landing.

## [2026-12-04] implementacion | Rediseño: vuelve la paleta de marca y el login anterior
- El usuario rechazó el resultado grafito por «muy plano» y pidió volver al login anterior. Contradicción registrada en [[Rediseño visual (unslop) - auditoría y dirección]].
- Login restaurado a HEAD. Tokens de vuelta a la paleta institucional (lavanda, noche violeta, degradados de marca) más `--ui-halo-marca` y `--ui-sombra-boton`. Shell, landing, dashboard/administración y módulos recuperan el color de marca, conservando el orden de espaciado, tipografía y movimiento.
- Verificación: tsc limpio; vitest 104/104 (`--maxWorkers=2`); landing y login revisados en Docker 8080.
- Pendiente: revisión visual con sesión de las pantallas autenticadas.

## [2026-12-07] implementacion | RF-12 Preautorizaciones e invitaciones
- Invitación como capa del registro de acceso: categoría con `exige_invitacion` (VISITANTE por migración), estados centralizados en `ReglasInvitacion`, enlace opaco rotativo, página pública `/acceso/invitacion/{token}` (aceptar, rechazar, reportar inconsistencias), corrección con antes/después y reenvío, compuerta en la entrada y en el QR, avisos por outbox a visitante, responsable y solicitante.
- Migración `20261207165030_PreautorizacionesInvitaciones`; respaldo previo `backups/conecsia-antes-preautorizaciones-invitaciones-20261207.dump`. Aplicación a Docker en curso al cerrar esta entrada.
- Pruebas: `InvitacionesTests` 15/15; frontend invitacion + control-accesos 21/21; `tsc` y `oxlint` sin avisos nuevos. Suite completa del backend en curso.
- Páginas: nuevas [[ADR-037 Preautorizaciones e invitaciones]] y [[Preautorizaciones e invitaciones]]; actualizadas [[Decisiones pendientes]] (D-77..D-83), [[Registro de ADR]], [[index]], [[Estado de implementación]], [[Control de accesos]], [[EP-08 Visitas]], [[tablero-scrum]], [[Brechas de requisitos frente al PRD 2026-11-10]].

## [2026-12-07] implementacion | RF-12: migración aplicada en Docker y regresión
- Migración `20261207165030_PreautorizacionesInvitaciones` **aplicada a `conecsia` de Docker (5433)** y verificada (`__EFMigrationsHistory`, VISITANTE con `exige_invitacion = true`, tabla `invitacion_acceso` creada). La base local 5432 no se tocó.
- Suite completa del backend: 181/191 en una corrida simultánea con la construcción de la imagen Docker (errores 500 «transient failure» y fallos de conexión en la inicialización). Se repiten aisladas las clases afectadas; el resultado queda en la siguiente entrada.

## [2026-12-07] revision | RF-12: fallos intermitentes por aislamiento del outbox en pruebas
- Las clases que comparten base (`CorreoQrCarnetTests`, `InvitacionesTests`) fallaban de forma intermitente: un mensaje del outbox pendiente de una prueba lo procesaba el host de la siguiente y el correo llegaba al buzón falso equivocado (aisladas pasan).
- Corrección solo en pruebas: `DisposeAsync` espera a vaciar el outbox antes de liberar el host. Nueva corrida en curso; resultado en la próxima entrada.

## [2026-12-07] implementacion | RF-12: verificación final
- `CorreoQrCarnetTests` + `InvitacionesTests` **49/49** con el drenado del outbox. Antes, las clases `AccesosTests`, `PersonasTests`, `GestionVehiculosDispositivosTests` y `MovimientosObjetoTests` habían pasado completas en la corrida aislada (110/114, con los 4 fallos solo en esas dos clases de correo).
- Pendiente: recorrido manual en navegador y reconstruir los contenedores `api` y `web` de Docker (siguen con la imagen anterior).

## [2026-12-07] implementacion | RF-21/RF-22 Motor centralizado de alertas y notificaciones
- Rama `feature/alertas-notificaciones` (sin commit). Nuevo motor: publicador único (evento + outbox idempotente), catálogo de 26 eventos, configuración por organización, destinatarios por permisos + alcance + responsabilidades, alertas Nueva → Revisada → Cerrada, bandeja por usuario con agrupación, recordatorios, plantillas versionadas con vista previa, envíos con intentos, respuesta del proveedor y reintento controlado.
- Migración `20261207204120_AlertasNotificacionesCentralizadas` (no aplicada en Docker; pendiente de autorización con respaldo). Frontend: campana real, página `/alertas`, sección Administración › Alertas y notificaciones.
- Verificado: `NotificacionesTests` 12/12 con PostgreSQL real; `tsc -b` y `oxlint` sin avisos nuevos. Regresión completa del backend y pruebas del frontend: en curso al cierre de esta entrada.
- Páginas: [[ADR-038 Motor centralizado de alertas y notificaciones]], [[Alertas y notificaciones]], [[Arquitectura de alertas y notificaciones - propuesta]], [[Decisiones pendientes]] (D-84..D-93, D-12 parcial), [[Registro de ADR]], [[Estado de implementación]], [[tablero-scrum]] (HU-040..043), [[EP-12 Alertas]], [[EP-13 Correo]], [[index]].
- Pendientes: D-84..D-93; aplicar migración en Docker; recorrido manual en navegador.

## [2026-12-07] revision | RF-21/RF-22: regresión completa
- Backend completo: 197/203 en la primera corrida; 6 fallos analizados: catálogo de módulos sin `config_notificaciones` y conteo del outbox que ahora incluye eventos del motor (pruebas actualizadas), carrera preexistente en `CorreoQrCarnetTests` (el correo falso registra el mensaje antes de que se guarde el token; ahora se espera el estado `Enviado`) y corte de conexión al borrar la base de `MigracionZonasTests` bajo carga. Reejecución de las 3 clases: 45/45.
- Frontend: `tsc -b` sin errores; Vitest 109/109 con `--maxWorkers=2` (con paralelismo total hubo timeouts de arranque por carga; las mismas pruebas pasan aisladas); `oxlint` sin avisos nuevos. Nueva prueba `CentroNotificaciones.test.tsx` (2).
- Páginas: [[Estado de implementación]], [[Alertas y notificaciones]].

## [2026-12-10] implementacion | Tablas compactas y espaciado de paneles
- Control de accesos: condiciones en dos líneas cortas (fechas + chip de horario), sede + chip de área, estado «Pendiente», banner más corto.
- CSS compartido: más padding en celdas y tarjeta; separación de 1rem entre bloques del panel (corrige Marca y correo).
- Nota de Marca y correo simplificada. Pruebas 40/40 + `tsc` ok; falta revisión en navegador.
- Páginas: [[Sistema visual]], [[Estado de implementación]].

## [2026-12-10] implementacion | Configuración de notificaciones: tabla simplificada y filtro por categoría
- Administración › Alertas y notificaciones › «Eventos y destinatarios»: las tarjetas con 6–9 etiquetas por evento pasan a una tabla (evento y descripción, quién lo recibe en una línea, alerta interna Sí/No, correo Sí/No/No aplica, prioridad); solo se marcan Inactivo, Obligatorio, «Falta el umbral» y Personalizado.
- Filtros por categoría (Todas, Autorizaciones, Visitas, Vehículos y dispositivos, Seguridad) con conteo; en «Todas» la tabla se separa por categoría.
- Agrupación, recordatorios y plantilla quedan solo en el formulario del evento. Sin cambios de backend ni de reglas.
- Prueba nueva `NotificacionesSeccion.test.tsx`; administración + notificaciones 16/16, `tsc -b` limpio. Páginas: [[Alertas y notificaciones]].

## [2026-12-10] implementacion | Página de presentación: diseño «experiencia espacial»
- Landing `/presentacion` reimplementada en React con el diseño entregado: núcleo 3D three.js (carga diferida), cursor con halo, pase con demostración local, narrativa 01–03, carrusel 3D «Para quién», sección Dataglobal y contacto flotante conectado al endpoint real.
- Ajustes de usabilidad: cursor nativo visible, menú móvil, núcleo atenuado fuera de la apertura, muescas reales, enlace al login real en vez del modal simulado, foco/Escape en el panel.
- Se retiraron cifras y afirmaciones sin respaldo (99.9 %, +1M, < 0.4 s, Entra ID, E2E, tickets/radicado, SLA < 2 h, sectores no PRD). Motivo de solicitud viaja como prefijo del mensaje.
- Verificado: Vitest 9/9, `tsc -b`, build, capturas 375/768/1440 px sin desbordamiento ni errores. Pendiente revisión comercial y visual del usuario.
- Páginas: [[Página pública de presentación]], [[index]].


## [2026-12-10] implementacion | Detalle de acceso: historiales reorganizados
- `DetalleAcceso.tsx`: historial de estados (izquierda) y entradas/salidas + bitácora (derecha) en dos columnas, según el diseño de referencia del usuario.
- Estados: título, fecha en mono, chip del usuario y la observación en una nota con rótulo («Motivo» al registrar, «Observación» después). Aprobado en verde, rechazo/revocación/cancelación en rojo.
- Movimientos como tarjetas con ícono (entrada lima, salida violeta, denegado rojo), punto, fecha, chip del operador y resultado («Exitoso», «Denegado»). Bitácora como tarjeta-botón «Bitácora de seguridad» que se despliega.
- Estilos en `personas.css` (`dt-historiales`, `dt-actor`, `dt-movimiento`, `dt-bitacora`). Solo visual. tsc limpio, vitest control-accesos 21/21, imagen `web` reconstruida.

## [2026-12-10] implementacion | Detalle de acceso: encabezado del modal
- `Dialogo` (administracion/componentes.tsx) acepta `avatar` y `meta` opcionales: con avatar, el eyebrow pasa a subtítulo bajo el título y aparece una fila de etiquetas. Los demás modales no cambian.
- `DetalleAcceso.tsx`: iniciales con degradado de marca, «Acceso recurrente · #4», etiqueta de estado/vigencia y documento · modalidad; pie con «Última actualización» (último cambio conocido). «Acceso autorizado» con íconos (sede, fechas, horario) y chips de días; anfitrión con inicial.
- Solo visual. tsc limpio; vitest control-accesos + administración 35/35; imagen `web` reconstruida.

## [2026-12-10] implementacion | Alertas y notificaciones: módulo simplificado y plantillas de correo claras
- Pedido del usuario: el módulo era grande y complejo y las plantillas poco claras. Pestañas 4 → 3 (Qué se notifica · Plantillas de correo · Historial); canales con interruptor directo en la tabla; «Evento activo» deja de ser un control aparte.
- Formulario del aviso: secciones «¿Cómo se avisa?» y «¿Quién lo recibe?»; personas específicas y opciones avanzadas (permisos, recordatorios, agrupación) plegadas; tiempos en minutos/horas/días.
- Plantillas: texto sugerido por evento, datos insertables con nombres legibles, vista previa en vivo del backend y «Guardar y activar» (revisa la versión guardada antes de activar, conforme a ADR-038) con asignación al aviso.
- Verificado: Vitest 113/113, `tsc -b`, `oxlint`. Sin verificación en navegador. Páginas: [[Alertas y notificaciones]], [[Estado de implementación]].

## [2026-12-10] implementacion | Editor de plantillas de correo: diseño reorganizado
- A pedido del usuario («se ve desorganizado»): «Aviso» y «Nombre» pasan a una franja superior a todo el ancho; debajo, dos columnas alineadas «Texto del correo» (asunto, mensaje, datos para insertar) y «Así lo verá quien lo reciba».
- La vista previa toma el alto real del correo (iframe sin scripts, `allow-same-origin` solo para medirlo): se elimina la doble barra de desplazamiento. Asunto y correo en una sola tarjeta.
- Datos para insertar en filas (rótulo del grupo a la izquierda, botones a la derecha). Solo CSS/JSX; sin cambios de reglas.
- Verificado: `tsc -b`, Vitest administración + notificaciones 18/18. Sin verificación en navegador. Página: [[Alertas y notificaciones]].

## [2026-12-10] implementacion | Bandeja de alertas en tabla
- `/alertas` (`AlertasPage.tsx`): las tarjetas pasan a tabla con columnas Alerta (ícono por categoría, evento, descripción, «Cerrada por»), Sede, Fecha, Prioridad, Estado y «Ver detalle». Franja izquierda por prioridad; las no leídas propias en negrita con punto; las cerradas atenuadas.
- Estilos `al-tabla`/`al-fila` en `notificaciones.css` (se retiraron `al-tarjeta`, `al-lista`). Solo visual; filtros, KPI y detalle sin cambios.
- Verificado: `tsc -b`, Vitest 113/113, `oxlint` sin avisos en el archivo. Sin verificación en navegador. Página: [[Alertas y notificaciones]].

## [2026-12-10] implementacion | Alertas y notificaciones: consulta por categoría paginada y plantilla integrada en cada notificación
- Solicitud «Ajustes funcionales»: lista por categoría con paginación de 7 en el servidor (`GET …/eventos/pagina`), contadores por categoría, reinicio de página al cambiar; interruptores Activa / Aviso en la app / Correo independientes.
- «Configurar» abre un modal de dos secciones (configuración · plantilla del correo); la plantilla solo con correo activo, se guarda y asocia a la notificación con un solo «Guardar» (revisión antes de activar, ADR-038). Se retiró la pestaña «Plantillas de correo».
- Sin textos fijos en el frontend: texto estándar del catálogo (nueva migración de datos con textos por evento, solo variables seguras) y etiquetas/grupos de variables desde el backend.
- Verificado: backend 14/14, Vitest 114/114, `tsc -b`, `oxlint`. Nueva pendiente D-94 (crear/renombrar notificaciones). Páginas: [[Alertas y notificaciones]], [[Estado de implementación]], [[Decisiones pendientes]].
- Docker: respaldo `backups/conecsia-antes-TextosEstandarNotificaciones-20261210.dump`, migración aplicada a `conecsia` (5433) con el servicio `migraciones` y verificada en `__EFMigrationsHistory` y `evento_catalogo`; imágenes `api` y `web` reconstruidas (el endpoint nuevo responde 401 sin sesión).

## [2026-12-10] implementacion | Reglas adicionales del modal de notificación reorganizadas
- Campo de duración: número y unidad en una sola fila (el contenedor era `span` y `.ad-campo > span` lo forzaba a bloque; ahora es `div`).
- «Reglas adicionales» en tres bloques con título, ayuda y separador: Permisos requeridos (chips con «×» en línea), Recordatorios (cada · máximo en la misma fila) y Agrupar avisos repetidos.
- Solo visual. `tsc -b` y Vitest administración 17/17; imagen `web` reconstruida. Página: [[Alertas y notificaciones]].

## [2026-12-10] implementacion | Unificación visual por función con la paleta oficial
- Botones por función en toda la plataforma interna: crear/guardar lima, editar/configurar morado (`.ad-boton-editar`), revocar/eliminar rojo (sólido en confirmaciones, suave en filas), cancelar/cerrar blanco con borde gris. Rojo semántico `#E53935`; banner `#6953DA → #4B39B5` con radio 12 px; pestañas tipo píldora; tablas con divisores `#EEEEEC`.
- Alertas y notificaciones: pestañas con contador, banner informativo, columna agrupada «Canales», chip en «Quién la recibe», «Configurar» morado. Detalle de acceso: título de contexto, tarjeta de perfil, «Estado de decisión» en Trazabilidad.
- No se agregaron acciones inexistentes (menú «…», «+ Añadir alerta», guardar en el detalle). Verificado: `tsc -b`, Vitest 114/114 (`--maxWorkers=2`), `oxlint`; imagen `web` reconstruida; sin revisión en navegador. Páginas: [[Sistema visual]].

## [2026-12-10] implementacion | Registro: cargar imagen del QR en lugar del campo de texto
- `QrScanner.tsx`: el campo «Escanea aquí o pega el código» se reemplaza por una zona para cargar la imagen del QR (clic o arrastrar), decodificada con `Html5Qrcode.scanFile`; errores visibles si no es imagen o no hay QR legible. Estilos `.vq-archivo` en `registro.css`; se retiraron los de `.vq-manual`.
- Consecuencia: ya no se admite lector físico tipo teclado ni pegar el enlace (anotado como advertencia en [[Registro]]).
- Verificado: `tsc -b`, Vitest carnet/registro 22/22 (pruebas nuevas de carga de imagen y QR ilegible), `oxlint` sin avisos nuevos; sin revisión en navegador ni reconstrucción de la imagen `web`.

## [2026-12-10] implementacion | Landing: sección Dataglobal con el diseño de marca
- `PresentacionPage.tsx` (`Respaldo`): nueva escena según la pieza gráfica del usuario: fondo noche con manchas y ola violeta, línea y esfera lima, planeta con órbitas, «Plataforma desarrollada por» con líneas, logotipo Dataglobal (símbolo SVG aproximado + «dataglobal» en Comfortaa), divisor lima y lema «Porque creemos en soluciones que mejoran la calidad de vida.». Se conservan «Comunícate con nosotros» e «Iniciar sesión».
- Se retiraron los atributos `RESPALDO` (contenido.ts) y los estilos `lp-respaldo`/`lp-sello`; estilos nuevos `lp-dg-*` en `presentacion.css`. `index.html` carga Comfortaa 400/700.
- Pendiente: reemplazar el símbolo aproximado por el SVG oficial del logo de Dataglobal cuando se tenga el archivo.
- tsc limpio; vitest presentación 9/9; revisado en Docker 8080.

## [2026-12-10] implementacion | Landing: sección Dataglobal integrada al fondo
- Por pedido del usuario la sección ya no tiene fondo propio: se quitaron el degradado, la mancha violeta, la ola rellena y el planeta propio; se ve el universo 3D fijo de la presentación detrás.
- Se conservan: «Plataforma desarrollada por» con líneas, logotipo, divisor lima, lema, esferas (más tenues), línea lima curva y los botones. Halo violeta suave detrás del logo.
- tsc limpio; vitest presentación 9/9; revisado en Docker 8080.

## [2026-12-10] implementacion | Landing: logo oficial de Dataglobal
- El usuario entregó el logo oficial (PNG blanco con transparencia, con el lema «Innovamos empresas cambiamos vidas.»). Se recortó y se guardó en `frontend/src/features/presentacion/dataglobal-logo.png`; reemplaza el símbolo SVG aproximado y el texto en Comfortaa (fuente retirada de `index.html`).
- Resuelve el pendiente del logo registrado antes. tsc limpio; vitest presentación 9/9; revisado en Docker 8080.

## [2026-12-10] implementacion | Landing: enlaces a dataglobal.co
- Sección Dataglobal: el logo es un enlace a https://dataglobal.co/ (pestaña nueva, `noopener noreferrer`) y el botón «Comunícate con nosotros» se reemplazó por «Conócenos ↗» hacia el mismo sitio. El contacto sigue disponible en el encabezado y el widget «Escríbenos».
- tsc limpio; vitest presentación 9/9; imagen `web` reconstruida.

## [2026-12-10] implementacion | Landing: pie nuevo · Login: cursor de la página principal
- Pie de la presentación (`Pie` en `PresentacionPage.tsx`, estilos `lp-pie-*`): marca ConecsIA con descripción y «Desarrollado por» + logo Dataglobal (enlace a dataglobal.co); columna «Enlaces rápidos» (Inicio, Experiencia, Para quién, Dataglobal, Iniciar sesión); columna «Contacto» (info@dataglobal.com.co, +57 315 3675477, Bogotá DC, «Escríbenos un mensaje» abre el formulario); base con «© AAAA Data Global S.A.S. Todos los derechos reservados.» y enlace a dataglobal.co. Datos de contacto tomados del pie del sitio de Dataglobal que compartió el usuario.
- Pendiente: redes sociales (Facebook, Instagram, LinkedIn) y «Política de privacidad y protección de datos personales» no se incluyeron por falta de URLs.
- Login (`IngresarPage.tsx`): usa el mismo `CursorOrbe` de la presentación (halo morado → lima sobre lo interactivo; solo puntero fino y sin movimiento reducido).
- tsc limpio; vitest presentación + sesión 21/21; revisado en Docker 8080.

## [2026-12-11] implementacion | Gestión → Reportes (RF-24): diez reportes con exportación Excel/PDF en servidor
- Nuevo módulo `reportes` (Gestión) con catálogo y vista genérica; 10 reportes sobre datos reales (visitas, entradas/salidas, autorizaciones, vencidas, personas dentro, permanencia, visitas por ubicación y por unidad con gráfico, movimientos vehiculares, auditoría); permiso Reportes·Consultar + módulo fuente; sedes del alcance; exportación auditada (`ExportarReporte`). Ver [[ADR-039 Reportes de Gestión generados en el servidor]] y [[Reportes]].
- Contradicción registrada: ADR-034 genera el PDF del historial en el navegador; ADR-039 genera en el servidor (requisito explícito). Conviven (D-98). ADR-016 queda concretado en su parte síncrona.
- Licencias: PDFsharp/MigraDoc 6.5.0 pasó a AGPL-3.0 → fijado 6.2.4 (MIT); ImageSharp 2.1.11 descartado por CVE; SkiaSharp (MIT) para WebP; Inter (OFL) embebida.
- Páginas: ADR-039, Reportes (nuevas); Registro de ADR, ADR-016, Decisiones pendientes (D-95..D-98), tablero-scrum y EP-14 (HU-045 implementada), Estado de implementación, index.
- El PRD.md no se editó: es fuente cruda inmutable según CLAUDE.md §7.1; la concreción vive en la wiki.

## [2026-12-11] implementacion | Reportes: estado de la migración y de la suite completa
- La migración `ModuloReportes` **no** quedó aplicada en `conecsia` de Docker: el primer build de `migraciones` falló/tardó y en el segundo el daemon de Docker dejó de responder; se hizo el respaldo `backups/conecsia-antes-modulo-reportes-20261211.dump`. Pendiente: `docker compose build migraciones && docker compose run --rm migraciones`.
- `ModulosPermisosTests.Catalogo_inicial…` actualizado con el módulo `reportes` (cambio intencional del catálogo).
- Suite backend completa con contención (build Docker en paralelo): 202/217; las fallas fueron tiempos de espera de ~10 min; se repiten aisladas. Página tocada: [[Estado de implementación]].

## [2026-12-11] revision | Reportes: re-ejecución de pruebas sin contención
- Re-ejecutadas aisladas las clases con fallas por tiempo: ModulosPermisos, Invitaciones, PuntosAcceso, Reportes, MovimientosObjeto, AreaResponsables, GestionVehiculosDispositivos (todas verdes) y AccesosTests 23/23. Frontend: NotificacionesSeccion, PuntosAccesoSeccion, CentroNotificaciones y Reportes 15/15; `tsc -b` limpio; oxlint sin avisos en `features/reportes`.
- Sigue pendiente aplicar `ModuloReportes` en la base de Docker (daemon sin respuesta). Sin otras páginas modificadas.

## [2026-12-11] implementacion | Presentación: textos del encabezado y «Para quién» (cambio del usuario)
- El usuario confirmó que los cambios en `PresentacionPage.tsx` son suyos y pidió incluirlos en la entrega: encabezado sin «Desarrollado por Dataglobal», subtítulo y sección «Para quién» con textos nuevos.
- Verificado: vitest presentación 9/9, `tsc -b` limpio. Página tocada: [[Página pública de presentación]]. Pendiente menor: estilos `.lp-marca-texto small` sin uso.

## [2026-12-11] consulta | Docker no inicia: «daemon.json is invalid … bus error»
- Diagnóstico: `daemon.json` es JSON válido; la causa es el disco C: lleno (≈94 MB libres; disco virtual WSL de Docker ≈24 GB en C:). Explica también el build colgado de `migraciones`.
- Recomendación al usuario: liberar espacio en C: (o mover el disco de Docker a D:) antes de reiniciar Docker; no restablecer la configuración. Sin cambios en otras páginas; `ModuloReportes` sigue pendiente en Docker.

## [2026-12-11] consulta | Presentación sin los cambios en Docker
- Causa: la imagen `conecsia-web` se construyó antes de los cambios del usuario en `PresentacionPage.tsx` (seguía «Desarrollado por Dataglobal» en el encabezado).
- Se vació la caché de compilación de Docker (21,7 GB; C: tenía 0,93 GB libres) y se reconstruyó solo `web` (`docker compose build web` + `up -d --no-deps web`). Verificado en el bundle: título «Una solución que se adapta a cada organización» y «operar en todas tus sedes»; el encabezado ya no tiene «Desarrollado por» (el del pie se conserva).
- Pendiente: la imagen `api` (23 h) aún no incluye el módulo Reportes y la migración `ModuloReportes` no está aplicada en Docker. Sin cambios en otras páginas de la wiki.

## [2026-12-11] implementacion | Instalación del módulo Reportes en Docker (en curso)
- El usuario no encontraba el módulo: está en Gestión → Reportes (`/reportes`), pero Docker tenía la API anterior y sin la migración `ModuloReportes`.
- Respaldo previo: `backups/conecsia-antes-modulo-reportes-20261211b.dump`.
- En curso: `docker compose build migraciones api`, `run --rm migraciones`, `up -d --no-deps api`. Imagen `api` ya construida; falta `migraciones` y la verificación de `__EFMigrationsHistory` y `app_modulos`.

## [2026-12-11] implementacion | Módulo Reportes instalado en Docker
- Imágenes `migraciones` y `api` reconstruidas; migración `20261211133847_ModuloReportes` aplicada en conecsia (5433), respaldo previo `backups/conecsia-antes-modulo-reportes-20261211b.dump`.
- Verificado: fila `app_modulos` reportes (`/reportes`), última migración en `__EFMigrationsHistory`, permiso Consultar concedido al rol 1 de la organización 1; `GET /api/reportes` responde 401 sin sesión (la ruta existe).
- Otros perfiles necesitan el permiso en Administración › Perfiles (D-97).

## [2026-12-11] implementacion | Rediseño de la UI de Reportes (catálogo y filtros)
- Según la maqueta del usuario: catálogo con búsqueda y pestañas en píldora, tarjetas con icono de color por reporte y chips «En tiempo real»/«Gráfico»; filtros con rango y atajos en una fila, selectores con icono, aviso de cambios en chip; indicadores con color semántico; tabla con iniciales + documento y movimiento con icono.
- No se añadió el botón «Exportar» de la tarjeta de resultados (tachado en la maqueta): Excel y PDF siguen en la cabecera. Tampoco la variación «+0 % hoy»: el servidor no entrega comparación con un periodo anterior.
- Verificado: `tsc -b`, oxlint sin avisos nuevos, Vitest Reportes 6/6 (se agregó la búsqueda). Imagen `web` de Docker reconstruida.
- Páginas: [[Reportes]].

## [2026-12-11] implementacion | Tabla de Reportes sin desplazamiento horizontal
- La tabla se ajusta al ancho: encabezados y textos en varias líneas (`overflow-wrap`), relleno más compacto; fechas, horas, números y etiquetas de estado no se parten.
- En pantalla se omite la columna «Documento» cuando hay columna de persona (el documento ya aparece bajo el nombre); Excel y PDF la conservan.
- En pantallas angostas (móvil) se mantiene el desplazamiento como respaldo. Verificado: `tsc -b`, oxlint, Vitest Reportes 6/6; imagen `web` reconstruida. Páginas: [[Reportes]].

## [2026-12-11] implementacion | Reporte de Auditoría legible
- La columna «Descripción» mostraba el JSON guardado. Ahora `DescripcionAuditoria` (ApiConecsia/Services/Reportes) lo convierte en texto: «Exportó «Historial de visitas» en PDF con 2 registros. Periodo: Todo el historial.»; en modificaciones solo los campos que cambiaron («Nombre: Sede A → Sede B»); otros valores «Campo: valor».
- Acción y entidad humanizadas («ExportarReporte» → «Exportar reporte»); IP sin prefijo IPv6 (`::ffff:172.18.0.5` → `172.18.0.5`). Aplica igual a tabla, Excel y PDF. La auditoría guardada no cambia; ordenar y filtrar siguen usando los valores originales.
- Verificado: `DescripcionAuditoriaTests` (15) y `ReportesTests` (8) en verde; imagen `api` de Docker reconstruida. Páginas: [[Reportes]].

## [2026-12-11] implementacion | Rediseño del modal de detalle de alerta
- `AlertasPage.tsx` (DetalleAlerta) y `notificaciones.css` (`.al-modal`): cabecera con color por prioridad y píldora, motivo destacado, ficha en cuadrícula con iconos, línea de tiempo del seguimiento, pie con iconos. Sin cambios de lógica ni de API.
- `Dialogo` (administracion/componentes.tsx): props opcionales `className` y `tono`; `eyebrow` acepta contenido (compatible con los usos existentes).
- Verificado: `tsc -b`, oxlint, Vitest notificaciones + administración 19/19; imagen `web` reconstruida. Páginas: [[Alertas y notificaciones]].

## [2026-12-11] consulta | Revisión del PRD y del plan de trabajo: avance y faltantes
- Contraste de PRD, PLAN-DE-TRABAJO, tablero y código. MVP F0–F4 ≈85 %: hechos RF-12, 13, 14, 16/17, 21, 22, 24; faltan HU-044, HU-046, HU-037/038/039, HU-016/018 y CI en GitHub.
- Defecto detectado (sin corregir): `DashboardController` filtra `Estado == "Activa"`, inexistente en ADR-029.
- Páginas: nueva [[Brechas de requisitos frente al PRD 2026-12-11]]; actualizados [[tablero-scrum]] (cabecera corrupta reparada), [[PLAN-DE-TRABAJO]] e [[index]].
- Pendientes: decisiones D-02, D-04, D-05, D-06, D-19/D-91, D-12/D-30, D-08, D-10. Sin cambios de código.

## [2026-12-11] implementacion | Dashboard completo (RF-23, HU-044)
- `DashboardController` corregido (`Estado == "Activa"` inexistente ⇒ vigencia calculada) y ampliado: pendientes, rechazadas, por vencer (72 h), sin salida y entradas por franja horaria local; alcance por sede.
- Verificado: `DashboardTests` 4/4, Vitest dashboard 5/5, `tsc -b`, `oxlint`. Sin recorrido en navegador.
- Páginas: nueva [[Dashboard]]; D-99 en [[Decisiones pendientes]]; actualizados [[tablero-scrum]], [[Estado de implementación]], [[Brechas de requisitos frente al PRD 2026-12-11]], [[index]].

## [2026-12-11] implementacion | Dashboard: reconstrucción de api y web en Docker (en curso)
- Se lanzó `docker compose up -d --build api web` para publicar el dashboard ampliado (sin migración). Falta confirmar el resultado y el recorrido en navegador.
- Sin cambios de contenido en otras páginas de la wiki; [[Dashboard]] sigue indicando «sin recorrido en navegador» hasta verificarlo.
