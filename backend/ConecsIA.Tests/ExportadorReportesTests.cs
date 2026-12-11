using ClosedXML.Excel;
using ConecsIA.Application.DTOs;
using ConecsIA.Infrastructure.Reportes;
using PdfSharp.Pdf.IO;
using SkiaSharp;

namespace ConecsIA.Tests;

/// <summary>
/// Generador de archivos de reportes (sin base de datos): estructura del Excel (encabezado, formatos, filtros automáticos,
/// encabezado inmovilizado), PDF multipágina con texto largo sin cortes, logo PNG/WebP y resultado vacío.
/// </summary>
public sealed class ExportadorReportesTests
{
    private static readonly ExportadorReportes Exportador = new();

    private static byte[] Imagen(SKEncodedImageFormat formato, int ancho = 300, int alto = 100)
    {
        using var mapa = new SKBitmap(ancho, alto);
        using (var lienzo = new SKCanvas(mapa)) lienzo.Clear(new SKColor(0xD5, 0xF3, 0x79));
        using var imagen = SKImage.FromBitmap(mapa);
        return imagen.Encode(formato, 90).ToArray();
    }

    private static EncabezadoReporte Encabezado(byte[]? logo) => new()
    {
        Organizacion = "Organización Ñandú S.A.S.", Identificacion = "NIT/ID 900123456", Contacto = "contacto@ejemplo.test · 601 555 0000",
        PiePagina = "Pie institucional", ColorPrimario = "#6953DA", Logo = logo, NombreReporte = "Entradas y salidas",
        Descripcion = "Movimientos de ingreso y salida.", GeneradoEnLocal = new DateTime(2026, 12, 11, 9, 30, 0), ZonaHoraria = "America/Bogota",
        GeneradoPor = "gerente@ejemplo.test", Periodo = "01/12/2026 – 11/12/2026",
        Filtros = [new() { Etiqueta = "Periodo", Valor = "01/12/2026 – 11/12/2026" }, new() { Etiqueta = "Sede", Valor = "Sede Norte" }],
    };

    private static ResultadoReporteDto Resultado(int filas) => new()
    {
        Codigo = "entradas-salidas", Nombre = "Entradas y salidas", Total = filas, Pagina = 1, Tamano = filas,
        Columnas =
        [
            new() { Clave = "persona", Titulo = "Persona", Tipo = "texto" },
            new() { Clave = "fecha", Titulo = "Fecha", Tipo = "fecha" },
            new() { Clave = "hora", Titulo = "Hora", Tipo = "hora" },
            new() { Clave = "creacion", Titulo = "Creación", Tipo = "fechaHora" },
            new() { Clave = "duracion", Titulo = "Permanencia", Tipo = "duracion" },
            new() { Clave = "cantidad", Titulo = "Cantidad", Tipo = "numero" },
            new() { Clave = "detalle", Titulo = "Descripción", Tipo = "texto" },
            new() { Clave = "estado", Titulo = "Estado", Tipo = "estado" },
        ],
        Filas = Enumerable.Range(1, filas).Select(i => new Dictionary<string, object?>
        {
            ["persona"] = $"Persona {i} Ñúñez",
            ["fecha"] = new DateOnly(2026, 12, 1).AddDays(i % 10),
            ["hora"] = new TimeOnly(8, i % 60),
            ["creacion"] = new DateTime(2026, 12, 1, 10, 15, 0),
            ["duracion"] = i % 3 == 0 ? null : (long)(i * 61),
            ["cantidad"] = (long)i,
            ["detalle"] = i % 7 == 0 ? new string('x', 400) + "@dominio-muy-largo.test" : "=SUMA(A1:A2)",
            ["estado"] = "Confirmado",
        }).ToList(),
        Indicadores = [new() { Clave = "total", Etiqueta = "Movimientos", Valor = filas }, new() { Clave = "promedio", Etiqueta = "Promedio", Valor = 3725, Formato = "duracion" }],
        Grafico = new() { Titulo = "Comparativo", Categorias = ["Sede Norte", "Sede Sur"], Series = [new() { Etiqueta = "Visitas", Valores = [5, 3] }] },
        Nota = "Nota de cálculo.",
    };

    [Fact]
    public void El_pdf_tiene_varias_paginas_logo_y_soporta_texto_largo_y_resultado_vacio()
    {
        var pdf = Exportador.GenerarPdf(Encabezado(Imagen(SKEncodedImageFormat.Png)), Resultado(400));
        using var documento = PdfReader.Open(new MemoryStream(pdf), PdfDocumentOpenMode.Import);
        Assert.True(documento.PageCount > 3, $"Páginas: {documento.PageCount}");
        Assert.Matches(@"/Subtype\s*/Image", System.Text.Encoding.Latin1.GetString(pdf));

        var vacio = Exportador.GenerarPdf(Encabezado(null), Resultado(0));
        using var sinFilas = PdfReader.Open(new MemoryStream(vacio), PdfDocumentOpenMode.Import);
        Assert.Equal(1, sinFilas.PageCount);
        Assert.DoesNotMatch(@"/Subtype\s*/Image", System.Text.Encoding.Latin1.GetString(vacio));
    }

    [Fact]
    public void El_excel_tiene_encabezado_corporativo_formatos_filtro_automatico_y_texto_literal()
    {
        var xlsx = Exportador.GenerarExcel(Encabezado(Imagen(SKEncodedImageFormat.Jpeg)), Resultado(25));
        using var libro = new XLWorkbook(new MemoryStream(xlsx));
        var hoja = libro.Worksheet(1);
        Assert.Equal("Organización Ñandú S.A.S.", hoja.Cell(2, 1).GetString());
        Assert.Single(hoja.Pictures);
        var encabezado = hoja.CellsUsed().Single(c => c.GetString() == "Permanencia").Address.RowNumber;
        Assert.Equal(encabezado, hoja.SheetView.SplitRow);
        Assert.True(hoja.AutoFilter.IsEnabled);
        var primera = encabezado + 1;
        Assert.Equal(XLDataType.DateTime, hoja.Cell(primera, 2).DataType);
        Assert.Equal("dd/mm/yyyy", hoja.Cell(primera, 2).Style.NumberFormat.Format);
        Assert.Equal("[h]:mm:ss", hoja.Cell(primera, 5).Style.NumberFormat.Format);
        Assert.Equal(61d / 86400d, hoja.Cell(primera, 5).Value.GetUnifiedNumber(), 9);
        Assert.Equal(XLDataType.Number, hoja.Cell(primera, 6).DataType);
        // Un texto que parece fórmula se guarda como texto, no se ejecuta.
        Assert.False(hoja.Cell(primera, 7).HasFormula);
        Assert.Equal("=SUMA(A1:A2)", hoja.Cell(primera, 7).GetString());
        Assert.Equal(25, hoja.RowsUsed().Count(r => r.RowNumber() > encabezado));
        Assert.Equal("Indicadores", libro.Worksheet(2).Name);
    }

    [Fact]
    public void El_logo_webp_se_convierte_a_png_y_un_archivo_invalido_se_descarta()
    {
        var png = Exportador.NormalizarLogo(Imagen(SKEncodedImageFormat.Webp));
        Assert.NotNull(png);
        Assert.Equal(0x89, png![0]);
        var jpeg = Imagen(SKEncodedImageFormat.Jpeg);
        Assert.Same(jpeg, Exportador.NormalizarLogo(jpeg));
        Assert.Null(Exportador.NormalizarLogo("no es una imagen válida"u8.ToArray()));
    }

    [Fact]
    public void Duraciones_y_fechas_se_presentan_en_formato_legible()
    {
        Assert.Equal("45 s", ExportadorReportes.Duracion(45));
        Assert.Equal("1 h 2 min", ExportadorReportes.Duracion(3725));
        Assert.Equal("1 d 2 h 0 min", ExportadorReportes.Duracion(93600));
        Assert.Equal("09/01/2026", ExportadorReportes.Texto("fecha", new DateOnly(2026, 1, 9)));
        Assert.Equal("22:00", ExportadorReportes.Texto("hora", new TimeOnly(22, 0)));
        Assert.Equal("—", ExportadorReportes.Texto("duracion", null));
    }
}
