using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ApiConecsia.Services;
using ClosedXML.Excel;
using ConecsIA.Domain.Entities;
using ConecsIA.Tests.Infraestructura;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using SkiaSharp;

namespace ConecsIA.Tests;

/// <summary>
/// Gestión → Reportes (RF-24, ADR-039): catálogo según módulos, los diez reportes sobre datos reales creados por la API,
/// filtros en servidor (fechas locales de la sede, sede, destino, persona, tipo, estado), alcance por sede, aislamiento entre
/// organizaciones, exportación Excel/PDF con encabezado y logo, coherencia de filas con la consulta, límites y auditoría.
/// </summary>
public sealed class ReportesTests(ApiFactory api) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private int _orgA, _orgB, _sedeA, _areaA, _puntoA, _sedeA2, _areaA2, _puntoA2, _sedeB, _areaB, _puntoB, _membresia, _tipoPersona, _cc, _categoria;
    private int _categoriaB, _membresiaB, _tipoPersonaB;
    private string _sufijo = "";
    private static DateOnly Hoy => DateOnly.FromDateTime(DateTime.UtcNow);

    public async Task InitializeAsync()
    {
        _sufijo = Guid.NewGuid().ToString("N")[..8];
        _orgA = await api.CrearOrganizacionAsync($"Reportes A {_sufijo}");
        _orgB = await api.CrearOrganizacionAsync($"Reportes B {_sufijo}");

        // Gerencia: reportes + todas las fuentes (y organizaciones para cargar el logo).
        var gerencia = await api.CrearRolAsync(_orgA, "Gerencia");
        await api.AsignarModuloAsync(_orgA, gerencia, "reportes", consultar: true, anadir: false, editar: false);
        foreach (var m in new[] { "personas", "control_accesos", "autorizaciones", "vehiculos", "auditoria", "organizaciones" }) await api.AsignarModuloAsync(_orgA, gerencia, m);
        await api.CrearUsuarioAsync(Correo("gerente"), _orgA, gerencia);
        // Operadora: reportes + control de accesos, limitada a la sede A2.
        var operacion = await api.CrearRolAsync(_orgA, "Operación");
        await api.AsignarModuloAsync(_orgA, operacion, "reportes", consultar: true, anadir: false, editar: false);
        await api.AsignarModuloAsync(_orgA, operacion, "control_accesos");
        await api.AsignarModuloAsync(_orgA, operacion, "auditoria", consultar: true, anadir: false, editar: false);
        await api.CrearUsuarioAsync(Correo("operadora"), _orgA, operacion);
        // Sin el módulo Reportes / solo Reportes sin fuentes.
        var sinReportes = await api.CrearRolAsync(_orgA, "Sin reportes");
        await api.AsignarModuloAsync(_orgA, sinReportes, "control_accesos");
        await api.CrearUsuarioAsync(Correo("sinreportes"), _orgA, sinReportes);
        var soloReportes = await api.CrearRolAsync(_orgA, "Solo reportes");
        await api.AsignarModuloAsync(_orgA, soloReportes, "reportes", consultar: true, anadir: false, editar: false);
        await api.CrearUsuarioAsync(Correo("soloreportes"), _orgA, soloReportes);
        // Otra organización con permisos completos.
        var gerenciaB = await api.CrearRolAsync(_orgB, "Gerencia B");
        await api.AsignarModuloAsync(_orgB, gerenciaB, "reportes", consultar: true, anadir: false, editar: false);
        foreach (var m in new[] { "personas", "control_accesos", "autorizaciones", "vehiculos", "auditoria" }) await api.AsignarModuloAsync(_orgB, gerenciaB, m);
        await api.CrearUsuarioAsync(Correo("gerenteb"), _orgB, gerenciaB);

        var ciudad = await api.ScalarAsync<int>("SELECT min(id_ciudad) FROM ciudad");
        (_sedeA, _areaA, _puntoA) = await SedeAsync(_orgA, ciudad, "Sede Norte", "UTC", "Gerencia");
        (_sedeA2, _areaA2, _puntoA2) = await SedeAsync(_orgA, ciudad, "Sede Bogotá", "America/Bogota", "Bodega");
        (_sedeB, _areaB, _puntoB) = await SedeAsync(_orgB, ciudad, "Sede B", "UTC", "Recepción B");
        await api.EjecutarAsync("INSERT INTO membresia_sede (id_organizacion, id_membresia, id_sede) VALUES (@p0, @p1, @p2)", _orgA, await Membresia(Correo("operadora")), _sedeA2);
        _membresia = await Membresia(Correo("gerente"));
        _membresiaB = await Membresia(Correo("gerenteb"));
        _cc = await api.ScalarAsync<int>("SELECT id_tipo_documento FROM tipo_documento WHERE codigo = 'CC'");
        _tipoPersona = await api.ScalarAsync<int>("INSERT INTO tipo_persona (id_organizacion, nombre, activo) VALUES (@p0, 'Visitante', true) RETURNING id_tipo_persona", _orgA);
        _tipoPersonaB = await api.ScalarAsync<int>("INSERT INTO tipo_persona (id_organizacion, nombre, activo) VALUES (@p0, 'Visitante', true) RETURNING id_tipo_persona", _orgB);
        _categoria = await CategoriaAsync(_orgA);
        _categoriaB = await CategoriaAsync(_orgB);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // ---------- Apoyo ----------

    private string Correo(string nombre) => $"{nombre}.{_sufijo}@reportes.test";
    private Task<HttpClient> Cliente(string nombre) => api.ClienteAutenticadoAsync(Correo(nombre));
    private Task<int> Membresia(string correo) =>
        api.ScalarAsync<int>("SELECT m.id_membresia FROM membresia_organizacion m JOIN usuario u ON u.id_usuario = m.id_usuario WHERE u.correo = @p0", correo);

    private async Task<(int Sede, int Area, int Punto)> SedeAsync(int org, int ciudad, string nombre, string zona, string area)
    {
        var sede = await api.ScalarAsync<int>("INSERT INTO sede (id_organizacion, id_ciudad, nombre, zona_horaria, activo) VALUES (@p0, @p1, @p2, @p3, true) RETURNING id_sede", org, ciudad, nombre, zona);
        var idArea = await api.ScalarAsync<int>("INSERT INTO area (id_organizacion, id_sede, nombre, es_comun_zona_empresarial, activo) VALUES (@p0, @p1, @p2, false, true) RETURNING id_area", org, sede, area);
        var punto = await api.ScalarAsync<int>("INSERT INTO punto_acceso (id_organizacion, id_sede, nombre, modo_acceso, activo, creado_en) VALUES (@p0, @p1, @p2, 'Ambos', true, now()) RETURNING id_punto_acceso", org, sede, $"Portería {nombre}");
        return (sede, idArea, punto);
    }

    /// <summary>Categoría de flujo automático: el registro nace aprobado (sin decisión humana).</summary>
    private Task<int> CategoriaAsync(int org) =>
        api.ScalarAsync<int>("""
            INSERT INTO categoria_acceso (id_organizacion, codigo, nombre, flujo_aprobacion, modalidades_permitidas, exige_anfitrion, exige_motivo, permite_vehiculos, permite_dispositivos, orden, activo, creado_en)
            VALUES (@p0, 'VISITA', 'Visita', 'Automatico', '{Unica,Diaria,Temporal}'::text[], true, true, true, true, 0, true, now()) RETURNING id_categoria_acceso
            """, org);

    private static async Task<JsonElement> Leer(HttpResponseMessage respuesta, HttpStatusCode esperado)
    {
        var cuerpo = await respuesta.Content.ReadAsStringAsync();
        Assert.True(esperado == respuesta.StatusCode, $"Se esperaba {(int)esperado} y llegó {(int)respuesta.StatusCode}: {cuerpo}");
        return cuerpo.Length == 0 ? default : JsonDocument.Parse(cuerpo).RootElement.Clone();
    }

    private async Task<int> PersonaAsync(HttpClient cliente, string nombre, int? tipo = null, string? empresa = null)
    {
        var persona = await Leer(await cliente.PostAsJsonAsync("/api/personas", new
        {
            idTipoPersona = tipo ?? _tipoPersona, idTipoDocumento = _cc, numeroDocumento = Random.Shared.NextInt64(10_000_000, 9_999_999_999).ToString(),
            nombres = nombre, apellidos = $"Rep {_sufijo}", correo = "persona@reportes.test", empresaProcedencia = empresa,
        }), HttpStatusCode.Created);
        return persona.GetProperty("idPersona").GetInt32();
    }

    private async Task<int> AccesoAsync(HttpClient cliente, int persona, int sede, int area, string modalidad = "Unica", int? categoria = null, int? membresia = null, object[]? objetos = null)
    {
        var registro = await Leer(await cliente.PostAsJsonAsync("/api/accesos", new
        {
            idPersona = persona, idCategoriaAcceso = categoria ?? _categoria, idSede = sede, idArea = area, idMembresiaResponsable = membresia ?? _membresia,
            modalidad, fechaInicio = Hoy, fechaFin = modalidad == "Temporal" ? Hoy.AddDays(2) : (DateOnly?)null,
            horaInicio = modalidad == "Temporal" ? "00:00:00" : null, horaFin = modalidad == "Temporal" ? "23:59:59" : null,
            motivo = "Reunión", objetos = objetos ?? [],
        }), HttpStatusCode.Created);
        Assert.Equal("Aprobada", registro.GetProperty("estado").GetString());
        return registro.GetProperty("idAutorizacion").GetInt32();
    }

    private static Task<HttpResponseMessage> Post(HttpClient cliente, string ruta, int punto)
    {
        var mensaje = new HttpRequestMessage(HttpMethod.Post, ruta) { Content = JsonContent.Create(new { idPuntoAcceso = punto }) };
        mensaje.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        return cliente.SendAsync(mensaje);
    }

    private static async Task<int> EntradaAsync(HttpClient cliente, int acceso, int punto) =>
        (await Leer(await Post(cliente, $"/api/accesos/{acceso}/entrada", punto), HttpStatusCode.OK)).GetProperty("idPermanencia").GetInt32();

    private static async Task SalidaAsync(HttpClient cliente, int permanencia, int punto) =>
        await Leer(await Post(cliente, $"/api/accesos/permanencias/{permanencia}/salida", punto), HttpStatusCode.OK);

    private static async Task<JsonElement> Reporte(HttpClient cliente, string codigo, string consulta = "", HttpStatusCode esperado = HttpStatusCode.OK) =>
        await Leer(await cliente.GetAsync($"/api/reportes/{codigo}?{consulta}"), esperado);

    private static List<JsonElement> Filas(JsonElement r) => r.GetProperty("filas").EnumerateArray().ToList();
    private static string? Texto(JsonElement fila, string clave) => fila.GetProperty(clave).ValueKind == JsonValueKind.Null ? null : fila.GetProperty(clave).ToString();
    private static decimal? Indicador(JsonElement r, string clave) =>
        r.GetProperty("indicadores").EnumerateArray().Single(x => x.GetProperty("clave").GetString() == clave).GetProperty("valor") is { ValueKind: JsonValueKind.Number } v ? v.GetDecimal() : null;

    /// <summary>Escenario base: una visita finalizada (entrada y salida) y una en curso en la sede Norte.</summary>
    private async Task<(int Finalizada, int EnCurso, string Filtro)> EscenarioVisitasAsync(HttpClient gerente, string etiqueta)
    {
        var p1 = await PersonaAsync(gerente, $"Salió{etiqueta}", empresa: "Proveedora SAS");
        var p2 = await PersonaAsync(gerente, $"Dentro{etiqueta}");
        var a1 = await AccesoAsync(gerente, p1, _sedeA, _areaA);
        var a2 = await AccesoAsync(gerente, p2, _sedeA, _areaA);
        var permanencia = await EntradaAsync(gerente, a1, _puntoA);
        await SalidaAsync(gerente, permanencia, _puntoA);
        await EntradaAsync(gerente, a2, _puntoA);
        return (p1, p2, $"persona={Uri.EscapeDataString(etiqueta)}");
    }

    // ---------- Catálogo y permisos ----------

    [Fact]
    public async Task El_catalogo_depende_de_los_modulos_y_del_alcance_y_sin_permisos_no_se_consulta_ni_exporta()
    {
        var gerente = await Cliente("gerente");
        var catalogo = await Leer(await gerente.GetAsync("/api/reportes"), HttpStatusCode.OK);
        Assert.Equal(10, catalogo.GetArrayLength());

        // Operadora: sin vehículos y, por estar limitada a una sede, sin auditoría (la bitácora no tiene sede).
        var operadora = await Cliente("operadora");
        var suyo = (await Leer(await operadora.GetAsync("/api/reportes"), HttpStatusCode.OK)).EnumerateArray().Select(x => x.GetProperty("codigo").GetString()).ToList();
        Assert.Equal(8, suyo.Count);
        Assert.DoesNotContain("movimientos-vehiculares", suyo);
        Assert.DoesNotContain("auditoria", suyo);
        await Reporte(operadora, "auditoria", esperado: HttpStatusCode.Forbidden);
        await Reporte(operadora, "movimientos-vehiculares", esperado: HttpStatusCode.Forbidden);
        Assert.Equal(HttpStatusCode.Forbidden, (await operadora.GetAsync("/api/reportes/movimientos-vehiculares/excel")).StatusCode);

        // Sin el módulo Reportes: 403 en todo (consulta y exportación).
        var sin = await Cliente("sinreportes");
        Assert.Equal(HttpStatusCode.Forbidden, (await sin.GetAsync("/api/reportes")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await sin.GetAsync("/api/reportes/entradas-salidas")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await sin.GetAsync("/api/reportes/entradas-salidas/pdf")).StatusCode);
        // Reportes sin módulos fuente: catálogo vacío y 403 por reporte.
        var solo = await Cliente("soloreportes");
        Assert.Equal(0, (await Leer(await solo.GetAsync("/api/reportes"), HttpStatusCode.OK)).GetArrayLength());
        await Reporte(solo, "historial-visitas", esperado: HttpStatusCode.Forbidden);
        Assert.Equal(HttpStatusCode.Forbidden, (await solo.GetAsync("/api/reportes/historial-visitas/excel")).StatusCode);
        await Reporte(gerente, "no-existe", esperado: HttpStatusCode.NotFound);
    }

    // ---------- Visitas, movimientos, presencia y permanencia ----------

    [Fact]
    public async Task Visitas_movimientos_presencia_y_permanencia_salen_de_los_registros_reales()
    {
        var gerente = await Cliente("gerente");
        var (finalizada, enCurso, filtro) = await EscenarioVisitasAsync(gerente, $"V{_sufijo}");

        var historial = await Reporte(gerente, "historial-visitas", filtro);
        Assert.Equal(2, historial.GetProperty("total").GetInt32());
        var filas = Filas(historial);
        var salio = filas.Single(x => Texto(x, "persona")!.StartsWith("Salió"));
        var dentro = filas.Single(x => Texto(x, "persona")!.StartsWith("Dentro"));
        Assert.Equal("Proveedora SAS", Texto(salio, "empresa"));
        Assert.Equal("Finalizada", Texto(salio, "estado"));
        Assert.NotNull(Texto(salio, "salida"));
        Assert.Equal("En curso", Texto(dentro, "estado"));
        Assert.Null(Texto(dentro, "salida")); // Sin salida ficticia.
        Assert.Equal(Correo("gerente"), Texto(dentro, "anfitrion"));
        Assert.Equal("Gerencia", Texto(dentro, "area"));
        Assert.Equal(1, Indicador(historial, "enCurso"));
        // Filtro por estado y por tipo de persona (combinados).
        Assert.Equal(1, (await Reporte(gerente, "historial-visitas", $"{filtro}&estado=Ingreso&tipo={_tipoPersona}")).GetProperty("total").GetInt32());

        var movimientos = await Reporte(gerente, "entradas-salidas", filtro);
        Assert.Equal(3, movimientos.GetProperty("total").GetInt32());
        Assert.Equal(2, Indicador(movimientos, "entradas"));
        Assert.Equal(1, (await Reporte(gerente, "entradas-salidas", $"{filtro}&tipo=Salida")).GetProperty("total").GetInt32());
        Assert.All(Filas(movimientos), f => Assert.Equal(Correo("gerente"), Texto(f, "operador")));

        // Personas dentro: solo la entrada sin salida.
        var presentes = await Reporte(gerente, "personas-dentro", filtro);
        Assert.Equal(1, presentes.GetProperty("total").GetInt32());
        Assert.StartsWith("Dentro", Texto(Filas(presentes)[0], "persona"));
        Assert.True(Filas(presentes)[0].GetProperty("tiempo").GetInt64() >= 0);

        // Permanencia: la finalizada tiene duración; la abierta no tiene salida ni duración final.
        var permanencia = await Reporte(gerente, "permanencia", filtro);
        Assert.Equal(2, permanencia.GetProperty("total").GetInt32());
        var abierta = Filas(permanencia).Single(x => Texto(x, "estado") == "En curso");
        Assert.Null(Texto(abierta, "salida"));
        Assert.Null(Texto(abierta, "duracion"));
        var cerrada = Filas(permanencia).Single(x => Texto(x, "estado") == "Finalizada");
        var duracion = await api.ScalarAsync<long>("SELECT duracion_segundos FROM permanencia WHERE id_persona = @p0", finalizada);
        Assert.Equal(duracion, cerrada.GetProperty("duracion").GetInt64());
        Assert.Equal(duracion, Indicador(permanencia, "maxima"));
        Assert.Equal(1, Indicador(permanencia, "abiertas"));
        Assert.Equal(1, (await Reporte(gerente, "permanencia", $"{filtro}&estado=Cerrada")).GetProperty("total").GetInt32());

        // Agregados por ubicación y por unidad (con gráfico).
        var ubicacion = await Reporte(gerente, "visitas-ubicacion", filtro);
        var norte = Filas(ubicacion).Single();
        Assert.Equal("Sede Norte", Texto(norte, "sede"));
        Assert.Equal(2, norte.GetProperty("visitas").GetInt64());
        Assert.Equal(2, norte.GetProperty("visitantes").GetInt64());
        Assert.Equal(2, norte.GetProperty("entradas").GetInt64());
        Assert.Equal(1, norte.GetProperty("salidas").GetInt64());
        Assert.Equal(1, norte.GetProperty("pendientes").GetInt64());
        Assert.Equal("Sede Norte", ubicacion.GetProperty("grafico").GetProperty("categorias")[0].GetString());
        var unidad = Filas(await Reporte(gerente, "visitas-unidad", filtro)).Single();
        Assert.Equal("Gerencia", Texto(unidad, "area"));
        Assert.Equal(1, unidad.GetProperty("activas").GetInt64());
        Assert.Equal(1, unidad.GetProperty("finalizadas").GetInt64());
        Assert.Equal(Hoy.ToString("yyyy-MM-dd"), Texto(unidad, "ultima"));
        _ = enCurso;
    }

    [Fact]
    public async Task Paginacion_y_ordenamiento_se_hacen_en_el_servidor_y_el_orden_se_valida()
    {
        var gerente = await Cliente("gerente");
        var (_, _, filtro) = await EscenarioVisitasAsync(gerente, $"P{_sufijo}");
        var pagina1 = await Reporte(gerente, "entradas-salidas", $"{filtro}&tamano=2&pagina=1&orden=persona&direccion=asc");
        var pagina2 = await Reporte(gerente, "entradas-salidas", $"{filtro}&tamano=2&pagina=2&orden=persona&direccion=asc");
        Assert.Equal(3, pagina1.GetProperty("total").GetInt32());
        Assert.Equal(2, Filas(pagina1).Count);
        Assert.Single(Filas(pagina2));
        var nombres = Filas(pagina1).Concat(Filas(pagina2)).Select(x => Texto(x, "persona")!).ToList();
        Assert.Equal(nombres.OrderBy(x => x, StringComparer.Ordinal).ToList(), nombres);
        Assert.Equal("persona", pagina1.GetProperty("orden").GetString());
        // Una columna no ordenable o inexistente no llega a la consulta.
        await Reporte(gerente, "entradas-salidas", "orden=hora", HttpStatusCode.BadRequest);
        await Reporte(gerente, "entradas-salidas", "orden=id_persona;drop", HttpStatusCode.BadRequest);
        await Reporte(gerente, "entradas-salidas", "direccion=arriba", HttpStatusCode.BadRequest);
    }

    // ---------- Autorizaciones y vencidas ----------

    [Fact]
    public async Task Autorizaciones_vencidas_aplican_la_regla_de_vigencia_en_la_hora_local_de_la_sede()
    {
        var gerente = await Cliente("gerente");
        var etiqueta = $"Z{_sufijo}";
        var persona = await PersonaAsync(gerente, etiqueta);
        // Se crean por la API (aprobadas) y se llevan al pasado una a una para no cruzar periodos en la misma sede.
        var vencida = await AccesoAsync(gerente, persona, _sedeA, _areaA, "Temporal");
        await api.EjecutarAsync("UPDATE autorizacion SET fecha_inicio = @p1, fecha_fin = @p2 WHERE id_autorizacion = @p0", vencida, Hoy.AddDays(-10), Hoy.AddDays(-3));
        var rechazadaVieja = await AccesoAsync(gerente, persona, _sedeA, _areaA, "Temporal");
        await api.EjecutarAsync("UPDATE autorizacion SET fecha_inicio = @p1, fecha_fin = @p2, estado = 'Rechazada', motivo_decision = 'Datos incompletos' WHERE id_autorizacion = @p0", rechazadaVieja, Hoy.AddDays(-20), Hoy.AddDays(-12));
        // Temporal que terminó hoy a las 00:00:01 (UTC): ya venció aunque la fecha final sea hoy.
        var hoyMismo = await AccesoAsync(gerente, persona, _sedeA, _areaA, "Temporal");
        await api.EjecutarAsync("UPDATE autorizacion SET fecha_inicio = @p1, fecha_fin = @p1, hora_inicio = '00:00:00', hora_fin = '00:00:01' WHERE id_autorizacion = @p0", hoyMismo, Hoy);
        var vigente = await AccesoAsync(gerente, persona, _sedeA2, _areaA2, "Temporal");

        var reporte = await Reporte(gerente, "autorizaciones-vencidas", $"persona={etiqueta}&orden=dias&direccion=desc");
        var filas = Filas(reporte);
        Assert.Equal([vencida, hoyMismo], filas.Select(x => x.GetProperty("id").GetInt32()).ToArray());
        Assert.Equal(3, filas[0].GetProperty("dias").GetInt32());
        Assert.Equal(0, filas[1].GetProperty("dias").GetInt32());
        // Coherente con la regla del sistema (ReglasAutorizacion.Vencio) sobre las filas de la base.
        foreach (var id in new[] { vencida, vigente, rechazadaVieja, hoyMismo })
        {
            var a = new Autorizacion
            {
                Modalidad = "Temporal",
                FechaFin = DateOnly.FromDateTime(await api.ScalarAsync<DateTime>("SELECT fecha_fin FROM autorizacion WHERE id_autorizacion = @p0", id)),
                HoraFin = TimeOnly.FromTimeSpan(await api.ScalarAsync<TimeSpan>("SELECT hora_fin FROM autorizacion WHERE id_autorizacion = @p0", id)),
            };
            var estado = await api.ScalarAsync<string>("SELECT estado FROM autorizacion WHERE id_autorizacion = @p0", id);
            Assert.Equal(estado == "Aprobada" && ReglasAutorizacion.Vencio(a, DateTime.UtcNow), filas.Any(f => f.GetProperty("id").GetInt32() == id));
        }
        // Rango de fechas sobre el vencimiento.
        Assert.Equal(1, (await Reporte(gerente, "autorizaciones-vencidas", $"persona={etiqueta}&desde={Hoy.AddDays(-4):yyyy-MM-dd}&hasta={Hoy.AddDays(-1):yyyy-MM-dd}")).GetProperty("total").GetInt32());

        // Reporte general: las cuatro, con vigencia calculada y filtros por estado y modalidad.
        var todas = await Reporte(gerente, "autorizaciones", $"persona={etiqueta}");
        Assert.Equal(4, todas.GetProperty("total").GetInt32());
        Assert.Equal("Vencida", Texto(Filas(todas).Single(x => x.GetProperty("id").GetInt32() == vencida), "vigencia"));
        Assert.Equal("Vigente", Texto(Filas(todas).Single(x => x.GetProperty("id").GetInt32() == vigente), "vigencia"));
        Assert.Equal("Automática (política)", Texto(Filas(todas).Single(x => x.GetProperty("id").GetInt32() == vigente), "autoriza"));
        Assert.Equal(1, (await Reporte(gerente, "autorizaciones", $"persona={etiqueta}&estado=Rechazada")).GetProperty("total").GetInt32());
        Assert.Equal(0, (await Reporte(gerente, "autorizaciones", $"persona={etiqueta}&tipo=Unica")).GetProperty("total").GetInt32());
    }

    // ---------- Filtros, alcance y aislamiento ----------

    [Fact]
    public async Task Fechas_locales_de_la_sede_alcance_por_sede_y_aislamiento_entre_organizaciones()
    {
        var gerente = await Cliente("gerente");
        var etiqueta = $"B{_sufijo}";
        var persona = await PersonaAsync(gerente, etiqueta);
        var acceso = await AccesoAsync(gerente, persona, _sedeA2, _areaA2);
        await EntradaAsync(gerente, acceso, _puntoA2);
        // 03:00 UTC del 10 de enero = 22:00 del 9 de enero en Bogotá: el movimiento pertenece al día local 9.
        await api.EjecutarAsync("UPDATE movimiento_acceso SET ocurrido_en = '2026-01-10T03:00:00Z' WHERE id_autorizacion = @p0", acceso);
        Assert.Equal(1, (await Reporte(gerente, "entradas-salidas", $"persona={etiqueta}&desde=2026-01-09&hasta=2026-01-09")).GetProperty("total").GetInt32());
        Assert.Equal(0, (await Reporte(gerente, "entradas-salidas", $"persona={etiqueta}&desde=2026-01-10")).GetProperty("total").GetInt32());
        var fila = Filas(await Reporte(gerente, "entradas-salidas", $"persona={etiqueta}"))[0];
        Assert.Equal("2026-01-09", Texto(fila, "fecha"));
        Assert.Equal("22:00:00", Texto(fila, "hora"));

        // Validaciones de filtros.
        await Reporte(gerente, "entradas-salidas", "desde=2026-01-10&hasta=2026-01-09", HttpStatusCode.BadRequest);
        Assert.Equal(HttpStatusCode.BadRequest, (await gerente.GetAsync("/api/reportes/entradas-salidas/excel?desde=2026-01-10&hasta=2026-01-09")).StatusCode);
        await Reporte(gerente, "entradas-salidas", $"idSede={_sedeB}", HttpStatusCode.Forbidden); // Sede de otra organización.
        await Reporte(gerente, "entradas-salidas", $"idArea={_areaB}", HttpStatusCode.Forbidden);

        // Operadora limitada a la sede Bogotá: no puede pedir la sede Norte ni la ve en los resultados u opciones.
        var operadora = await Cliente("operadora");
        await Reporte(operadora, "historial-visitas", $"idSede={_sedeA}", HttpStatusCode.Forbidden);
        Assert.Equal(HttpStatusCode.Forbidden, (await operadora.GetAsync($"/api/reportes/historial-visitas/pdf?idSede={_sedeA}")).StatusCode);
        var opciones = await Leer(await operadora.GetAsync("/api/reportes/historial-visitas/filtros"), HttpStatusCode.OK);
        Assert.Equal([_sedeA2.ToString()], opciones.GetProperty("sedes").EnumerateArray().Select(x => x.GetProperty("valor").GetString()!).ToArray());
        Assert.All(opciones.GetProperty("areas").EnumerateArray(), a => Assert.Equal(_sedeA2, a.GetProperty("idSede").GetInt32()));
        var visitasNorte = await EscenarioVisitasAsync(gerente, $"N{_sufijo}");
        Assert.Equal(0, (await Reporte(operadora, "historial-visitas", visitasNorte.Filtro)).GetProperty("total").GetInt32());
        Assert.Equal(1, (await Reporte(operadora, "personas-dentro", $"persona={etiqueta}")).GetProperty("total").GetInt32());

        // Otra organización: con los mismos filtros no ve nada de A, y sus opciones no traen sedes de A.
        var otra = await Cliente("gerenteb");
        Assert.Equal(0, (await Reporte(otra, "entradas-salidas", $"persona={etiqueta}")).GetProperty("total").GetInt32());
        Assert.Equal(0, (await Reporte(otra, "historial-visitas", visitasNorte.Filtro)).GetProperty("total").GetInt32());
        await Reporte(otra, "entradas-salidas", $"idSede={_sedeA}", HttpStatusCode.Forbidden);
        var opcionesB = await Leer(await otra.GetAsync("/api/reportes/entradas-salidas/filtros"), HttpStatusCode.OK);
        Assert.Equal([_sedeB.ToString()], opcionesB.GetProperty("sedes").EnumerateArray().Select(x => x.GetProperty("valor").GetString()!).ToArray());
        // Un X-Organizacion-Id ajeno no cambia la organización (solo la plataforma puede seleccionarla).
        var forzada = new HttpRequestMessage(HttpMethod.Get, $"/api/reportes/entradas-salidas?persona={etiqueta}");
        forzada.Headers.Add("X-Organizacion-Id", _orgA.ToString());
        var respuesta = await otra.SendAsync(forzada);
        Assert.True(respuesta.StatusCode is HttpStatusCode.Forbidden || (await Leer(respuesta, HttpStatusCode.OK)).GetProperty("total").GetInt32() == 0);
    }

    // ---------- Vehículos y auditoría ----------

    [Fact]
    public async Task Movimientos_vehiculares_coinciden_con_movimiento_objeto_y_la_auditoria_es_de_la_organizacion()
    {
        var gerente = await Cliente("gerente");
        var etiqueta = $"C{_sufijo}";
        var persona = await PersonaAsync(gerente, etiqueta);
        var placa = $"RP{_sufijo[..4].ToUpperInvariant()}";
        var vehiculo = await api.ScalarAsync<int>("INSERT INTO vehiculo (id_organizacion, placa, placa_normalizada, tipo, activo) VALUES (@p0, @p1, @p1, 'Camioneta', true) RETURNING id_vehiculo", _orgA, placa);
        await api.EjecutarAsync("INSERT INTO persona_vehiculo (id_organizacion, id_persona, id_vehiculo, relacion, activo) VALUES (@p0, @p1, @p2, 'Propietario', true)", _orgA, persona, vehiculo);
        var registro = await Leer(await gerente.PostAsJsonAsync("/api/accesos", new
        {
            idPersona = persona, idCategoriaAcceso = _categoria, idSede = _sedeA, idArea = _areaA, idMembresiaResponsable = _membresia,
            modalidad = "Unica", fechaInicio = Hoy, motivo = "Entrega", objetos = new[] { new { tipoObjeto = "Vehiculo", idObjeto = vehiculo } },
        }), HttpStatusCode.Created);
        var acceso = registro.GetProperty("idAutorizacion").GetInt32();
        var objeto = registro.GetProperty("objetos")[0].GetProperty("idAutorizacionObjeto").GetInt32();
        if (registro.GetProperty("objetos")[0].GetProperty("estado").GetString() != "Aprobada")
            await Leer(await gerente.PostAsJsonAsync($"/api/accesos/{acceso}/objetos/{objeto}/aprobar", new { motivo = (string?)null }), HttpStatusCode.OK);
        await EntradaAsync(gerente, acceso, _puntoA);
        await Leer(await Post(gerente, $"/api/accesos/{acceso}/objetos/{objeto}/entrada", _puntoA), HttpStatusCode.OK);

        var dentro = await Reporte(gerente, "movimientos-vehiculares", $"persona={placa.ToLowerInvariant()}");
        Assert.Equal(1, dentro.GetProperty("total").GetInt32());
        Assert.Equal("Dentro", Texto(Filas(dentro)[0], "estado"));
        await Leer(await Post(gerente, $"/api/accesos/{acceso}/objetos/{objeto}/salida", _puntoA), HttpStatusCode.OK);
        var ambos = await Reporte(gerente, "movimientos-vehiculares", $"persona={etiqueta}");
        Assert.Equal(await api.ScalarAsync<long>("SELECT count(*) FROM movimiento_objeto WHERE id_vehiculo = @p0", vehiculo), ambos.GetProperty("total").GetInt32());
        Assert.Equal(["Con salida", "Salida registrada"], Filas(ambos).Select(x => Texto(x, "estado")!).Order().ToArray());
        Assert.All(Filas(ambos), f => { Assert.Equal(placa, Texto(f, "placa")); Assert.Equal("Camioneta", Texto(f, "tipoVehiculo")); });
        Assert.Equal(0, (await Reporte(gerente, "movimientos-vehiculares", $"persona={etiqueta}&estado=Dentro")).GetProperty("total").GetInt32());
        Assert.Equal(1, (await Reporte(gerente, "movimientos-vehiculares", $"persona={etiqueta}&tipo=Salida")).GetProperty("total").GetInt32());

        // Auditoría: eventos reales de la organización (la entrada quedó auditada), filtrables por entidad y usuario.
        var auditoria = await Reporte(gerente, "auditoria", $"tipo=Autorizacion&persona={Uri.EscapeDataString(Correo("gerente"))}");
        Assert.True(auditoria.GetProperty("total").GetInt32() > 0);
        Assert.Contains(Filas(auditoria), f => Texto(f, "accion") == "Registrar entrada" && Texto(f, "registro") == acceso.ToString());
        Assert.All(Filas(auditoria), f => Assert.Equal(Correo("gerente"), Texto(f, "usuario")));
        var otra = await Cliente("gerenteb");
        var auditoriaB = await Reporte(otra, "auditoria", $"tipo=Autorizacion&persona={Uri.EscapeDataString(Correo("gerente"))}");
        Assert.Equal(0, auditoriaB.GetProperty("total").GetInt32());
    }

    // ---------- Exportaciones ----------

    private static byte[] Imagen(SKEncodedImageFormat formato)
    {
        using var mapa = new SKBitmap(240, 80);
        using (var lienzo = new SKCanvas(mapa)) lienzo.Clear(new SKColor(0x69, 0x53, 0xDA));
        using var imagen = SKImage.FromBitmap(mapa);
        return imagen.Encode(formato, 90).ToArray();
    }

    [Fact]
    public async Task Excel_y_pdf_traen_encabezado_logo_filtros_y_las_mismas_filas_de_la_consulta_y_quedan_auditados()
    {
        var gerente = await Cliente("gerente");
        // Logo WebP configurado en la organización: el reporte lo convierte (Excel y PDF no lo admiten de forma uniforme).
        using var logo = new MultipartFormDataContent { { new ByteArrayContent(Imagen(SKEncodedImageFormat.Webp)), "archivo", "logo.webp" } };
        await Leer(await gerente.PostAsync($"/api/administracion/organizaciones/{_orgA}/logo", logo), HttpStatusCode.OK);
        var (_, _, filtro) = await EscenarioVisitasAsync(gerente, $"E{_sufijo}");
        var consulta = await Reporte(gerente, "entradas-salidas", $"{filtro}&tamano=1");
        Assert.Equal(3, consulta.GetProperty("total").GetInt32());

        var excel = await gerente.GetAsync($"/api/reportes/entradas-salidas/excel?{filtro}&tamano=1&desde={Hoy:yyyy-MM-dd}");
        Assert.Equal(HttpStatusCode.OK, excel.StatusCode);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", excel.Content.Headers.ContentType?.MediaType);
        using (var libro = new XLWorkbook(await excel.Content.ReadAsStreamAsync()))
        {
            var hoja = libro.Worksheet(1);
            var textos = hoja.CellsUsed().Select(c => c.GetString()).ToList();
            Assert.Contains($"Reportes A {_sufijo}", textos);
            Assert.Contains("Entradas y salidas", textos);
            Assert.Contains(textos, t => t.Contains(Correo("gerente")) && t.StartsWith("Generado:"));
            Assert.Contains("Periodo", textos);
            Assert.Contains(textos, t => t.StartsWith($"Desde {Hoy.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture)}"));
            Assert.Contains($"E{_sufijo}", textos);
            Assert.Single(hoja.Pictures); // Logo de la organización.
            // Exporta todas las filas de los filtros (no solo la página de 1): las 3 de la consulta.
            var encabezado = hoja.CellsUsed().Last(c => c.GetString() == "Persona").Address.RowNumber;
            Assert.Equal(3, hoja.RowsUsed().Count(r => r.RowNumber() > encabezado));
            Assert.True(hoja.AutoFilter.IsEnabled);
            Assert.Equal(encabezado, hoja.SheetView.SplitRow);
            Assert.Equal("Indicadores", libro.Worksheet(2).Name);
        }

        var pdf = await gerente.GetAsync($"/api/reportes/entradas-salidas/pdf?{filtro}");
        Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
        var bytes = await pdf.Content.ReadAsByteArrayAsync();
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
        Assert.Matches(@"/Subtype\s*/Image", System.Text.Encoding.Latin1.GetString(bytes)); // Logo embebido.

        // Reportes agregados con gráfico también se exportan.
        Assert.Equal(HttpStatusCode.OK, (await gerente.GetAsync($"/api/reportes/visitas-ubicacion/pdf?{filtro}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await gerente.GetAsync($"/api/reportes/visitas-unidad/excel?{filtro}")).StatusCode);

        var auditadas = await api.ScalarAsync<long>(
            "SELECT count(*) FROM auditoria WHERE id_organizacion = @p0 AND accion = 'ExportarReporte' AND id_registro = 'entradas-salidas' AND valor_nuevo LIKE '%\"Filas\":3%'", _orgA);
        Assert.Equal(2, auditadas);
    }

    [Fact]
    public async Task Exportaciones_extensas_paginan_el_pdf_y_respetan_el_maximo_configurado()
    {
        var gerente = await Cliente("gerente");
        var etiqueta = $"X{_sufijo}";
        var persona = await PersonaAsync(gerente, etiqueta);
        var usuario = await api.ScalarAsync<int>("SELECT id_usuario FROM usuario WHERE correo = @p0", Correo("gerente"));
        // 1 200 intentos denegados (datos de volumen insertados en la tabla real de movimientos).
        await api.EjecutarAsync("""
            INSERT INTO movimiento_acceso (id_organizacion, id_persona, id_sede, id_punto_acceso, id_usuario_registra, tipo_movimiento, resultado, motivo_denegacion, medio, ocurrido_en)
            SELECT @p0, @p1, @p2, @p3, @p4, 'Entrada', 'Denegado', 'Prueba de volumen ' || g, 'Manual', now() - (g || ' minutes')::interval
            FROM generate_series(1, 1200) g
            """, _orgA, persona, _sedeA, _puntoA, usuario);

        var excel = await gerente.GetAsync($"/api/reportes/entradas-salidas/excel?persona={etiqueta}");
        Assert.Equal(HttpStatusCode.OK, excel.StatusCode);
        using (var libro = new XLWorkbook(await excel.Content.ReadAsStreamAsync()))
        {
            var hoja = libro.Worksheet(1);
            var encabezado = hoja.CellsUsed().Last(c => c.GetString() == "Persona").Address.RowNumber;
            Assert.Equal(1200, hoja.RowsUsed().Count(r => r.RowNumber() > encabezado));
        }
        var pdf = await gerente.GetAsync($"/api/reportes/entradas-salidas/pdf?persona={etiqueta}");
        Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
        var contenido = await pdf.Content.ReadAsByteArrayAsync();
        using var documento = PdfSharp.Pdf.IO.PdfReader.Open(new MemoryStream(contenido), PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import);
        Assert.True(documento.PageCount > 10, $"Páginas: {documento.PageCount}");

        // Con un máximo menor, la exportación se rechaza (422) en lugar de truncarse en silencio; la consulta paginada sigue funcionando.
        using var limitada = api.WithWebHostBuilder(b => b.UseSetting("Reportes:MaximoFilasPdf", "100"));
        var cliente = limitada.CreateClient();
        var login = await Leer(await cliente.PostAsJsonAsync("/api/auth/login", new { correo = Correo("gerente"), password = ApiFactory.Contrasena }), HttpStatusCode.OK);
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", login.GetProperty("accessToken").GetString());
        var rechazo = await Leer(await cliente.GetAsync($"/api/reportes/entradas-salidas/pdf?persona={etiqueta}"), HttpStatusCode.UnprocessableEntity);
        Assert.Contains("acota", rechazo.GetProperty("detail").GetString());
        Assert.Equal(1200, (await Reporte(cliente, "entradas-salidas", $"persona={etiqueta}")).GetProperty("total").GetInt32());
    }
}
