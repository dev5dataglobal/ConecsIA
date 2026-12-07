using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class GestionVehiculosDispositivos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "id_autorizacion_objeto_anterior",
                schema: "public",
                table: "autorizacion_objeto",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_autorizacion_objeto_id_organizacion_id_autorizacion_objeto_~",
                schema: "public",
                table: "autorizacion_objeto",
                columns: new[] { "id_organizacion", "id_autorizacion_objeto_anterior" },
                unique: true,
                filter: "id_autorizacion_objeto_anterior IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_autorizacion_objeto_autorizacion_objeto_id_organizacion_id_~",
                schema: "public",
                table: "autorizacion_objeto",
                columns: new[] { "id_organizacion", "id_autorizacion_objeto_anterior" },
                principalSchema: "public",
                principalTable: "autorizacion_objeto",
                principalColumns: new[] { "id_organizacion", "id_autorizacion_objeto" },
                onDelete: ReferentialAction.Restrict);

            // Un mismo vehículo o dispositivo no puede tener dos solicitudes activas (Pendiente o Aprobada) en el mismo registro de
            // acceso, aunque se pidan a la vez desde Control de accesos y desde su módulo. Si ya existen duplicados, la migración se
            // detiene con un mensaje explícito: se revisan a mano (no se modifica el historial en silencio).
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM public.autorizacion_objeto
                        WHERE id_autorizacion IS NOT NULL AND estado IN ('Pendiente', 'Aprobada')
                        GROUP BY id_organizacion, id_autorizacion, tipo_objeto, COALESCE(id_vehiculo, id_dispositivo)
                        HAVING count(*) > 1)
                    THEN
                        RAISE EXCEPTION 'Hay vehículos o dispositivos con más de una solicitud Pendiente/Aprobada en el mismo registro de acceso. Revíselos antes de aplicar la migración.';
                    END IF;
                END $$;
                CREATE UNIQUE INDEX ux_autorizacion_objeto_activa_por_registro
                    ON public.autorizacion_objeto (id_organizacion, id_autorizacion, tipo_objeto, COALESCE(id_vehiculo, id_dispositivo))
                    WHERE id_autorizacion IS NOT NULL AND estado IN ('Pendiente', 'Aprobada');
                """);

            // Vehículos y Dispositivos pasan a tener pantalla propia (antes solo concedían permisos).
            migrationBuilder.Sql("""
                UPDATE public.app_modulos SET ruta = '/vehiculos', descripcion = 'Vehículos de las personas y sus autorizaciones de ingreso.' WHERE codigo = 'vehiculos';
                UPDATE public.app_modulos SET ruta = '/dispositivos', descripcion = 'Dispositivos de las personas y sus autorizaciones de ingreso.' WHERE codigo = 'dispositivos';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP INDEX IF EXISTS public.ux_autorizacion_objeto_activa_por_registro;
                UPDATE public.app_modulos SET ruta = NULL WHERE codigo IN ('vehiculos', 'dispositivos');
                """);
            migrationBuilder.DropForeignKey(
                name: "FK_autorizacion_objeto_autorizacion_objeto_id_organizacion_id_~",
                schema: "public",
                table: "autorizacion_objeto");

            migrationBuilder.DropIndex(
                name: "IX_autorizacion_objeto_id_organizacion_id_autorizacion_objeto_~",
                schema: "public",
                table: "autorizacion_objeto");

            migrationBuilder.DropColumn(
                name: "id_autorizacion_objeto_anterior",
                schema: "public",
                table: "autorizacion_objeto");
        }
    }
}
