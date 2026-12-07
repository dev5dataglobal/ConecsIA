using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class PreautorizacionesInvitaciones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "exige_invitacion",
                schema: "public",
                table: "plantilla_categoria_acceso",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "rol_destinatario",
                schema: "public",
                table: "notificacion_acceso",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "exige_invitacion",
                schema: "public",
                table: "categoria_acceso",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // RF-12 (ADR-037): la categoría «Visitante» (código VISITANTE) exige invitación en organizaciones y plantillas existentes.
            // Configurable por categoría: no cambia ningún registro ya creado (solo los nuevos generan invitación).
            migrationBuilder.Sql("UPDATE public.categoria_acceso SET exige_invitacion = true WHERE codigo = 'VISITANTE';");
            migrationBuilder.Sql("UPDATE public.plantilla_categoria_acceso SET exige_invitacion = true WHERE codigo = 'VISITANTE';");

            migrationBuilder.CreateTable(
                name: "invitacion_acceso",
                schema: "public",
                columns: table => new
                {
                    id_invitacion = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_autorizacion = table.Column<int>(type: "integer", nullable: false),
                    estado = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    token_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    token_expira_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    correo_destino = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                    telefono_destino = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    enviada_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    envios = table.Column<int>(type: "integer", nullable: false),
                    datos_enviados = table.Column<string>(type: "jsonb", maxLength: 2000, nullable: true),
                    respuesta = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    respondida_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    motivo_rechazo = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    id_usuario_crea = table.Column<int>(type: "integer", nullable: false),
                    creado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    actualizado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    id_organizacion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_invitacion_acceso", x => x.id_invitacion);
                    table.UniqueConstraint("AK_invitacion_acceso_id_organizacion_id_invitacion", x => new { x.id_organizacion, x.id_invitacion });
                    table.CheckConstraint("ck_invitacion_acceso_envios", "envios >= 0");
                    table.CheckConstraint("ck_invitacion_acceso_estado", "estado IN ('PendienteEnvio','PendienteConfirmacion','Aceptada','Rechazada','ConInconsistencias','EnCorreccion','Vencida','Cancelada','IngresoRegistrado')");
                    table.CheckConstraint("ck_invitacion_acceso_respuesta", "respuesta IS NULL OR respuesta IN ('Aceptada','Rechazada','Inconsistencia')");
                    table.ForeignKey(
                        name: "FK_invitacion_acceso_autorizacion_id_organizacion_id_autorizac~",
                        columns: x => new { x.id_organizacion, x.id_autorizacion },
                        principalSchema: "public",
                        principalTable: "autorizacion",
                        principalColumns: new[] { "id_organizacion", "id_autorizacion" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_invitacion_acceso_usuario_id_usuario_crea",
                        column: x => x.id_usuario_crea,
                        principalSchema: "public",
                        principalTable: "usuario",
                        principalColumn: "id_usuario",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "invitacion_acceso_transicion",
                schema: "public",
                columns: table => new
                {
                    id_transicion = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_invitacion = table.Column<int>(type: "integer", nullable: false),
                    estado_anterior = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    estado_nuevo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    actor_tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    id_usuario_actor = table.Column<int>(type: "integer", nullable: true),
                    observacion = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ocurrido_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    id_organizacion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_invitacion_acceso_transicion", x => x.id_transicion);
                    table.CheckConstraint("ck_invitacion_acceso_transicion_actor", "actor_tipo IN ('Usuario','Visitante','Sistema')");
                    table.CheckConstraint("ck_invitacion_acceso_transicion_estado", "estado_nuevo IN ('PendienteEnvio','PendienteConfirmacion','Aceptada','Rechazada','ConInconsistencias','EnCorreccion','Vencida','Cancelada','IngresoRegistrado')");
                    table.ForeignKey(
                        name: "FK_invitacion_acceso_transicion_invitacion_acceso_id_organizac~",
                        columns: x => new { x.id_organizacion, x.id_invitacion },
                        principalSchema: "public",
                        principalTable: "invitacion_acceso",
                        principalColumns: new[] { "id_organizacion", "id_invitacion" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_invitacion_acceso_transicion_usuario_id_usuario_actor",
                        column: x => x.id_usuario_actor,
                        principalSchema: "public",
                        principalTable: "usuario",
                        principalColumn: "id_usuario",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "invitacion_correccion",
                schema: "public",
                columns: table => new
                {
                    id_correccion = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_invitacion = table.Column<int>(type: "integer", nullable: false),
                    id_usuario = table.Column<int>(type: "integer", nullable: false),
                    valores_anteriores = table.Column<string>(type: "jsonb", maxLength: 2000, nullable: false),
                    valores_nuevos = table.Column<string>(type: "jsonb", maxLength: 2000, nullable: false),
                    observacion = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    corregida_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    id_organizacion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_invitacion_correccion", x => x.id_correccion);
                    table.ForeignKey(
                        name: "FK_invitacion_correccion_invitacion_acceso_id_organizacion_id_~",
                        columns: x => new { x.id_organizacion, x.id_invitacion },
                        principalSchema: "public",
                        principalTable: "invitacion_acceso",
                        principalColumns: new[] { "id_organizacion", "id_invitacion" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_invitacion_correccion_usuario_id_usuario",
                        column: x => x.id_usuario,
                        principalSchema: "public",
                        principalTable: "usuario",
                        principalColumn: "id_usuario",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "invitacion_inconsistencia",
                schema: "public",
                columns: table => new
                {
                    id_inconsistencia = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_invitacion = table.Column<int>(type: "integer", nullable: false),
                    campo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    valor_registrado = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    valor_sugerido = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    comentario = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    reportada_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    resuelta_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    id_usuario_resuelve = table.Column<int>(type: "integer", nullable: true),
                    id_correccion = table.Column<int>(type: "integer", nullable: true),
                    id_organizacion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_invitacion_inconsistencia", x => x.id_inconsistencia);
                    table.CheckConstraint("ck_invitacion_inconsistencia_campo", "campo IN ('Nombre','Identificacion','Fecha','Horario','Ubicacion','Unidad','Responsable','Motivo')");
                    table.CheckConstraint("ck_invitacion_inconsistencia_estado", "estado IN ('Pendiente','Resuelta')");
                    table.CheckConstraint("ck_invitacion_inconsistencia_resuelta", "(estado = 'Pendiente' AND resuelta_en IS NULL) OR (estado = 'Resuelta' AND resuelta_en IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_invitacion_inconsistencia_invitacion_acceso_id_organizacion~",
                        columns: x => new { x.id_organizacion, x.id_invitacion },
                        principalSchema: "public",
                        principalTable: "invitacion_acceso",
                        principalColumns: new[] { "id_organizacion", "id_invitacion" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_invitacion_inconsistencia_invitacion_correccion_id_correcci~",
                        column: x => x.id_correccion,
                        principalSchema: "public",
                        principalTable: "invitacion_correccion",
                        principalColumn: "id_correccion",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_invitacion_inconsistencia_usuario_id_usuario_resuelve",
                        column: x => x.id_usuario_resuelve,
                        principalSchema: "public",
                        principalTable: "usuario",
                        principalColumn: "id_usuario",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_notificacion_acceso_rol",
                schema: "public",
                table: "notificacion_acceso",
                sql: "rol_destinatario IS NULL OR rol_destinatario IN ('Visitante','Responsable','Solicitante')");

            migrationBuilder.CreateIndex(
                name: "IX_invitacion_acceso_id_organizacion_estado",
                schema: "public",
                table: "invitacion_acceso",
                columns: new[] { "id_organizacion", "estado" });

            migrationBuilder.CreateIndex(
                name: "IX_invitacion_acceso_id_organizacion_id_autorizacion",
                schema: "public",
                table: "invitacion_acceso",
                columns: new[] { "id_organizacion", "id_autorizacion" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_invitacion_acceso_id_organizacion_id_invitacion",
                schema: "public",
                table: "invitacion_acceso",
                columns: new[] { "id_organizacion", "id_invitacion" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_invitacion_acceso_id_usuario_crea",
                schema: "public",
                table: "invitacion_acceso",
                column: "id_usuario_crea");

            migrationBuilder.CreateIndex(
                name: "IX_invitacion_acceso_token_hash",
                schema: "public",
                table: "invitacion_acceso",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_invitacion_acceso_transicion_id_organizacion_id_invitacion_~",
                schema: "public",
                table: "invitacion_acceso_transicion",
                columns: new[] { "id_organizacion", "id_invitacion", "ocurrido_en" });

            migrationBuilder.CreateIndex(
                name: "IX_invitacion_acceso_transicion_id_usuario_actor",
                schema: "public",
                table: "invitacion_acceso_transicion",
                column: "id_usuario_actor");

            migrationBuilder.CreateIndex(
                name: "IX_invitacion_correccion_id_organizacion_id_invitacion_corregi~",
                schema: "public",
                table: "invitacion_correccion",
                columns: new[] { "id_organizacion", "id_invitacion", "corregida_en" });

            migrationBuilder.CreateIndex(
                name: "IX_invitacion_correccion_id_usuario",
                schema: "public",
                table: "invitacion_correccion",
                column: "id_usuario");

            migrationBuilder.CreateIndex(
                name: "IX_invitacion_inconsistencia_id_correccion",
                schema: "public",
                table: "invitacion_inconsistencia",
                column: "id_correccion");

            migrationBuilder.CreateIndex(
                name: "IX_invitacion_inconsistencia_id_organizacion_id_invitacion_est~",
                schema: "public",
                table: "invitacion_inconsistencia",
                columns: new[] { "id_organizacion", "id_invitacion", "estado" });

            migrationBuilder.CreateIndex(
                name: "IX_invitacion_inconsistencia_id_usuario_resuelve",
                schema: "public",
                table: "invitacion_inconsistencia",
                column: "id_usuario_resuelve");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "invitacion_acceso_transicion",
                schema: "public");

            migrationBuilder.DropTable(
                name: "invitacion_inconsistencia",
                schema: "public");

            migrationBuilder.DropTable(
                name: "invitacion_correccion",
                schema: "public");

            migrationBuilder.DropTable(
                name: "invitacion_acceso",
                schema: "public");

            migrationBuilder.DropCheckConstraint(
                name: "ck_notificacion_acceso_rol",
                schema: "public",
                table: "notificacion_acceso");

            migrationBuilder.DropColumn(
                name: "exige_invitacion",
                schema: "public",
                table: "plantilla_categoria_acceso");

            migrationBuilder.DropColumn(
                name: "rol_destinatario",
                schema: "public",
                table: "notificacion_acceso");

            migrationBuilder.DropColumn(
                name: "exige_invitacion",
                schema: "public",
                table: "categoria_acceso");
        }
    }
}
