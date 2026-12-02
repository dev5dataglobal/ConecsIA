using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class EstadoRecuperacionContrasena : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_recuperacion_contrasena_id_usuario",
                schema: "public",
                table: "recuperacion_contrasena");

            migrationBuilder.AddColumn<DateTime>(
                name: "anulada_en",
                schema: "public",
                table: "recuperacion_contrasena",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "estado",
                schema: "public",
                table: "recuperacion_contrasena",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Pendiente");

            // Antes, usado_en se marcaba tanto al usar el enlace como al anularlo por una solicitud nueva: no se
            // distinguen, así que esas filas quedan «Utilizada» (en ambos casos el enlace ya no sirve).
            migrationBuilder.Sql("UPDATE public.recuperacion_contrasena SET estado = 'Utilizada' WHERE usado_en IS NOT NULL;");

            migrationBuilder.CreateIndex(
                name: "IX_recuperacion_contrasena_id_usuario_creado_en",
                schema: "public",
                table: "recuperacion_contrasena",
                columns: new[] { "id_usuario", "creado_en" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_recuperacion_contrasena_estado",
                schema: "public",
                table: "recuperacion_contrasena",
                sql: "estado IN ('Pendiente', 'Utilizada', 'Anulada')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_recuperacion_contrasena_id_usuario_creado_en",
                schema: "public",
                table: "recuperacion_contrasena");

            migrationBuilder.DropCheckConstraint(
                name: "ck_recuperacion_contrasena_estado",
                schema: "public",
                table: "recuperacion_contrasena");

            migrationBuilder.DropColumn(
                name: "anulada_en",
                schema: "public",
                table: "recuperacion_contrasena");

            migrationBuilder.DropColumn(
                name: "estado",
                schema: "public",
                table: "recuperacion_contrasena");

            migrationBuilder.CreateIndex(
                name: "IX_recuperacion_contrasena_id_usuario",
                schema: "public",
                table: "recuperacion_contrasena",
                column: "id_usuario");
        }
    }
}
