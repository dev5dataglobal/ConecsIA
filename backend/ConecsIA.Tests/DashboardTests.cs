using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ApiConecsia.Services;
using ConecsIA.Tests.Infraestructura;

namespace ConecsIA.Tests;

/// <summary>
/// Dashboard operativo (RF-23, CA-18): corrige «autorizaciones activas» (estado Aprobada y vigente), y comprueba pendientes, rechazadas,
/// por vencer, personas sin salida y entradas por franja horaria, el alcance por sede y el aislamiento entre organizaciones.
/// </summary>
public sealed class DashboardTests(ApiFactory api) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private int _orgA, _orgB, _sedeA, _areaA, _puntoA, _sedeA2, _areaA2, _puntoA2, _membresia, _tipoPersona, _cc, _catAuto, _catSeguridad;
    private string _sufijo = "";
    private static DateOnly Hoy => DateOnly.FromDateTime(DateTime.UtcNow);

    public async Task InitializeAsync()
    {
        _sufijo = Guid.NewGuid().ToString("N")[..8];
        _orgA = await api.CrearOrganizacionAsync($"Dash A {_sufijo}");
        _orgB = await api.CrearOrganizacionAsync($"Dash B {_sufijo}");
        var gerencia = await api.CrearRolAsync(_orgA, "Gerencia");
        foreach (var m in new[] { "dashboard", "personas", "control_accesos", "autorizaciones" }) await api.AsignarModuloAsync(_orgA, gerencia, m);
        await api.CrearUsuarioAsync(Correo("gerente"), _orgA, gerencia);
        // Operadora limitada a la sede A2.
        await api.CrearUsuarioAsync(Correo("operadora"), _orgA, gerencia);
        var rolB = await api.CrearRolAsync(_orgB, "Gerencia B");
        await api.AsignarModuloAsync(_orgB, rolB, "dashboard");
        await api.CrearUsuarioAsync(Correo("gerenteb"), _orgB, rolB);

        var ciudad = await api.ScalarAsync<int>("SELECT min(id_ciudad) FROM ciudad");
        (_sedeA, _areaA, _puntoA) = await SedeAsync(_orgA, ciudad, "Sede Norte", "UTC");
        (_sedeA2, _areaA2, _puntoA2) = await SedeAsync(_orgA, ciudad, "Sede Bogotá", "America/Bogota");
        await api.EjecutarAsync("INSERT INTO membresia_sede (id_organizacion, id_membresia, id_sede) VALUES (@p0, @p1, @p2)", _orgA, await Membresia(Correo("operadora")), _sedeA2);
        _membresia = await Membresia(Correo("gerente"));
        _cc = await api.ScalarAsync<int>("SELECT id_tipo_documento FROM tipo_documento WHERE codigo = 'CC'");
        _tipoPersona = await api.ScalarAsync<int>("INSERT INTO tipo_persona (id_organizacion, nombre, activo) VALUES (@p0, 'Visitante', true) RETURNING id_tipo_persona", _orgA);
        _catAuto = await CategoriaAsync("VISITA", "Automatico");
        _catSeguridad = await CategoriaAsync("CONTRATISTA", "Seguridad");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private string Correo(string nombre) => $"{nombre}.{_sufijo}@dashboard.test";
    private Task<HttpClient> Cliente(string nombre) => api.ClienteAutenticadoAsync(Correo(nombre));
    private Task<int> Membresia(string correo) =>
        api.ScalarAsync<int>("SELECT m.id_membresia FROM membresia_organizacion m JOIN usuario u ON u.id_usuario = m.id_usuario WHERE u.correo = @p0", correo);

    private async Task<(int Sede, int Area, int Punto)> SedeAsync(int org, int ciudad, string nombre, string zona)
    {
        var sede = await api.ScalarAsync<int>("INSERT INTO sede (id_organizacion, id_ciudad, nombre, zona_horaria, activo) VALUES (@p0, @p1, @p2, @p3, true) RETURNING id_sede", org, ciudad, nombre, zona);
        var area = await api.ScalarAsync<int>("INSERT INTO area (id_organizacion, id_sede, nombre, es_comun_zona_empresarial, activo) VALUES (@p0, @p1, 'Área', false, true) RETURNING id_area", org, sede);
        var punto = await api.ScalarAsync<int>("INSERT INTO punto_acceso (id_organizacion, id_sede, nombre, modo_acceso, activo, creado_en) VALUES (@p0, @p1, @p2, 'Ambos', true, now()) RETURNING id_punto_acceso", org, sede, $"Portería {nombre}");
        return (sede, area, punto);
    }

    private Task<int> CategoriaAsync(string codigo, string flujo) =>
        api.ScalarAsync<int>("""
            INSERT INTO categoria_acceso (id_organizacion, codigo, nombre, flujo_aprobacion, modalidades_permitidas, exige_anfitrion, exige_motivo, permite_vehiculos, permite_dispositivos, orden, activo, creado_en)
            VALUES (@p0, @p1, @p1, @p2, '{Unica,Diaria,Temporal}'::text[], true, true, true, true, 0, true, now()) RETURNING id_categoria_acceso
            """, _orgA, codigo, flujo);

    private static async Task<JsonElement> Leer(HttpResponseMessage respuesta, HttpStatusCode esperado)
    {
        var cuerpo = await respuesta.Content.ReadAsStringAsync();
        Assert.True(esperado == respuesta.StatusCode, $"Se esperaba {(int)esperado} y llegó {(int)respuesta.StatusCode}: {cuerpo}");
        return cuerpo.Length == 0 ? default : JsonDocument.Parse(cuerpo).RootElement.Clone();
    }

    private async Task<int> PersonaAsync(HttpClient cliente, string nombre)
    {
        var persona = await Leer(await cliente.PostAsJsonAsync("/api/personas", new
        {
            idTipoPersona = _tipoPersona, idTipoDocumento = _cc, numeroDocumento = Random.Shared.NextInt64(10_000_000, 9_999_999_999).ToString(),
            nombres = nombre, apellidos = $"Dash {_sufijo}", correo = "persona@dashboard.test",
        }), HttpStatusCode.Created);
        return persona.GetProperty("idPersona").GetInt32();
    }

    /// <summary>Registro de acceso: «Unica» de hoy, o «Temporal» desde hoy hasta hoy + <paramref name="diasFin"/> a las 23:59:59.</summary>
    private async Task<(int Id, string Estado)> AccesoAsync(HttpClient cliente, int persona, int sede, int area, int categoria, string modalidad = "Unica", int diasFin = 0)
    {
        var temporal = modalidad == "Temporal";
        var registro = await Leer(await cliente.PostAsJsonAsync("/api/accesos", new
        {
            idPersona = persona, idCategoriaAcceso = categoria, idSede = sede, idArea = area, idMembresiaResponsable = _membresia,
            modalidad, fechaInicio = Hoy, fechaFin = temporal ? Hoy.AddDays(diasFin) : (DateOnly?)null,
            horaInicio = temporal ? "00:00:00" : null, horaFin = temporal ? "23:59:59" : null, motivo = "Reunión", objetos = Array.Empty<object>(),
        }), HttpStatusCode.Created);
        return (registro.GetProperty("idAutorizacion").GetInt32(), registro.GetProperty("estado").GetString()!);
    }

    private static async Task<int> EntradaAsync(HttpClient cliente, int acceso, int punto)
    {
        var mensaje = new HttpRequestMessage(HttpMethod.Post, $"/api/accesos/{acceso}/entrada") { Content = JsonContent.Create(new { idPuntoAcceso = punto }) };
        mensaje.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        return (await Leer(await cliente.SendAsync(mensaje), HttpStatusCode.OK)).GetProperty("idPermanencia").GetInt32();
    }

    private static Task<JsonElement> Dashboard(HttpClient cliente, string consulta = "periodo=7d", HttpStatusCode esperado = HttpStatusCode.OK) =>
        cliente.GetAsync($"/api/dashboard?{consulta}").ContinueWith(t => Leer(t.Result, esperado)).Unwrap();

    private static int Resumen(JsonElement d, string clave) => d.GetProperty("resumen").GetProperty(clave).GetInt32();

    [Fact]
    public async Task Los_indicadores_distinguen_activas_pendientes_rechazadas_por_vencer_y_sin_salida()
    {
        var gerente = await Cliente("gerente");
        var vacio = await Dashboard(gerente);
        Assert.All(new[] { "autorizacionesActivas", "autorizacionesPendientes", "autorizacionesRechazadas", "autorizacionesPorVencer", "personasSinSalida", "personasDentro" }, c => Assert.Equal(0, Resumen(vacio, c)));
        Assert.Equal(24, vacio.GetProperty("entradasPorHora").GetArrayLength());

        // Aprobada y vigente, fuera de la ventana: activa, no por vencer. Con entrada: queda dentro (una «Única» se consumiría).
        var normal = await AccesoAsync(gerente, await PersonaAsync(gerente, "Normal"), _sedeA, _areaA, _catAuto, "Temporal", diasFin: 5);
        Assert.Equal("Aprobada", normal.Estado);
        await EntradaAsync(gerente, normal.Id, _puntoA);
        // Temporal que termina en ~2 días: activa y por vencer dentro de la ventana de 72 h.
        var proxima = await AccesoAsync(gerente, await PersonaAsync(gerente, "Proxima"), _sedeA, _areaA, _catAuto, "Temporal", diasFin: 2);
        // Temporal que termina en ~5 días: activa, fuera de la ventana.
        await AccesoAsync(gerente, await PersonaAsync(gerente, "Lejana"), _sedeA, _areaA, _catAuto, "Temporal", diasFin: 5);
        // Flujo con decisión: una queda pendiente y otra se rechaza.
        var pendiente = await AccesoAsync(gerente, await PersonaAsync(gerente, "Pendiente"), _sedeA, _areaA, _catSeguridad);
        Assert.Equal("Pendiente", pendiente.Estado);
        var rechazada = await AccesoAsync(gerente, await PersonaAsync(gerente, "Rechazada"), _sedeA, _areaA, _catSeguridad);
        await Leer(await gerente.PostAsJsonAsync($"/api/accesos/{rechazada.Id}/rechazar", new { motivo = "Sin cita" }), HttpStatusCode.OK);
        // Aprobada y revocada: no cuenta como activa.
        var revocada = await AccesoAsync(gerente, await PersonaAsync(gerente, "Revocada"), _sedeA, _areaA, _catAuto);
        await Leer(await gerente.PostAsJsonAsync($"/api/accesos/{revocada.Id}/revocar", new { motivo = "Cambio de planes" }), HttpStatusCode.OK);

        var d = await Dashboard(gerente);
        Assert.Equal(3, Resumen(d, "autorizacionesActivas"));
        Assert.Equal(1, Resumen(d, "autorizacionesPendientes"));
        Assert.Equal(1, Resumen(d, "autorizacionesRechazadas"));
        Assert.Equal(1, Resumen(d, "autorizacionesPorVencer"));
        Assert.Equal(0, Resumen(d, "personasSinSalida"));
        Assert.Equal(1, Resumen(d, "personasDentro"));
        Assert.Equal(ReglasDashboard.VentanaPorVencerHoras, d.GetProperty("ventanaPorVencerHoras").GetInt32());
        var porVencer = d.GetProperty("porVencer").EnumerateArray().Single();
        Assert.Equal(proxima.Id, porVencer.GetProperty("idAutorizacion").GetInt32());
        Assert.Equal("Sede Norte", porVencer.GetProperty("sede").GetString());
        // Entradas por franja: una entrada confirmada, en la hora local (UTC) de la sede Norte.
        var franjas = d.GetProperty("entradasPorHora").EnumerateArray().ToList();
        Assert.Equal(Enumerable.Range(0, 24), franjas.Select(f => f.GetProperty("hora").GetInt32()));
        Assert.Equal(1, franjas.Sum(f => f.GetProperty("total").GetInt32()));

        // El periodo «hoy» conserva los pendientes (no dependen del periodo) y las rechazadas de hoy.
        var hoy = await Dashboard(gerente, "periodo=hoy");
        Assert.Equal(1, Resumen(hoy, "autorizacionesPendientes"));
        Assert.Equal(1, Resumen(hoy, "autorizacionesRechazadas"));
    }

    [Fact]
    public async Task Una_permanencia_abierta_de_un_dia_anterior_cuenta_como_sin_salida()
    {
        var gerente = await Cliente("gerente");
        var acceso = await AccesoAsync(gerente, await PersonaAsync(gerente, "Olvidada"), _sedeA, _areaA, _catAuto);
        var permanencia = await EntradaAsync(gerente, acceso.Id, _puntoA);
        var reciente = await Dashboard(gerente);
        Assert.Equal(0, Resumen(reciente, "personasSinSalida"));

        await api.EjecutarAsync("UPDATE permanencia SET abierta_en = now() - interval '2 days' WHERE id_permanencia = @p0", permanencia);
        var d = await Dashboard(gerente);
        Assert.Equal(1, Resumen(d, "personasSinSalida"));
        var fila = d.GetProperty("sinSalida").EnumerateArray().Single();
        Assert.Equal(permanencia, fila.GetProperty("idPermanencia").GetInt32());
        Assert.Equal("Sede Norte", fila.GetProperty("sede").GetString());
        Assert.Equal(1, Resumen(d, "personasDentro"));
    }

    [Fact]
    public async Task El_alcance_por_sede_y_la_organizacion_limitan_todos_los_indicadores()
    {
        var gerente = await Cliente("gerente");
        var enA = await AccesoAsync(gerente, await PersonaAsync(gerente, "EnNorte"), _sedeA, _areaA, _catAuto, "Temporal", diasFin: 5);
        await EntradaAsync(gerente, enA.Id, _puntoA);
        await AccesoAsync(gerente, await PersonaAsync(gerente, "PendNorte"), _sedeA, _areaA, _catSeguridad);
        await AccesoAsync(gerente, await PersonaAsync(gerente, "EnBogota"), _sedeA2, _areaA2, _catAuto);

        var todo = await Dashboard(gerente);
        Assert.Equal(2, Resumen(todo, "autorizacionesActivas"));
        Assert.Equal(2, todo.GetProperty("sedes").GetArrayLength());
        var soloBogota = await Dashboard(gerente, $"periodo=7d&sedeId={_sedeA2}");
        Assert.Equal(1, Resumen(soloBogota, "autorizacionesActivas"));
        Assert.Equal(0, Resumen(soloBogota, "autorizacionesPendientes"));

        // La operadora solo ve la sede Bogotá y no puede pedir otra.
        var operadora = await Cliente("operadora");
        var d = await Dashboard(operadora);
        Assert.Equal(1, Resumen(d, "autorizacionesActivas"));
        Assert.Equal(0, Resumen(d, "autorizacionesPendientes"));
        Assert.Equal(0, Resumen(d, "personasDentro"));
        Assert.Equal(["Sede Bogotá"], d.GetProperty("sedes").EnumerateArray().Select(s => s.GetProperty("nombre").GetString()).ToList());
        Assert.Equal(HttpStatusCode.BadRequest, (await operadora.GetAsync($"/api/dashboard?periodo=7d&sedeId={_sedeA}")).StatusCode);

        // Otra organización no ve nada de A.
        var b = await Dashboard(await Cliente("gerenteb"));
        Assert.Equal(0, Resumen(b, "autorizacionesActivas"));
        Assert.Equal(0, Resumen(b, "autorizacionesPendientes"));
        Assert.Equal(0, b.GetProperty("sedes").GetArrayLength());
    }

    [Fact]
    public void Reglas_de_por_vencer_y_sin_salida()
    {
        var ahora = new DateTime(2026, 12, 1, 10, 0, 0);
        Assert.True(ReglasDashboard.PorVencer("Temporal", new DateOnly(2026, 12, 4), new TimeOnly(9, 0), ahora));
        Assert.False(ReglasDashboard.PorVencer("Temporal", new DateOnly(2026, 12, 4), new TimeOnly(11, 0), ahora));
        Assert.False(ReglasDashboard.PorVencer("Temporal", new DateOnly(2026, 11, 30), new TimeOnly(9, 0), ahora));
        Assert.False(ReglasDashboard.PorVencer("Permanente", null, null, ahora));
        // Recurrente termina al acabar su día final, no a la hora de la franja diaria.
        Assert.True(ReglasDashboard.PorVencer("Recurrente", new DateOnly(2026, 12, 3), new TimeOnly(8, 0), ahora));
        Assert.False(ReglasDashboard.PorVencer("Recurrente", new DateOnly(2026, 12, 4), new TimeOnly(8, 0), ahora));

        var entrada = new DateTime(2026, 12, 1, 8, 0, 0);
        Assert.False(ReglasDashboard.SinSalida(entrada, null, new DateTime(2026, 12, 1, 23, 0, 0)));
        Assert.True(ReglasDashboard.SinSalida(entrada, null, new DateTime(2026, 12, 2, 0, 0, 0)));
        Assert.True(ReglasDashboard.SinSalida(entrada, new TimeOnly(17, 0), new DateTime(2026, 12, 1, 17, 0, 0)));
        Assert.False(ReglasDashboard.SinSalida(entrada, new TimeOnly(17, 0), new DateTime(2026, 12, 1, 16, 59, 0)));
    }
}
