using ApiConecsia.Services.Reportes;

namespace ConecsIA.Tests;

/// <summary>Texto legible del reporte de Auditoría a partir de los valores JSON registrados (sin base de datos).</summary>
public sealed class DescripcionAuditoriaTests
{
    [Theory]
    [InlineData("ExportarReporte", "Exportar reporte")]
    [InlineData("MovimientoAcceso", "Movimiento acceso")]
    [InlineData("Crear", "Crear")]
    [InlineData("IdQR", "Id QR")]
    public void Humaniza_acciones_y_entidades(string entrada, string esperado) =>
        Assert.Equal(esperado, DescripcionAuditoria.Humanizar(entrada));

    [Fact]
    public void Exportacion_de_reporte_en_lenguaje_natural()
    {
        var texto = DescripcionAuditoria.Describir("ExportarReporte", null,
            """{"Formato":"PDF","Reporte":"historial-visitas","Filtros":["Periodo: Todo el historial","Otros filtros: Ninguno"],"Filas":2}""");
        Assert.Equal("Exportó «Historial de visitas» en PDF con 2 registros. Periodo: Todo el historial.", texto);

        var conFiltros = DescripcionAuditoria.Describir("ExportarReporte", null,
            """{"Formato":"Excel","Reporte":"visitas-unidad","Filtros":["Periodo: 01/12/2026 a 11/12/2026","Sede: Norte"],"Filas":1}""");
        Assert.Equal("Exportó «Visitas por unidad» en Excel con 1 registro. Periodo: 01/12/2026 a 11/12/2026. Sede: Norte.", conFiltros);
    }

    [Fact]
    public void Modificacion_muestra_solo_los_campos_que_cambiaron()
    {
        var texto = DescripcionAuditoria.Describir("Modificar", """{"Nombre":"Sede A","Activo":true,"Ciudad":"Cali"}""", """{"Nombre":"Sede B","Activo":false,"Ciudad":"Cali"}""");
        Assert.Equal("Nombre: Sede A → Sede B; Activo: Sí → No", texto);
    }

    [Fact]
    public void Valor_simple_texto_plano_y_recorte()
    {
        Assert.Equal("Nombre: Ana; Correo electronico: ana@x.co", DescripcionAuditoria.Describir("Crear", null, """{"Nombre":"Ana","CorreoElectronico":"ana@x.co","Foto":null}"""));
        Assert.Equal("Motivo libre", DescripcionAuditoria.Describir("Denegar", null, "Motivo libre"));
        Assert.Null(DescripcionAuditoria.Describir("Crear", null, null));
        var largo = DescripcionAuditoria.Describir("Crear", null, new string('x', 900))!;
        Assert.Equal(DescripcionAuditoria.LargoMaximo, largo.Length);
        Assert.EndsWith("…", largo);
    }

    [Theory]
    [InlineData("::ffff:172.18.0.5", "172.18.0.5")]
    [InlineData("10.0.0.1", "10.0.0.1")]
    [InlineData("2001:db8::1", "2001:db8::1")]
    [InlineData(null, null)]
    public void Ip_sin_prefijo_ipv6(string? entrada, string? esperado) => Assert.Equal(esperado, DescripcionAuditoria.Ip(entrada));
}
