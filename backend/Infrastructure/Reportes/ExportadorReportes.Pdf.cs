using System.Globalization;
using System.Text;
using ConecsIA.Application.DTOs;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Shapes.Charts;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Fonts;

namespace ConecsIA.Infrastructure.Reportes;

public sealed partial class ExportadorReportes
{
    private const string Fuente = "Inter";
    private static readonly Lock CerrojoFuentes = new();
    private static bool _fuentesListas;

    /// <summary>Registra una sola vez el resolvedor de fuentes embebidas (PDFsharp usa una configuración global).</summary>
    private static void AsegurarFuentes()
    {
        lock (CerrojoFuentes)
        {
            if (_fuentesListas) return;
            GlobalFontSettings.FontResolver ??= new ResolverFuentesReportes();
            _fuentesListas = true;
        }
    }

    public byte[] GenerarPdf(EncabezadoReporte e, ResultadoReporteDto r)
    {
        AsegurarFuentes();
        var primario = ColorDe(ColorValido(e.ColorPrimario));
        var gris = new Color(0x6B, 0x69, 0x80);
        var documento = new Document();
        documento.Info.Title = e.NombreReporte;
        documento.Info.Author = e.Organizacion;
        documento.Info.Subject = $"{e.NombreReporte} · {e.Organizacion}";
        var normal = documento.Styles[StyleNames.Normal]!;
        normal.Font.Name = Fuente;
        normal.Font.Size = 8.5;
        normal.Font.Color = new Color(0x13, 0x13, 0x15);

        var seccion = documento.AddSection();
        var pagina = seccion.PageSetup;
        pagina.PageFormat = PageFormat.A4;
        pagina.Orientation = r.Columnas.Count > 6 ? Orientation.Landscape : Orientation.Portrait;
        pagina.LeftMargin = pagina.RightMargin = Unit.FromCentimeter(1.4);
        pagina.TopMargin = Unit.FromCentimeter(3.1);
        pagina.BottomMargin = Unit.FromCentimeter(1.8);
        pagina.HeaderDistance = Unit.FromCentimeter(0.9);
        pagina.FooterDistance = Unit.FromCentimeter(0.8);
        var anchoPagina = (pagina.Orientation == Orientation.Landscape ? Unit.FromCentimeter(29.7) : Unit.FromCentimeter(21)).Point;
        var anchoUtil = anchoPagina - pagina.LeftMargin.Point - pagina.RightMargin.Point;

        // ---------- Encabezado corporativo (todas las páginas) ----------
        var cabecera = seccion.Headers.Primary.AddTable();
        cabecera.Borders.Visible = false;
        var tieneLogo = e.Logo is { } logo && Dimensiones(logo) is { Alto: > 0 };
        var anchoLogo = tieneLogo ? 4.2 * 28.3465 : 0;
        if (tieneLogo) cabecera.AddColumn(Unit.FromPoint(anchoLogo));
        cabecera.AddColumn(Unit.FromPoint(anchoUtil - anchoLogo - 150));
        cabecera.AddColumn(Unit.FromPoint(150));
        var filaCabecera = cabecera.AddRow();
        filaCabecera.VerticalAlignment = VerticalAlignment.Center;
        var indice = 0;
        if (tieneLogo)
        {
            var imagen = filaCabecera.Cells[indice++].AddParagraph().AddImage("base64:" + Convert.ToBase64String(e.Logo!));
            imagen.LockAspectRatio = true;
            var (ancho, alto) = Dimensiones(e.Logo!)!.Value;
            // Alto máximo 1,4 cm y ancho máximo de la columna, sin deformar.
            var escala = Math.Min(Unit.FromCentimeter(1.4).Point / alto, (anchoLogo - 8) / ancho);
            imagen.Height = Unit.FromPoint(alto * escala);
        }
        var titulo = filaCabecera.Cells[indice++];
        var nombre = titulo.AddParagraph(e.Organizacion);
        nombre.Format.Font.Size = 12;
        nombre.Format.Font.Bold = true;
        var reporte = titulo.AddParagraph(e.NombreReporte);
        reporte.Format.Font.Size = 10.5;
        reporte.Format.Font.Bold = true;
        reporte.Format.Font.Color = primario;
        var generado = filaCabecera.Cells[indice].AddParagraph($"Generado\n{e.GeneradoEnLocal.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)}");
        generado.Format.Alignment = ParagraphAlignment.Right;
        generado.Format.Font.Size = 7.5;
        generado.Format.Font.Color = gris;
        filaCabecera.Borders.Bottom.Width = 1.2;
        filaCabecera.Borders.Bottom.Color = primario;
        filaCabecera.BottomPadding = Unit.FromPoint(4);

        // ---------- Pie: texto institucional y numeración ----------
        var pie = seccion.Footers.Primary.AddTable();
        pie.Borders.Visible = false;
        pie.AddColumn(Unit.FromPoint(anchoUtil * 0.7));
        pie.AddColumn(Unit.FromPoint(anchoUtil * 0.3));
        var filaPie = pie.AddRow();
        filaPie.Borders.Top.Width = 0.5;
        filaPie.Borders.Top.Color = new Color(0xD9, 0xD3, 0xF6);
        var institucional = filaPie.Cells[0].AddParagraph(PieInstitucional(e));
        institucional.Format.Font.Size = 7;
        institucional.Format.Font.Color = gris;
        var numeracion = filaPie.Cells[1].AddParagraph("Página ");
        numeracion.AddPageField();
        numeracion.AddText(" de ");
        numeracion.AddNumPagesField();
        numeracion.Format.Alignment = ParagraphAlignment.Right;
        numeracion.Format.Font.Size = 7;
        numeracion.Format.Font.Color = gris;

        // ---------- Datos de generación y filtros (primera página) ----------
        if (!string.IsNullOrWhiteSpace(e.Descripcion))
        {
            var descripcion = seccion.AddParagraph(e.Descripcion);
            descripcion.Format.Font.Color = gris;
            descripcion.Format.SpaceAfter = Unit.FromPoint(6);
        }
        var datos = seccion.AddTable();
        datos.Borders.Visible = false;
        datos.Shading.Color = new Color(0xF4, 0xF2, 0xFB);
        datos.LeftPadding = datos.RightPadding = Unit.FromPoint(6);
        datos.TopPadding = datos.BottomPadding = Unit.FromPoint(2.5);
        var anchoEtiqueta = 110d;
        datos.AddColumn(Unit.FromPoint(anchoEtiqueta));
        datos.AddColumn(Unit.FromPoint(anchoUtil / 2 - anchoEtiqueta));
        datos.AddColumn(Unit.FromPoint(anchoEtiqueta));
        datos.AddColumn(Unit.FromPoint(anchoUtil / 2 - anchoEtiqueta));
        var pares = new List<(string, string)>
        {
            ("Generado", $"{e.GeneradoEnLocal.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)} ({e.ZonaHoraria})"),
            ("Generado por", e.GeneradoPor),
            ("Registros", r.Total.ToString("N0", Cultura)),
        };
        pares.AddRange(e.Filtros.Select(f => (f.Etiqueta, f.Valor)));
        for (var i = 0; i < pares.Count; i += 2)
        {
            var filaDatos = datos.AddRow();
            for (var j = 0; j < 2 && i + j < pares.Count; j++)
            {
                var etiqueta = filaDatos.Cells[j * 2].AddParagraph(pares[i + j].Item1);
                etiqueta.Format.Font.Bold = true;
                etiqueta.Format.Font.Color = gris;
                filaDatos.Cells[j * 2 + 1].AddParagraph(Partir(pares[i + j].Item2, 60));
            }
        }

        if (r.Indicadores.Count > 0) Indicadores(seccion, r.Indicadores, anchoUtil, primario);
        if (r.Grafico is { Categorias.Count: > 0 } grafico) Grafico(seccion, grafico, anchoUtil, primario);
        if (r.Nota is not null)
        {
            var nota = seccion.AddParagraph(r.Nota);
            nota.Format.Font.Size = 7.5;
            nota.Format.Font.Italic = true;
            nota.Format.Font.Color = gris;
            nota.Format.SpaceBefore = Unit.FromPoint(6);
        }

        Resultados(seccion, r, anchoUtil, primario);

        var renderizador = new PdfDocumentRenderer { Document = documento };
        renderizador.RenderDocument();
        using var salida = new MemoryStream();
        renderizador.PdfDocument.Save(salida, false);
        return salida.ToArray();
    }

    private static void Indicadores(Section seccion, List<IndicadorReporteDto> indicadores, double anchoUtil, Color primario)
    {
        seccion.AddParagraph().Format.SpaceAfter = Unit.FromPoint(4);
        var tabla = seccion.AddTable();
        tabla.Borders.Color = new Color(0xE5, 0xE2, 0xF3);
        tabla.Borders.Width = 0.5;
        tabla.TopPadding = tabla.BottomPadding = Unit.FromPoint(4);
        tabla.LeftPadding = Unit.FromPoint(6);
        var cantidad = Math.Min(indicadores.Count, 5);
        for (var i = 0; i < cantidad; i++) tabla.AddColumn(Unit.FromPoint(anchoUtil / cantidad));
        for (var inicio = 0; inicio < indicadores.Count; inicio += cantidad)
        {
            var fila = tabla.AddRow();
            for (var i = 0; i < cantidad && inicio + i < indicadores.Count; i++)
            {
                var indicador = indicadores[inicio + i];
                var etiqueta = fila.Cells[i].AddParagraph(indicador.Etiqueta);
                etiqueta.Format.Font.Size = 7;
                etiqueta.Format.Font.Color = new Color(0x4D, 0x4B, 0x5C);
                var valor = fila.Cells[i].AddParagraph(indicador.Valor is decimal v
                    ? indicador.Formato == "duracion" ? Duracion((long)v) : v.ToString("N0", Cultura)
                    : "Sin datos");
                valor.Format.Font.Size = 12;
                valor.Format.Font.Bold = true;
                valor.Format.Font.Color = primario;
            }
        }
    }

    private static void Grafico(Section seccion, GraficoReporteDto grafico, double anchoUtil, Color primario)
    {
        var titulo = seccion.AddParagraph(grafico.Titulo);
        titulo.Format.Font.Bold = true;
        titulo.Format.SpaceBefore = Unit.FromPoint(8);
        titulo.Format.SpaceAfter = Unit.FromPoint(2);
        var chart = seccion.AddChart(ChartType.Column2D);
        chart.Width = Unit.FromPoint(anchoUtil);
        chart.Height = Unit.FromCentimeter(5.5);
        chart.Format.Font.Name = Fuente;
        chart.Format.Font.Size = 7;
        var colores = new[] { primario, new Color(0x9C, 0x8B, 0xE7), new Color(0xA6, 0xC8, 0x3A) };
        for (var i = 0; i < grafico.Series.Count; i++)
        {
            var serie = chart.SeriesCollection.AddSeries();
            serie.Name = grafico.Series[i].Etiqueta;
            serie.Add(grafico.Series[i].Valores.Select(x => (double)x).ToArray());
            serie.FillFormat.Color = colores[i % colores.Length];
            serie.HasDataLabel = false;
        }
        var ejeX = chart.XValues.AddXSeries();
        ejeX.Add(grafico.Categorias.Select(x => x.Length > 22 ? x[..21] + "…" : x).ToArray());
        chart.XAxis.MajorTickMark = TickMarkType.None;
        chart.YAxis.MajorTickMark = TickMarkType.Outside;
        chart.YAxis.HasMajorGridlines = true;
        chart.YAxis.TickLabels.Format = "#0";
        chart.YAxis.MajorGridlines.LineFormat.Color = new Color(0xE5, 0xE2, 0xF3);
        chart.PlotArea.LineFormat.Visible = false;
        chart.RightArea.AddLegend();
    }

    private static void Resultados(Section seccion, ResultadoReporteDto r, double anchoUtil, Color primario)
    {
        var subtitulo = seccion.AddParagraph($"Resultados ({r.Total.ToString("N0", Cultura)} registros)");
        subtitulo.Format.Font.Bold = true;
        subtitulo.Format.Font.Size = 9.5;
        subtitulo.Format.SpaceBefore = Unit.FromPoint(10);
        subtitulo.Format.SpaceAfter = Unit.FromPoint(4);

        var columnas = r.Columnas;
        var tamano = columnas.Count > 10 ? 6.8 : columnas.Count > 7 ? 7.4 : 8.2;
        // Ancho proporcional al contenido (título y muestra de valores), acotado para que ninguna columna se coma la tabla.
        var muestra = r.Filas.Take(300).ToList();
        var pesos = columnas.Select(c =>
        {
            var largoTitulo = c.Titulo.Split(' ').Max(x => x.Length) + 1;
            var promedio = muestra.Count == 0 ? 8 : muestra.Average(f => Texto(c.Tipo, f.GetValueOrDefault(c.Clave)).Length);
            var maximo = muestra.Count == 0 ? 8 : muestra.Max(f => Texto(c.Tipo, f.GetValueOrDefault(c.Clave)).Length);
            return Math.Clamp(Math.Max(largoTitulo, (promedio + maximo) / 2), 5, 38);
        }).ToList();
        var suma = pesos.Sum();
        var tabla = seccion.AddTable();
        tabla.Borders.Color = new Color(0xE5, 0xE2, 0xF3);
        tabla.Borders.Width = 0.4;
        tabla.LeftPadding = tabla.RightPadding = Unit.FromPoint(3);
        tabla.TopPadding = tabla.BottomPadding = Unit.FromPoint(2);
        tabla.Format.Font.Size = tamano;
        var anchos = pesos.Select(p => anchoUtil * p / suma).ToList();
        foreach (var ancho in anchos) tabla.AddColumn(Unit.FromPoint(ancho));

        var encabezado = tabla.AddRow();
        encabezado.HeadingFormat = true; // se repite en cada página
        encabezado.Shading.Color = primario;
        encabezado.Format.Font.Bold = true;
        encabezado.Format.Font.Color = Colors.White;
        encabezado.VerticalAlignment = VerticalAlignment.Center;
        for (var c = 0; c < columnas.Count; c++) encabezado.Cells[c].AddParagraph(columnas[c].Titulo);

        if (r.Filas.Count == 0)
        {
            var vacia = tabla.AddRow();
            vacia.Cells[0].MergeRight = columnas.Count - 1;
            vacia.Cells[0].AddParagraph("Sin registros para los filtros aplicados.").Format.Font.Italic = true;
            return;
        }
        var alterno = new Color(0xFA, 0xF9, 0xFE);
        for (var i = 0; i < r.Filas.Count; i++)
        {
            var fila = tabla.AddRow();
            if (i % 2 == 1) fila.Shading.Color = alterno;
            for (var c = 0; c < columnas.Count; c++)
            {
                // Capacidad aproximada de caracteres por línea: las palabras más largas se parten para que no se corten.
                var capacidad = Math.Max(4, (int)((anchos[c] - 6) / (tamano * 0.56)));
                var parrafo = fila.Cells[c].AddParagraph(Partir(Texto(columnas[c].Tipo, r.Filas[i].GetValueOrDefault(columnas[c].Clave)), capacidad));
                if (columnas[c].Tipo is "numero" or "duracion") parrafo.Format.Alignment = ParagraphAlignment.Right;
            }
        }
    }

    /// <summary>Inserta espacios en palabras más largas que la columna (correos, códigos, JSON) para que el texto ajuste sin cortarse.</summary>
    private static string Partir(string texto, int capacidad)
    {
        if (texto.Length <= capacidad || capacidad < 4) return texto;
        var resultado = new StringBuilder(texto.Length + 8);
        var corrida = 0;
        foreach (var ch in texto)
        {
            if (char.IsWhiteSpace(ch)) corrida = 0;
            else if (++corrida > capacidad)
            {
                resultado.Append(' ');
                corrida = 1;
            }
            resultado.Append(ch);
        }
        return resultado.ToString();
    }

    private static string PieInstitucional(EncabezadoReporte e)
    {
        var partes = new[] { e.PiePagina ?? e.Organizacion, e.Identificacion, e.Contacto }.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct();
        return string.Join(" · ", partes) + " · Documento generado por ConecsIA";
    }

    private static Color ColorDe(string hex) =>
        new(byte.Parse(hex[1..3], NumberStyles.HexNumber), byte.Parse(hex[3..5], NumberStyles.HexNumber), byte.Parse(hex[5..7], NumberStyles.HexNumber));
}

/// <summary>
/// Fuentes del PDF embebidas en el ensamblado (Inter, licencia SIL OFL 1.1): el documento se ve igual en Windows y en el
/// contenedor Linux, que no trae fuentes del sistema. Cualquier familia pedida se resuelve a Inter.
/// </summary>
internal sealed class ResolverFuentesReportes : IFontResolver
{
    private const string Regular = "Inter#Regular", Negrita = "Inter#Bold";

    public FontResolverInfo ResolveTypeface(string familyName, bool bold, bool italic) =>
        new(bold ? Negrita : Regular, mustSimulateBold: false, mustSimulateItalic: italic);

    public byte[] GetFont(string faceName)
    {
        var recurso = faceName == Negrita ? "Inter-Bold.ttf" : "Inter-Regular.ttf";
        var ensamblado = typeof(ResolverFuentesReportes).Assembly;
        var nombre = ensamblado.GetManifestResourceNames().Single(x => x.EndsWith(recurso, StringComparison.Ordinal));
        using var flujo = ensamblado.GetManifestResourceStream(nombre)!;
        using var memoria = new MemoryStream();
        flujo.CopyTo(memoria);
        return memoria.ToArray();
    }
}
