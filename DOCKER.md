# Ejecutar ConecsIA con Docker

Requisitos: Docker Desktop (o Docker Engine) con Docker Compose v2.

## Servicios

| Servicio | Qué es | URL / puerto en el host | Notas |
|---|---|---|---|
| `postgres` | PostgreSQL 18 | `127.0.0.1:${POSTGRES_HOST_PORT}` (5433 por defecto) | Datos en el volumen `postgres-datos` |
| `migraciones` | Aplica las migraciones EF Core pendientes y termina | — | Nunca borra datos; la API espera a que termine bien |
| `mailpit` | Captura local de correo | http://localhost:8025 (SMTP 1025) | Los correos de la API llegan aquí |
| `api` | API ASP.NET Core (.NET 10) | http://localhost:${API_HOST_PORT} (5080) · Swagger en `/swagger` | Archivos subidos en el volumen `api-archivos` |
| `web` | SPA React servida por nginx | http://localhost:${WEB_HOST_PORT} (8080) | nginx reenvía `/api/` a `api:8080` |

Los servicios hablan entre sí por la red interna de Compose usando el nombre del servicio
(`postgres`, `api`, `mailpit`). El navegador solo usa `web`; la SPA llama a `/api` en el mismo origen
y nginx la reenvía a la API. Los puertos solo se publican en `127.0.0.1`.

## Variables (`.env`)

Copia `.env.example` a `.env` y cambia los valores. `.env` no se versiona.

| Variable | Uso | Ejemplo |
|---|---|---|
| `POSTGRES_DB` / `POSTGRES_USER` | Base y usuario del contenedor | `conecsia` |
| `POSTGRES_PASSWORD` | Contraseña de PostgreSQL (obligatoria) | `cambia-esto-postgres` |
| `POSTGRES_HOST_PORT` | Puerto del host para PostgreSQL | `5433` |
| `JWT_KEY` | Clave JWT, mínimo 32 caracteres (obligatoria) | — |
| `JWT_ISSUER` / `JWT_AUDIENCE` | Emisor y audiencia del token | `ConecsIA` / `ConecsIA.Client` |
| `JWT_DURATION_MINUTES` | Vida del token (1–120) | `60` |
| `API_HOST_PORT` / `WEB_HOST_PORT` | Puertos del host | `5080` / `8080` |
| `URL_PUBLICA_FRONTEND` | Dirección pública de la SPA (`Sesion__UrlFrontend`): arma el enlace «Ver mi carnet de acceso», el QR y el de recuperación. Por defecto `http://localhost:${WEB_HOST_PORT}`; fuera de desarrollo, el dominio con HTTPS | `https://app.ejemplo.com` |
| `QR_CLAVE_MAESTRA` | Clave maestra de los QR firmados (≥ 32 caracteres). **Obligatoria fuera de Development**; vacía en local se deriva de `JWT_KEY` | — |
| `CORREO_HOST` / `CORREO_PUERTO` / `CORREO_USAR_SSL` | SMTP del correo de acceso (por defecto Mailpit: `mailpit` / `1025` / `false`) | `smtp.ejemplo.com` / `587` / `true` |
| `CORREO_USUARIO` / `CORREO_CONTRASENA` | Credenciales SMTP (secretos: solo en `.env` o secretos de Docker) | — |
| `CORREO_REMITENTE` / `CORREO_NOMBRE_REMITENTE` | Remitente por defecto; cada organización puede personalizar el nombre en Marca y correo | `no-responder@conecsia.local` / `ConecsIA` |
| `OUTBOX_MAXIMO_INTENTOS` / `OUTBOX_BASE_SEGUNDOS` | Reintentos del correo: espera = base · 2^(intento−1), hasta quedar Fallido | `6` / `30` |

Los correos de acceso con QR llegan a Mailpit en http://localhost:8025 (el QR va incrustado como imagen `cid:`).
Funcionamiento, endpoints y configuración de la marca: wiki, página «Correo de acceso con QR y carnet digital».

La contraseña de PostgreSQL solo se aplica al **crear** el volumen; cambiarla después no modifica una base existente.

> [!NOTE]
> El volumen `conecsia_postgres-data` pertenece a la integración Docker anterior (otro esquema y otros usuarios).
> Este compose usa `postgres-datos` y no lo toca. Si ya no lo necesitas, puedes borrarlo tú a mano.

## Comandos

```bash
cp .env.example .env          # una sola vez, luego edita los valores
docker compose up -d --build  # construir e iniciar
docker compose ps             # estado
docker compose logs -f api    # registros (api, web, postgres, migraciones, mailpit)
docker compose stop           # detener sin borrar contenedores
docker compose down           # detener y quitar contenedores; los volúmenes (datos) se conservan
```

> [!WARNING]
> `docker compose down -v` borra los volúmenes: la base de datos y los archivos subidos.

Las semillas de verificación (`backend/scripts/*.sql`) no se ejecutan solas. Para cargarlas a mano:

```bash
docker compose exec -T postgres psql -U conecsia -d conecsia < backend/scripts/seed-permisos-perfil-1.sql
```

## Levantar en otro PC

1. Instala Docker Desktop y Git.
2. Clona el repositorio y cambia a la rama con estos archivos (deben estar commiteados y subidos).
3. `cp .env.example .env` y define `POSTGRES_PASSWORD` y `JWT_KEY` propios.
4. `docker compose up -d --build`.

La base nace vacía. Para llevar los datos de otro equipo, en el **origen**:
`docker compose exec -T postgres pg_dump -U conecsia -d conecsia -Fc --no-owner --no-privileges > conecsia.dump`;
copia el archivo y en el **destino** sigue los pasos de restauración de la sección siguiente (desde `stop api web`).

## Copiar la base local a Docker

La base de Docker nace vacía. Para usar los usuarios y datos del PostgreSQL local (el de `dotnet run`),
cópialos. **Reemplaza todo el contenido de la base de Docker**; la base local solo se lee.

```bash
export MSYS_NO_PATHCONV=1   # solo en Git Bash
docker run --rm -e PGPASSWORD='<contraseña local>' postgres:18-alpine pg_dump -h host.docker.internal -U postgres -d conecsia -Fc --no-owner --no-privileges > conecsia-local.dump
docker compose stop api web
docker compose exec -T postgres psql -U conecsia -d conecsia -c "drop schema public cascade; create schema public;"
docker compose exec -T postgres pg_restore -U conecsia -d conecsia --no-owner --no-privileges < conecsia-local.dump
docker compose up -d        # `migraciones` aplica lo que le falte a la copia
```

Borra `conecsia-local.dump` al terminar: contiene datos personales.

## Flujo de desarrollo sin Docker

Sigue igual: `dotnet run` en `backend/ApiConecsia` (puerto 5191, con `appsettings.Local.json`) y
`npm run dev` en `frontend/` (puerto 5173, proxy a `API_PROXY_TARGET`). Con PostgreSQL de Docker,
apunta la cadena de conexión local a `Host=localhost;Port=5433;...`.
