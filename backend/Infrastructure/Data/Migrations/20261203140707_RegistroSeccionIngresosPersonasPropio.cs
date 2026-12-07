using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Data.Migrations
{
    /// <summary>
    /// ADR-036 (reemplaza la parte de Personas de ADR-033). Solo datos del catálogo app_modulos: no cambia esquema ni permisos.
    /// - «personas» vuelve a ser un ítem propio del menú (/personas); /registro/personas redirige en el frontend.
    /// - «registro» tiene dos secciones: Registro (escaneo) e Ingresos (quién está dentro y su salida).
    /// </summary>
    public partial class RegistroSeccionIngresosPersonasPropio : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE public.app_modulos SET ruta = '/personas',
                  descripcion = 'Registro reutilizable de personas, tipos de persona y «Gestionar acceso».'
                WHERE codigo = 'personas';
                UPDATE public.app_modulos SET
                  descripcion = 'Registro: escanear el QR y registrar entradas y salidas. Ingresos: quién está dentro y su salida.'
                WHERE codigo = 'registro';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE public.app_modulos SET ruta = '/registro/personas',
                  descripcion = 'Sección Personas del módulo Registro: registro reutilizable de personas y «Gestionar acceso».'
                WHERE codigo = 'personas';
                UPDATE public.app_modulos SET
                  descripcion = 'Registro: escanear el QR, registrar entradas y salidas y ver quién está dentro.'
                WHERE codigo = 'registro';
                """);
        }
    }
}
