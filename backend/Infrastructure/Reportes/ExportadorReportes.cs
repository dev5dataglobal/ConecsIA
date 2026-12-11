using System.Globalization;
using ClosedXML.Excel;
using ConecsIA.Application.DTOs;
using ConecsIA.Application.Interfaces;
using SkiaSharp;

namespace ConecsIA.Infrastructure.Reportes;

/// <summary>
/// Genera los archivos de los reportes (RF-24) a partir del mismo <see cref="ResultadoReporteDto"/> que ve la pantalla:
/// Excel con ClosedXML (MIT) y PDF con PDFsharp/MigraDoc (MIT). Ambos llevan el encabezado corporativo de la organización.
/// </summary>
public sealed partial class ExportadorReportes : IExportadorReportes
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-CO");

    public byte[]? NormalizarLogo(byte[] contenido)
    {
        if (contenido.Length < 12) return null;
        if (EsPng(contenido) || EsJpeg(contenido)) return contenido;
        try
        {
            // WebP (u otro formato que admita Skia): se convierte a PNG porque Excel y PDF no lo soportan de forma uniforme.
            using var mapa = SKBitmap.Decode(contenido);
            if (mapa is null) return null;
            using var imagen = SKImage.FromBitmap(mapa);
            using var datos = imagen.Encode(SKEncodedImageFormat.Png, 100);
            return datos?.ToArray();
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static bool EsPng(byte[] b) => b.Length > 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47;
    private static bool EsJpeg(byte[] b) => b.Length > 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF;

    /// <summary>Ancho y alto en píxeles del logo (ya normalizado); null si no se puede leer.</summary>
    private static (int Ancho, int Alto)? Dimensiones(byte[] logo)
    {
        try
        {
            using var codec = SKCodec.Create(new SKMemoryStream(logo));
            return codec is null ? null : (codec.Info.Width, codec.Info.Height);
        }
        catch (Exception)
        {
            return null;
        }
    }

    // ======================================================================
    // Excel
    // ======================================================================

    public byte[] GenerarExcel(EncabezadoReporte e, ResultadoReporteDto r)
    {
        using var libro = new XLWorkbook();
        var hoja = libro.Worksheets.Add(NombreHoja(e.NombreReporte));
        var columnas = Math.Max(r.Columnas.Count, 4);
        var primario = XLColor.FromHtml(ColorValido(e.ColorPrimario));
        var fila = 1;

        if (e.Logo is { } logo && Dimensiones(logo) is { } dim && dim.Alto > 0)
        {
            const int alto = 56;
            var ancho = (int)Math.Round(dim.Ancho * (alto / (double)dim.Alto));
            hoja.Row(1).Height = alto * 0.75 + 8;
            hoja.AddPicture(new MemoryStream(logo)).MoveTo(hoja.Cell(1, 1), 4, 4).WithSize(Math.Min(ancho, 320), alto);
            fila = 2;
        }

        void Linea(string texto, double tamano, bool negrita, XLColor? color = null, bool cursiva = false)
        {
            var rango = hoja.Range(fila, 1, fila, columnas).Merge();
            rango.Value = texto;
            rango.Style.Font.FontSize = tamano;
            rango.Style.Font.Bold = negrita;
            rango.Style.Font.Italic = cursiva;
            rango.Style.Font.FontColor = color ?? XLColor.FromHtml("#131315");
            rango.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            rango.Style.Alignment.WrapText = true;
            fila++;
        }

        Linea(e.Organizacion, 16, true);
        var datosOrganizacion = string.Join(" · ", new[] { e.Identificacion, e.Contacto }.Where(x => !string.IsNullOrWhiteSpace(x)));
        if (datosOrganizacion.Length > 0) Linea(datosOrganizacion, 9, false, XLColor.FromHtml("#6B6980"));
        Linea(e.NombreReporte, 13, true, primario);
        if (!string.IsNullOrWhiteSpace(e.Descripcion)) Linea(e.Descripcion, 9, false, XLColor.FromHtml("#4D4B5C"), cursiva: true);
        Linea($"Generado: {e.GeneradoEnLocal.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)} ({e.ZonaHoraria}) · Por: {e.GeneradoPor} · Registros: {r.Total.ToString("N0", Cultura)}",
            9, false, XLColor.FromHtml("#4D4B5C"));
        foreach (var filtro in e.Filtros)
        {
            hoja.Cell(fila, 1).Value = filtro.Etiqueta;
            hoja.Cell(fila, 1).Style.Font.Bold = true;
            var valor = hoja.Range(fila, 2, fila, columnas).Merge();
            valor.Value = filtro.Valor;
            hoja.Range(fila, 1, fila, columnas).Style.Font.FontSize = 9;
            hoja.Range(fila, 1, fila, columnas).Style.Fill.BackgroundColor = XLColor.FromHtml("#F4F2FB");
            fila++;
        }
        fila++;

        // Tabla de resultados
        var encabezado = fila;
        for (var c = 0; c < r.Columnas.Count; c++)
        {
            var celda = hoja.Cell(encabezado, c + 1);
            celda.Value = r.Columnas[c].Titulo;
            celda.Style.Font.Bold = true;
            celda.Style.Font.FontColor = XLColor.White;
            celda.Style.Fill.BackgroundColor = primario;
            celda.Style.Alignment.WrapText = true;
            celda.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            celda.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            celda.Style.Border.OutsideBorderColor = primario;
        }
        hoja.Row(encabezado).Height = 30;
        fila = encabezado + 1;
        foreach (var registro in r.Filas)
        {
            for (var c = 0; c < r.Columnas.Count; c++)
                EscribirCelda(hoja.Cell(fila, c + 1), r.Columnas[c].Tipo, registro.GetValueOrDefault(r.Columnas[c].Clave));
            fila++;
        }
        var ultima = Math.Max(encabezado + 1, fila - 1);
        if (r.Filas.Count == 0)
        {
            hoja.Range(encabezado + 1, 1, encabezado + 1, r.Columnas.Count).Merge().Value = "Sin registros para los filtros aplicados.";
        }
        var tabla = hoja.Range(encabezado, 1, ultima, r.Columnas.Count);
        tabla.Style.Border.InsideBorder = XLBorderStyleValues.Hair;
        tabla.Style.Border.InsideBorderColor = XLColor.FromHtml("#E5E2F3");
        tabla.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        tabla.Style.Border.OutsideBorderColor = XLColor.FromHtml("#D9D3F6");
        tabla.Style.Font.FontSize = 10;
        if (r.Filas.Count > 0) tabla.SetAutoFilter();

        // Anchos: se miden sobre el encabezado y una muestra de filas (rendimiento) y se acotan.
        for (var c = 1; c <= r.Columnas.Count; c++)
        {
            var columna = hoja.Column(c);
            columna.AdjustToContents(encabezado, Math.Min(ultima, encabezado + 400));
            columna.Width = Math.Clamp(columna.Width + 2, 10, r.Columnas[c - 1].Tipo == "texto" ? 60 : 24);
        }
        hoja.Range(encabezado + 1, 1, ultima, r.Columnas.Count).Style.Alignment.WrapText = true;
        hoja.Range(encabezado + 1, 1, ultima, r.Columnas.Count).Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
        hoja.SheetView.FreezeRows(encabezado);

        hoja.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        hoja.PageSetup.PaperSize = XLPaperSize.A4Paper;
        hoja.PageSetup.FitToPages(1, 0);
        hoja.PageSetup.SetRowsToRepeatAtTop(encabezado, encabezado);
        hoja.PageSetup.Footer.Left.AddText(e.PiePagina ?? e.Organizacion);
        hoja.PageSetup.Footer.Right.AddText("Página ");
        hoja.PageSetup.Footer.Right.AddText(XLHFPredefinedText.PageNumber);
        hoja.PageSetup.Footer.Right.AddText(" de ");
        hoja.PageSetup.Footer.Right.AddText(XLHFPredefinedText.NumberOfPages);

        if (r.Indicadores.Count > 0 || r.Nota is not null) HojaResumen(libro, e, r, primario);

        using var salida = new MemoryStream();
        libro.SaveAs(salida);
        return salida.ToArray();
    }

    private static void HojaResumen(XLWorkbook libro, EncabezadoReporte e, ResultadoReporteDto r, XLColor primario)
    {
        var hoja = libro.Worksheets.Add("Indicadores");
        hoja.Cell(1, 1).Value = $"{e.NombreReporte} · Indicadores";
        hoja.Cell(1, 1).Style.Font.Bold = true;
        hoja.Cell(1, 1).Style.Font.FontSize = 13;
        hoja.Cell(1, 1).Style.Font.FontColor = primario;
        var fila = 3;
        hoja.Cell(fila, 1).Value = "Indicador";
        hoja.Cell(fila, 2).Value = "Valor";
        hoja.Range(fila, 1, fila, 2).Style.Font.Bold = true;
        hoja.Range(fila, 1, fila, 2).Style.Font.FontColor = XLColor.White;
        hoja.Range(fila, 1, fila, 2).Style.Fill.BackgroundColor = primario;
        fila++;
        foreach (var indicador in r.Indicadores)
        {
            hoja.Cell(fila, 1).Value = indicador.Etiqueta;
            var celda = hoja.Cell(fila, 2);
            if (indicador.Valor is decimal valor)
            {
                if (indicador.Formato == "duracion")
                {
                    celda.Value = (double)valor / 86400d;
                    celda.Style.NumberFormat.Format = "[h]:mm:ss";
                }
                else
                {
                    celda.Value = valor;
                    celda.Style.NumberFormat.Format = "#,##0";
                }
            }
            else celda.Value = "Sin datos";
            fila++;
        }
        if (r.Nota is not null)
        {
            fila++;
            hoja.Range(fila, 1, fila, 4).Merge().Value = r.Nota;
            hoja.Range(fila, 1, fila, 4).Style.Alignment.WrapText = true;
            hoja.Range(fila, 1, fila, 4).Style.Font.Italic = true;
            hoja.Row(fila).Height = 45;
        }
        hoja.Column(1).Width = 40;
        hoja.Column(2).Width = 18;
    }

    private static void EscribirCelda(IXLCell celda, string tipo, object? valor)
    {
        switch (valor)
        {
            case null:
                return;
            case DateOnly fecha:
                celda.Value = fecha.ToDateTime(TimeOnly.MinValue);
                celda.Style.NumberFormat.Format = "dd/mm/yyyy";
                return;
            case TimeOnly hora:
                celda.Value = hora.ToTimeSpan();
                celda.Style.NumberFormat.Format = "hh:mm";
                return;
            case DateTime instante:
                celda.Value = instante;
                celda.Style.NumberFormat.Format = tipo == "fecha" ? "dd/mm/yyyy" : "dd/mm/yyyy hh:mm";
                return;
        }
        if (tipo == "duracion" && Convert.ToDouble(valor, CultureInfo.InvariantCulture) is var segundos)
        {
            // Valor de tiempo de Excel (días): permite sumar y promediar; el formato [h] no reinicia a las 24 h.
            celda.Value = segundos / 86400d;
            celda.Style.NumberFormat.Format = "[h]:mm:ss";
            return;
        }
        switch (valor)
        {
            case int or long or short:
                celda.Value = Convert.ToInt64(valor, CultureInfo.InvariantCulture);
                celda.Style.NumberFormat.Format = "#,##0";
                break;
            case decimal or double or float:
                celda.Value = Convert.ToDouble(valor, CultureInfo.InvariantCulture);
                celda.Style.NumberFormat.Format = "#,##0.##";
                break;
            case bool b:
                celda.Value = b ? "Sí" : "No";
                break;
            default:
                // Texto literal: evita que Excel interprete fórmulas o fechas en datos ingresados por usuarios.
                celda.Value = Convert.ToString(valor, CultureInfo.InvariantCulture) ?? "";
                celda.Style.NumberFormat.Format = "@";
                break;
        }
    }

    private static string NombreHoja(string nombre)
    {
        var limpio = new string(nombre.Where(ch => !"[]:*?/\\".Contains(ch)).ToArray()).Trim();
        return limpio.Length == 0 ? "Reporte" : limpio[..Math.Min(31, limpio.Length)];
    }

    private static string ColorValido(string? color) =>
        color is { Length: 7 } && color[0] == '#' && color[1..].All(Uri.IsHexDigit) ? color : "#6953DA";

    // ======================================================================
    // Texto común (PDF)
    // ======================================================================

    /// <summary>Valor de una celda como texto con el formato de la interfaz (fechas dd/MM/yyyy, horas HH:mm, duraciones h m).</summary>
    public static string Texto(string tipo, object? valor) => valor switch
    {
        null => tipo == "hora" || tipo == "fechaHora" || tipo == "duracion" || tipo == "fecha" ? "—" : "",
        DateOnly fecha => fecha.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
        TimeOnly hora => hora.ToString("HH:mm", CultureInfo.InvariantCulture),
        DateTime instante => instante.ToString(tipo == "fecha" ? "dd/MM/yyyy" : "dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture),
        _ when tipo == "duracion" => Duracion(Convert.ToInt64(valor, CultureInfo.InvariantCulture)),
        int or long or short => Convert.ToInt64(valor, CultureInfo.InvariantCulture).ToString("N0", Cultura),
        decimal or double or float => Convert.ToDecimal(valor, CultureInfo.InvariantCulture).ToString("N2", Cultura),
        bool b => b ? "Sí" : "No",
        _ => Convert.ToString(valor, CultureInfo.InvariantCulture) ?? "",
    };

    public static string Duracion(long segundos)
    {
        if (segundos < 60) return $"{Math.Max(0, segundos)} s";
        var t = TimeSpan.FromSeconds(segundos);
        var horas = (long)t.TotalHours;
        return horas >= 24 ? $"{horas / 24} d {horas % 24} h {t.Minutes} min" : horas > 0 ? $"{horas} h {t.Minutes} min" : $"{t.Minutes} min";
    }
}
