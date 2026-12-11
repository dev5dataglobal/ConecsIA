using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class ModuloReportes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Gestión → Reportes (RF-24, ADR-039). Sin cambios de esquema: alta del módulo en el catálogo y concesión de
            // Consultar (la única acción con sentido: los reportes no crean ni editan datos) a los roles que ya administran la
            // organización (Organizaciones·Editar) o consultan la auditoría (perfil Auditor). El resto se asigna desde Perfiles.
            migrationBuilder.Sql("""
                INSERT INTO public.app_modulos (codigo, nombre, descripcion, ruta, icono, orden, activo, creado_en) VALUES
                  ('reportes', 'Reportes', 'Reportes de visitas, accesos, autorizaciones, vehículos y auditoría con exportación a Excel y PDF.', '/reportes', 'reportes', 105, true, now())
                ON CONFLICT (codigo) DO NOTHING;

                INSERT INTO public.modulos_permisos (id_organizacion, id_rol, id_app_modulo, asignado_en, puede_consultar, puede_anadir, puede_editar)
                SELECT DISTINCT mp.id_organizacion, mp.id_rol, nuevo.id_app_modulo, now(), true, false, false
                FROM public.modulos_permisos mp
                JOIN public.app_modulos origen ON origen.id_app_modulo = mp.id_app_modulo
                CROSS JOIN public.app_modulos nuevo
                WHERE nuevo.codigo = 'reportes'
                  AND ((origen.codigo = 'organizaciones' AND mp.puede_editar) OR (origen.codigo = 'auditoria' AND mp.puede_consultar))
                ON CONFLICT (id_rol, id_app_modulo) DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM public.modulos_permisos WHERE id_app_modulo IN (SELECT id_app_modulo FROM public.app_modulos WHERE codigo = 'reportes');
                DELETE FROM public.app_modulos WHERE codigo = 'reportes';
                """);
        }
    }
}
