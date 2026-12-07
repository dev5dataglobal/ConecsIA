using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class MarcaPorSedeYTipoDispositivoNormalizado : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_tipo_dispositivo_id_organizacion_nombre",
                schema: "public",
                table: "tipo_dispositivo");

            // Datos existentes (compatibilidad con el nuevo índice único sin distinguir mayúsculas ni espacios):
            // 1) el nombre visible se guarda recortado y con un solo espacio entre palabras;
            // 2) si dos tipos de la misma organización ya coincidían («Portátil» y «PORTATIL »), se conserva el más antiguo y a
            //    los demás se les agrega « (id N)» al nombre. No se fusionan ni se tocan sus dispositivos: el administrador decide.
            migrationBuilder.Sql("""
                UPDATE public.tipo_dispositivo
                   SET nombre = regexp_replace(btrim(nombre), '\s+', ' ', 'g')
                 WHERE nombre <> regexp_replace(btrim(nombre), '\s+', ' ', 'g');

                UPDATE public.tipo_dispositivo t
                   SET nombre = t.nombre || ' (id ' || t.id_tipo_dispositivo || ')'
                  FROM (SELECT id_tipo_dispositivo,
                               row_number() OVER (PARTITION BY id_organizacion, upper(nombre) ORDER BY id_tipo_dispositivo) AS orden
                          FROM public.tipo_dispositivo) d
                 WHERE d.id_tipo_dispositivo = t.id_tipo_dispositivo AND d.orden > 1;
                """);

            migrationBuilder.AddColumn<string>(
                name: "nombre_normalizado",
                schema: "public",
                table: "tipo_dispositivo",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: false,
                computedColumnSql: "upper(regexp_replace(btrim(nombre), '\\s+', ' ', 'g'))",
                stored: true);

            migrationBuilder.CreateTable(
                name: "marca_sede",
                schema: "public",
                columns: table => new
                {
                    id_sede = table.Column<int>(type: "integer", nullable: false),
                    nombre_comercial = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    color_primario = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: true),
                    color_secundario = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: true),
                    remitente_nombre = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    remitente_correo = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    pie_pagina = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    texto_bienvenida = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    texto_instrucciones = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    terminologia_destino = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    id_archivo_logo = table.Column<Guid>(type: "uuid", nullable: true),
                    creado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    actualizado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    id_usuario_actualiza = table.Column<int>(type: "integer", nullable: true),
                    id_organizacion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_marca_sede", x => x.id_sede);
                    table.CheckConstraint("ck_marca_sede_color_primario", "color_primario IS NULL OR color_primario ~ '^#[0-9A-Fa-f]{6}$'");
                    table.CheckConstraint("ck_marca_sede_color_secundario", "color_secundario IS NULL OR color_secundario ~ '^#[0-9A-Fa-f]{6}$'");
                    table.ForeignKey(
                        name: "FK_marca_sede_archivo_id_archivo_logo",
                        column: x => x.id_archivo_logo,
                        principalSchema: "public",
                        principalTable: "archivo",
                        principalColumn: "id_archivo",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_marca_sede_sede_id_organizacion_id_sede",
                        columns: x => new { x.id_organizacion, x.id_sede },
                        principalSchema: "public",
                        principalTable: "sede",
                        principalColumns: new[] { "id_organizacion", "id_sede" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_tipo_dispositivo_id_organizacion_nombre_normalizado",
                schema: "public",
                table: "tipo_dispositivo",
                columns: new[] { "id_organizacion", "nombre_normalizado" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_marca_sede_id_archivo_logo",
                schema: "public",
                table: "marca_sede",
                column: "id_archivo_logo");

            migrationBuilder.CreateIndex(
                name: "IX_marca_sede_id_organizacion_id_sede",
                schema: "public",
                table: "marca_sede",
                columns: new[] { "id_organizacion", "id_sede" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "marca_sede",
                schema: "public");

            migrationBuilder.DropIndex(
                name: "IX_tipo_dispositivo_id_organizacion_nombre_normalizado",
                schema: "public",
                table: "tipo_dispositivo");

            migrationBuilder.DropColumn(
                name: "nombre_normalizado",
                schema: "public",
                table: "tipo_dispositivo");

            migrationBuilder.CreateIndex(
                name: "IX_tipo_dispositivo_id_organizacion_nombre",
                schema: "public",
                table: "tipo_dispositivo",
                columns: new[] { "id_organizacion", "nombre" },
                unique: true);
        }
    }
}
