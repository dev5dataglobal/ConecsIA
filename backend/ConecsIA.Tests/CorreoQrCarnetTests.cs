using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using ApiConecsia.Services;
using ConecsIA.Application.Interfaces;
using ConecsIA.Tests.Infraestructura;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace ConecsIA.Tests;

/// <summary>
/// Correo de acceso aprobado con QR y carnet digital: aprobación → outbox → correo (con QR inline y enlace) → carnet público;
/// reenvío y revocación (el QR anterior queda inactivo de inmediato), motivos de INACTIVO, reintentos con backoff, validación
/// operativa con aislamiento entre organizaciones, auditoría de escaneos y marca por organización. Cada prueba usa su propio host
/// (con un correo falso) y lo libera al terminar para que su proceso de fondo no reclame mensajes de otras pruebas.
/// </summary>
public sealed class CorreoQrCarnetTests(ApiFactory api) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private sealed class CorreoFalso : IEnviadorCorreo
    {
        private int _llamadas;
        public int FallarPrimeras { get; set; }
        public List<MensajeCorreo> Enviados { get; } = [];
        public bool Configurado => true;

        public Task EnviarAsync(string destinatario, string asunto, string cuerpoTexto, string cuerpoHtml, CancellationToken cancellationToken = default) =>
            EnviarAsync(new MensajeCorreo(destinatario, asunto, cuerpoTexto, cuerpoHtml), cancellationToken);

        public Task EnviarAsync(MensajeCorreo mensaje, CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref _llamadas) <= FallarPrimeras) throw new InvalidOperationException("SMTP caído (simulado).");
            lock (Enviados) Enviados.Add(mensaje);
            return Task.CompletedTask;
        }

        public int Cantidad { get { lock (Enviados) return Enviados.Count; } }
    }

    private readonly CorreoFalso _correo = new();
    private WebApplicationFactory<Program>? _host;
    private int _orgA, _orgB, _sedeA, _areaA, _puntoA, _membresiaAdmin, _tipoPersona, _cc, _catVisitante, _catAutomatica;
    private string _sufijo = "";
    private static string EnDias(int dias) => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(dias).ToString("yyyy-MM-dd");

    public async Task InitializeAsync()
    {
        _sufijo = Guid.NewGuid().ToString("N")[..8];
        _orgA = await api.CrearOrganizacionAsync($"Org QR A {_sufijo}");
        _orgB = await api.CrearOrganizacionAsync($"Org QR B {_sufijo}");
        var rolAdmin = await api.CrearRolAsync(_orgA, "Administrador");
        foreach (var m in new[] { "personas", "control_accesos", "registro", "autorizaciones", "organizaciones" }) await api.AsignarModuloAsync(_orgA, rolAdmin, m);
        await api.CrearUsuarioAsync(Correo("admin"), _orgA, rolAdmin);
        // Portería: solo el módulo Registro (escanear, entrada, salida, presencia). Gestión: solo Control de accesos.
        var rolPorteria = await api.CrearRolAsync(_orgA, "Portería A");
        await api.AsignarModuloAsync(_orgA, rolPorteria, "registro");
        await api.CrearUsuarioAsync(Correo("porteriaa"), _orgA, rolPorteria);
        var rolGestion = await api.CrearRolAsync(_orgA, "Gestión A");
        await api.AsignarModuloAsync(_orgA, rolGestion, "control_accesos");
        await api.CrearUsuarioAsync(Correo("gestiona"), _orgA, rolGestion);
        var rolB = await api.CrearRolAsync(_orgB, "Portería B");
        foreach (var m in new[] { "personas", "control_accesos", "registro" }) await api.AsignarModuloAsync(_orgB, rolB, m);
        await api.CrearUsuarioAsync(Correo("porteriab"), _orgB, rolB);

        var ciudad = await api.ScalarAsync<int>("SELECT min(id_ciudad) FROM ciudad");
        _sedeA = await api.ScalarAsync<int>("INSERT INTO sede (id_organizacion, id_ciudad, nombre, zona_horaria, activo) VALUES (@p0, @p1, 'Sede Norte', 'UTC', true) RETURNING id_sede", _orgA, ciudad);
        _areaA = await api.ScalarAsync<int>("INSERT INTO area (id_organizacion, id_sede, nombre, es_comun_zona_empresarial, activo) VALUES (@p0, @p1, 'Oficina 301', false, true) RETURNING id_area", _orgA, _sedeA);
        _puntoA = await api.ScalarAsync<int>("INSERT INTO punto_acceso (id_organizacion, id_sede, nombre, modo_acceso, activo, creado_en) VALUES (@p0, @p1, 'Portería', 'Ambos', true, now()) RETURNING id_punto_acceso", _orgA, _sedeA);
        _membresiaAdmin = await api.ScalarAsync<int>("SELECT m.id_membresia FROM membresia_organizacion m JOIN usuario u ON u.id_usuario = m.id_usuario WHERE u.correo = @p0", Correo("admin"));
        _cc = await api.ScalarAsync<int>("SELECT id_tipo_documento FROM tipo_documento WHERE codigo = 'CC'");
        _tipoPersona = await api.ScalarAsync<int>("INSERT INTO tipo_persona (id_organizacion, nombre, activo) VALUES (@p0, 'Visitante', true) RETURNING id_tipo_persona", _orgA);
        _catVisitante = await Categoria("VISITANTE", "Visitante", "Anfitrion", "{Unica,Diaria,Temporal,Recurrente}");
        _catAutomatica = await Categoria("DOMICILIARIO", "Domiciliario", "Automatico", "{Unica,Temporal}");
    }

    public async Task DisposeAsync()
    {
        if (_host is null) return;
        // Antes de liberar el host se vacía el outbox: un mensaje pendiente lo procesaría el host de la prueba siguiente
        // (misma base de la clase) y su correo llegaría al buzón falso equivocado.
        var limite = DateTime.UtcNow.AddSeconds(30);
        while (await api.ScalarAsync<long>("SELECT count(*) FROM outbox WHERE estado IN ('Pendiente', 'Procesando')") > 0 && DateTime.UtcNow < limite)
            await Task.Delay(100);
        await _host.DisposeAsync();
    }

    // ---------- Apoyo ----------

    private string Correo(string nombre) => $"{nombre}.{_sufijo}@ejemplo.test";

    private Task<int> Categoria(string codigo, string nombre, string flujo, string modalidades) =>
        api.ScalarAsync<int>("""
            INSERT INTO categoria_acceso (id_organizacion, codigo, nombre, flujo_aprobacion, modalidades_permitidas, exige_anfitrion, exige_motivo, permite_vehiculos, permite_dispositivos, orden, activo, creado_en)
            VALUES (@p0, @p1, @p2, @p3, @p4::text[], true, true, true, true, 0, true, now()) RETURNING id_categoria_acceso
            """, _orgA, codigo, nombre, flujo, modalidades);

    private async Task<HttpClient> ClienteAsync(string nombre)
    {
        _host ??= api.WithWebHostBuilder(b =>
        {
            b.UseSetting("Outbox:IntervaloMs", "200");
            b.UseSetting("Outbox:BaseSegundos", "1");
            b.UseSetting("Sesion:UrlFrontend", "http://localhost:5173");
            b.ConfigureTestServices(s => s.AddSingleton<IEnviadorCorreo>(_correo));
        });
        var cliente = _host.CreateClient();
        var login = await cliente.PostAsJsonAsync("/api/auth/login", new { correo = Correo(nombre), password = ApiFactory.Contrasena });
        Assert.True(login.IsSuccessStatusCode, await login.Content.ReadAsStringAsync());
        var cuerpo = await login.Content.ReadFromJsonAsync<JsonElement>();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", cuerpo.GetProperty("accessToken").GetString());
        return cliente;
    }

    private HttpClient Anonimo() => _host!.CreateClient();

    private static async Task<JsonElement> Leer(HttpResponseMessage r, HttpStatusCode esperado)
    {
        var cuerpo = await r.Content.ReadAsStringAsync();
        Assert.True(esperado == r.StatusCode, $"Se esperaba {(int)esperado} y llegó {(int)r.StatusCode}: {cuerpo}");
        return cuerpo.Length == 0 ? default : JsonDocument.Parse(cuerpo).RootElement.Clone();
    }

    private async Task<int> PersonaAsync(HttpClient admin, string? correo = "ana@ejemplo.test")
    {
        var persona = await Leer(await admin.PostAsJsonAsync("/api/personas", new
        {
            idTipoPersona = _tipoPersona, idTipoDocumento = _cc, numeroDocumento = Random.Shared.NextInt64(1_000_000_000, 9_999_999_999).ToString(),
            nombres = "Ana", apellidos = $"Pérez {_sufijo}", correo,
        }), HttpStatusCode.Created);
        return persona.GetProperty("idPersona").GetInt32();
    }

    private async Task<int> CrearRegistroAsync(HttpClient admin, int persona, int categoria, string modalidad = "Diaria") =>
        (await Leer(await admin.PostAsJsonAsync("/api/accesos", new
        {
            idPersona = persona, idCategoriaAcceso = categoria, idSede = _sedeA, idArea = _areaA, idMembresiaResponsable = _membresiaAdmin,
            modalidad, fechaInicio = EnDias(0), motivo = "Reunión de seguimiento",
        }), HttpStatusCode.Created)).GetProperty("idAutorizacion").GetInt32();

    private static async Task Aprobar(HttpClient admin, int id) =>
        await Leer(await admin.PostAsJsonAsync($"/api/accesos/{id}/aprobar", new { motivo = (string?)null }), HttpStatusCode.OK);

    private static async Task Esperar(Func<bool> condicion, int segundos = 25)
    {
        var limite = DateTime.UtcNow.AddSeconds(segundos);
        while (!condicion())
        {
            Assert.True(DateTime.UtcNow < limite, "Se agotó la espera de la condición.");
            await Task.Delay(100);
        }
    }

    /// <summary>El correo se envía antes de guardar el estado: se espera a que la notificación quede persistida.</summary>
    private async Task EsperarEstadoAsync(int idAutorizacion, string estado)
    {
        var limite = DateTime.UtcNow.AddSeconds(25);
        while (await api.ScalarAsync<string>("SELECT estado FROM notificacion_acceso WHERE id_autorizacion = @p0 ORDER BY id_notificacion_acceso DESC LIMIT 1", idAutorizacion) != estado)
        {
            Assert.True(DateTime.UtcNow < limite, $"La notificación no llegó al estado {estado}.");
            await Task.Delay(100);
        }
    }

    private static string TokenDe(MensajeCorreo m) => Regex.Match(m.CuerpoTexto, "/acceso/v/([A-Za-z0-9_.-]+)").Groups[1].Value;

    private static async Task<JsonElement> Carnet(HttpClient c, string token) =>
        await Leer(await c.GetAsync($"/api/publico/carnet/{token}"), HttpStatusCode.OK);

    /// <summary>Crea un registro, lo aprueba y espera el correo con el QR; devuelve id y token en claro.</summary>
    private async Task<(HttpClient Admin, int Id, string Token)> AprobadoConCorreoAsync(string modalidad = "Diaria")
    {
        var admin = await ClienteAsync("admin");
        var id = await CrearRegistroAsync(admin, await PersonaAsync(admin), _catVisitante, modalidad);
        await Aprobar(admin, id);
        await Esperar(() => _correo.Cantidad >= 1);
        // El correo sale antes de guardar el token emitido: se espera a que quede persistido para consultar el carnet.
        await EsperarEstadoAsync(id, "Enviado");
        return (admin, id, TokenDe(_correo.Enviados[0]));
    }

    // ---------- Aprobación → outbox → correo ----------

    [Fact]
    public async Task Aprobar_envia_correo_con_qr_inline_enlace_y_datos_enmascarados()
    {
        var (_, id, token) = await AprobadoConCorreoAsync();

        var correo = _correo.Enviados[0];
        Assert.Equal("ana@ejemplo.test", correo.Destinatario);
        Assert.Contains($"Org QR A {_sufijo}", correo.Asunto);
        Assert.Contains("cid:qr", correo.CuerpoHtml);
        Assert.Contains("Ver mi carnet de acceso", correo.CuerpoHtml);
        Assert.Contains("Oficina 301", correo.CuerpoHtml);
        Assert.Contains("****", correo.CuerpoHtml);
        Assert.Contains("http://localhost:5173/acceso/v/", correo.CuerpoTexto);
        var qr = Assert.Single(correo.Imagenes!, i => i.ContentId == "qr");
        Assert.Equal("image/png", qr.TipoContenido);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, qr.Contenido[..4]);

        // Estado del envío y del outbox; en BD solo está el hash del token (nunca el token).
        await EsperarEstadoAsync(id, "Enviado");
        Assert.Equal("Procesado", await api.ScalarAsync<string>("SELECT estado FROM outbox WHERE id_organizacion = @p0", _orgA));
        Assert.Equal(1, await api.ScalarAsync<long>("SELECT count(*) FROM token_qr WHERE id_autorizacion = @p0 AND estado = 'Activo'", id));
        Assert.Equal(0, await api.ScalarAsync<long>("SELECT count(*) FROM token_qr WHERE hash_sha256 = @p0", token));
        Assert.Equal(1, await api.ScalarAsync<long>("SELECT count(*) FROM token_qr WHERE hash_sha256 = @p0", TokensHash(token)));
    }

    private static string TokensHash(string token) => TokenQrFirmado.Hash(token);

    [Fact]
    public async Task Aprobacion_automatica_por_politica_tambien_envia_el_correo()
    {
        var admin = await ClienteAsync("admin");
        var id = await CrearRegistroAsync(admin, await PersonaAsync(admin), _catAutomatica, "Unica");
        await Esperar(() => _correo.Cantidad >= 1);
        Assert.Contains("cid:qr", _correo.Enviados[0].CuerpoHtml);
        await EsperarEstadoAsync(id, "Enviado");
    }

    [Fact]
    public async Task Un_fallo_del_correo_no_bloquea_la_aprobacion_y_se_reintenta_con_backoff()
    {
        _correo.FallarPrimeras = 1;
        var admin = await ClienteAsync("admin");
        var id = await CrearRegistroAsync(admin, await PersonaAsync(admin), _catVisitante);
        await Aprobar(admin, id); // responde 200 aunque el correo falle

        await Esperar(() => _correo.Cantidad >= 1);
        await EsperarEstadoAsync(id, "Enviado");
        Assert.Equal(2, await api.ScalarAsync<int>("SELECT intentos FROM notificacion_acceso WHERE id_autorizacion = @p0", id));
        Assert.Equal("Aprobada", await api.ScalarAsync<string>("SELECT estado FROM autorizacion WHERE id_autorizacion = @p0", id));
    }

    [Fact]
    public async Task Persona_sin_correo_deja_la_notificacion_fallida_con_su_motivo_y_sin_mensaje_en_outbox()
    {
        var admin = await ClienteAsync("admin");
        var persona = await PersonaAsync(admin);
        // La API exige correo al crear la persona; se lo quitamos en BD para simular una persona sin correo.
        await api.EjecutarAsync("UPDATE persona SET correo = NULL WHERE id_persona = @p0", persona);
        var id = await CrearRegistroAsync(admin, persona, _catVisitante);
        await Aprobar(admin, id);

        Assert.Equal("Fallido", await api.ScalarAsync<string>("SELECT estado FROM notificacion_acceso WHERE id_autorizacion = @p0", id));
        Assert.Contains("correo", await api.ScalarAsync<string>("SELECT ultimo_error FROM notificacion_acceso WHERE id_autorizacion = @p0", id));
        // Solo cuenta el correo de acceso: los eventos del motor de notificaciones (ADR-038) usan el mismo outbox con otro tipo.
        Assert.Equal(0, await api.ScalarAsync<long>("SELECT count(*) FROM outbox WHERE id_organizacion = @p0 AND tipo = 'acceso.correo'", _orgA));
    }

    // ---------- Carnet público ----------

    [Fact]
    public async Task Carnet_publico_activo_muestra_datos_minimos_y_no_expone_documento_telefono_ni_correo()
    {
        var (_, _, token) = await AprobadoConCorreoAsync();
        var respuesta = await Anonimo().GetAsync($"/api/publico/carnet/{token}");
        var texto = await respuesta.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("no-store", respuesta.Headers.CacheControl?.ToString());

        var carnet = JsonDocument.Parse(texto).RootElement;
        Assert.Equal("ACTIVO", carnet.GetProperty("estado").GetString());
        Assert.StartsWith("Ana", carnet.GetProperty("nombre").GetString());
        Assert.EndsWith(carnet.GetProperty("documentoEnmascarado").GetString()![^4..], carnet.GetProperty("documentoEnmascarado").GetString());
        Assert.StartsWith("****", carnet.GetProperty("documentoEnmascarado").GetString());
        Assert.Equal("Oficina 301", carnet.GetProperty("destino").GetString());
        Assert.True(carnet.TryGetProperty("consultadoEn", out _));
        Assert.DoesNotContain("ana@ejemplo.test", texto);
        Assert.DoesNotContain("telefono", texto, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("", "TokenInvalido")]
    [InlineData("abc.def", "TokenInvalido")]
    [InlineData("eyJhIjoxfQ.firma", "TokenInvalido")]
    public async Task Tokens_inventados_son_inactivos_sin_pistas(string token, string motivo)
    {
        await ClienteAsync("admin"); // arranca el host
        var respuesta = await Anonimo().GetAsync($"/api/publico/carnet/{(token.Length == 0 ? "x" : token)}");
        var carnet = await Leer(respuesta, HttpStatusCode.OK);
        Assert.Equal("INACTIVO", carnet.GetProperty("estado").GetString());
        Assert.Equal(motivo, carnet.GetProperty("motivo").GetString());
        Assert.Equal(JsonValueKind.Null, carnet.GetProperty("nombre").ValueKind);
    }

    [Fact]
    public async Task Token_con_la_firma_alterada_es_inactivo()
    {
        var (_, _, token) = await AprobadoConCorreoAsync();
        var alterado = token[..^2] + (token[^1] == 'A' ? "BB" : "AA");
        var carnet = await Carnet(Anonimo(), alterado);
        Assert.Equal("INACTIVO", carnet.GetProperty("estado").GetString());
        Assert.Equal("TokenInvalido", carnet.GetProperty("motivo").GetString());
    }

    [Theory]
    [InlineData("aun_no_inicia", "AunNoInicia")]
    [InlineData("vencido", "Vencido")]
    [InlineData("agotado", "Agotado")]
    [InlineData("fuera_de_horario", "FueraDeHorario")]
    public async Task Carnet_inactivo_indica_el_motivo_segun_la_vigencia_real(string caso, string motivo)
    {
        var (_, id, token) = await AprobadoConCorreoAsync(caso == "agotado" ? "Unica" : "Diaria");
        switch (caso)
        {
            case "aun_no_inicia":
                await api.EjecutarAsync("UPDATE autorizacion SET fecha_inicio = (now() at time zone 'UTC')::date + 1, fecha_fin = (now() at time zone 'UTC')::date + 1 WHERE id_autorizacion = @p0", id);
                break;
            case "vencido":
                await api.EjecutarAsync("UPDATE autorizacion SET fecha_inicio = (now() at time zone 'UTC')::date - 1, fecha_fin = (now() at time zone 'UTC')::date - 1 WHERE id_autorizacion = @p0", id);
                break;
            case "agotado":
                await api.EjecutarAsync("UPDATE autorizacion SET cupo_ingresos = 1, ingresos_consumidos = 1 WHERE id_autorizacion = @p0", id);
                break;
            default:
                // Franja de una hora que no contiene el instante actual (la sede está en UTC).
                var franja = DateTime.UtcNow.Hour < 12 ? "'20:00'::time, '21:00'::time" : "'01:00'::time, '02:00'::time";
                var dia = DateTime.UtcNow.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)DateTime.UtcNow.DayOfWeek;
                await api.EjecutarAsync("UPDATE autorizacion SET modalidad = 'Recurrente', fecha_fin = NULL WHERE id_autorizacion = @p0", id);
                await api.EjecutarAsync($"INSERT INTO autorizacion_horario (id_organizacion, id_autorizacion, dia_semana, hora_inicio, hora_fin) VALUES (@p0, @p1, @p2, {franja})", _orgA, id, dia);
                break;
        }
        var carnet = await Carnet(Anonimo(), token);
        Assert.Equal("INACTIVO", carnet.GetProperty("estado").GetString());
        Assert.Equal(motivo, carnet.GetProperty("motivo").GetString());
    }

    // ---------- Revocar, modificar y reenviar ----------

    [Fact]
    public async Task Revocar_deja_el_qr_inactivo_de_inmediato_y_avisa_a_la_persona_sin_qr()
    {
        var (admin, id, token) = await AprobadoConCorreoAsync();
        Assert.Equal("ACTIVO", (await Carnet(Anonimo(), token)).GetProperty("estado").GetString());

        await Leer(await admin.PostAsJsonAsync($"/api/accesos/{id}/revocar", new { motivo = "Ya no corresponde" }), HttpStatusCode.OK);

        var carnet = await Carnet(Anonimo(), token);
        Assert.Equal("INACTIVO", carnet.GetProperty("estado").GetString());
        Assert.Equal("Revocado", carnet.GetProperty("motivo").GetString());
        Assert.Equal(JsonValueKind.Null, carnet.GetProperty("nombre").ValueKind);
        await Esperar(() => _correo.Cantidad >= 2);
        Assert.DoesNotContain("cid:qr", _correo.Enviados[1].CuerpoHtml);
        Assert.Contains("revocado", _correo.Enviados[1].Asunto);
    }

    [Fact]
    public async Task Reenviar_emite_un_token_nuevo_invalida_el_anterior_y_queda_auditado()
    {
        var (admin, id, anterior) = await AprobadoConCorreoAsync();

        var reenvio = await Leer(await admin.PostAsync($"/api/accesos/{id}/reenviar-correo", null), HttpStatusCode.OK);
        Assert.Equal("Reenvio", reenvio.GetProperty("tipo").GetString());
        // El QR anterior queda inactivo de inmediato, aun antes de que salga el correo nuevo.
        Assert.Equal("Revocado", (await Carnet(Anonimo(), anterior)).GetProperty("motivo").GetString());

        await Esperar(() => _correo.Cantidad >= 2);
        await EsperarEstadoAsync(id, "Enviado");
        var nuevo = TokenDe(_correo.Enviados[1]);
        Assert.NotEqual(anterior, nuevo);
        Assert.Equal("ACTIVO", (await Carnet(Anonimo(), nuevo)).GetProperty("estado").GetString());
        Assert.Equal(1, await api.ScalarAsync<long>("SELECT count(*) FROM token_qr WHERE id_autorizacion = @p0 AND estado = 'Activo'", id));
        Assert.Equal(1, await api.ScalarAsync<long>("SELECT count(*) FROM auditoria WHERE entidad = 'Autorizacion' AND id_registro = @p0 AND accion = 'ReenviarCorreoAcceso'", id.ToString()));
    }

    [Fact]
    public async Task No_se_reenvia_el_correo_de_un_acceso_pendiente_ni_con_otro_envio_en_curso()
    {
        var admin = await ClienteAsync("admin");
        var id = await CrearRegistroAsync(admin, await PersonaAsync(admin), _catVisitante);
        await Leer(await admin.PostAsync($"/api/accesos/{id}/reenviar-correo", null), HttpStatusCode.Conflict);
    }

    // ---------- Validación operativa ----------

    [Fact]
    public async Task Validacion_operativa_devuelve_estado_datos_y_movimientos_y_registra_el_escaneo()
    {
        var (admin, id, token) = await AprobadoConCorreoAsync();

        var resultado = await Leer(await admin.PostAsJsonAsync("/api/accesos/validar-qr", new { token, idPuntoAcceso = _puntoA }), HttpStatusCode.OK);
        Assert.Equal("ACTIVO", resultado.GetProperty("carnet").GetProperty("estado").GetString());
        Assert.Equal(id, resultado.GetProperty("idAutorizacion").GetInt32());
        Assert.Equal(_sedeA, resultado.GetProperty("idSede").GetInt32());
        Assert.Equal(0, resultado.GetProperty("ultimosMovimientos").GetArrayLength());

        Assert.Equal(1, await api.ScalarAsync<long>(
            "SELECT count(*) FROM validacion_acceso WHERE id_organizacion = @p0 AND id_autorizacion = @p1 AND resultado = 'Activo' AND id_sede = @p2 AND id_punto_acceso = @p3 AND id_usuario > 0",
            _orgA, id, _sedeA, _puntoA));
        Assert.Equal(1, await api.ScalarAsync<long>("SELECT count(*) FROM auditoria WHERE accion = 'ValidarQr' AND id_registro = @p0", id.ToString()));
        // Validar no consume ni registra la entrada.
        Assert.Equal(0, await api.ScalarAsync<int>("SELECT ingresos_consumidos FROM autorizacion WHERE id_autorizacion = @p0", id));

        // Desde la misma pantalla se registra la entrada y se ve en la siguiente validación.
        var entrada = new HttpRequestMessage(HttpMethod.Post, $"/api/accesos/{id}/entrada") { Content = JsonContent.Create(new { idPuntoAcceso = _puntoA }) };
        entrada.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        Assert.Equal(HttpStatusCode.OK, (await admin.SendAsync(entrada)).StatusCode);
        var despues = await Leer(await admin.PostAsJsonAsync("/api/accesos/validar-qr", new { token }), HttpStatusCode.OK);
        Assert.Equal(1, despues.GetProperty("ultimosMovimientos").GetArrayLength());
        Assert.NotEqual(JsonValueKind.Null, despues.GetProperty("idPermanenciaAbierta").ValueKind);
    }

    [Fact]
    public async Task Un_qr_de_otra_organizacion_no_valida_y_el_intento_queda_en_la_organizacion_de_quien_escanea()
    {
        var (_, id, token) = await AprobadoConCorreoAsync();
        var porteriaB = await ClienteAsync("porteriab");

        var resultado = await Leer(await porteriaB.PostAsJsonAsync("/api/accesos/validar-qr", new { token }), HttpStatusCode.OK);
        Assert.Equal("INACTIVO", resultado.GetProperty("carnet").GetProperty("estado").GetString());
        Assert.Equal("TokenInvalido", resultado.GetProperty("carnet").GetProperty("motivo").GetString());
        Assert.Equal(JsonValueKind.Null, resultado.GetProperty("carnet").GetProperty("nombre").ValueKind);
        Assert.Equal(JsonValueKind.Null, resultado.GetProperty("idAutorizacion").ValueKind);

        Assert.Equal(1, await api.ScalarAsync<long>("SELECT count(*) FROM validacion_acceso WHERE id_organizacion = @p0 AND id_autorizacion IS NULL AND resultado = 'Inactivo'", _orgB));
        Assert.Equal(0, await api.ScalarAsync<long>("SELECT count(*) FROM validacion_acceso WHERE id_organizacion = @p0 AND id_autorizacion = @p1", _orgB, id));
    }

    [Fact]
    public async Task El_modulo_registro_valida_registra_entrada_y_salida_sin_gestionar_accesos()
    {
        var (_, id, token) = await AprobadoConCorreoAsync();
        var porteria = await ClienteAsync("porteriaa");

        var validacion = await Leer(await porteria.PostAsJsonAsync("/api/accesos/validar-qr", new { token, idPuntoAcceso = _puntoA }), HttpStatusCode.OK);
        Assert.Equal("ACTIVO", validacion.GetProperty("carnet").GetProperty("estado").GetString());
        Assert.Equal(HttpStatusCode.OK, (await porteria.GetAsync("/api/accesos/opciones")).StatusCode);

        var entrada = new HttpRequestMessage(HttpMethod.Post, $"/api/accesos/{id}/entrada") { Content = JsonContent.Create(new { idPuntoAcceso = _puntoA }) };
        entrada.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        var confirmada = await Leer(await porteria.SendAsync(entrada), HttpStatusCode.OK);
        var idPermanencia = confirmada.GetProperty("idPermanencia").GetInt32();

        var presencia = await Leer(await porteria.GetAsync("/api/accesos/presencia"), HttpStatusCode.OK);
        Assert.Contains(presencia.EnumerateArray(), x => x.GetProperty("idPermanencia").GetInt32() == idPermanencia);

        var salida = new HttpRequestMessage(HttpMethod.Post, $"/api/accesos/permanencias/{idPermanencia}/salida") { Content = JsonContent.Create(new { idPuntoAcceso = _puntoA }) };
        salida.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        Assert.Equal(HttpStatusCode.OK, (await porteria.SendAsync(salida)).StatusCode);
        Assert.Equal("Cerrada", await api.ScalarAsync<string>("SELECT estado FROM permanencia WHERE id_permanencia = @p0", idPermanencia));

        // Registro no da acceso a la gestión de registros de acceso.
        Assert.Equal(HttpStatusCode.Forbidden, (await porteria.GetAsync("/api/accesos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await porteria.GetAsync($"/api/accesos/{id}")).StatusCode);
    }

    [Fact]
    public async Task Validar_qr_ya_no_pertenece_a_control_de_accesos()
    {
        var (_, _, token) = await AprobadoConCorreoAsync();
        var gestion = await ClienteAsync("gestiona");
        Assert.Equal(HttpStatusCode.Forbidden, (await gestion.PostAsJsonAsync("/api/accesos/validar-qr", new { token })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await gestion.GetAsync("/api/accesos/presencia")).StatusCode);
    }

    [Fact]
    public async Task La_validacion_operativa_exige_sesion()
    {
        await ClienteAsync("admin");
        var respuesta = await Anonimo().PostAsJsonAsync("/api/accesos/validar-qr", new { token = "x" });
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    // ---------- Marca por organización ----------

    [Fact]
    public async Task Sin_configuracion_rige_la_marca_de_conecsia_y_la_marca_guardada_llega_al_correo()
    {
        var admin = await ClienteAsync("admin");
        var porDefecto = await Leer(await admin.GetAsync("/api/administracion/marca"), HttpStatusCode.OK);
        Assert.False(porDefecto.GetProperty("personalizada").GetBoolean());
        Assert.Equal("#0B5FFF", porDefecto.GetProperty("colorPrimario").GetString());

        await Leer(await admin.PutAsJsonAsync("/api/administracion/marca", new
        {
            nombreComercial = "Torre Norte", colorPrimario = "#12AB34", colorSecundario = "#222222", remitenteNombre = "Portería Torre Norte",
            piePagina = "Torre Norte · Cra 7 # 1-23", textoBienvenida = "bienvenido a Torre Norte.", idioma = "es-CO", terminologiaDestino = "Oficina", notificarCambios = "Reenviar",
        }), HttpStatusCode.OK);

        var id = await CrearRegistroAsync(admin, await PersonaAsync(admin), _catVisitante);
        await Aprobar(admin, id);
        await Esperar(() => _correo.Cantidad >= 1);
        var correo = _correo.Enviados[0];
        Assert.Contains("#12AB34", correo.CuerpoHtml);
        Assert.Contains("Torre Norte", correo.Asunto);
        Assert.Contains("Cra 7 # 1-23", correo.CuerpoHtml);
        Assert.Contains(">Oficina<", correo.CuerpoHtml);
        Assert.Equal("Portería Torre Norte", correo.RemitenteNombre);
        Assert.Equal(1, await api.ScalarAsync<long>("SELECT count(*) FROM auditoria WHERE accion = 'ModificarMarca' AND id_organizacion = @p0", _orgA));

        var token = TokenDe(correo);
        var carnet = await Carnet(Anonimo(), token);
        Assert.Equal("#12AB34", carnet.GetProperty("marca").GetProperty("colorPrimario").GetString());
        Assert.Equal("Oficina", carnet.GetProperty("etiquetaDestino").GetString());
    }

    [Theory]
    [InlineData("rojo", "#222222")]
    [InlineData("#12AB34", "url(javascript:1)")]
    public async Task La_marca_rechaza_colores_que_no_son_hexadecimales(string primario, string secundario)
    {
        var admin = await ClienteAsync("admin");
        var respuesta = await admin.PutAsJsonAsync("/api/administracion/marca", new
        {
            colorPrimario = primario, colorSecundario = secundario, idioma = "es-CO", terminologiaDestino = "Destino", notificarCambios = "Reenviar",
        });
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task La_vista_previa_devuelve_correo_y_carnet_sin_guardar_la_marca()
    {
        var admin = await ClienteAsync("admin");
        var previa = await Leer(await admin.PostAsJsonAsync("/api/administracion/marca/vista-previa", new
        {
            nombreComercial = "Marca de prueba", colorPrimario = "#AA00AA", colorSecundario = "#111111", idioma = "es-CO", terminologiaDestino = "Apartamento", notificarCambios = "Reenviar",
        }), HttpStatusCode.OK);
        var html = previa.GetProperty("correoHtml").GetString()!;
        Assert.Contains("#AA00AA", html);
        Assert.Contains("data:image/png;base64,", html);
        Assert.DoesNotContain("cid:", html);
        Assert.Equal("Apartamento", previa.GetProperty("carnet").GetProperty("etiquetaDestino").GetString());
        Assert.Equal(0, await api.ScalarAsync<long>("SELECT count(*) FROM marca_organizacion WHERE id_organizacion = @p0", _orgA));
    }

    // ---------- Marca: configuración general y personalización por sede ----------

    private static object General(string color, string nombre = "Torre Norte") => new
    {
        nombreComercial = nombre, colorPrimario = color, colorSecundario = "#222222", remitenteNombre = "Portería general",
        textoInstrucciones = "Instrucciones generales.", idioma = "es-CO", terminologiaDestino = "Oficina", notificarCambios = "Reenviar",
    };

    [Fact]
    public async Task La_sede_hereda_la_configuracion_general_y_su_personalizacion_prevalece_sin_afectar_otras_sedes()
    {
        var admin = await ClienteAsync("admin");
        var ciudad = await api.ScalarAsync<int>("SELECT min(id_ciudad) FROM ciudad");
        var sedeSur = await api.ScalarAsync<int>("INSERT INTO sede (id_organizacion, id_ciudad, nombre, zona_horaria, activo) VALUES (@p0, @p1, 'Sede Sur', 'UTC', true) RETURNING id_sede", _orgA, ciudad);
        var areaSur = await api.ScalarAsync<int>("INSERT INTO area (id_organizacion, id_sede, nombre, es_comun_zona_empresarial, activo) VALUES (@p0, @p1, 'Casa 4', false, true) RETURNING id_area", _orgA, sedeSur);
        await Leer(await admin.PutAsJsonAsync("/api/administracion/marca", General("#12AB34")), HttpStatusCode.OK);

        // Sin personalización la sede hereda todo de la general.
        var heredada = await Leer(await admin.GetAsync($"/api/administracion/marca/sedes/{_sedeA}"), HttpStatusCode.OK);
        Assert.False(heredada.GetProperty("personalizada").GetBoolean());
        Assert.Equal("#12AB34", heredada.GetProperty("efectiva").GetProperty("colorPrimario").GetString());

        // La sede Norte personaliza solo algunos campos; los demás siguen heredando.
        var norte = await Leer(await admin.PutAsJsonAsync($"/api/administracion/marca/sedes/{_sedeA}", new
        {
            colorPrimario = "#aa0000", textoInstrucciones = "Ingresa por la calle 5 con tu documento.", terminologiaDestino = "Apartamento", remitenteNombre = "  ",
        }), HttpStatusCode.OK);
        Assert.True(norte.GetProperty("personalizada").GetBoolean());
        Assert.Equal("#AA0000", norte.GetProperty("personalizacion").GetProperty("colorPrimario").GetString());
        Assert.Equal(JsonValueKind.Null, norte.GetProperty("personalizacion").GetProperty("colorSecundario").ValueKind);
        Assert.Equal(JsonValueKind.Null, norte.GetProperty("personalizacion").GetProperty("remitenteNombre").ValueKind);
        var efectiva = norte.GetProperty("efectiva");
        Assert.Equal("#AA0000", efectiva.GetProperty("colorPrimario").GetString());
        Assert.Equal("#222222", efectiva.GetProperty("colorSecundario").GetString());
        Assert.Equal("Torre Norte", efectiva.GetProperty("nombreComercial").GetString());
        Assert.Equal("Apartamento", efectiva.GetProperty("terminologiaDestino").GetString());

        var sedes = await Leer(await admin.GetAsync("/api/administracion/marca/sedes"), HttpStatusCode.OK);
        var resumenNorte = sedes.EnumerateArray().Single(x => x.GetProperty("idSede").GetInt32() == _sedeA);
        var resumenSur = sedes.EnumerateArray().Single(x => x.GetProperty("idSede").GetInt32() == sedeSur);
        Assert.True(resumenNorte.GetProperty("personalizada").GetBoolean());
        Assert.Equal(3, resumenNorte.GetProperty("camposPersonalizados").GetInt32());
        Assert.False(resumenSur.GetProperty("personalizada").GetBoolean());

        // Correo y carnet: la sede Norte usa su personalización; la Sur, la general.
        var idNorte = await CrearRegistroAsync(admin, await PersonaAsync(admin), _catVisitante);
        await Aprobar(admin, idNorte);
        await Esperar(() => _correo.Cantidad >= 1);
        var correoNorte = _correo.Enviados[0];
        Assert.Contains("#AA0000", correoNorte.CuerpoHtml);
        Assert.Contains("Ingresa por la calle 5", correoNorte.CuerpoHtml);
        Assert.Contains(">Apartamento<", correoNorte.CuerpoHtml);
        Assert.Contains("Torre Norte", correoNorte.Asunto);
        Assert.Equal("Portería general", correoNorte.RemitenteNombre);
        var carnetNorte = await Carnet(Anonimo(), TokenDe(correoNorte));
        Assert.Equal("#AA0000", carnetNorte.GetProperty("marca").GetProperty("colorPrimario").GetString());
        Assert.Equal("Apartamento", carnetNorte.GetProperty("etiquetaDestino").GetString());

        var idSur = (await Leer(await admin.PostAsJsonAsync("/api/accesos", new
        {
            idPersona = await PersonaAsync(admin), idCategoriaAcceso = _catVisitante, idSede = sedeSur, idArea = areaSur, idMembresiaResponsable = _membresiaAdmin,
            modalidad = "Diaria", fechaInicio = EnDias(0), motivo = "Visita",
        }), HttpStatusCode.Created)).GetProperty("idAutorizacion").GetInt32();
        await Aprobar(admin, idSur);
        await Esperar(() => _correo.Cantidad >= 2);
        var correoSur = _correo.Enviados[1];
        Assert.Contains("#12AB34", correoSur.CuerpoHtml);
        Assert.DoesNotContain("#AA0000", correoSur.CuerpoHtml);
        Assert.Contains("Instrucciones generales.", correoSur.CuerpoHtml);
        Assert.Contains(">Oficina<", correoSur.CuerpoHtml);

        // Cambiar la general no pisa lo personalizado de la sede, pero sí lo que hereda.
        await Leer(await admin.PutAsJsonAsync("/api/administracion/marca", General("#0000CC", "Torre Norte S.A.")), HttpStatusCode.OK);
        var tras = (await Leer(await admin.GetAsync($"/api/administracion/marca/sedes/{_sedeA}"), HttpStatusCode.OK)).GetProperty("efectiva");
        Assert.Equal("#AA0000", tras.GetProperty("colorPrimario").GetString());
        Assert.Equal("Torre Norte S.A.", tras.GetProperty("nombreComercial").GetString());
        var sur = (await Leer(await admin.GetAsync($"/api/administracion/marca/sedes/{sedeSur}"), HttpStatusCode.OK)).GetProperty("efectiva");
        Assert.Equal("#0000CC", sur.GetProperty("colorPrimario").GetString());

        // Restablecer: la sede vuelve a heredar todo; queda auditado.
        var restablecida = await Leer(await admin.DeleteAsync($"/api/administracion/marca/sedes/{_sedeA}"), HttpStatusCode.OK);
        Assert.False(restablecida.GetProperty("personalizada").GetBoolean());
        Assert.Equal("#0000CC", restablecida.GetProperty("efectiva").GetProperty("colorPrimario").GetString());
        Assert.Equal(0, await api.ScalarAsync<long>("SELECT count(*) FROM marca_sede WHERE id_organizacion = @p0", _orgA));
        Assert.Equal(1, await api.ScalarAsync<long>("SELECT count(*) FROM auditoria WHERE accion = 'CrearMarcaSede' AND id_organizacion = @p0", _orgA));
        Assert.Equal(1, await api.ScalarAsync<long>("SELECT count(*) FROM auditoria WHERE accion = 'RestablecerMarcaSede' AND id_organizacion = @p0", _orgA));
    }

    [Fact]
    public async Task Guardar_una_sede_sin_campos_propios_no_crea_personalizacion_y_valida_colores_y_organizacion()
    {
        var admin = await ClienteAsync("admin");
        var vacia = await Leer(await admin.PutAsJsonAsync($"/api/administracion/marca/sedes/{_sedeA}", new { nombreComercial = " " }), HttpStatusCode.OK);
        Assert.False(vacia.GetProperty("personalizada").GetBoolean());
        Assert.Equal(0, await api.ScalarAsync<long>("SELECT count(*) FROM marca_sede WHERE id_organizacion = @p0", _orgA));
        await Leer(await admin.PutAsJsonAsync($"/api/administracion/marca/sedes/{_sedeA}", new { colorPrimario = "rojo" }), HttpStatusCode.BadRequest);

        // Sede de otra organización: no existe para A (ni para leer ni para escribir).
        var ciudad = await api.ScalarAsync<int>("SELECT min(id_ciudad) FROM ciudad");
        var sedeB = await api.ScalarAsync<int>("INSERT INTO sede (id_organizacion, id_ciudad, nombre, zona_horaria, activo) VALUES (@p0, @p1, 'Sede B', 'UTC', true) RETURNING id_sede", _orgB, ciudad);
        await Leer(await admin.GetAsync($"/api/administracion/marca/sedes/{sedeB}"), HttpStatusCode.NotFound);
        await Leer(await admin.PutAsJsonAsync($"/api/administracion/marca/sedes/{sedeB}", new { colorPrimario = "#123456" }), HttpStatusCode.NotFound);
        Assert.DoesNotContain((await Leer(await admin.GetAsync("/api/administracion/marca/sedes"), HttpStatusCode.OK)).EnumerateArray(),
            x => x.GetProperty("idSede").GetInt32() == sedeB);
    }

    [Fact]
    public async Task La_vista_previa_arma_el_enlace_del_carnet_con_la_url_del_entorno_y_la_marca_de_la_sede()
    {
        var admin = await ClienteAsync("admin");
        var previa = await Leer(await admin.PostAsJsonAsync("/api/administracion/marca/vista-previa", General("#12AB34")), HttpStatusCode.OK);
        var enlace = previa.GetProperty("enlaceCarnet").GetString()!;
        // Sesion:UrlFrontend del host de pruebas: nunca un «#» ni el host de la petición.
        Assert.Equal("http://localhost:5173/acceso/v/vista-previa", enlace);
        Assert.Contains($"href=\"{enlace}\"", previa.GetProperty("correoHtml").GetString());
        Assert.DoesNotContain("href=\"#\"", previa.GetProperty("correoHtml").GetString());

        await Leer(await admin.PutAsJsonAsync("/api/administracion/marca", General("#12AB34")), HttpStatusCode.OK);
        var sede = await Leer(await admin.PostAsJsonAsync($"/api/administracion/marca/sedes/{_sedeA}/vista-previa", new { colorPrimario = "#AA0000" }), HttpStatusCode.OK);
        Assert.Contains("#AA0000", sede.GetProperty("correoHtml").GetString());
        Assert.Equal("Sede Norte", sede.GetProperty("carnet").GetProperty("sede").GetString());
        Assert.Equal("Torre Norte", sede.GetProperty("carnet").GetProperty("marca").GetProperty("nombreComercial").GetString());
        // La vista previa no guarda nada.
        Assert.Equal(0, await api.ScalarAsync<long>("SELECT count(*) FROM marca_sede WHERE id_organizacion = @p0", _orgA));
        // El token reservado de la vista previa nunca abre un carnet real.
        Assert.Equal("INACTIVO", (await Carnet(Anonimo(), "vista-previa")).GetProperty("estado").GetString());
    }

    // ---------- Unitarias: firma de tokens y plantillas ----------

    private sealed class EntornoFalso(string nombre) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = nombre;
        public string ApplicationName { get; set; } = "Pruebas";
        public string ContentRootPath { get; set; } = ".";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    private static TokenQrFirmado Firmador(string clave = "una-clave-maestra-de-pruebas-de-32-caracteres!") =>
        new(Options.Create(new QrOptions { ClaveMaestra = clave }), new ConfigurationBuilder().Build(), new EntornoFalso("Production"));

    [Fact]
    public void El_token_firmado_se_verifica_y_lleva_solo_identificadores()
    {
        var firmador = Firmador();
        var jti = Guid.NewGuid();
        var token = firmador.Firmar(new TokenQrFirmado.Carga(42, 7, jti, DateTime.UtcNow));

        var carga = firmador.Verificar(token);
        Assert.NotNull(carga);
        Assert.Equal((42, 7, jti), (carga!.IdAutorizacion, carga.IdOrganizacion, carga.Jti));
        Assert.DoesNotMatch("@", token);
    }

    [Fact]
    public void El_token_no_verifica_si_se_altera_la_carga_la_firma_o_se_cambia_de_organizacion()
    {
        var firmador = Firmador();
        var token = firmador.Firmar(new TokenQrFirmado.Carga(42, 7, Guid.NewGuid(), DateTime.UtcNow));
        var partes = token.Split('.');

        Assert.Null(firmador.Verificar(partes[0] + "." + partes[1][..^1] + (partes[1][^1] == 'A' ? 'B' : 'A')));
        // Carga de otra organización con la firma de la primera: la clave derivada es distinta.
        var otraCarga = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(
            $"{{\"a\":42,\"t\":8,\"j\":\"{Guid.NewGuid():N}\",\"i\":1}}")).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        Assert.Null(firmador.Verificar(otraCarga + "." + partes[1]));
        Assert.Null(Firmador("otra-clave-maestra-de-pruebas-de-32-caracteres!!").Verificar(token));
        Assert.Null(firmador.Verificar(null));
        Assert.Null(firmador.Verificar("sin-punto"));
        Assert.Null(firmador.Verificar(new string('a', 600)));
    }

    [Fact]
    public void Fuera_de_desarrollo_la_clave_maestra_es_obligatoria()
    {
        Assert.Throws<InvalidOperationException>(() => Firmador(""));
        Assert.Throws<InvalidOperationException>(() => Firmador("corta"));
    }

    [Fact]
    public void La_plantilla_escapa_el_html_de_los_textos_de_la_organizacion()
    {
        var marca = MarcaResuelta.ConecsIA with { Nombre = "<script>alert(1)</script>", Bienvenida = "<img src=x onerror=alert(2)>" };
        var carnet = new ConecsIA.Application.DTOs.CarnetDto
        {
            Nombre = "Ana <b>Pérez</b>", Sede = "Sede", Destino = "101", DocumentoEnmascarado = "****5678", ZonaHoraria = "UTC",
            Vigencia = new ConecsIA.Application.DTOs.VigenciaCarnetDto { Modalidad = "diaria", Desde = new DateOnly(2026, 12, 1) },
        };
        var modelo = EnvioAccesoService.ArmarModelo("Aprobado", marca, carnet, null);
        modelo["enlace"] = "https://x/acceso/v/t";

        var html = PlantillasCorreo.Renderizar("AccesoAprobado.html.scriban", modelo);
        Assert.DoesNotContain("<script>", html);
        Assert.DoesNotContain("<img src=x", html);
        Assert.DoesNotContain("<b>Pérez</b>", html);
        Assert.Contains("&lt;script&gt;", html);
        Assert.Contains("****5678", html);
        Assert.Contains("cid:qr", html);
        Assert.Contains("sin fecha final", html);
    }

    [Fact]
    public void El_backoff_es_exponencial_y_tiene_tope()
    {
        var o = new OutboxOptions { BaseSegundos = 30, MaximoSegundos = 3600 };
        Assert.Equal(TimeSpan.FromSeconds(30), ProcesadorOutboxLote.Espera(o, 1));
        Assert.Equal(TimeSpan.FromSeconds(60), ProcesadorOutboxLote.Espera(o, 2));
        Assert.Equal(TimeSpan.FromSeconds(240), ProcesadorOutboxLote.Espera(o, 4));
        Assert.Equal(TimeSpan.FromSeconds(3600), ProcesadorOutboxLote.Espera(o, 20));
    }

    [Fact]
    public void El_documento_se_enmascara_dejando_solo_los_ultimos_cuatro_caracteres()
    {
        Assert.Equal("****5678", CarnetService.EnmascararDocumento("1012345678"));
        Assert.Equal("****", CarnetService.EnmascararDocumento("123"));
    }
}
