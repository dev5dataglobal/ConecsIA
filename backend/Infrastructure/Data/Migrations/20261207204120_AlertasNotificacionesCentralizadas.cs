using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AlertasNotificacionesCentralizadas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ADR-038: las tablas esbozadas (alerta, notificacion, notificacion_destinatario, plantilla_notificacion) nunca tuvieron
            // escritores y cambian de significado. Si alguna tuviera filas se detiene la migración para revisarlas (no se borran en silencio).
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                  IF EXISTS (SELECT 1 FROM public.notificacion) OR EXISTS (SELECT 1 FROM public.notificacion_destinatario)
                     OR EXISTS (SELECT 1 FROM public.plantilla_notificacion) OR EXISTS (SELECT 1 FROM public.alerta) THEN
                    RAISE EXCEPTION 'ADR-038: alerta, notificacion, notificacion_destinatario o plantilla_notificacion tienen datos; revíselos antes de migrar.';
                  END IF;
                END $$;
                """);

            migrationBuilder.DropTable(
                name: "notificacion_destinatario",
                schema: "public");

            migrationBuilder.DropColumn(
                name: "evento",
                schema: "public",
                table: "notificacion");

            migrationBuilder.RenameColumn(
                name: "id_plantilla",
                schema: "public",
                table: "notificacion",
                newName: "id_alerta");

            migrationBuilder.AlterColumn<string>(
                name: "evento",
                schema: "public",
                table: "plantilla_notificacion",
                type: "character varying(80)",
                maxLength: 80,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(2000)",
                oldMaxLength: 2000);

            migrationBuilder.AlterColumn<string>(
                name: "cuerpo",
                schema: "public",
                table: "plantilla_notificacion",
                type: "character varying(10000)",
                maxLength: 10000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(2000)",
                oldMaxLength: 2000);

            migrationBuilder.AlterColumn<string>(
                name: "canal",
                schema: "public",
                table: "plantilla_notificacion",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(2000)",
                oldMaxLength: 2000);

            migrationBuilder.AlterColumn<string>(
                name: "asunto",
                schema: "public",
                table: "plantilla_notificacion",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(2000)",
                oldMaxLength: 2000);

            migrationBuilder.AddColumn<DateTime>(
                name: "actualizado_en",
                schema: "public",
                table: "plantilla_notificacion",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "creado_en",
                schema: "public",
                table: "plantilla_notificacion",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<int>(
                name: "id_usuario_actualiza",
                schema: "public",
                table: "plantilla_notificacion",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "id_usuario_crea",
                schema: "public",
                table: "plantilla_notificacion",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "nombre",
                schema: "public",
                table: "plantilla_notificacion",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "version_actual",
                schema: "public",
                table: "plantilla_notificacion",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "version_previsualizada",
                schema: "public",
                table: "plantilla_notificacion",
                type: "integer",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "titulo",
                schema: "public",
                table: "notificacion",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(2000)",
                oldMaxLength: 2000);

            migrationBuilder.AlterColumn<string>(
                name: "mensaje",
                schema: "public",
                table: "notificacion",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(2000)",
                oldMaxLength: 2000);

            migrationBuilder.AlterColumn<long>(
                name: "id_notificacion",
                schema: "public",
                table: "notificacion",
                type: "bigint",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer")
                .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn)
                .OldAnnotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn);

            migrationBuilder.AddColumn<string>(
                name: "clave_grupo",
                schema: "public",
                table: "notificacion",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "codigo_evento",
                schema: "public",
                table: "notificacion",
                type: "character varying(80)",
                maxLength: 80,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "conteo",
                schema: "public",
                table: "notificacion",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "enlace",
                schema: "public",
                table: "notificacion",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "es_recordatorio",
                schema: "public",
                table: "notificacion",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "id_usuario",
                schema: "public",
                table: "notificacion",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "leida_en",
                schema: "public",
                table: "notificacion",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "prioridad",
                schema: "public",
                table: "notificacion",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "ultimo_evento_en",
                schema: "public",
                table: "notificacion",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AlterColumn<string>(
                name: "observacion",
                schema: "public",
                table: "alerta_transicion",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(2000)",
                oldMaxLength: 2000,
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "id_usuario_actor",
                schema: "public",
                table: "alerta_transicion",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AlterColumn<string>(
                name: "estado_nuevo",
                schema: "public",
                table: "alerta_transicion",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(2000)",
                oldMaxLength: 2000);

            migrationBuilder.AlterColumn<string>(
                name: "estado_anterior",
                schema: "public",
                table: "alerta_transicion",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(2000)",
                oldMaxLength: 2000);

            migrationBuilder.AlterColumn<string>(
                name: "tipo_alerta",
                schema: "public",
                table: "alerta",
                type: "character varying(80)",
                maxLength: 80,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(2000)",
                oldMaxLength: 2000);

            migrationBuilder.AlterColumn<int>(
                name: "id_sede",
                schema: "public",
                table: "alerta",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AlterColumn<string>(
                name: "estado",
                schema: "public",
                table: "alerta",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(2000)",
                oldMaxLength: 2000);

            migrationBuilder.AlterColumn<string>(
                name: "clave_deduplicacion",
                schema: "public",
                table: "alerta",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(2000)",
                oldMaxLength: 2000);

            migrationBuilder.AddColumn<DateTime>(
                name: "cerrada_en",
                schema: "public",
                table: "alerta",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "enlace",
                schema: "public",
                table: "alerta",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "entidad",
                schema: "public",
                table: "alerta",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "id_entidad",
                schema: "public",
                table: "alerta",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "id_evento",
                schema: "public",
                table: "alerta",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "id_usuario_cierra",
                schema: "public",
                table: "alerta",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "id_usuario_revisa",
                schema: "public",
                table: "alerta",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "prioridad",
                schema: "public",
                table: "alerta",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "revisada_en",
                schema: "public",
                table: "alerta",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "titulo",
                schema: "public",
                table: "alerta",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "version",
                schema: "public",
                table: "alerta",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_plantilla_notificacion_id_organizacion_id_plantilla",
                schema: "public",
                table: "plantilla_notificacion",
                columns: new[] { "id_organizacion", "id_plantilla" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_alerta_id_organizacion_id_alerta",
                schema: "public",
                table: "alerta",
                columns: new[] { "id_organizacion", "id_alerta" });

            migrationBuilder.CreateTable(
                name: "envio_correo",
                schema: "public",
                columns: table => new
                {
                    id_envio = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_usuario = table.Column<int>(type: "integer", nullable: false),
                    destino = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    codigo_evento = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    clave_grupo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    conteo = table.Column<int>(type: "integer", nullable: false),
                    es_recordatorio = table.Column<bool>(type: "boolean", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    intentos = table.Column<int>(type: "integer", nullable: false),
                    id_plantilla = table.Column<int>(type: "integer", nullable: true),
                    version_plantilla = table.Column<int>(type: "integer", nullable: true),
                    asunto = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    respuesta_proveedor = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ultimo_error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    creado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    programado_para = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    enviado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    id_usuario_reintenta = table.Column<int>(type: "integer", nullable: true),
                    id_organizacion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_envio_correo", x => x.id_envio);
                    table.UniqueConstraint("AK_envio_correo_id_organizacion_id_envio", x => new { x.id_organizacion, x.id_envio });
                    table.CheckConstraint("ck_envio_correo_conteo", "conteo >= 1 AND intentos >= 0");
                    table.CheckConstraint("ck_envio_correo_estado", "estado IN ('Pendiente','EnProceso','Enviado','Reintentando','Error','Omitido')");
                    table.ForeignKey(
                        name: "FK_envio_correo_usuario_id_usuario",
                        column: x => x.id_usuario,
                        principalSchema: "public",
                        principalTable: "usuario",
                        principalColumn: "id_usuario",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "evento_catalogo",
                schema: "public",
                columns: table => new
                {
                    codigo = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    categoria = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    nombre = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    descripcion = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    prioridad_defecto = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    obligatorio = table.Column<bool>(type: "boolean", nullable: false),
                    activo_defecto = table.Column<bool>(type: "boolean", nullable: false),
                    alerta_defecto = table.Column<bool>(type: "boolean", nullable: false),
                    correo_defecto = table.Column<bool>(type: "boolean", nullable: false),
                    correo_disponible = table.Column<bool>(type: "boolean", nullable: false),
                    reglas_defecto = table.Column<string>(type: "jsonb", maxLength: 2000, nullable: false),
                    variables = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    asunto_defecto = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    cuerpo_defecto = table.Column<string>(type: "character varying(10000)", maxLength: 10000, nullable: false),
                    requiere_umbral = table.Column<bool>(type: "boolean", nullable: false),
                    admite_recordatorio = table.Column<bool>(type: "boolean", nullable: false),
                    orden = table.Column<int>(type: "integer", nullable: false),
                    activo = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_evento_catalogo", x => x.codigo);
                    table.CheckConstraint("ck_evento_catalogo_categoria", "categoria IN ('Autorizaciones','Visitas','Objetos','Seguridad')");
                    table.CheckConstraint("ck_evento_catalogo_prioridad", "prioridad_defecto IN ('Baja','Media','Alta','Critica')");
                });

            migrationBuilder.CreateTable(
                name: "plantilla_notificacion_version",
                schema: "public",
                columns: table => new
                {
                    id_version = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_plantilla = table.Column<int>(type: "integer", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    asunto = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    cuerpo = table.Column<string>(type: "character varying(10000)", maxLength: 10000, nullable: false),
                    creado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    id_usuario = table.Column<int>(type: "integer", nullable: true),
                    id_organizacion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_plantilla_notificacion_version", x => x.id_version);
                    table.ForeignKey(
                        name: "FK_plantilla_notificacion_version_plantilla_notificacion_id_or~",
                        columns: x => new { x.id_organizacion, x.id_plantilla },
                        principalSchema: "public",
                        principalTable: "plantilla_notificacion",
                        principalColumns: new[] { "id_organizacion", "id_plantilla" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "envio_correo_intento",
                schema: "public",
                columns: table => new
                {
                    id_intento = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_envio = table.Column<long>(type: "bigint", nullable: false),
                    intento = table.Column<int>(type: "integer", nullable: false),
                    iniciado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    finalizado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    resultado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    respuesta_proveedor = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    id_organizacion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_envio_correo_intento", x => x.id_intento);
                    table.ForeignKey(
                        name: "FK_envio_correo_intento_envio_correo_id_organizacion_id_envio",
                        columns: x => new { x.id_organizacion, x.id_envio },
                        principalSchema: "public",
                        principalTable: "envio_correo",
                        principalColumns: new[] { "id_organizacion", "id_envio" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "evento_configuracion",
                schema: "public",
                columns: table => new
                {
                    id_organizacion = table.Column<int>(type: "integer", nullable: false),
                    codigo_evento = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    activo = table.Column<bool>(type: "boolean", nullable: false),
                    alerta_interna = table.Column<bool>(type: "boolean", nullable: false),
                    correo = table.Column<bool>(type: "boolean", nullable: false),
                    prioridad = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    reglas = table.Column<string>(type: "jsonb", maxLength: 2000, nullable: false),
                    umbral_minutos = table.Column<int>(type: "integer", nullable: true),
                    recordatorio_minutos = table.Column<int>(type: "integer", nullable: true),
                    maximo_recordatorios = table.Column<int>(type: "integer", nullable: true),
                    agrupar_minutos = table.Column<int>(type: "integer", nullable: true),
                    id_plantilla = table.Column<int>(type: "integer", nullable: true),
                    actualizado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    id_usuario_actualiza = table.Column<int>(type: "integer", nullable: true),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_evento_configuracion", x => new { x.id_organizacion, x.codigo_evento });
                    table.CheckConstraint("ck_evento_configuracion_minutos", "(umbral_minutos IS NULL OR umbral_minutos > 0) AND (recordatorio_minutos IS NULL OR recordatorio_minutos >= 5) AND (agrupar_minutos IS NULL OR agrupar_minutos >= 0) AND (maximo_recordatorios IS NULL OR maximo_recordatorios BETWEEN 1 AND 20)");
                    table.CheckConstraint("ck_evento_configuracion_prioridad", "prioridad IN ('Baja','Media','Alta','Critica')");
                    table.ForeignKey(
                        name: "FK_evento_configuracion_evento_catalogo_codigo_evento",
                        column: x => x.codigo_evento,
                        principalSchema: "public",
                        principalTable: "evento_catalogo",
                        principalColumn: "codigo",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_evento_configuracion_plantilla_notificacion_id_organizacion~",
                        columns: x => new { x.id_organizacion, x.id_plantilla },
                        principalSchema: "public",
                        principalTable: "plantilla_notificacion",
                        principalColumns: new[] { "id_organizacion", "id_plantilla" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "evento_notificacion",
                schema: "public",
                columns: table => new
                {
                    id_evento = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    codigo_evento = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    clave_deduplicacion = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    id_sede = table.Column<int>(type: "integer", nullable: true),
                    entidad = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    id_entidad = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    id_autorizacion = table.Column<int>(type: "integer", nullable: true),
                    id_persona = table.Column<int>(type: "integer", nullable: true),
                    id_visita = table.Column<int>(type: "integer", nullable: true),
                    id_movimiento = table.Column<long>(type: "bigint", nullable: true),
                    id_usuario_actor = table.Column<int>(type: "integer", nullable: true),
                    datos = table.Column<string>(type: "jsonb", maxLength: 2000, nullable: true),
                    ocurrido_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    procesado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    resultado = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    id_alerta = table.Column<int>(type: "integer", nullable: true),
                    destinatarios = table.Column<int>(type: "integer", nullable: false),
                    recordatorios = table.Column<int>(type: "integer", nullable: false),
                    ultimo_recordatorio_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    id_organizacion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_evento_notificacion", x => x.id_evento);
                    table.UniqueConstraint("AK_evento_notificacion_id_organizacion_id_evento", x => new { x.id_organizacion, x.id_evento });
                    table.CheckConstraint("ck_evento_notificacion_estado", "estado IN ('Pendiente','Procesado','Omitido','Error')");
                    table.ForeignKey(
                        name: "FK_evento_notificacion_evento_catalogo_codigo_evento",
                        column: x => x.codigo_evento,
                        principalSchema: "public",
                        principalTable: "evento_catalogo",
                        principalColumn: "codigo",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "notificacion_evento",
                schema: "public",
                columns: table => new
                {
                    id_vinculo = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_evento = table.Column<long>(type: "bigint", nullable: false),
                    canal = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    id_usuario = table.Column<int>(type: "integer", nullable: false),
                    secuencia = table.Column<int>(type: "integer", nullable: false),
                    id_notificacion = table.Column<long>(type: "bigint", nullable: true),
                    id_envio = table.Column<long>(type: "bigint", nullable: true),
                    creado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    id_organizacion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notificacion_evento", x => x.id_vinculo);
                    table.CheckConstraint("ck_notificacion_evento_canal", "canal IN ('Interna','Correo')");
                    table.CheckConstraint("ck_notificacion_evento_entrega", "(canal = 'Interna' AND id_notificacion IS NOT NULL) OR (canal = 'Correo' AND id_envio IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_notificacion_evento_evento_notificacion_id_organizacion_id_~",
                        columns: x => new { x.id_organizacion, x.id_evento },
                        principalSchema: "public",
                        principalTable: "evento_notificacion",
                        principalColumns: new[] { "id_organizacion", "id_evento" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_plantilla_notificacion_evento",
                schema: "public",
                table: "plantilla_notificacion",
                column: "evento");

            migrationBuilder.CreateIndex(
                name: "IX_plantilla_notificacion_id_organizacion_evento",
                schema: "public",
                table: "plantilla_notificacion",
                columns: new[] { "id_organizacion", "evento" });

            migrationBuilder.CreateIndex(
                name: "IX_plantilla_notificacion_id_organizacion_id_plantilla",
                schema: "public",
                table: "plantilla_notificacion",
                columns: new[] { "id_organizacion", "id_plantilla" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_plantilla_notificacion_canal",
                schema: "public",
                table: "plantilla_notificacion",
                sql: "canal IN ('Correo')");

            migrationBuilder.CreateIndex(
                name: "IX_notificacion_id_organizacion_id_notificacion",
                schema: "public",
                table: "notificacion",
                columns: new[] { "id_organizacion", "id_notificacion" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_notificacion_id_organizacion_id_usuario_clave_grupo",
                schema: "public",
                table: "notificacion",
                columns: new[] { "id_organizacion", "id_usuario", "clave_grupo" });

            migrationBuilder.CreateIndex(
                name: "IX_notificacion_id_organizacion_id_usuario_leida_en_ultimo_eve~",
                schema: "public",
                table: "notificacion",
                columns: new[] { "id_organizacion", "id_usuario", "leida_en", "ultimo_evento_en" });

            migrationBuilder.CreateIndex(
                name: "IX_notificacion_id_usuario",
                schema: "public",
                table: "notificacion",
                column: "id_usuario");

            migrationBuilder.AddCheckConstraint(
                name: "ck_notificacion_conteo",
                schema: "public",
                table: "notificacion",
                sql: "conteo >= 1");

            migrationBuilder.AddCheckConstraint(
                name: "ck_notificacion_prioridad",
                schema: "public",
                table: "notificacion",
                sql: "prioridad IN ('Baja','Media','Alta','Critica')");

            migrationBuilder.CreateIndex(
                name: "IX_alerta_transicion_id_organizacion_id_alerta_ocurrido_en",
                schema: "public",
                table: "alerta_transicion",
                columns: new[] { "id_organizacion", "id_alerta", "ocurrido_en" });

            migrationBuilder.CreateIndex(
                name: "IX_alerta_id_organizacion_estado_generada_en",
                schema: "public",
                table: "alerta",
                columns: new[] { "id_organizacion", "estado", "generada_en" });

            migrationBuilder.CreateIndex(
                name: "IX_alerta_id_organizacion_id_alerta",
                schema: "public",
                table: "alerta",
                columns: new[] { "id_organizacion", "id_alerta" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_alerta_id_organizacion_id_evento",
                schema: "public",
                table: "alerta",
                columns: new[] { "id_organizacion", "id_evento" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_alerta_estado",
                schema: "public",
                table: "alerta",
                sql: "estado IN ('Nueva','Revisada','Cerrada')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_alerta_prioridad",
                schema: "public",
                table: "alerta",
                sql: "prioridad IN ('Baja','Media','Alta','Critica')");

            migrationBuilder.CreateIndex(
                name: "IX_envio_correo_id_organizacion_estado_creado_en",
                schema: "public",
                table: "envio_correo",
                columns: new[] { "id_organizacion", "estado", "creado_en" });

            migrationBuilder.CreateIndex(
                name: "IX_envio_correo_id_organizacion_id_envio",
                schema: "public",
                table: "envio_correo",
                columns: new[] { "id_organizacion", "id_envio" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_envio_correo_id_organizacion_id_usuario_clave_grupo_estado",
                schema: "public",
                table: "envio_correo",
                columns: new[] { "id_organizacion", "id_usuario", "clave_grupo", "estado" });

            migrationBuilder.CreateIndex(
                name: "IX_envio_correo_id_usuario",
                schema: "public",
                table: "envio_correo",
                column: "id_usuario");

            migrationBuilder.CreateIndex(
                name: "IX_envio_correo_intento_id_organizacion_id_envio_intento",
                schema: "public",
                table: "envio_correo_intento",
                columns: new[] { "id_organizacion", "id_envio", "intento" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_evento_configuracion_codigo_evento",
                schema: "public",
                table: "evento_configuracion",
                column: "codigo_evento");

            migrationBuilder.CreateIndex(
                name: "IX_evento_configuracion_id_organizacion_id_plantilla",
                schema: "public",
                table: "evento_configuracion",
                columns: new[] { "id_organizacion", "id_plantilla" });

            migrationBuilder.CreateIndex(
                name: "IX_evento_notificacion_codigo_evento",
                schema: "public",
                table: "evento_notificacion",
                column: "codigo_evento");

            migrationBuilder.CreateIndex(
                name: "IX_evento_notificacion_id_organizacion_codigo_evento_clave_ded~",
                schema: "public",
                table: "evento_notificacion",
                columns: new[] { "id_organizacion", "codigo_evento", "clave_deduplicacion" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_evento_notificacion_id_organizacion_entidad_id_entidad",
                schema: "public",
                table: "evento_notificacion",
                columns: new[] { "id_organizacion", "entidad", "id_entidad" });

            migrationBuilder.CreateIndex(
                name: "IX_evento_notificacion_id_organizacion_id_evento",
                schema: "public",
                table: "evento_notificacion",
                columns: new[] { "id_organizacion", "id_evento" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_evento_notificacion_id_organizacion_ocurrido_en",
                schema: "public",
                table: "evento_notificacion",
                columns: new[] { "id_organizacion", "ocurrido_en" });

            migrationBuilder.CreateIndex(
                name: "IX_notificacion_evento_id_organizacion_id_envio",
                schema: "public",
                table: "notificacion_evento",
                columns: new[] { "id_organizacion", "id_envio" });

            migrationBuilder.CreateIndex(
                name: "IX_notificacion_evento_id_organizacion_id_evento_canal_id_usua~",
                schema: "public",
                table: "notificacion_evento",
                columns: new[] { "id_organizacion", "id_evento", "canal", "id_usuario", "secuencia" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_notificacion_evento_id_organizacion_id_notificacion",
                schema: "public",
                table: "notificacion_evento",
                columns: new[] { "id_organizacion", "id_notificacion" });

            migrationBuilder.CreateIndex(
                name: "IX_plantilla_notificacion_version_id_organizacion_id_plantilla~",
                schema: "public",
                table: "plantilla_notificacion_version",
                columns: new[] { "id_organizacion", "id_plantilla", "version" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_alerta_transicion_alerta_id_organizacion_id_alerta",
                schema: "public",
                table: "alerta_transicion",
                columns: new[] { "id_organizacion", "id_alerta" },
                principalSchema: "public",
                principalTable: "alerta",
                principalColumns: new[] { "id_organizacion", "id_alerta" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_notificacion_usuario_id_usuario",
                schema: "public",
                table: "notificacion",
                column: "id_usuario",
                principalSchema: "public",
                principalTable: "usuario",
                principalColumn: "id_usuario",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_plantilla_notificacion_evento_catalogo_evento",
                schema: "public",
                table: "plantilla_notificacion",
                column: "evento",
                principalSchema: "public",
                principalTable: "evento_catalogo",
                principalColumn: "codigo",
                onDelete: ReferentialAction.Restrict);

            // Catálogo inicial de eventos (ADR-038). Correo desactivado por defecto: cada organización lo activa por evento (D-84).
            migrationBuilder.Sql(@"INSERT INTO public.evento_catalogo (codigo, categoria, nombre, descripcion, prioridad_defecto, obligatorio, activo_defecto, alerta_defecto, correo_defecto, correo_disponible, reglas_defecto, variables, asunto_defecto, cuerpo_defecto, requiere_umbral, admite_recordatorio, orden, activo) VALUES
  ('autorizacion.solicitada', 'Autorizaciones', 'Solicitud de autorización', 'Se registró un acceso que requiere aprobación.', 'Alta', false, true, true, false, true, '{""permisos"": [{""modulo"": ""autorizaciones"", ""accion"": ""Editar""}], ""responsable"": true, ""solicitante"": false, ""responsablesArea"": false, ""responsableSede"": false, ""usuarios"": []}'::jsonb, 'organizacion,evento,descripcion,fecha_evento,hora_evento,prioridad,sede,enlace,destino,nombre_visitante,identificacion_visitante,anfitrion,fecha_visita,fecha_vencimiento,usuario_accion,estado_solicitud,motivo', '{{evento}} · {{organizacion}}', '{{descripcion}}' || chr(10) || 'Fecha: {{fecha_evento}} a las {{hora_evento}} (hora de la sede).' || chr(10) || 'Estado actual: {{estado_solicitud}}' || chr(10) || 'Ingresa a ConecsIA para consultar y gestionar el registro.', false, true, 10, true),
  ('autorizacion.aprobada', 'Autorizaciones', 'Autorización aprobada', 'Un acceso fue aprobado (por un usuario o por la política de la categoría).', 'Baja', false, true, true, false, true, '{""permisos"": [], ""responsable"": true, ""solicitante"": true, ""responsablesArea"": false, ""responsableSede"": false, ""usuarios"": []}'::jsonb, 'organizacion,evento,descripcion,fecha_evento,hora_evento,prioridad,sede,enlace,destino,nombre_visitante,identificacion_visitante,anfitrion,fecha_visita,fecha_vencimiento,usuario_accion,estado_solicitud,motivo', '{{evento}} · {{organizacion}}', '{{descripcion}}' || chr(10) || 'Fecha: {{fecha_evento}} a las {{hora_evento}} (hora de la sede).' || chr(10) || 'Estado actual: {{estado_solicitud}}' || chr(10) || 'Ingresa a ConecsIA para consultar y gestionar el registro.', false, false, 20, true),
  ('autorizacion.rechazada', 'Autorizaciones', 'Autorización rechazada', 'Un acceso pendiente fue rechazado.', 'Media', false, true, true, false, true, '{""permisos"": [], ""responsable"": true, ""solicitante"": true, ""responsablesArea"": false, ""responsableSede"": false, ""usuarios"": []}'::jsonb, 'organizacion,evento,descripcion,fecha_evento,hora_evento,prioridad,sede,enlace,destino,nombre_visitante,identificacion_visitante,anfitrion,fecha_visita,fecha_vencimiento,usuario_accion,estado_solicitud,motivo', '{{evento}} · {{organizacion}}', '{{descripcion}}' || chr(10) || 'Fecha: {{fecha_evento}} a las {{hora_evento}} (hora de la sede).' || chr(10) || 'Estado actual: {{estado_solicitud}}' || chr(10) || 'Ingresa a ConecsIA para consultar y gestionar el registro.', false, false, 30, true),
  ('autorizacion.proxima_vencer', 'Autorizaciones', 'Autorización próxima a vencer', 'Un acceso aprobado vence dentro de la anticipación configurada.', 'Media', false, true, true, false, true, '{""permisos"": [], ""responsable"": true, ""solicitante"": true, ""responsablesArea"": false, ""responsableSede"": false, ""usuarios"": []}'::jsonb, 'organizacion,evento,descripcion,fecha_evento,hora_evento,prioridad,sede,enlace,destino,nombre_visitante,identificacion_visitante,anfitrion,fecha_visita,fecha_vencimiento,usuario_accion,estado_solicitud,motivo', '{{evento}} · {{organizacion}}', '{{descripcion}}' || chr(10) || 'Fecha: {{fecha_evento}} a las {{hora_evento}} (hora de la sede).' || chr(10) || 'Estado actual: {{estado_solicitud}}' || chr(10) || 'Ingresa a ConecsIA para consultar y gestionar el registro.', true, true, 40, true),
  ('autorizacion.vencida', 'Autorizaciones', 'Autorización vencida', 'Un acceso aprobado llegó a su fecha final.', 'Baja', false, true, true, false, true, '{""permisos"": [], ""responsable"": true, ""solicitante"": false, ""responsablesArea"": false, ""responsableSede"": false, ""usuarios"": []}'::jsonb, 'organizacion,evento,descripcion,fecha_evento,hora_evento,prioridad,sede,enlace,destino,nombre_visitante,identificacion_visitante,anfitrion,fecha_visita,fecha_vencimiento,usuario_accion,estado_solicitud,motivo', '{{evento}} · {{organizacion}}', '{{descripcion}}' || chr(10) || 'Fecha: {{fecha_evento}} a las {{hora_evento}} (hora de la sede).' || chr(10) || 'Estado actual: {{estado_solicitud}}' || chr(10) || 'Ingresa a ConecsIA para consultar y gestionar el registro.', false, false, 50, true),
  ('autorizacion.revocada', 'Autorizaciones', 'Autorización revocada', 'Un acceso aprobado fue revocado.', 'Media', false, true, true, false, true, '{""permisos"": [], ""responsable"": true, ""solicitante"": true, ""responsablesArea"": false, ""responsableSede"": false, ""usuarios"": []}'::jsonb, 'organizacion,evento,descripcion,fecha_evento,hora_evento,prioridad,sede,enlace,destino,nombre_visitante,identificacion_visitante,anfitrion,fecha_visita,fecha_vencimiento,usuario_accion,estado_solicitud,motivo', '{{evento}} · {{organizacion}}', '{{descripcion}}' || chr(10) || 'Fecha: {{fecha_evento}} a las {{hora_evento}} (hora de la sede).' || chr(10) || 'Estado actual: {{estado_solicitud}}' || chr(10) || 'Ingresa a ConecsIA para consultar y gestionar el registro.', false, false, 60, true),
  ('invitacion.creada', 'Visitas', 'Invitación creada', 'Se envió una invitación de preautorización al visitante (RF-12).', 'Baja', false, true, true, false, true, '{""permisos"": [], ""responsable"": true, ""solicitante"": false, ""responsablesArea"": false, ""responsableSede"": false, ""usuarios"": []}'::jsonb, 'organizacion,evento,descripcion,fecha_evento,hora_evento,prioridad,sede,enlace,destino,nombre_visitante,identificacion_visitante,anfitrion,fecha_visita,fecha_vencimiento,usuario_accion,estado_solicitud,motivo', '{{evento}} · {{organizacion}}', '{{descripcion}}' || chr(10) || 'Fecha: {{fecha_evento}} a las {{hora_evento}} (hora de la sede).' || chr(10) || 'Estado actual: {{estado_solicitud}}' || chr(10) || 'Ingresa a ConecsIA para consultar y gestionar el registro.', false, false, 70, true),
  ('visita.pendiente_autorizacion', 'Visitas', 'Visita pendiente de autorización', 'Se registró una visita que requiere autorización.', 'Alta', false, true, true, false, true, '{""permisos"": [{""modulo"": ""autorizaciones"", ""accion"": ""Editar""}], ""responsable"": true, ""solicitante"": false, ""responsablesArea"": false, ""responsableSede"": false, ""usuarios"": []}'::jsonb, 'organizacion,evento,descripcion,fecha_evento,hora_evento,prioridad,sede,enlace,destino,nombre_visitante,identificacion_visitante,anfitrion,fecha_visita,fecha_vencimiento,usuario_accion,estado_solicitud,motivo', '{{evento}} · {{organizacion}}', '{{descripcion}}' || chr(10) || 'Fecha: {{fecha_evento}} a las {{hora_evento}} (hora de la sede).' || chr(10) || 'Estado actual: {{estado_solicitud}}' || chr(10) || 'Ingresa a ConecsIA para consultar y gestionar el registro.', false, true, 80, true),
  ('visita.aprobada', 'Visitas', 'Visita aprobada', 'Una visita fue aprobada.', 'Baja', false, true, true, false, true, '{""permisos"": [], ""responsable"": true, ""solicitante"": true, ""responsablesArea"": false, ""responsableSede"": false, ""usuarios"": []}'::jsonb, 'organizacion,evento,descripcion,fecha_evento,hora_evento,prioridad,sede,enlace,destino,nombre_visitante,identificacion_visitante,anfitrion,fecha_visita,fecha_vencimiento,usuario_accion,estado_solicitud,motivo', '{{evento}} · {{organizacion}}', '{{descripcion}}' || chr(10) || 'Fecha: {{fecha_evento}} a las {{hora_evento}} (hora de la sede).' || chr(10) || 'Estado actual: {{estado_solicitud}}' || chr(10) || 'Ingresa a ConecsIA para consultar y gestionar el registro.', false, false, 90, true),
  ('visita.rechazada', 'Visitas', 'Visita rechazada', 'Una visita fue rechazada.', 'Media', false, true, true, false, true, '{""permisos"": [], ""responsable"": true, ""solicitante"": true, ""responsablesArea"": false, ""responsableSede"": false, ""usuarios"": []}'::jsonb, 'organizacion,evento,descripcion,fecha_evento,hora_evento,prioridad,sede,enlace,destino,nombre_visitante,identificacion_visitante,anfitrion,fecha_visita,fecha_vencimiento,usuario_accion,estado_solicitud,motivo', '{{evento}} · {{organizacion}}', '{{descripcion}}' || chr(10) || 'Fecha: {{fecha_evento}} a las {{hora_evento}} (hora de la sede).' || chr(10) || 'Estado actual: {{estado_solicitud}}' || chr(10) || 'Ingresa a ConecsIA para consultar y gestionar el registro.', false, false, 100, true),
  ('visita.llegada', 'Visitas', 'Visitante llegó a recepción', 'Se validó el QR activo de un visitante en portería.', 'Media', false, true, true, false, true, '{""permisos"": [], ""responsable"": true, ""solicitante"": false, ""responsablesArea"": false, ""responsableSede"": false, ""usuarios"": []}'::jsonb, 'organizacion,evento,descripcion,fecha_evento,hora_evento,prioridad,sede,enlace,destino,nombre_visitante,identificacion_visitante,anfitrion,fecha_visita,fecha_vencimiento,usuario_accion,estado_solicitud,motivo,hora_llegada,punto_acceso', '{{evento}} · {{organizacion}}', '{{descripcion}}' || chr(10) || 'Fecha: {{fecha_evento}} a las {{hora_evento}} (hora de la sede).' || chr(10) || 'Estado actual: {{estado_solicitud}}' || chr(10) || 'Ingresa a ConecsIA para consultar y gestionar el registro.', false, false, 110, true),
  ('visita.ingreso', 'Visitas', 'Visitante registrado', 'Se registró el ingreso de un visitante.', 'Baja', false, true, true, false, true, '{""permisos"": [], ""responsable"": true, ""solicitante"": false, ""responsablesArea"": false, ""responsableSede"": false, ""usuarios"": []}'::jsonb, 'organizacion,evento,descripcion,fecha_evento,hora_evento,prioridad,sede,enlace,destino,nombre_visitante,identificacion_visitante,anfitrion,fecha_visita,fecha_vencimiento,usuario_accion,estado_solicitud,motivo,hora_llegada,punto_acceso', '{{evento}} · {{organizacion}}', '{{descripcion}}' || chr(10) || 'Fecha: {{fecha_evento}} a las {{hora_evento}} (hora de la sede).' || chr(10) || 'Estado actual: {{estado_solicitud}}' || chr(10) || 'Ingresa a ConecsIA para consultar y gestionar el registro.', false, false, 120, true),
  ('visita.finalizada', 'Visitas', 'Visita finalizada', 'Se registró la salida del visitante.', 'Baja', false, true, true, false, true, '{""permisos"": [], ""responsable"": true, ""solicitante"": false, ""responsablesArea"": false, ""responsableSede"": false, ""usuarios"": []}'::jsonb, 'organizacion,evento,descripcion,fecha_evento,hora_evento,prioridad,sede,enlace,destino,nombre_visitante,identificacion_visitante,anfitrion,fecha_visita,fecha_vencimiento,usuario_accion,estado_solicitud,motivo,hora_llegada,punto_acceso', '{{evento}} · {{organizacion}}', '{{descripcion}}' || chr(10) || 'Fecha: {{fecha_evento}} a las {{hora_evento}} (hora de la sede).' || chr(10) || 'Estado actual: {{estado_solicitud}}' || chr(10) || 'Ingresa a ConecsIA para consultar y gestionar el registro.', false, false, 130, true),
  ('visita.sin_salida', 'Visitas', 'Visitante sin salida registrada', 'El visitante sigue dentro después del horario autorizado más el margen configurado.', 'Alta', false, true, true, false, true, '{""permisos"": [{""modulo"": ""alertas"", ""accion"": ""Editar""}], ""responsable"": true, ""solicitante"": false, ""responsablesArea"": false, ""responsableSede"": false, ""usuarios"": []}'::jsonb, 'organizacion,evento,descripcion,fecha_evento,hora_evento,prioridad,sede,enlace,destino,nombre_visitante,identificacion_visitante,anfitrion,fecha_visita,fecha_vencimiento,usuario_accion,estado_solicitud,motivo,hora_llegada,punto_acceso', '{{evento}} · {{organizacion}}', '{{descripcion}}' || chr(10) || 'Fecha: {{fecha_evento}} a las {{hora_evento}} (hora de la sede).' || chr(10) || 'Estado actual: {{estado_solicitud}}' || chr(10) || 'Ingresa a ConecsIA para consultar y gestionar el registro.', true, true, 140, true),
  ('vehiculo.solicitado', 'Objetos', 'Solicitud de autorización de vehículo', 'Se solicitó el ingreso de un vehículo.', 'Media', false, true, true, false, true, '{""permisos"": [{""modulo"": ""autorizaciones"", ""accion"": ""Editar""}, {""modulo"": ""vehiculos"", ""accion"": ""Consultar""}], ""responsable"": true, ""solicitante"": false, ""responsablesArea"": false, ""responsableSede"": false, ""usuarios"": []}'::jsonb, 'organizacion,evento,descripcion,fecha_evento,hora_evento,prioridad,sede,enlace,destino,nombre_visitante,identificacion_visitante,anfitrion,fecha_visita,fecha_vencimiento,usuario_accion,estado_solicitud,motivo,objeto', '{{evento}} · {{organizacion}}', '{{descripcion}}' || chr(10) || 'Fecha: {{fecha_evento}} a las {{hora_evento}} (hora de la sede).' || chr(10) || 'Estado actual: {{estado_solicitud}}' || chr(10) || 'Ingresa a ConecsIA para consultar y gestionar el registro.', false, true, 150, true),
  ('vehiculo.aprobado', 'Objetos', 'Vehículo aprobado', 'Se aprobó el ingreso de un vehículo.', 'Baja', false, true, true, false, true, '{""permisos"": [], ""responsable"": true, ""solicitante"": true, ""responsablesArea"": false, ""responsableSede"": false, ""usuarios"": []}'::jsonb, 'organizacion,evento,descripcion,fecha_evento,hora_evento,prioridad,sede,enlace,destino,nombre_visitante,identificacion_visitante,anfitrion,fecha_visita,fecha_vencimiento,usuario_accion,estado_solicitud,motivo,objeto', '{{evento}} · {{organizacion}}', '{{descripcion}}' || chr(10) || 'Fecha: {{fecha_evento}} a las {{hora_evento}} (hora de la sede).' || chr(10) || 'Estado actual: {{estado_solicitud}}' || chr(10) || 'Ingresa a ConecsIA para consultar y gestionar el registro.', false, false, 160, true),
  ('vehiculo.rechazado', 'Objetos', 'Vehículo rechazado', 'Se rechazó el ingreso de un vehículo.', 'Media', false, true, true, false, true, '{""permisos"": [], ""responsable"": true, ""solicitante"": true, ""responsablesArea"": false, ""responsableSede"": false, ""usuarios"": []}'::jsonb, 'organizacion,evento,descripcion,fecha_evento,hora_evento,prioridad,sede,enlace,destino,nombre_visitante,identificacion_visitante,anfitrion,fecha_visita,fecha_vencimiento,usuario_accion,estado_solicitud,motivo,objeto', '{{evento}} · {{organizacion}}', '{{descripcion}}' || chr(10) || 'Fecha: {{fecha_evento}} a las {{hora_evento}} (hora de la sede).' || chr(10) || 'Estado actual: {{estado_solicitud}}' || chr(10) || 'Ingresa a ConecsIA para consultar y gestionar el registro.', false, false, 170, true),
  ('dispositivo.solicitado', 'Objetos', 'Solicitud de autorización de dispositivo', 'Se solicitó el ingreso de un dispositivo.', 'Media', false, true, true, false, true, '{""permisos"": [{""modulo"": ""autorizaciones"", ""accion"": ""Editar""}, {""modulo"": ""dispositivos"", ""accion"": ""Consultar""}], ""responsable"": true, ""solicitante"": false, ""responsablesArea"": false, ""responsableSede"": false, ""usuarios"": []}'::jsonb, 'organizacion,evento,descripcion,fecha_evento,hora_evento,prioridad,sede,enlace,destino,nombre_visitante,identificacion_visitante,anfitrion,fecha_visita,fecha_vencimiento,usuario_accion,estado_solicitud,motivo,objeto', '{{evento}} · {{organizacion}}', '{{descripcion}}' || chr(10) || 'Fecha: {{fecha_evento}} a las {{hora_evento}} (hora de la sede).' || chr(10) || 'Estado actual: {{estado_solicitud}}' || chr(10) || 'Ingresa a ConecsIA para consultar y gestionar el registro.', false, true, 180, true),
  ('dispositivo.aprobado', 'Objetos', 'Dispositivo aprobado', 'Se aprobó el ingreso de un dispositivo.', 'Baja', false, true, true, false, true, '{""permisos"": [], ""responsable"": true, ""solicitante"": true, ""responsablesArea"": false, ""responsableSede"": false, ""usuarios"": []}'::jsonb, 'organizacion,evento,descripcion,fecha_evento,hora_evento,prioridad,sede,enlace,destino,nombre_visitante,identificacion_visitante,anfitrion,fecha_visita,fecha_vencimiento,usuario_accion,estado_solicitud,motivo,objeto', '{{evento}} · {{organizacion}}', '{{descripcion}}' || chr(10) || 'Fecha: {{fecha_evento}} a las {{hora_evento}} (hora de la sede).' || chr(10) || 'Estado actual: {{estado_solicitud}}' || chr(10) || 'Ingresa a ConecsIA para consultar y gestionar el registro.', false, false, 190, true),
  ('dispositivo.rechazado', 'Objetos', 'Dispositivo rechazado', 'Se rechazó el ingreso de un dispositivo.', 'Media', false, true, true, false, true, '{""permisos"": [], ""responsable"": true, ""solicitante"": true, ""responsablesArea"": false, ""responsableSede"": false, ""usuarios"": []}'::jsonb, 'organizacion,evento,descripcion,fecha_evento,hora_evento,prioridad,sede,enlace,destino,nombre_visitante,identificacion_visitante,anfitrion,fecha_visita,fecha_vencimiento,usuario_accion,estado_solicitud,motivo,objeto', '{{evento}} · {{organizacion}}', '{{descripcion}}' || chr(10) || 'Fecha: {{fecha_evento}} a las {{hora_evento}} (hora de la sede).' || chr(10) || 'Estado actual: {{estado_solicitud}}' || chr(10) || 'Ingresa a ConecsIA para consultar y gestionar el registro.', false, false, 200, true),
  ('objeto.revocado', 'Objetos', 'Autorización de vehículo o dispositivo revocada', 'Se revocó la autorización de un vehículo o dispositivo.', 'Media', false, true, true, false, true, '{""permisos"": [], ""responsable"": true, ""solicitante"": true, ""responsablesArea"": false, ""responsableSede"": false, ""usuarios"": []}'::jsonb, 'organizacion,evento,descripcion,fecha_evento,hora_evento,prioridad,sede,enlace,destino,nombre_visitante,identificacion_visitante,anfitrion,fecha_visita,fecha_vencimiento,usuario_accion,estado_solicitud,motivo,objeto', '{{evento}} · {{organizacion}}', '{{descripcion}}' || chr(10) || 'Fecha: {{fecha_evento}} a las {{hora_evento}} (hora de la sede).' || chr(10) || 'Estado actual: {{estado_solicitud}}' || chr(10) || 'Ingresa a ConecsIA para consultar y gestionar el registro.', false, false, 210, true),
  ('ingreso.sin_autorizacion', 'Seguridad', 'Intento de ingreso sin autorización', 'Se denegó un ingreso por no tener una autorización vigente.', 'Alta', true, true, true, false, true, '{""permisos"": [{""modulo"": ""alertas"", ""accion"": ""Editar""}], ""responsable"": false, ""solicitante"": false, ""responsablesArea"": false, ""responsableSede"": false, ""usuarios"": []}'::jsonb, 'organizacion,evento,descripcion,fecha_evento,hora_evento,prioridad,sede,enlace,destino,nombre_visitante,identificacion_visitante,anfitrion,fecha_visita,fecha_vencimiento,usuario_accion,estado_solicitud,motivo,punto_acceso', '{{evento}} · {{organizacion}}', '{{descripcion}}' || chr(10) || 'Fecha: {{fecha_evento}} a las {{hora_evento}} (hora de la sede).' || chr(10) || 'Estado actual: {{estado_solicitud}}' || chr(10) || 'Ingresa a ConecsIA para consultar y gestionar el registro.', false, false, 220, true),
  ('ingreso.fuera_horario', 'Seguridad', 'Intento de ingreso fuera del horario autorizado', 'Ingreso denegado o registrado fuera del horario autorizado.', 'Media', true, true, true, false, true, '{""permisos"": [{""modulo"": ""alertas"", ""accion"": ""Editar""}], ""responsable"": true, ""solicitante"": false, ""responsablesArea"": false, ""responsableSede"": false, ""usuarios"": []}'::jsonb, 'organizacion,evento,descripcion,fecha_evento,hora_evento,prioridad,sede,enlace,destino,nombre_visitante,identificacion_visitante,anfitrion,fecha_visita,fecha_vencimiento,usuario_accion,estado_solicitud,motivo,punto_acceso', '{{evento}} · {{organizacion}}', '{{descripcion}}' || chr(10) || 'Fecha: {{fecha_evento}} a las {{hora_evento}} (hora de la sede).' || chr(10) || 'Estado actual: {{estado_solicitud}}' || chr(10) || 'Ingresa a ConecsIA para consultar y gestionar el registro.', false, false, 230, true),
  ('seguridad.acceso_revocado', 'Seguridad', 'Intento de acceso con autorización revocada', 'Se intentó ingresar con un acceso revocado.', 'Alta', true, true, true, false, true, '{""permisos"": [{""modulo"": ""alertas"", ""accion"": ""Editar""}], ""responsable"": true, ""solicitante"": false, ""responsablesArea"": false, ""responsableSede"": false, ""usuarios"": []}'::jsonb, 'organizacion,evento,descripcion,fecha_evento,hora_evento,prioridad,sede,enlace,destino,nombre_visitante,identificacion_visitante,anfitrion,fecha_visita,fecha_vencimiento,usuario_accion,estado_solicitud,motivo,punto_acceso', '{{evento}} · {{organizacion}}', '{{descripcion}}' || chr(10) || 'Fecha: {{fecha_evento}} a las {{hora_evento}} (hora de la sede).' || chr(10) || 'Estado actual: {{estado_solicitud}}' || chr(10) || 'Ingresa a ConecsIA para consultar y gestionar el registro.', false, false, 240, true),
  ('seguridad.qr_reutilizado', 'Seguridad', 'Intento de reutilización de QR', 'Se intentó usar de nuevo un acceso de ingreso único ya utilizado.', 'Alta', true, true, true, false, true, '{""permisos"": [{""modulo"": ""alertas"", ""accion"": ""Editar""}], ""responsable"": false, ""solicitante"": false, ""responsablesArea"": false, ""responsableSede"": false, ""usuarios"": []}'::jsonb, 'organizacion,evento,descripcion,fecha_evento,hora_evento,prioridad,sede,enlace,destino,nombre_visitante,identificacion_visitante,anfitrion,fecha_visita,fecha_vencimiento,usuario_accion,estado_solicitud,motivo,punto_acceso', '{{evento}} · {{organizacion}}', '{{descripcion}}' || chr(10) || 'Fecha: {{fecha_evento}} a las {{hora_evento}} (hora de la sede).' || chr(10) || 'Estado actual: {{estado_solicitud}}' || chr(10) || 'Ingresa a ConecsIA para consultar y gestionar el registro.', false, false, 250, true),
  ('permanencia.prolongada', 'Seguridad', 'Permanencia prolongada', 'Una persona lleva dentro más tiempo que el umbral configurado.', 'Alta', true, true, true, false, true, '{""permisos"": [{""modulo"": ""alertas"", ""accion"": ""Editar""}], ""responsable"": true, ""solicitante"": false, ""responsablesArea"": false, ""responsableSede"": false, ""usuarios"": []}'::jsonb, 'organizacion,evento,descripcion,fecha_evento,hora_evento,prioridad,sede,enlace,destino,nombre_visitante,identificacion_visitante,anfitrion,fecha_visita,fecha_vencimiento,usuario_accion,estado_solicitud,motivo,hora_llegada,punto_acceso', '{{evento}} · {{organizacion}}', '{{descripcion}}' || chr(10) || 'Fecha: {{fecha_evento}} a las {{hora_evento}} (hora de la sede).' || chr(10) || 'Estado actual: {{estado_solicitud}}' || chr(10) || 'Ingresa a ConecsIA para consultar y gestionar el registro.', true, true, 260, true)
ON CONFLICT (codigo) DO NOTHING;");

            // Módulo de configuración de notificaciones (sección de Administración). Se concede con todas sus acciones a los roles
            // que ya administran la organización (Organizaciones·Editar), igual que «Marca y correo». La bandeja usa el módulo «alertas».
            migrationBuilder.Sql("""
                INSERT INTO public.app_modulos (codigo, nombre, descripcion, ruta, icono, orden, activo, creado_en) VALUES
                  ('config_notificaciones', 'Alertas y notificaciones', 'Eventos, destinatarios, plantillas de correo e historial de envíos.', '/administracion/notificaciones', 'alertas', 96, true, now())
                ON CONFLICT (codigo) DO NOTHING;
                UPDATE public.app_modulos SET ruta = '/alertas', descripcion = 'Bandeja de alertas: revisar y cerrar alertas operativas y de seguridad.' WHERE codigo = 'alertas';

                INSERT INTO public.modulos_permisos (id_organizacion, id_rol, id_app_modulo, asignado_en, puede_consultar, puede_anadir, puede_editar)
                SELECT mp.id_organizacion, mp.id_rol, nuevo.id_app_modulo, now(), true, true, true
                FROM public.modulos_permisos mp
                JOIN public.app_modulos org ON org.id_app_modulo = mp.id_app_modulo AND org.codigo = 'organizaciones'
                CROSS JOIN public.app_modulos nuevo
                WHERE nuevo.codigo = 'config_notificaciones' AND mp.puede_editar
                ON CONFLICT (id_rol, id_app_modulo) DO NOTHING;
                """);

            // Historiales de solo inserción (mismo mecanismo que auditoria y movimiento_objeto).
            migrationBuilder.Sql("""
                CREATE TRIGGER tr_alerta_transicion_inmutable BEFORE UPDATE OR DELETE ON public.alerta_transicion
                  FOR EACH ROW EXECUTE FUNCTION public.impedir_modificacion_historial();
                CREATE TRIGGER tr_plantilla_notificacion_version_inmutable BEFORE UPDATE OR DELETE ON public.plantilla_notificacion_version
                  FOR EACH ROW EXECUTE FUNCTION public.impedir_modificacion_historial();
                CREATE TRIGGER tr_envio_correo_intento_inmutable BEFORE UPDATE OR DELETE ON public.envio_correo_intento
                  FOR EACH ROW EXECUTE FUNCTION public.impedir_modificacion_historial();
                CREATE TRIGGER tr_notificacion_evento_inmutable BEFORE UPDATE OR DELETE ON public.notificacion_evento
                  FOR EACH ROW EXECUTE FUNCTION public.impedir_modificacion_historial();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS tr_alerta_transicion_inmutable ON public.alerta_transicion;
                DELETE FROM public.modulos_permisos WHERE id_app_modulo IN (SELECT id_app_modulo FROM public.app_modulos WHERE codigo = 'config_notificaciones');
                DELETE FROM public.app_modulos WHERE codigo = 'config_notificaciones';
                UPDATE public.app_modulos SET ruta = NULL, descripcion = 'Alertas y notificaciones.' WHERE codigo = 'alertas';
                """);
            migrationBuilder.DropForeignKey(
                name: "FK_alerta_transicion_alerta_id_organizacion_id_alerta",
                schema: "public",
                table: "alerta_transicion");

            migrationBuilder.DropForeignKey(
                name: "FK_notificacion_usuario_id_usuario",
                schema: "public",
                table: "notificacion");

            migrationBuilder.DropForeignKey(
                name: "FK_plantilla_notificacion_evento_catalogo_evento",
                schema: "public",
                table: "plantilla_notificacion");

            migrationBuilder.DropTable(
                name: "envio_correo_intento",
                schema: "public");

            migrationBuilder.DropTable(
                name: "evento_configuracion",
                schema: "public");

            migrationBuilder.DropTable(
                name: "notificacion_evento",
                schema: "public");

            migrationBuilder.DropTable(
                name: "plantilla_notificacion_version",
                schema: "public");

            migrationBuilder.DropTable(
                name: "envio_correo",
                schema: "public");

            migrationBuilder.DropTable(
                name: "evento_notificacion",
                schema: "public");

            migrationBuilder.DropTable(
                name: "evento_catalogo",
                schema: "public");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_plantilla_notificacion_id_organizacion_id_plantilla",
                schema: "public",
                table: "plantilla_notificacion");

            migrationBuilder.DropIndex(
                name: "IX_plantilla_notificacion_evento",
                schema: "public",
                table: "plantilla_notificacion");

            migrationBuilder.DropIndex(
                name: "IX_plantilla_notificacion_id_organizacion_evento",
                schema: "public",
                table: "plantilla_notificacion");

            migrationBuilder.DropIndex(
                name: "IX_plantilla_notificacion_id_organizacion_id_plantilla",
                schema: "public",
                table: "plantilla_notificacion");

            migrationBuilder.DropCheckConstraint(
                name: "ck_plantilla_notificacion_canal",
                schema: "public",
                table: "plantilla_notificacion");

            migrationBuilder.DropIndex(
                name: "IX_notificacion_id_organizacion_id_notificacion",
                schema: "public",
                table: "notificacion");

            migrationBuilder.DropIndex(
                name: "IX_notificacion_id_organizacion_id_usuario_clave_grupo",
                schema: "public",
                table: "notificacion");

            migrationBuilder.DropIndex(
                name: "IX_notificacion_id_organizacion_id_usuario_leida_en_ultimo_eve~",
                schema: "public",
                table: "notificacion");

            migrationBuilder.DropIndex(
                name: "IX_notificacion_id_usuario",
                schema: "public",
                table: "notificacion");

            migrationBuilder.DropCheckConstraint(
                name: "ck_notificacion_conteo",
                schema: "public",
                table: "notificacion");

            migrationBuilder.DropCheckConstraint(
                name: "ck_notificacion_prioridad",
                schema: "public",
                table: "notificacion");

            migrationBuilder.DropIndex(
                name: "IX_alerta_transicion_id_organizacion_id_alerta_ocurrido_en",
                schema: "public",
                table: "alerta_transicion");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_alerta_id_organizacion_id_alerta",
                schema: "public",
                table: "alerta");

            migrationBuilder.DropIndex(
                name: "IX_alerta_id_organizacion_estado_generada_en",
                schema: "public",
                table: "alerta");

            migrationBuilder.DropIndex(
                name: "IX_alerta_id_organizacion_id_alerta",
                schema: "public",
                table: "alerta");

            migrationBuilder.DropIndex(
                name: "IX_alerta_id_organizacion_id_evento",
                schema: "public",
                table: "alerta");

            migrationBuilder.DropCheckConstraint(
                name: "ck_alerta_estado",
                schema: "public",
                table: "alerta");

            migrationBuilder.DropCheckConstraint(
                name: "ck_alerta_prioridad",
                schema: "public",
                table: "alerta");

            migrationBuilder.DropColumn(
                name: "actualizado_en",
                schema: "public",
                table: "plantilla_notificacion");

            migrationBuilder.DropColumn(
                name: "creado_en",
                schema: "public",
                table: "plantilla_notificacion");

            migrationBuilder.DropColumn(
                name: "id_usuario_actualiza",
                schema: "public",
                table: "plantilla_notificacion");

            migrationBuilder.DropColumn(
                name: "id_usuario_crea",
                schema: "public",
                table: "plantilla_notificacion");

            migrationBuilder.DropColumn(
                name: "nombre",
                schema: "public",
                table: "plantilla_notificacion");

            migrationBuilder.DropColumn(
                name: "version_actual",
                schema: "public",
                table: "plantilla_notificacion");

            migrationBuilder.DropColumn(
                name: "version_previsualizada",
                schema: "public",
                table: "plantilla_notificacion");

            migrationBuilder.DropColumn(
                name: "clave_grupo",
                schema: "public",
                table: "notificacion");

            migrationBuilder.DropColumn(
                name: "codigo_evento",
                schema: "public",
                table: "notificacion");

            migrationBuilder.DropColumn(
                name: "conteo",
                schema: "public",
                table: "notificacion");

            migrationBuilder.DropColumn(
                name: "enlace",
                schema: "public",
                table: "notificacion");

            migrationBuilder.DropColumn(
                name: "es_recordatorio",
                schema: "public",
                table: "notificacion");

            migrationBuilder.DropColumn(
                name: "id_usuario",
                schema: "public",
                table: "notificacion");

            migrationBuilder.DropColumn(
                name: "leida_en",
                schema: "public",
                table: "notificacion");

            migrationBuilder.DropColumn(
                name: "prioridad",
                schema: "public",
                table: "notificacion");

            migrationBuilder.DropColumn(
                name: "ultimo_evento_en",
                schema: "public",
                table: "notificacion");

            migrationBuilder.DropColumn(
                name: "cerrada_en",
                schema: "public",
                table: "alerta");

            migrationBuilder.DropColumn(
                name: "enlace",
                schema: "public",
                table: "alerta");

            migrationBuilder.DropColumn(
                name: "entidad",
                schema: "public",
                table: "alerta");

            migrationBuilder.DropColumn(
                name: "id_entidad",
                schema: "public",
                table: "alerta");

            migrationBuilder.DropColumn(
                name: "id_evento",
                schema: "public",
                table: "alerta");

            migrationBuilder.DropColumn(
                name: "id_usuario_cierra",
                schema: "public",
                table: "alerta");

            migrationBuilder.DropColumn(
                name: "id_usuario_revisa",
                schema: "public",
                table: "alerta");

            migrationBuilder.DropColumn(
                name: "prioridad",
                schema: "public",
                table: "alerta");

            migrationBuilder.DropColumn(
                name: "revisada_en",
                schema: "public",
                table: "alerta");

            migrationBuilder.DropColumn(
                name: "titulo",
                schema: "public",
                table: "alerta");

            migrationBuilder.DropColumn(
                name: "version",
                schema: "public",
                table: "alerta");

            migrationBuilder.RenameColumn(
                name: "id_alerta",
                schema: "public",
                table: "notificacion",
                newName: "id_plantilla");

            migrationBuilder.AlterColumn<string>(
                name: "evento",
                schema: "public",
                table: "plantilla_notificacion",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(80)",
                oldMaxLength: 80);

            migrationBuilder.AlterColumn<string>(
                name: "cuerpo",
                schema: "public",
                table: "plantilla_notificacion",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(10000)",
                oldMaxLength: 10000);

            migrationBuilder.AlterColumn<string>(
                name: "canal",
                schema: "public",
                table: "plantilla_notificacion",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20);

            migrationBuilder.AlterColumn<string>(
                name: "asunto",
                schema: "public",
                table: "plantilla_notificacion",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "titulo",
                schema: "public",
                table: "notificacion",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "mensaje",
                schema: "public",
                table: "notificacion",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(1000)",
                oldMaxLength: 1000);

            migrationBuilder.AlterColumn<int>(
                name: "id_notificacion",
                schema: "public",
                table: "notificacion",
                type: "integer",
                nullable: false,
                oldClrType: typeof(long),
                oldType: "bigint")
                .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn)
                .OldAnnotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn);

            migrationBuilder.AddColumn<string>(
                name: "evento",
                schema: "public",
                table: "notificacion",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AlterColumn<string>(
                name: "observacion",
                schema: "public",
                table: "alerta_transicion",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(1000)",
                oldMaxLength: 1000,
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "id_usuario_actor",
                schema: "public",
                table: "alerta_transicion",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "estado_nuevo",
                schema: "public",
                table: "alerta_transicion",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20);

            migrationBuilder.AlterColumn<string>(
                name: "estado_anterior",
                schema: "public",
                table: "alerta_transicion",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20);

            migrationBuilder.AlterColumn<string>(
                name: "tipo_alerta",
                schema: "public",
                table: "alerta",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(80)",
                oldMaxLength: 80);

            migrationBuilder.AlterColumn<int>(
                name: "id_sede",
                schema: "public",
                table: "alerta",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "estado",
                schema: "public",
                table: "alerta",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20);

            migrationBuilder.AlterColumn<string>(
                name: "clave_deduplicacion",
                schema: "public",
                table: "alerta",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.CreateTable(
                name: "notificacion_destinatario",
                schema: "public",
                columns: table => new
                {
                    id_destinatario = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    canal = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    direccion = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    enviado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    estado = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    id_notificacion = table.Column<int>(type: "integer", nullable: false),
                    id_organizacion = table.Column<int>(type: "integer", nullable: false),
                    id_persona = table.Column<int>(type: "integer", nullable: true),
                    id_usuario = table.Column<int>(type: "integer", nullable: true),
                    intentos = table.Column<int>(type: "integer", nullable: false),
                    leido_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ultimo_error = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notificacion_destinatario", x => x.id_destinatario);
                });
        }
    }
}
