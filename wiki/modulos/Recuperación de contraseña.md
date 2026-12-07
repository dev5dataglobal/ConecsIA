---
tipo: modulo
estado: implementado
fuentes: [solicitud del usuario 2026-12-01, PRD v0.1]
relacionados: [ADR-006, ADR-025, D-29, D-30, D-64]
actualizado: 2026-12-02
tags: [conecsia, modulo, seguridad, autenticacion]
---

# Recuperación de contraseña

Flujo «¿Olvidaste tu contraseña?» del inicio de sesión. La base existía desde 2026-10-26 ([[ADR-025 Sesión renovable y recuperación de contraseña]]). El 2026-12-01 se completó según la especificación del usuario.

> [!note] Estado
> - **Implementado y verificado con pruebas automáticas** 2026-12-01: backend 25/25 en `RecuperacionContrasenaTests` + `SesionTests`, frontend 12/12 en `IngresarPage.test.tsx`.
> - **Sin probar:** el envío por un SMTP real y la visualización del correo en clientes reales.
> - **Migración** `EstadoRecuperacionContrasena`: generada, aplicada solo a las bases temporales de las pruebas. **No se aplicó** a `conecsia` ni a Docker.
> - Los límites y los textos son **Propuesta** del agente ([[Decisiones pendientes|D-64]]).

## Diagnóstico previo (2026-12-01)

| Aspecto | Ya existía | Brecha cerrada |
|---|---|---|
| Login y hash | `UserService` + `PasswordHasher<Usuario>` (ASP.NET Identity), `sello_seguridad`, bloqueo por intentos | Se reutilizan sin cambios. |
| Usuarios | `usuario.correo` / `correo_normalizado` (único). El nombre está en `persona` (vía `membresia_organizacion.id_persona`) | El saludo del correo usa el nombre de la persona vinculada, si existe. |
| Tabla | `recuperacion_contrasena` (hash, creación, expiración, `usado_en`) | Se agregan `estado` y `anulada_en`. Antes `usado_en` mezclaba «usado» con «anulado». |
| Endpoints | `POST /api/auth/recuperar-contrasena`, `POST /api/auth/restablecer-contrasena` | Nuevo `POST /api/auth/restablecer-contrasena/validar` y códigos de error por motivo. |
| Correo | `IEnviadorCorreo` → `SmtpEnviadorCorreo` (MailKit) y plantillas Scriban del correo de acceso | Plantilla propia (HTML + texto). El envío pasa a segundo plano. |
| Configuración | Secciones `Sesion` y `Correo` de appsettings / variables de entorno | Límites configurables. HTTPS obligatorio fuera de Development. |
| Límites | 5 solicitudes por IP cada 15 min | Límite por cuenta y política separada para validar y restablecer. |
| Pantallas | `/recuperar-contrasena` y `/restablecer-contrasena` dentro de `IngresarPage` | Validación del enlace al cargar, indicadores de política, confirmación y mensajes por motivo. |

> [!info] Diferencias con la solicitud
> La solicitud menciona WebForms y procedimientos almacenados. El proyecto usa ASP.NET Core Web API, EF Core sobre PostgreSQL ([[Registro de ADR|ADR-002, ADR-003]]) y React. Por eso se usó el acceso a datos establecido (EF Core en servicios del backend) y no hay SQL en la interfaz.
>
> El proyecto tampoco tiene una configuración key-value global. `parametro_organizacion` existe, pero es por organización, y la recuperación ocurre antes de conocer la organización. Por eso los parámetros van en `appsettings` y en variables de entorno.

## Flujo

1. **Login.** El enlace «¿Olvidaste tu contraseña?» lleva a `/recuperar-contrasena`.
2. **Solicitud.** El usuario ingresa el correo. El frontend y el backend validan el formato (`SolicitarRecuperacionDto`, regex `x@y.z`). El backend responde **202** con el mensaje genérico «Si el correo electrónico se encuentra registrado, recibirás instrucciones para restablecer tu contraseña.», exista o no la cuenta.
3. **Cuenta activa existente.** Si la cuenta no superó el límite por cuenta, en una transacción:
   - anula sus solicitudes pendientes (`estado = Anulada`);
   - crea un token de 256 bits con `RandomNumberGenerator` (`TokensSeguros`) y guarda solo su SHA-256;
   - fija la expiración en `Sesion:MinutosRecuperacion` (30);
   - audita la operación;
   - encola el correo en `ColaCorreoRecuperacion`.
4. **Envío.** `ProcesadorCorreoRecuperacion` (servicio de fondo) envía el correo con `IEnviadorCorreo`. Un fallo solo se registra en el log, con el id de usuario y el tipo de error.
5. **Enlace.** El correo lleva `{Sesion:UrlFrontend}/restablecer-contrasena#token=…`. El token va en el fragmento, que no llega al servidor, a los logs ni al `Referer`. La SPA lo retira de la barra de direcciones.
6. **Validación al cargar.** El formulario llama `POST /restablecer-contrasena/validar`, que no consume el token:
   - **204** si el enlace sirve;
   - **400** con `code` `ENLACE_RECUPERACION_INVALIDO`, `_VENCIDO`, `_UTILIZADO` o `_REEMPLAZADO`.
7. **Restablecimiento.** `POST /restablecer-contrasena` procesa en este orden:
   - confirmación igual (`CONTRASENAS_NO_COINCIDEN`);
   - nueva validación del enlace;
   - `PoliticaContrasena` (`CONTRASENA_NO_CUMPLE_POLITICA`);
   - consumo condicional `Pendiente → Utilizada` con `ExecuteUpdate`, que impide usar el enlace dos veces bajo concurrencia;
   - hash con el mismo `PasswordHasher`;
   - nuevo `sello_seguridad`, que invalida los JWT y las sesiones renovables;
   - revocación de `sesion_refresco`, desbloqueo de la cuenta, anulación de otros pendientes y auditoría.
8. **Confirmación.** Pantalla «Contraseña restablecida» con el botón «Volver al inicio de sesión».

## Base de datos

Migración `20261201222045_EstadoRecuperacionContrasena` (documentada en `db.md`):

- `estado varchar(20) NOT NULL DEFAULT 'Pendiente'` con `CHECK (estado IN ('Pendiente','Utilizada','Anulada'))`.
- `anulada_en timestamptz NULL`.
- Índice `(id_usuario, creado_en)`, que reemplaza al índice de `id_usuario`. Se usa para anular pendientes y para el límite por cuenta. Se mantiene el único `token_hash` y la FK a `usuario` (`Restrict`).
- Datos: las filas con `usado_en` quedan `Utilizada`, porque antes no se distinguía el uso de la anulación.
- **Vencido** no se persiste: es `Pendiente` con `expira_en <= now()`, igual que la vigencia de autorizaciones (ADR-009).
- No se duplican datos del usuario. La IP y la correlación quedan en `auditoria` (acciones `SolicitarRecuperacionContrasena` con resultado `Exitoso`/`Limitado` y `RestablecerContrasena`).

## Configuración (sección `Sesion`)

| Clave | Por defecto | Uso |
|---|---|---|
| `MinutosRecuperacion` | 30 | Vigencia del enlace |
| `UrlFrontend` | — | Base del enlace. **HTTPS obligatorio fuera de Development**; sin ella o sin `Correo` configurado → 503 |
| `MaximoSolicitudesRecuperacionPorUsuario` / `VentanaSolicitudesRecuperacionMinutos` | 3 / 60 | Límite por cuenta: responde igual, pero no crea un enlace ni envía correo |
| `LimiteRecuperacionPorIp` | 5 | Política `recuperacion` (solicitar) → 429 |
| `LimiteRestablecimientoPorIp` | 20 | Política `restablecimiento` (validar y restablecer) → 429 |
| `VentanaLimitePorIpMinutos` | 15 | Ventana de ambos límites por IP |

- El servicio de correo usa la sección `Correo`, con las credenciales en variables de entorno o secretos.
- En Docker se exponen `RECUPERACION_MINUTOS`, `RECUPERACION_MAXIMO_POR_USUARIO` y `RECUPERACION_LIMITE_POR_IP`.

## Seguridad

- **Enumeración por contenido.** Mismo 202 y mismo cuerpo exista o no la cuenta, esté o no limitada.
- **Enumeración por tiempo.** El correo se envía en segundo plano. Queda una diferencia menor por las escrituras en BD cuando la cuenta existe.
- **Tokens.** 256 bits de un CSPRNG, base64url y solo el hash en BD. Son de un solo uso, vencen, se anulan al pedir otro y al restablecer.
- **CSRF.** No aplica en la práctica: los endpoints no usan cookies y el cuerpo JSON fuerza el preflight CORS. El token viaja en el cuerpo, nunca en la URL de la API.
- **Manipulación.** El token se busca por hash. Un token alterado responde `INVALIDO`. No se acepta `idUsuario` del cliente.
- **Logs.** Nunca incluyen el token, la contraseña ni el correo. El correo no se guarda en el outbox de BD porque contiene el token en claro.

## Componentes

- **Backend:**
  - `Services/RecuperacionContrasenaService.cs` (reescrito);
  - `Services/ColaCorreoRecuperacion.cs` (nuevo: cola + `BackgroundService`);
  - `Plantillas/RecuperacionContrasena.{html,txt}.scriban` (nuevas);
  - `Controllers/AuthController.cs` (validar + códigos);
  - `Extensions/RateLimitingExtensions.cs` (políticas configurables);
  - `Helpers/SesionOptions.cs`;
  - `DTOs/RecuperacionContrasenaDto.cs`;
  - entidad y configuración `RecuperacionContrasena`.
- **Frontend:**
  - `features/sesion/IngresarPage.tsx`: formularios de solicitud y de restablecimiento, `EnlaceNoValido`, lista de requisitos y cabecera «Contraseña restablecida»;
  - `apiSesion.ts`: `validarEnlaceRecuperacion`;
  - `ingresar.css`: `.lg-reglas` y tono de éxito.
- **Pruebas:**
  - `ConecsIA.Tests/RecuperacionContrasenaTests.cs` (nuevo; las pruebas de recuperación salieron de `SesionTests`);
  - `IngresarPage.test.tsx`.

## Escenarios verificados

| Escenario | Prueba |
|---|---|
| Correo registrado (correo enviado, solo hash, 30 min, estado Pendiente) | `Correo_registrado_envia_correo_con_enlace_y_guarda_solo_el_hash` |
| Correo no registrado (misma respuesta, sin envío) | `Correo_no_registrado_responde_igual_y_no_envia_nada` |
| Formato inválido | `Correo_con_formato_invalido_responde_400` + vitest |
| Error en el servicio de correo | `Error_del_servicio_de_correo_no_se_revela_y_el_enlace_queda_creado` |
| Correo sin configurar / URL HTTP fuera de Development | `Sin_correo_configurado_…`, `Fuera_de_Development_exige_url_https` |
| Token válido, inexistente, manipulado, vencido, utilizado | `Restablecer_…`, `Token_inexistente_o_manipulado_…`, `Token_vencido_…` + vitest |
| Solicitudes consecutivas (reemplazo) | `Solicitudes_consecutivas_reemplazan_el_enlace_anterior` |
| Contraseñas distintas o que no cumplen la política (no consumen el enlace) | `Contrasenas_que_no_coinciden_o_no_cumplen_…` + vitest |
| Restablecimiento exitoso, cierre de sesiones, login con la nueva | `Restablecer_cambia_la_contrasena_una_sola_vez_y_cierra_las_sesiones` |
| Reutilizar el enlace tras el cambio | ídem (`ENLACE_RECUPERACION_UTILIZADO`) |
| Solicitudes masivas (IP → 429; cuenta → sin más correos) | `Solicitudes_masivas_desde_una_ip_reciben_429`, `Limite_por_cuenta_…` |
| Doble envío simultáneo | `Envios_simultaneos_del_mismo_enlace_solo_restablecen_una_vez` |
| Usuario inactivo | `Usuario_inactivo_no_puede_usar_el_enlace` |

## Limitaciones y pendientes

> [!todo] Pendiente
> - Aplicar la migración a `conecsia` y a Docker. Requiere respaldo y `--connection` explícito (ver la memoria del agente sobre `appsettings.Local`).
> - Probar con un SMTP real y con varios clientes de correo ([[Decisiones pendientes|D-30]]).
> - Cola en memoria: si la API se reinicia antes de enviar, el correo se pierde y el usuario debe pedir otro enlace. Con varias instancias, cada una envía lo suyo (sin duplicados).
> - El límite por IP es por instancia (memoria del proceso). Detrás de un proxy hay que configurar `ForwardedHeaders` para ver la IP real; hoy no está configurado.
> - Definir [[Decisiones pendientes|D-64]]: valores de los límites y si se envía un aviso de «tu contraseña cambió».

## Rediseño del correo (2026-12-02, Implementado)
- Plantilla `RecuperacionContrasena.html.scriban` nueva: tablas y estilos en línea (los clientes que eliminan `<style>` la muestran igual), ancho 600 px adaptable a móvil, botón «Restablecer contraseña» con VML para Outlook, encabezado con el color y el **logo** de la organización (imagen inline `cid:logo`, sin recursos externos), vigencia del enlace, aviso «¿No fuiste tú?», enlace alternativo y pie institucional (pie de la marca, contacto, cuenta destinataria). Texto plano equivalente.
- Marca: la general de la organización de la primera membresía activa del usuario (sin organización, ConecsIA). Asunto «Restablece tu contraseña · {organización}», remitente con el nombre de la marca ([[Decisiones pendientes|D-72]]).
- Sin cambios en el token: mismo mecanismo (hash, un solo uso, 30 min, anulación de pendientes, límites).
- Enlace: siempre `Sesion:UrlFrontend` (nunca el host de la petición). **Fuera de Development** la URL debe ser HTTPS y **no local** (`localhost`, `127.x`, `::1`, `0.0.0.0`); si no, la solicitud responde 503 y no se envía nada. En Docker local se usa `URL_PUBLICA_FRONTEND`.
- Pruebas: `RecuperacionContrasenaTests` 20/20 (asunto, remitente y contenido de marca; sin logo no hay `cid:logo`; `https://localhost` y `https://127.0.0.1` rechazados en Production).
