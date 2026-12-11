---
tipo: indice
estado: vigente
actualizado: 2026-12-07
tags: [conecsia]
---

# Índice de la wiki

Inicio: [[overview]] · Bitácora: [[log]]

## Conceptos
- [[Organización]] — cliente SaaS y frontera de aislamiento
- [[Sede]] — instalación física
- [[Área o destino]] — unidad receptora de la visita
- [[Zona y punto de acceso]] — **obsoleto 2026-10-31**: zonas de acceso retiradas; el punto pertenece a la sede (ADR-028)
- [[Persona]] — individuo por organización, ≠ usuario
- [[Usuarios, roles y permisos]] — perfiles y acceso efectivo
- [[Autorización]] — modalidades, vigencia, consumo
- [[Visita]] — episodio operativo
- [[Permanencia]] — intervalo entrada–salida
- [[Movimiento]] — eventos de entrada/salida, idempotencia
- [[QR]] — identificador sin datos sensibles
- [[Multi-tenancy y aislamiento]] — reglas de aislamiento
- [[Zona empresarial]] — organización superior que agrupa empresas; acceso compartido

## Requisitos
- [[Reglas de negocio]] — RN-01..RN-11 y su trazabilidad
- [[Criterios de aceptación]] — CA-01..CA-26
- [[Fases y MVP]] — secuencia propuesta (MVP = fases 0–4)

## Decisiones
- [[Decisiones pendientes]] — D-01..D-93
- [[Registro de ADR]] — ADR-001..ADR-020: 9 aprobados, 11 en Propuesta
- Aprobados 2026-10-17: ADR-001, 002, 003, 004, 005, 014, 017, 018, 020
- [[ADR-006 Identidad y sesiones]] — Aprobada 2026-10-19: opción A (ASP.NET Core Identity + cookie); cierra D-03
- [[ADR-021 DbContext compartido y ensamblado de migraciones]] — Propuesta, implementada de forma provisional en HU-001
- [[ADR-022 Autenticación de desarrollo provisional]] — Aprobada 2026-10-19, solo Development y pruebas
- [[ADR-023 Acceso a módulos por rol en base de datos]] — Implementado 2026-10-22: app_modulos, modulos_permisos y denegación por defecto
- [[ADR-024 Acciones por módulo y contexto de organización]] — Implementado 2026-10-24: Consultar/Añadir/Editar por módulo, selector de organización solo para plataforma
- [[ADR-027 Punto de acceso como entidad dentro de la zona]] — Obsoleta 2026-10-31 (reemplazada por ADR-028)
- [[ADR-028 Zona empresarial por sede y retiro de zonas de acceso]] — Implementado 2026-10-31: zona empresarial desde la sede, sin vínculo con organizaciones; puntos de acceso directos en la sede; migración con bitácora de pendientes
- [[ADR-026 Autorización de ingreso de vehículos y dispositivos]] — Implementado 2026-10-26: ciclo propio Pendiente/Aprobada/Rechazada/Revocada, separado de la autorización de la persona, historial inmutable
- [[ADR-029 Registro de acceso unificado]] — Implementado 2026-11-04: `autorizacion` como registro de acceso, `visita` como episodio; Visitas y Autorizaciones retirados como pantallas
- [[ADR-030 Movimientos de vehículos y dispositivos]] — Implementado 2026-11-11: `movimiento_objeto` único, solo inserción, vinculado al episodio; la salida de la persona no cierra sus objetos
- [[ADR-031 Correo de acceso con QR firmado y outbox]] — Implementado 2026-11-25: token HMAC por organización con hash revocable, outbox con backoff, carnet público y validación operativa; D-58..D-62
- [[ADR-032 Marca por sede con herencia campo a campo]] — Implementado 2026-12-02: configuración general + personalización por sede (solo lo que cambia), resuelta en el servidor para correo y carnet; D-68
- [[ADR-033 Navegación por secciones de Registro y Administración]] — Implementado 2026-12-02: Registro con secciones Registro y Personas; Administración con Sedes y áreas, Puntos de acceso y Marca y correo; D-70
- [[ADR-034 Reporte PDF del historial de accesos]] — Implementado 2026-12-02: filtros por placa parcial y días locales de la sede; PDF con marca, filtros y paginación (reemplaza CSV); D-71
- [[ADR-035 Gestión de solicitudes de vehículos y dispositivos desde sus módulos]] — Implementado 2026-12-02: módulos Vehículos y Dispositivos sobre el mismo núcleo que Control de accesos; reenvío vinculado; índices únicos contra duplicados; D-73..D-76
- [[ADR-036 Registro con sección Ingresos y Personas como ítem propio]] — Implementado 2026-12-03: Registro con secciones Registro e Ingresos (personas dentro); Personas vuelve a /personas en Gestión
- [[ADR-039 Reportes de Gestión generados en el servidor]] — Implementado 2026-12-11: 10 reportes RF-24, consulta única para tabla/Excel/PDF, permiso por módulo fuente y sedes, límites 50 000/5 000, ClosedXML + MigraDoc 6.2.4 (MIT), encabezado con marca y logo; D-95..D-98
- [[ADR-038 Motor centralizado de alertas y notificaciones]] — Implementado 2026-12-07: publicador único con outbox, catálogo de eventos, configuración por organización, destinatarios por permisos, alertas con ciclo, bandeja por usuario, plantillas versionadas, reintentos; D-84..D-93
- [[ADR-037 Preautorizaciones e invitaciones]] — Implementado 2026-12-07: invitación como capa del registro de acceso, estados centralizados, enlace opaco rotativo, QR solo con invitación aceptada
- [[ADR-025 Sesión renovable y recuperación de contraseña]] — Implementado 2026-10-26: cookie HttpOnly de renovación («Recordarme», 8 h) y restablecimiento por correo de un solo uso

## Backlog Scrum
- [[PLAN-DE-TRABAJO]] — fases F0–F7, DoR/DoD, ruta crítica, bloqueos y sprints propuestos
- [[tablero-scrum]] — estado de HU-001..HU-056
- [[EP-01 Fundamentos técnicos]] — F0 · HU-001..004
- [[EP-02 Tenancy, identidad y auditoría base]] — F0 · HU-005..008
- [[EP-03 Organizaciones y plano SaaS]] — F1 · HU-009..012
- [[EP-04 Estructura física]] — F1 · HU-013..015
- [[EP-05 Usuarios, roles y permisos]] — F1 · HU-016..018
- [[EP-06 Personas]] — F1 · HU-019..022
- [[EP-07 Autorizaciones]] — F2 · HU-023..027
- [[EP-08 Visitas]] — F2 · HU-028..029
- [[EP-09 QR]] — F2 · HU-030..031
- [[EP-10 Entradas y salidas]] — F3 · HU-032..036
- [[EP-11 Presencia e historial]] — F3 · HU-037..039
- [[EP-12 Alertas]] — F4 · HU-040..041
- [[EP-13 Correo]] — F4 · HU-042..043
- [[Dashboard]] — módulo: indicadores, reglas y alcance (RF-23, HU-044)
- [[EP-14 Dashboard y reportes]] — F4 · HU-044..045
- [[EP-15 Auditoría consultable]] — F4 · HU-046
- [[EP-16 Vehículos]] — F5 · HU-047..048
- [[EP-17 Equipos externos]] — F5 · HU-049..050
- [[EP-18 Adaptación sectorial]] — F6 · HU-051..052
- [[EP-19 Preparación productiva]] — F7 · HU-053..056

## Arquitectura
- [[Stack y arquitectura]] — confirmado vs propuesto
- [[Seguridad y auditoría]] — controles transversales
- [[Modelo unificado de control de accesos]] — Propuesta 2026-11-03: registro de acceso, categorías, horarios, ER
- [[Sistema visual]] — paleta oficial, tokens Tailwind y patrones del mockup de Figma

## Módulos
- [[Plataforma base]] — fundaciones técnicas F0 (HU-001 a HU-004)
- [[Sedes]] — primera vertical funcional: HU-013 con aislamiento, contexto por membresía y auditoría
- [[Administración]] — usuarios, perfiles (matriz de acciones), organizaciones (logo) y zonas empresariales
- [[Personas]] — registro por organización, catálogos, foto privada, teléfonos 1:N, vehículos N:M y dispositivos 1:N
- [[Autorizaciones de vehículos y dispositivos]] — dispositivos por persona y autorizaciones de ingreso de objetos con historial y auditoría inmutables
- [[Configuración del control de accesos por tipo de organización]] — categorías, plantillas, horario base y parámetros
- [[Puntos de acceso]] — puntos de acceso por sede (RF-05, ADR-028), marca común de la zona empresarial
- [[Zonas y puntos de acceso]] — **obsoleto 2026-10-31** (reemplazado por [[Puntos de acceso]])
- [[Visitas]] — registro de visitas, estados, entrada/salida idempotentes, permanencias y personas dentro
- [[Vehículos y Dispositivos]] — tablas con filtros y gestión de solicitudes (solicitar, aprobar, rechazar, revocar, reenviar) sincronizada con Control de accesos (2026-12-02)
- [[Registro]] — portería: escanear QR, registrar entrada/salida y personas dentro (2026-12-02)
- [[Control de accesos]] — registro unificado, entradas y salidas de personas, vehículos y dispositivos (2026-11-11)
- [[Alertas y notificaciones]] — RF-21/RF-22: motor centralizado, campana, bandeja `/alertas`, configuración de eventos y plantillas, historial de envíos (2026-12-07)
- [[Preautorizaciones e invitaciones]] — RF-12: invitación al visitante, página pública para aceptar/rechazar/reportar, corrección y reenvío, integración con entrada y QR (2026-12-07)
- [[Recuperación de contraseña]] — «¿Olvidaste tu contraseña?»: enlace de un solo uso con hash, validación al cargar, límites y correo en segundo plano (2026-12-01)
- [[Correo de acceso con QR y carnet digital]] — correo al aprobar con QR inline, carnet público ACTIVO/INACTIVO, validación en portería y marca por organización (2026-11-25)
- [[Reportes]] — Gestión → Reportes (RF-24, 2026-12-11): diez reportes con filtros en servidor, indicadores, gráficos y exportación Excel/PDF con encabezado corporativo
- [[Página pública de presentación]] — landing pública `/presentacion` (diseño «experiencia espacial» con núcleo 3D, 2026-12-10) con contacto flotante conectado a `POST /api/publico/contactos`

## Implementación
- [[Estado de implementación]] — qué existe realmente en el código
- [[Guía de migración al control de accesos unificado]] — migraciones ADR-029, verificación y procedimiento

## ImplementaciÃ³n reciente
- [[Fase 1 backend hexagonal]] â€” reorganizaciÃ³n .NET, modelo EF Core y evidencia de migraciÃ³n

## Fuentes
- [[PRD v0.1]] — PRD funcional y técnico (original en `fuentes/raw/`)

## Consultas
- [[Arquitectura de alertas y notificaciones - propuesta]] — revisión previa (correo, permisos, eventos, auditoría) y arquitectura presentada (2026-12-07)
- [[Brechas de requisitos frente al PRD 2026-12-11]] — revisión vigente: RF-01..RF-26 con lo construido hasta ADR-039, avance por fase y faltantes priorizados
- [[Brechas de requisitos frente al PRD 2026-11-10]] — estado RF-01..RF-26, CA del MVP sin evidencia, scaffolds riesgosos y orden sugerido
- [[Unificación de Visitas y Control de accesos - análisis inicial]] — estado actual, supuestos y D-49..D-55 (2026-11-03)
- [[Revisión del backlog v1]] — inconsistencias y bloqueos detectados al crear el backlog
- [[Revisión del modelo ER db.md]] — 35 adaptaciones propuestas al diagrama ER frente a PRD y ADR
- [[Opciones para decidir D-03]] — opciones de identidad y sesión (D-03a–f) con la recomendación del agente
- [[Opciones para decidir D-20]] — idioma de rutas y contratos; aprobada la opción A (español)
- [[Opciones para decidir ADR-021]] — DbContext compartido y migraciones: impacto en Docker, CI, producción, rollback y pruebas
- [[Integración en main antes de loop_core]] — qué integrar en main y decisiones previas al loop core
- [[Plan - Correo de acceso con QR y carnet digital]] — Propuesta 2026-11-25: outbox, token QR firmado, carnet público, validación operativa y marca por organización; D-58..D-62
- [[Rediseño visual (unslop) - auditoría y dirección]] — Implementado 2026-12-03, corregido 2026-12-04 (vuelve la paleta de marca y el login anterior): rediseño visual del frontend con unslop

