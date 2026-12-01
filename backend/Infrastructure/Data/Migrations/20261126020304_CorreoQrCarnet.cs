using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class CorreoQrCarnet : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "jti",
                schema: "public",
                table: "token_qr",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "motivo_revocacion",
                schema: "public",
                table: "token_qr",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "carga",
                schema: "public",
                table: "outbox",
                type: "character varying(20000)",
                maxLength: 20000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(2000)",
                oldMaxLength: 2000);

            migrationBuilder.AddColumn<DateTime>(
                name: "creado_en",
                schema: "public",
                table: "outbox",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "ultimo_error",
                schema: "public",
                table: "outbox",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "marca_organizacion",
                schema: "public",
                columns: table => new
                {
                    id_organizacion = table.Column<int>(type: "integer", nullable: false),
                    nombre_comercial = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    color_primario = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                    color_secundario = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                    remitente_nombre = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    remitente_correo = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    pie_pagina = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    texto_bienvenida = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    texto_instrucciones = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    idioma = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    actualizado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    id_usuario_actualiza = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_marca_organizacion", x => x.id_organizacion);
                });

            migrationBuilder.CreateTable(
                name: "notificacion_acceso",
                schema: "public",
                columns: table => new
                {
                    id_notificacion_acceso = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_autorizacion = table.Column<int>(type: "integer", nullable: false),
                    canal = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    tipo = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    destino = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    estado = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    intentos = table.Column<int>(type: "integer", nullable: false),
                    ultimo_error = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    id_usuario_solicita = table.Column<int>(type: "integer", nullable: true),
                    creado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    enviado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    id_organizacion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notificacion_acceso", x => x.id_notificacion_acceso);
                });

            migrationBuilder.CreateTable(
                name: "validacion_acceso",
                schema: "public",
                columns: table => new
                {
                    id_validacion_acceso = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_autorizacion = table.Column<int>(type: "integer", nullable: true),
                    id_usuario = table.Column<int>(type: "integer", nullable: false),
                    id_sede = table.Column<int>(type: "integer", nullable: true),
                    id_punto_acceso = table.Column<int>(type: "integer", nullable: true),
                    resultado = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    motivo = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    escaneado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    dispositivo = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    id_organizacion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_validacion_acceso", x => x.id_validacion_acceso);
                });

            migrationBuilder.CreateIndex(
                name: "IX_token_qr_id_organizacion_id_autorizacion_estado",
                schema: "public",
                table: "token_qr",
                columns: new[] { "id_organizacion", "id_autorizacion", "estado" });

            migrationBuilder.CreateIndex(
                name: "IX_outbox_estado_disponible_en",
                schema: "public",
                table: "outbox",
                columns: new[] { "estado", "disponible_en" });

            migrationBuilder.CreateIndex(
                name: "IX_outbox_id_organizacion",
                schema: "public",
                table: "outbox",
                column: "id_organizacion");

            migrationBuilder.CreateIndex(
                name: "IX_notificacion_acceso_id_organizacion_id_autorizacion_creado_~",
                schema: "public",
                table: "notificacion_acceso",
                columns: new[] { "id_organizacion", "id_autorizacion", "creado_en" });

            migrationBuilder.CreateIndex(
                name: "IX_validacion_acceso_id_organizacion_escaneado_en",
                schema: "public",
                table: "validacion_acceso",
                columns: new[] { "id_organizacion", "escaneado_en" });

            migrationBuilder.CreateIndex(
                name: "IX_validacion_acceso_id_organizacion_id_autorizacion_escaneado~",
                schema: "public",
                table: "validacion_acceso",
                columns: new[] { "id_organizacion", "id_autorizacion", "escaneado_en" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "marca_organizacion",
                schema: "public");

            migrationBuilder.DropTable(
                name: "notificacion_acceso",
                schema: "public");

            migrationBuilder.DropTable(
                name: "validacion_acceso",
                schema: "public");

            migrationBuilder.DropIndex(
                name: "IX_token_qr_id_organizacion_id_autorizacion_estado",
                schema: "public",
                table: "token_qr");

            migrationBuilder.DropIndex(
                name: "IX_outbox_estado_disponible_en",
                schema: "public",
                table: "outbox");

            migrationBuilder.DropIndex(
                name: "IX_outbox_id_organizacion",
                schema: "public",
                table: "outbox");

            migrationBuilder.DropColumn(
                name: "jti",
                schema: "public",
                table: "token_qr");

            migrationBuilder.DropColumn(
                name: "motivo_revocacion",
                schema: "public",
                table: "token_qr");

            migrationBuilder.DropColumn(
                name: "creado_en",
                schema: "public",
                table: "outbox");

            migrationBuilder.DropColumn(
                name: "ultimo_error",
                schema: "public",
                table: "outbox");

            migrationBuilder.AlterColumn<string>(
                name: "carga",
                schema: "public",
                table: "outbox",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(20000)",
                oldMaxLength: 20000);
        }
    }
}
