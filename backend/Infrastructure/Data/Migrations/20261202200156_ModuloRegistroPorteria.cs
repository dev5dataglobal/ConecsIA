using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Data.Migrations
{
    /// <summary>
    /// Módulo «Registro» (grupo Gestión): validar el QR en portería, registrar entrada y salida y ver quién está dentro.
    /// La validación del QR deja de pertenecer a Control de accesos; para no quitar acceso a nadie, cada rol con
    /// «control_accesos» recibe «registro» con las mismas acciones. Solo datos: no cambia el esquema.
    /// </summary>
    public partial class ModuloRegistroPorteria : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO public.app_modulos (codigo, nombre, descripcion, ruta, icono, orden, activo, creado_en) VALUES
                  ('registro', 'Registro', 'Portería: escanear el QR, registrar entradas y salidas y ver quién está dentro.', '/registro', 'qr', 25, true, now())
                ON CONFLICT (codigo) DO NOTHING;

                INSERT INTO public.modulos_permisos (id_organizacion, id_rol, id_app_modulo, asignado_en, puede_consultar, puede_anadir, puede_editar)
                SELECT mp.id_organizacion, mp.id_rol, nuevo.id_app_modulo, now(), mp.puede_consultar, mp.puede_anadir, mp.puede_editar
                FROM public.modulos_permisos mp
                JOIN public.app_modulos viejo ON viejo.id_app_modulo = mp.id_app_modulo AND viejo.codigo = 'control_accesos'
                CROSS JOIN public.app_modulos nuevo
                WHERE nuevo.codigo = 'registro'
                ON CONFLICT (id_rol, id_app_modulo) DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM public.modulos_permisos WHERE id_app_modulo IN (SELECT id_app_modulo FROM public.app_modulos WHERE codigo = 'registro');
                DELETE FROM public.app_modulos WHERE codigo = 'registro';
                """);
        }
    }
}
