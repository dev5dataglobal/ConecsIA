using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using ApiConecsia.Helpers;
using ConecsIA.Application.Interfaces;
using ConecsIA.Tests.Infraestructura;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace ConecsIA.Tests;

/// <summary>
/// RF-12 Preautorizaciones e invitaciones (ADR-037): registro con categoría que exige invitación → correo con enlace opaco →
/// vista pública sin sesión → aceptar / rechazar / reportar inconsistencias → corrección y reenvío → integración con la entrada
/// y con el QR → cancelación, vencimiento, aislamiento entre organizaciones, concurrencia y auditoría. Cada prueba usa su propio
/// host con un correo falso (el proceso de fondo del outbox envía de verdad contra él).
/// </summary>
public sealed class InvitacionesTests(ApiFactory api) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private sealed class CorreoFalso : IEnviadorCorreo
    {
        public List<MensajeCorreo> Enviados { get; } = [];
        public bool Configurado => true;
        public Task EnviarAsync(string destinatario, string asunto, string cuerpoTexto, string cuerpoHtml, CancellationToken cancellationToken = default) =>
            EnviarAsync(new MensajeCorreo(destinatario, asunto, cuerpoTexto, cuerpoHtml), cancellationToken);
        public Task EnviarAsync(MensajeCorreo mensaje, CancellationToken cancellationToken = default)
        {
            lock (Enviados) Enviados.Add(mensaje);
            return Task.CompletedTask;
        }
        public List<MensajeCorreo> Copia() { lock (Enviados) return [.. Enviados]; }
    }

    private readonly CorreoFalso _correo = new();
    private WebApplicationFactory<Program>? _host;
    private int _orgA, _orgB, _sedeA, _areaA, _areaA2, _puntoA, _membresiaAdmin, _tipoPersona, _cc, _catAnfitrion, _catAutomatica, _catSinInvitacion;
    private string _sufijo = "";
    private static string EnDias(int dias) => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(dias).ToString("yyyy-MM-dd");

    public async Task InitializeAsync()
    {
        _sufijo = Guid.NewGuid().ToString("N")[..8];
        _orgA = await api.CrearOrganizacionAsync($"Org Inv A {_sufijo}");
        _orgB = await api.CrearOrganizacionAsync($"Org Inv B {_sufijo}");
        var rolAdmin = await api.CrearRolAsync(_orgA, "Administrador");
        foreach (var m in new[] { "personas", "control_accesos", "registro", "autorizaciones" }) await api.AsignarModuloAsync(_orgA, rolAdmin, m);
        await api.CrearUsuarioAsync(Correo("admin"), _orgA, rolAdmin);
        // Quien registra (solicitante) es distinto del responsable: ambos reciben los avisos.
        var rolGestion = await api.CrearRolAsync(_orgA, "Gestión");
        foreach (var m in new[] { "personas", "control_accesos" }) await api.AsignarModuloAsync(_orgA, rolGestion, m);
        await api.CrearUsuarioAsync(Correo("gestor"), _orgA, rolGestion);
        var rolConsulta = await api.CrearRolAsync(_orgA, "Consulta");
        await api.AsignarModuloAsync(_orgA, rolConsulta, "control_accesos", consultar: true, anadir: false, editar: false);
        await api.CrearUsuarioAsync(Correo("consulta"), _orgA, rolConsulta);
        var rolB = await api.CrearRolAsync(_orgB, "Admin B");
        foreach (var m in new[] { "personas", "control_accesos", "autorizaciones" }) await api.AsignarModuloAsync(_orgB, rolB, m);
        await api.CrearUsuarioAsync(Correo("adminb"), _orgB, rolB);

        var ciudad = await api.ScalarAsync<int>("SELECT min(id_ciudad) FROM ciudad");
        _sedeA = await api.ScalarAsync<int>("INSERT INTO sede (id_organizacion, id_ciudad, nombre, zona_horaria, activo) VALUES (@p0, @p1, 'Sede Centro', 'UTC', true) RETURNING id_sede", _orgA, ciudad);
        _areaA = await api.ScalarAsync<int>("INSERT INTO area (id_organizacion, id_sede, nombre, es_comun_zona_empresarial, activo) VALUES (@p0, @p1, 'Gerencia', false, true) RETURNING id_area", _orgA, _sedeA);
        _areaA2 = await api.ScalarAsync<int>("INSERT INTO area (id_organizacion, id_sede, nombre, es_comun_zona_empresarial, activo) VALUES (@p0, @p1, 'Sala de juntas', false, true) RETURNING id_area", _orgA, _sedeA);
        _puntoA = await api.ScalarAsync<int>("INSERT INTO punto_acceso (id_organizacion, id_sede, nombre, modo_acceso, activo, creado_en) VALUES (@p0, @p1, 'Recepción', 'Ambos', true, now()) RETURNING id_punto_acceso", _orgA, _sedeA);
        _membresiaAdmin = await api.ScalarAsync<int>("SELECT m.id_membresia FROM membresia_organizacion m JOIN usuario u ON u.id_usuario = m.id_usuario WHERE u.correo = @p0", Correo("admin"));
        _cc = await api.ScalarAsync<int>("SELECT id_tipo_documento FROM tipo_documento WHERE codigo = 'CC'");
        _tipoPersona = await api.ScalarAsync<int>("INSERT INTO tipo_persona (id_organizacion, nombre, activo) VALUES (@p0, 'Visitante', true) RETURNING id_tipo_persona", _orgA);
        _catAnfitrion = await Categoria("VISITANTE", "Visitante", "Anfitrion", true);
        _catAutomatica = await Categoria("INVITADO", "Invitado", "Automatico", true);
        _catSinInvitacion = await Categoria("PROVEEDOR", "Proveedor", "Automatico", false);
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

    private Task<int> Categoria(string codigo, string nombre, string flujo, bool invitacion) =>
        api.ScalarAsync<int>("""
            INSERT INTO categoria_acceso (id_organizacion, codigo, nombre, flujo_aprobacion, modalidades_permitidas, exige_anfitrion, exige_motivo, permite_vehiculos, permite_dispositivos, exige_invitacion, orden, activo, creado_en)
            VALUES (@p0, @p1, @p2, @p3, '{Unica,Diaria,Temporal}'::text[], true, true, true, true, @p4, 0, true, now()) RETURNING id_categoria_acceso
            """, _orgA, codigo, nombre, flujo, invitacion);

    private async Task<HttpClient> ClienteAsync(string nombre)
    {
        _host ??= api.WithWebHostBuilder(b =>
        {
            b.UseSetting("Outbox:IntervaloMs", "150");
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

    private async Task<int> PersonaAsync(HttpClient cliente, string correo = "visitante@ejemplo.test")
    {
        var persona = await Leer(await cliente.PostAsJsonAsync("/api/personas", new
        {
            idTipoPersona = _tipoPersona, idTipoDocumento = _cc, numeroDocumento = Random.Shared.NextInt64(1_000_000_000, 9_999_999_999).ToString(),
            nombres = "Laura", apellidos = $"Gómez {_sufijo}", correo,
        }), HttpStatusCode.Created);
        return persona.GetProperty("idPersona").GetInt32();
    }

    /// <summary>Visita Temporal vigente ahora (hoy 00:00 → mañana 23:59) para poder probar la entrada.</summary>
    private static object Visita(int persona, int categoria, int sede, int area, int responsable, string motivo = "Reunión comercial") => new
    {
        idPersona = persona, idCategoriaAcceso = categoria, idSede = sede, idArea = area, idMembresiaResponsable = responsable,
        modalidad = "Temporal", fechaInicio = EnDias(0), horaInicio = "00:00:00", fechaFin = EnDias(1), horaFin = "23:59:00", motivo,
    };

    private async Task<int> CrearAsync(HttpClient cliente, int persona, int categoria) =>
        (await Leer(await cliente.PostAsJsonAsync("/api/accesos", Visita(persona, categoria, _sedeA, _areaA, _membresiaAdmin)), HttpStatusCode.Created))
            .GetProperty("idAutorizacion").GetInt32();

    private async Task<MensajeCorreo> EsperarCorreoAsync(Func<MensajeCorreo, bool> condicion, int segundos = 25)
    {
        var limite = DateTime.UtcNow.AddSeconds(segundos);
        while (true)
        {
            if (_correo.Copia().LastOrDefault(condicion) is { } m) return m;
            Assert.True(DateTime.UtcNow < limite, "No llegó el correo esperado. Recibidos: " + string.Join(" | ", _correo.Copia().Select(x => $"{x.Destinatario}: {x.Asunto}")));
            await Task.Delay(100);
        }
    }

    private async Task EsperarNotificacionesAsync(int id)
    {
        var limite = DateTime.UtcNow.AddSeconds(25);
        while (await api.ScalarAsync<long>("SELECT count(*) FROM notificacion_acceso WHERE id_autorizacion = @p0 AND estado = 'Pendiente'", id) > 0)
        {
            Assert.True(DateTime.UtcNow < limite, "Quedaron notificaciones pendientes.");
            await Task.Delay(100);
        }
    }

    private static string TokenDe(MensajeCorreo m) => Regex.Match(m.CuerpoTexto, "/acceso/invitacion/([A-Za-z0-9_-]+)").Groups[1].Value;

    private Task<string?> EstadoAsync(int id) => api.ScalarAsync<string>("SELECT estado FROM invitacion_acceso WHERE id_autorizacion = @p0", id);

    /// <summary>Crea la preautorización y espera la invitación al visitante; devuelve id y token del enlace.</summary>
    private async Task<(HttpClient Gestor, int Id, string Token)> InvitadoAsync(int? categoria = null)
    {
        var gestor = await ClienteAsync("gestor");
        var id = await CrearAsync(gestor, await PersonaAsync(gestor), categoria ?? _catAutomatica);
        var correo = await EsperarCorreoAsync(m => m.Destinatario == "visitante@ejemplo.test" && m.Asunto.StartsWith("Tienes una invitación"));
        await EsperarNotificacionesAsync(id);
        return (gestor, id, TokenDe(correo));
    }

    private Task<HttpResponseMessage> EntradaAsync(HttpClient c, int id) =>
        c.SendAsync(new HttpRequestMessage(HttpMethod.Post, $"/api/accesos/{id}/entrada")
        {
            Content = JsonContent.Create(new { idPuntoAcceso = _puntoA }), Headers = { { "Idempotency-Key", Guid.NewGuid().ToString() } },
        });

    // ---------- Registro y envío ----------

    [Fact]
    public async Task Registrar_visita_genera_invitacion_con_enlace_opaco_y_queda_pendiente_de_confirmacion_sin_enviar_qr()
    {
        var (gestor, id, token) = await InvitadoAsync();

        Assert.Equal("PendienteConfirmacion", await EstadoAsync(id));
        Assert.Matches("^[A-Za-z0-9_-]{43}$", token);
        // En BD solo el hash del token; envío y foto de lo enviado registrados.
        Assert.Equal(TokensSeguros.Hash(token), await api.ScalarAsync<string>("SELECT token_hash FROM invitacion_acceso WHERE id_autorizacion = @p0", id));
        Assert.Equal(1, await api.ScalarAsync<int>("SELECT envios FROM invitacion_acceso WHERE id_autorizacion = @p0", id));
        Assert.NotNull(await api.ScalarAsync<DateTime?>("SELECT enviada_en FROM invitacion_acceso WHERE id_autorizacion = @p0", id));
        Assert.Contains("Gerencia", await api.ScalarAsync<string>("SELECT datos_enviados::text FROM invitacion_acceso WHERE id_autorizacion = @p0", id));
        var correo = Assert.Single(_correo.Copia(), m => m.Destinatario == "visitante@ejemplo.test");
        Assert.Contains("Consultar y responder la invitación", correo.CuerpoTexto);
        Assert.Contains("http://localhost:5173/acceso/invitacion/", correo.CuerpoHtml);
        Assert.Contains("Reunión comercial", correo.CuerpoTexto);
        Assert.Contains($"Org Inv A {_sufijo}", correo.Asunto);
        // Aunque la categoría aprueba sola, el QR no sale hasta que el visitante acepte.
        Assert.DoesNotContain(_correo.Copia(), m => m.CuerpoHtml.Contains("cid:qr"));
        Assert.Equal(0, await api.ScalarAsync<long>("SELECT count(*) FROM token_qr WHERE id_autorizacion = @p0", id));

        var detalle = await Leer(await gestor.GetAsync($"/api/accesos/{id}"), HttpStatusCode.OK);
        Assert.Equal("PendienteConfirmacion", detalle.GetProperty("invitacion").GetProperty("estado").GetString());
        Assert.Contains("aún no ha confirmado", detalle.GetProperty("motivosIngreso")[0].GetString());
        Assert.Equal("Usuario", await api.ScalarAsync<string>("SELECT tipo_actor FROM auditoria WHERE accion = 'CrearInvitacion' AND id_registro = @p0", id.ToString()));
    }

    [Fact]
    public async Task La_preautorizacion_valida_correo_motivo_horario_y_fecha_en_el_servidor()
    {
        var gestor = await ClienteAsync("gestor");
        var sinCorreo = await PersonaAsync(gestor);
        await api.EjecutarAsync("UPDATE persona SET correo = NULL WHERE id_persona = @p0", sinCorreo);
        var r = await Leer(await gestor.PostAsJsonAsync("/api/accesos", Visita(sinCorreo, _catAnfitrion, _sedeA, _areaA, _membresiaAdmin)), HttpStatusCode.BadRequest);
        Assert.Contains("correo electrónico válido", r.GetProperty("detail").GetString());

        var persona = await PersonaAsync(gestor, "otra@ejemplo.test");
        var sinHoras = new { idPersona = persona, idCategoriaAcceso = _catAnfitrion, idSede = _sedeA, idArea = _areaA, idMembresiaResponsable = _membresiaAdmin, modalidad = "Unica", fechaInicio = EnDias(1), motivo = "Visita" };
        Assert.Contains("hora de inicio", (await Leer(await gestor.PostAsJsonAsync("/api/accesos", sinHoras), HttpStatusCode.BadRequest)).GetProperty("detail").GetString());
        var pasada = new { idPersona = persona, idCategoriaAcceso = _catAnfitrion, idSede = _sedeA, idArea = _areaA, idMembresiaResponsable = _membresiaAdmin, modalidad = "Unica", fechaInicio = EnDias(-1), horaInicio = "08:00:00", horaFin = "10:00:00", motivo = "Visita" };
        await Leer(await gestor.PostAsJsonAsync("/api/accesos", pasada), HttpStatusCode.BadRequest);
        var horasInvertidas = new { idPersona = persona, idCategoriaAcceso = _catAnfitrion, idSede = _sedeA, idArea = _areaA, idMembresiaResponsable = _membresiaAdmin, modalidad = "Unica", fechaInicio = EnDias(1), horaInicio = "10:00:00", horaFin = "08:00:00", motivo = "Visita" };
        await Leer(await gestor.PostAsJsonAsync("/api/accesos", horasInvertidas), HttpStatusCode.BadRequest);
        Assert.Equal(0, await api.ScalarAsync<long>("SELECT count(*) FROM invitacion_acceso WHERE id_organizacion = @p0", _orgA));
    }

    [Fact]
    public async Task Las_categorias_sin_invitacion_siguen_igual_que_antes()
    {
        var gestor = await ClienteAsync("gestor");
        var id = await CrearAsync(gestor, await PersonaAsync(gestor), _catSinInvitacion);
        await EsperarCorreoAsync(m => m.CuerpoHtml.Contains("cid:qr")); // aprobación automática ⇒ QR de inmediato
        Assert.Null(await EstadoAsync(id));
        var detalle = await Leer(await gestor.GetAsync($"/api/accesos/{id}"), HttpStatusCode.OK);
        Assert.Equal(JsonValueKind.Null, detalle.GetProperty("invitacion").ValueKind);
        var admin = await ClienteAsync("admin");
        await Leer(await EntradaAsync(admin, id), HttpStatusCode.OK);
    }

    // ---------- Vista pública ----------

    [Fact]
    public async Task La_vista_publica_muestra_la_invitacion_sin_sesion_sin_ids_internos_ni_documento_completo()
    {
        var (_, id, token) = await InvitadoAsync();
        var respuesta = await Anonimo().GetAsync($"/api/publico/invitaciones/{token}");
        var texto = await respuesta.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("no-store", respuesta.Headers.CacheControl?.ToString());
        var inv = JsonDocument.Parse(texto).RootElement;
        Assert.Equal("PendienteConfirmacion", inv.GetProperty("estado").GetString());
        Assert.True(inv.GetProperty("puedeResponder").GetBoolean());
        var datos = inv.GetProperty("datos").EnumerateArray().ToDictionary(d => d.GetProperty("campo").GetString()!, d => d.GetProperty("valor").GetString()!);
        Assert.Equal($"Laura Gómez {_sufijo}", datos["Nombre"]);
        Assert.Matches(@"^CC \*{4}\d{4}$", datos["Identificacion"]);
        Assert.Equal("Sede Centro", datos["Ubicacion"]);
        Assert.Equal("Gerencia", datos["Unidad"]);
        Assert.Equal("Reunión comercial", datos["Motivo"]);
        Assert.DoesNotContain("idAutorizacion", texto);
        Assert.DoesNotContain("idOrganizacion", texto);
        Assert.DoesNotContain(Correo("admin"), texto);
        Assert.DoesNotContain("visitante@ejemplo.test", texto);

        foreach (var falso in new[] { "x", "token-inventado-0000000000000000000000000000", token + "a", id.ToString() })
            await Leer(await Anonimo().GetAsync($"/api/publico/invitaciones/{falso}"), HttpStatusCode.NotFound);
    }

    // ---------- Aceptar ----------

    [Fact]
    public async Task Aceptar_habilita_ingreso_envia_el_qr_avisa_al_equipo_y_no_admite_otra_respuesta()
    {
        var (gestor, id, token) = await InvitadoAsync();
        var admin = await ClienteAsync("admin");
        // Antes de aceptar: la entrada se deniega con el motivo y queda el intento.
        var denegada = await Leer(await EntradaAsync(admin, id), HttpStatusCode.Conflict);
        Assert.Contains("aún no ha confirmado", denegada.GetProperty("detail").GetString());
        await Leer(await gestor.PostAsync($"/api/accesos/{id}/reenviar-correo", null), HttpStatusCode.Conflict);

        var aceptada = await Leer(await Anonimo().PostAsync($"/api/publico/invitaciones/{token}/aceptar", null), HttpStatusCode.OK);
        Assert.Equal("Aceptada", aceptada.GetProperty("estado").GetString());
        Assert.False(aceptada.GetProperty("puedeResponder").GetBoolean());
        Assert.Equal("Aceptada", await EstadoAsync(id));
        // Respuesta repetida (doble clic, reintento): 409 sin cambios.
        await Leer(await Anonimo().PostAsync($"/api/publico/invitaciones/{token}/rechazar", JsonContent.Create(new { })), HttpStatusCode.Conflict);
        Assert.Equal("Aceptada", await EstadoAsync(id));

        // Avisos al responsable y a quien registró; el QR llega al visitante (acceso aprobado por la categoría).
        await EsperarCorreoAsync(m => m.Destinatario == Correo("admin") && m.Asunto.StartsWith("Invitación aceptada"));
        await EsperarCorreoAsync(m => m.Destinatario == Correo("gestor") && m.Asunto.StartsWith("Invitación aceptada"));
        var qr = await EsperarCorreoAsync(m => m.Destinatario == "visitante@ejemplo.test" && m.CuerpoHtml.Contains("cid:qr"));
        var tokenQr = Regex.Match(qr.CuerpoTexto, "/acceso/v/([A-Za-z0-9_.-]+)").Groups[1].Value;
        Assert.Equal("ACTIVO", (await Leer(await Anonimo().GetAsync($"/api/publico/carnet/{tokenQr}"), HttpStatusCode.OK)).GetProperty("estado").GetString());

        await Leer(await EntradaAsync(admin, id), HttpStatusCode.OK);
        Assert.Equal("IngresoRegistrado", await EstadoAsync(id));
        Assert.Equal("Visitante", await api.ScalarAsync<string>("SELECT tipo_actor FROM auditoria WHERE accion = 'AceptarInvitacion' AND id_registro = @p0", id.ToString()));
        Assert.Equal(1, await api.ScalarAsync<long>("SELECT count(*) FROM invitacion_acceso_transicion t JOIN invitacion_acceso i ON i.id_invitacion = t.id_invitacion WHERE i.id_autorizacion = @p0 AND t.estado_nuevo = 'Aceptada' AND t.actor_tipo = 'Visitante'", id));
    }

    [Fact]
    public async Task Con_flujo_de_aprobacion_el_qr_sale_al_aprobar_solo_si_el_visitante_ya_acepto()
    {
        var (_, id, token) = await InvitadoAsync(_catAnfitrion);
        var admin = await ClienteAsync("admin");
        await Leer(await Anonimo().PostAsync($"/api/publico/invitaciones/{token}/aceptar", null), HttpStatusCode.OK);
        await EsperarNotificacionesAsync(id);
        Assert.DoesNotContain(_correo.Copia(), m => m.CuerpoHtml.Contains("cid:qr")); // aún pendiente de aprobación
        await Leer(await admin.PostAsJsonAsync($"/api/accesos/{id}/aprobar", new { motivo = (string?)null }), HttpStatusCode.OK);
        await EsperarCorreoAsync(m => m.Destinatario == "visitante@ejemplo.test" && m.CuerpoHtml.Contains("cid:qr"));
    }

    [Fact]
    public async Task Dos_respuestas_simultaneas_dejan_una_sola_decision()
    {
        var (_, id, token) = await InvitadoAsync();
        var respuestas = await Task.WhenAll(
            Anonimo().PostAsync($"/api/publico/invitaciones/{token}/aceptar", null),
            Anonimo().PostAsync($"/api/publico/invitaciones/{token}/rechazar", JsonContent.Create(new { motivo = "No puedo" })));
        Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(1, await api.ScalarAsync<long>("SELECT count(*) FROM invitacion_acceso_transicion t JOIN invitacion_acceso i ON i.id_invitacion = t.id_invitacion WHERE i.id_autorizacion = @p0 AND t.actor_tipo = 'Visitante'", id));
    }

    // ---------- Rechazar ----------

    [Fact]
    public async Task Rechazar_registra_el_motivo_bloquea_ingreso_y_aprobacion_y_avisa_al_equipo()
    {
        var (_, id, token) = await InvitadoAsync(_catAnfitrion);
        var rechazada = await Leer(await Anonimo().PostAsJsonAsync($"/api/publico/invitaciones/{token}/rechazar", new { motivo = "Estaré de viaje" }), HttpStatusCode.OK);
        Assert.Equal("Rechazada", rechazada.GetProperty("estado").GetString());
        Assert.Equal("Estaré de viaje", await api.ScalarAsync<string>("SELECT motivo_rechazo FROM invitacion_acceso WHERE id_autorizacion = @p0", id));
        Assert.NotNull(await api.ScalarAsync<DateTime?>("SELECT respondida_en FROM invitacion_acceso WHERE id_autorizacion = @p0", id));

        var admin = await ClienteAsync("admin");
        Assert.Contains("rechazó la invitación", (await Leer(await admin.PostAsJsonAsync($"/api/accesos/{id}/aprobar", new { motivo = (string?)null }), HttpStatusCode.Conflict)).GetProperty("detail").GetString());
        var entrada = (await Leer(await EntradaAsync(admin, id), HttpStatusCode.Conflict)).GetProperty("detail").GetString();
        Assert.True(entrada!.Contains("rechazó la invitación"), entrada);
        var aviso = await EsperarCorreoAsync(m => m.Destinatario == Correo("admin") && m.Asunto.StartsWith("Invitación rechazada"));
        Assert.Contains("Estaré de viaje", aviso.CuerpoTexto);
        await EsperarCorreoAsync(m => m.Destinatario == Correo("gestor") && m.Asunto.StartsWith("Invitación rechazada"));
    }

    // ---------- Inconsistencias, corrección y reenvío ----------

    [Fact]
    public async Task Reportar_inconsistencias_corregir_y_reconfirmar_conserva_el_historial()
    {
        var (gestor, id, token) = await InvitadoAsync();
        // Validación del reporte.
        await Leer(await Anonimo().PostAsJsonAsync($"/api/publico/invitaciones/{token}/inconsistencias", new { items = Array.Empty<object>() }), HttpStatusCode.BadRequest);
        await Leer(await Anonimo().PostAsJsonAsync($"/api/publico/invitaciones/{token}/inconsistencias", new { items = new[] { new { campo = "Salario", valorCorrecto = "x" } } }), HttpStatusCode.BadRequest);

        var reporte = await Leer(await Anonimo().PostAsJsonAsync($"/api/publico/invitaciones/{token}/inconsistencias", new
        {
            items = new[] { new { campo = "Unidad", valorCorrecto = "Es en la sala de juntas" }, new { campo = "Motivo", valorCorrecto = "Entrevista" } },
            comentario = "Gracias",
        }), HttpStatusCode.OK);
        Assert.Equal("ConInconsistencias", reporte.GetProperty("estado").GetString());
        var aviso = await EsperarCorreoAsync(m => m.Destinatario == Correo("admin") && m.Asunto.StartsWith("Datos de la invitación por corregir"));
        Assert.Contains("Es en la sala de juntas", aviso.CuerpoTexto);

        var admin = await ClienteAsync("admin");
        Assert.Contains("inconsistencias", (await Leer(await EntradaAsync(admin, id), HttpStatusCode.Conflict)).GetProperty("detail").GetString());
        var detalle = await Leer(await gestor.GetAsync($"/api/accesos/{id}/invitacion"), HttpStatusCode.OK);
        var unidad = detalle.GetProperty("inconsistencias").EnumerateArray().Single(i => i.GetProperty("campo").GetString() == "Unidad");
        Assert.Equal("Gerencia", unidad.GetProperty("valorRegistrado").GetString());
        Assert.Equal("Es en la sala de juntas", unidad.GetProperty("valorSugerido").GetString());
        Assert.True(detalle.GetProperty("puedeCorregir").GetBoolean());

        // Solo lectura no corrige; el responsable pasa a corrección y corrige.
        var consulta = await ClienteAsync("consulta");
        Assert.Equal(HttpStatusCode.Forbidden, (await consulta.PutAsJsonAsync($"/api/accesos/{id}/invitacion/correccion", new { idArea = _areaA2 })).StatusCode);
        // El registro ya está aprobado (categoría automática): cambiar el destino exige además Autorizaciones·Editar.
        Assert.Equal(HttpStatusCode.Forbidden, (await gestor.PutAsJsonAsync($"/api/accesos/{id}/invitacion/correccion", new { idArea = _areaA2 })).StatusCode);
        Assert.Equal("EnCorreccion", (await Leer(await gestor.PostAsJsonAsync($"/api/accesos/{id}/invitacion/revisar", new { observacion = "Revisando" }), HttpStatusCode.OK)).GetProperty("estado").GetString());
        await Leer(await gestor.PutAsJsonAsync($"/api/accesos/{id}/invitacion/correccion", new { }), HttpStatusCode.BadRequest); // sin cambios ni observación
        var corregida = await Leer(await admin.PutAsJsonAsync($"/api/accesos/{id}/invitacion/correccion", new { idArea = _areaA2, motivo = "Entrevista", observacion = "Ajuste pedido por el visitante" }), HttpStatusCode.OK);
        Assert.Equal("PendienteConfirmacion", corregida.GetProperty("estado").GetString());
        var cambios = corregida.GetProperty("correcciones")[0].GetProperty("cambios").EnumerateArray().ToDictionary(c => c.GetProperty("campo").GetString()!, c => (c.GetProperty("anterior").GetString(), c.GetProperty("nuevo").GetString()));
        Assert.Equal(("Gerencia", "Sala de juntas"), cambios["Unidad"]);
        Assert.Equal(("Reunión comercial", "Entrevista"), cambios["Motivo"]);
        Assert.All(corregida.GetProperty("inconsistencias").EnumerateArray(), i => Assert.Equal("Resuelta", i.GetProperty("estado").GetString()));
        Assert.Equal(2, await api.ScalarAsync<long>("SELECT count(*) FROM invitacion_inconsistencia i JOIN invitacion_acceso a ON a.id_invitacion = i.id_invitacion WHERE a.id_autorizacion = @p0 AND i.id_correccion IS NOT NULL", id));
        Assert.Equal(_areaA2, await api.ScalarAsync<int>("SELECT id_area FROM autorizacion WHERE id_autorizacion = @p0", id));
        Assert.NotNull(await api.ScalarAsync<string>("SELECT valor_anterior FROM auditoria WHERE accion = 'CorregirInvitacion' AND id_registro = @p0", id.ToString()));

        // El enlace anterior deja de servir; el nuevo muestra lo corregido y se puede aceptar.
        var nuevo = await EsperarCorreoAsync(m => m.Destinatario == "visitante@ejemplo.test" && m.Asunto.StartsWith("Corregimos los datos"));
        var tokenNuevo = TokenDe(nuevo);
        Assert.NotEqual(token, tokenNuevo);
        await Leer(await Anonimo().GetAsync($"/api/publico/invitaciones/{token}"), HttpStatusCode.NotFound);
        var vista = await Leer(await Anonimo().GetAsync($"/api/publico/invitaciones/{tokenNuevo}"), HttpStatusCode.OK);
        Assert.Contains(vista.GetProperty("datos").EnumerateArray(), d => d.GetProperty("valor").GetString() == "Sala de juntas");
        await Leer(await Anonimo().PostAsync($"/api/publico/invitaciones/{tokenNuevo}/aceptar", null), HttpStatusCode.OK);
        Assert.Equal("Aceptada", await EstadoAsync(id));
    }

    [Fact]
    public async Task Reenviar_invalida_el_enlace_anterior_y_solo_aplica_mientras_espera_respuesta()
    {
        var (gestor, id, token) = await InvitadoAsync();
        var consulta = await ClienteAsync("consulta");
        Assert.Equal(HttpStatusCode.Forbidden, (await consulta.PostAsync($"/api/accesos/{id}/invitacion/reenviar", null)).StatusCode);
        await Leer(await gestor.PostAsync($"/api/accesos/{id}/invitacion/reenviar", null), HttpStatusCode.OK);
        await Leer(await Anonimo().GetAsync($"/api/publico/invitaciones/{token}"), HttpStatusCode.NotFound);
        var reenvio = await EsperarCorreoAsync(m => m.Asunto.StartsWith("Te recordamos tu invitación"));
        var tokenNuevo = TokenDe(reenvio);
        await EsperarNotificacionesAsync(id);
        Assert.Equal(2, await api.ScalarAsync<int>("SELECT envios FROM invitacion_acceso WHERE id_autorizacion = @p0", id));
        await Leer(await Anonimo().PostAsync($"/api/publico/invitaciones/{tokenNuevo}/aceptar", null), HttpStatusCode.OK);
        await Leer(await gestor.PostAsync($"/api/accesos/{id}/invitacion/reenviar", null), HttpStatusCode.Conflict);
    }

    // ---------- Cancelación, vencimiento, QR y aislamiento ----------

    [Fact]
    public async Task Cancelar_el_registro_cancela_la_invitacion_y_avisa_al_visitante_y_al_responsable()
    {
        var (gestor, id, token) = await InvitadoAsync();
        await Leer(await gestor.PostAsJsonAsync($"/api/accesos/{id}/cancelar", new { motivo = "Se reprogramó" }), HttpStatusCode.OK);
        Assert.Equal("Cancelada", await EstadoAsync(id));
        await Leer(await Anonimo().GetAsync($"/api/publico/invitaciones/{token}"), HttpStatusCode.NotFound);
        await EsperarCorreoAsync(m => m.Destinatario == "visitante@ejemplo.test" && m.Asunto.StartsWith("Tu invitación fue cancelada"));
        await EsperarCorreoAsync(m => m.Destinatario == Correo("admin") && m.Asunto.StartsWith("Invitación cancelada"));
    }

    [Fact]
    public async Task Una_invitacion_cuya_visita_ya_paso_queda_vencida_y_no_admite_respuestas()
    {
        var (gestor, id, token) = await InvitadoAsync();
        await api.EjecutarAsync("UPDATE autorizacion SET fecha_inicio = current_date - 3, fecha_fin = current_date - 2 WHERE id_autorizacion = @p0", id);
        var vista = await Leer(await Anonimo().GetAsync($"/api/publico/invitaciones/{token}"), HttpStatusCode.OK);
        Assert.Equal("Vencida", vista.GetProperty("estado").GetString());
        Assert.Equal("Vencida", await EstadoAsync(id));
        await Leer(await Anonimo().PostAsync($"/api/publico/invitaciones/{token}/aceptar", null), HttpStatusCode.NotFound); // el enlace quedó anulado
        await Leer(await gestor.PostAsync($"/api/accesos/{id}/invitacion/reenviar", null), HttpStatusCode.Conflict);
        var resumen = await Leer(await gestor.GetAsync("/api/accesos/invitaciones/resumen"), HttpStatusCode.OK);
        Assert.Equal(1, resumen.GetProperty("porEstado").GetProperty("Vencida").GetInt32());
    }

    [Fact]
    public async Task El_qr_solo_identifica_invitaciones_aceptadas()
    {
        var (_, id, token) = await InvitadoAsync();
        await Leer(await Anonimo().PostAsync($"/api/publico/invitaciones/{token}/aceptar", null), HttpStatusCode.OK);
        var qr = await EsperarCorreoAsync(m => m.CuerpoHtml.Contains("cid:qr"));
        var tokenQr = Regex.Match(qr.CuerpoTexto, "/acceso/v/([A-Za-z0-9_.-]+)").Groups[1].Value;
        // Si la invitación deja de estar aceptada (p. ej. corrección), el mismo QR queda INACTIVO al instante.
        await api.EjecutarAsync("UPDATE invitacion_acceso SET estado = 'ConInconsistencias' WHERE id_autorizacion = @p0", id);
        var carnet = await Leer(await Anonimo().GetAsync($"/api/publico/carnet/{tokenQr}"), HttpStatusCode.OK);
        Assert.Equal("INACTIVO", carnet.GetProperty("estado").GetString());
        Assert.Equal("InvitacionNoConfirmada", carnet.GetProperty("motivo").GetString());
    }

    [Fact]
    public async Task Otra_organizacion_no_ve_ni_gestiona_la_invitacion()
    {
        var (_, id, _) = await InvitadoAsync();
        var otra = await ClienteAsync("adminb");
        await Leer(await otra.GetAsync($"/api/accesos/{id}/invitacion"), HttpStatusCode.NotFound);
        await Leer(await otra.PostAsync($"/api/accesos/{id}/invitacion/reenviar", null), HttpStatusCode.NotFound);
        await Leer(await otra.PutAsJsonAsync($"/api/accesos/{id}/invitacion/correccion", new { motivo = "x", observacion = "x" }), HttpStatusCode.NotFound);
        var lista = await Leer(await otra.GetAsync("/api/accesos?estadoInvitacion=Todas"), HttpStatusCode.OK);
        Assert.Equal(0, lista.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task El_listado_filtra_por_estado_de_invitacion()
    {
        var (gestor, id, _) = await InvitadoAsync();
        var pendientes = await Leer(await gestor.GetAsync("/api/accesos?estadoInvitacion=PendienteConfirmacion"), HttpStatusCode.OK);
        Assert.Contains(pendientes.GetProperty("registros").EnumerateArray(), r => r.GetProperty("idAutorizacion").GetInt32() == id);
        var aceptadas = await Leer(await gestor.GetAsync("/api/accesos?estadoInvitacion=Aceptada"), HttpStatusCode.OK);
        Assert.DoesNotContain(aceptadas.GetProperty("registros").EnumerateArray(), r => r.GetProperty("idAutorizacion").GetInt32() == id);
        await Leer(await gestor.GetAsync("/api/accesos?estadoInvitacion=Inventado"), HttpStatusCode.BadRequest);
    }
}
