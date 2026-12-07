using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Data.Migrations
{
    /// <summary>
    /// Reorganización de la navegación (ADR-033). Solo datos del catálogo app_modulos: no cambia el esquema ni los permisos.
    /// - «personas» pasa a ser la sección Personas del módulo Registro (/registro/personas).
    /// - «sedes» habilita en Administración «Sedes y áreas» y «Puntos de acceso» (/administracion/sedes).
    /// - «organizaciones» habilita también «Marca y correo».
    /// Ningún rol pierde ni gana acciones: modulos_permisos no se toca.
    /// </summary>
    public partial class ReorganizacionNavegacionRegistroAdministracion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE public.app_modulos SET ruta = '/registro/personas',
                  descripcion = 'Sección Personas del módulo Registro: registro reutilizable de personas y «Gestionar acceso».'
                WHERE codigo = 'personas';
                UPDATE public.app_modulos SET nombre = 'Sedes y áreas', ruta = '/administracion/sedes', icono = 'sede',
                  descripcion = 'Administración: sedes y sus áreas, y puntos de acceso.'
                WHERE codigo = 'sedes';
                UPDATE public.app_modulos SET
                  descripcion = 'Datos de la organización y su marca y correo; el administrador de plataforma gestiona todas.'
                WHERE codigo = 'organizaciones';
                UPDATE public.app_modulos SET
                  descripcion = 'Registro: escanear el QR, registrar entradas y salidas y ver quién está dentro.'
                WHERE codigo = 'registro';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE public.app_modulos SET ruta = '/personas', descripcion = 'Registro reutilizable de personas.' WHERE codigo = 'personas';
                UPDATE public.app_modulos SET nombre = 'Sedes y zonas', ruta = NULL, descripcion = 'Sedes, áreas, zonas y zonas empresariales.' WHERE codigo = 'sedes';
                UPDATE public.app_modulos SET descripcion = 'Datos de la organización; el administrador de plataforma gestiona todas.' WHERE codigo = 'organizaciones';
                UPDATE public.app_modulos SET descripcion = 'Portería: escanear el QR, registrar entradas y salidas y ver quién está dentro.' WHERE codigo = 'registro';
                """);
        }
    }
}
